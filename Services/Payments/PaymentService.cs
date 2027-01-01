using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using MyApi.Hubs;
using MyApi.Models;

namespace MyApi.Services.Payments;

public class PaymentService
{
    private readonly PosDbContext _db;
    private readonly IPaymentProvider _paymentProvider;
    private readonly IHubContext<PaymentHub> _hubContext;

    public PaymentService(
        PosDbContext db, 
        IPaymentProvider paymentProvider, 
        IHubContext<PaymentHub> hubContext)
    {
        _db = db;
        _paymentProvider = paymentProvider;
        _hubContext = hubContext;
    }

    public async Task<CreateDynamicQrResult> CreateQrPaymentAsync(
        CreateDynamicQrRequest request, 
        CancellationToken cancellationToken = default)
    {
        if (request.Amount <= 0)
        {
            return new CreateDynamicQrResult
            {
                Success = false,
                ErrorMessage = "Invalid amount: Payment amount must be greater than zero."
            };
        }

        // Generate unique POS Order ID if not provided
        if (string.IsNullOrWhiteSpace(request.PosOrderId))
        {
            request.PosOrderId = $"POS-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpper()}";
        }

        // Generate provider dynamic QR
        var qrResult = await _paymentProvider.CreateDynamicQrAsync(request, cancellationToken);
        if (!qrResult.Success)
        {
            return qrResult;
        }

        // Find or associate table
        RestaurantTable? table = null;
        if (!string.IsNullOrWhiteSpace(request.TableNumber))
        {
            table = await _db.RestaurantTables.FirstOrDefaultAsync(t => t.TableNumber == request.TableNumber, cancellationToken);
        }

        // Save PaymentRecord in PostgreSQL
        var payment = new PaymentRecord
        {
            PosOrderId = request.PosOrderId,
            OrderId = request.OrderId,
            InvoiceId = request.InvoiceId,
            TableId = table?.Id ?? request.TableId,
            TableNumber = request.TableNumber,
            Provider = _paymentProvider.ProviderName,
            ProviderOrderId = qrResult.ProviderOrderId,
            ProviderQrId = qrResult.ProviderQrId,
            Amount = request.Amount,
            PaidAmount = 0m,
            PaymentStatus = PaymentStatuses.Pending,
            PaymentMode = "UPI",
            QrDataString = qrResult.QrDataString,
            QrImageBase64 = qrResult.QrImageBase64,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = qrResult.ExpiresAt
        };

        _db.PaymentRecords.Add(payment);

        // Update table status to Billed
        if (table != null)
        {
            table.Status = TableStatuses.Billed;
            table.CurrentBillAmount = request.Amount;
            table.LastPaymentStatus = PaymentStatuses.Pending;
            table.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);

        // Notify POS screens via SignalR
        var notification = new PaymentNotificationDto
        {
            PosOrderId = payment.PosOrderId,
            InvoiceId = payment.InvoiceId,
            TableNumber = payment.TableNumber,
            Amount = payment.Amount,
            PaymentStatus = payment.PaymentStatus,
            Message = "Dynamic UPI QR generated. Awaiting customer scan."
        };

        await _hubContext.Clients.All.SendAsync("PaymentUpdated", notification, cancellationToken);
        if (table != null)
        {
            await _hubContext.Clients.All.SendAsync("TableStatusUpdated", table, cancellationToken);
        }

        return qrResult;
    }

    public async Task<PaymentStatusResult> CheckAndVerifyStatusAsync(
        string posOrderId, 
        string? transactionId = null, 
        CancellationToken cancellationToken = default)
    {
        var payment = await _db.PaymentRecords.FirstOrDefaultAsync(p => p.PosOrderId == posOrderId, cancellationToken);
        if (payment == null)
        {
            return new PaymentStatusResult
            {
                Success = false,
                Status = PaymentStatuses.Unknown,
                ErrorMessage = $"Payment record for PosOrderId '{posOrderId}' not found."
            };
        }

        // Idempotency: If already paid, return success immediately
        if (payment.PaymentStatus == PaymentStatuses.Success)
        {
            return new PaymentStatusResult
            {
                Success = true,
                Status = PaymentStatuses.Success,
                PosOrderId = payment.PosOrderId,
                ProviderOrderId = payment.ProviderOrderId,
                TransactionId = payment.TransactionId,
                Amount = payment.Amount,
                PaidAmount = payment.PaidAmount,
                PayerVpa = payment.PayerVpa,
                PaidAt = payment.PaidAt
            };
        }

        // Check if QR expired
        if (DateTime.UtcNow > payment.ExpiresAt)
        {
            payment.PaymentStatus = PaymentStatuses.Expired;
            payment.ErrorMessage = "QR expired without customer payment.";
            await _db.SaveChangesAsync(cancellationToken);

            await _hubContext.Clients.All.SendAsync("PaymentUpdated", new PaymentNotificationDto
            {
                PosOrderId = payment.PosOrderId,
                InvoiceId = payment.InvoiceId,
                TableNumber = payment.TableNumber,
                Amount = payment.Amount,
                PaymentStatus = PaymentStatuses.Expired,
                Message = "UPI QR has expired."
            }, cancellationToken);

            return new PaymentStatusResult
            {
                Success = false,
                Status = PaymentStatuses.Expired,
                PosOrderId = payment.PosOrderId,
                ErrorMessage = "Payment QR code has expired."
            };
        }

        // Query official gateway API
        var statusResult = await _paymentProvider.GetPaymentStatusAsync(payment.ProviderOrderId, transactionId, cancellationToken);

        if (statusResult.Status == PaymentStatuses.Success)
        {
            await MarkPaymentSuccessAsync(payment, statusResult.TransactionId ?? transactionId ?? $"UPI{DateTime.UtcNow:yyyyMMddHHmmss}", statusResult.PayerVpa, cancellationToken);
        }
        else if (statusResult.Status == PaymentStatuses.Failed)
        {
            payment.PaymentStatus = PaymentStatuses.Failed;
            payment.ErrorMessage = statusResult.ErrorMessage;
            await _db.SaveChangesAsync(cancellationToken);

            await _hubContext.Clients.All.SendAsync("PaymentUpdated", new PaymentNotificationDto
            {
                PosOrderId = payment.PosOrderId,
                InvoiceId = payment.InvoiceId,
                TableNumber = payment.TableNumber,
                Amount = payment.Amount,
                PaymentStatus = PaymentStatuses.Failed,
                Message = "Payment failed or declined."
            }, cancellationToken);
        }

        return statusResult;
    }

    public async Task<WebhookProcessResult> ProcessWebhookAsync(
        string payload, 
        IDictionary<string, string> headers, 
        CancellationToken cancellationToken = default)
    {
        var webhookResult = await _paymentProvider.ProcessWebhookAsync(payload, headers, cancellationToken);
        if (!webhookResult.IsValid)
        {
            return webhookResult;
        }

        var payment = await _db.PaymentRecords.FirstOrDefaultAsync(
            p => p.ProviderOrderId == webhookResult.ProviderOrderId, cancellationToken);

        if (payment == null)
        {
            webhookResult.ErrorMessage = $"Order '{webhookResult.ProviderOrderId}' not found in database.";
            return webhookResult;
        }

        // Idempotency: Prevent duplicate payment processing
        if (payment.PaymentStatus == PaymentStatuses.Success)
        {
            webhookResult.IsDuplicate = true;
            return webhookResult;
        }

        if (webhookResult.Status == PaymentStatuses.Success)
        {
            await MarkPaymentSuccessAsync(payment, webhookResult.TransactionId ?? $"TXN_{Guid.NewGuid():N}", webhookResult.PayerVpa, cancellationToken);
        }
        else if (webhookResult.Status == PaymentStatuses.Failed)
        {
            payment.PaymentStatus = PaymentStatuses.Failed;
            payment.ErrorMessage = "Payment failed according to provider webhook.";
            await _db.SaveChangesAsync(cancellationToken);
        }

        return webhookResult;
    }

    public async Task<PaymentRecord> MarkPaymentSuccessAsync(
        PaymentRecord payment, 
        string transactionId, 
        string? payerVpa = null, 
        CancellationToken cancellationToken = default)
    {
        // Prevent duplicate processing
        if (payment.PaymentStatus == PaymentStatuses.Success)
        {
            return payment;
        }

        payment.PaymentStatus = PaymentStatuses.Success;
        payment.PaidAmount = payment.Amount;
        payment.TransactionId = transactionId;
        payment.PayerVpa = payerVpa ?? "upi.user@bank";
        payment.PaidAt = DateTime.UtcNow;

        // Update related Order if it exists
        if (payment.OrderId.HasValue)
        {
            var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == payment.OrderId.Value, cancellationToken);
            if (order != null)
            {
                // Order marked as paid
                order.PaymentStatus = "Paid";
                order.PaymentMethod = "UPI";
                order.TransactionId = transactionId;
            }
        }
        else if (!string.IsNullOrWhiteSpace(payment.InvoiceId))
        {
            var order = await _db.Orders.FirstOrDefaultAsync(o => o.OrderNumber == payment.InvoiceId, cancellationToken);
            if (order != null)
            {
                order.PaymentStatus = "Paid";
                order.PaymentMethod = "UPI";
                order.TransactionId = transactionId;
            }
        }

        // Update Restaurant Table
        RestaurantTable? table = null;
        if (payment.TableId.HasValue)
        {
            table = await _db.RestaurantTables.FirstOrDefaultAsync(t => t.Id == payment.TableId.Value, cancellationToken);
        }
        else if (!string.IsNullOrWhiteSpace(payment.TableNumber))
        {
            table = await _db.RestaurantTables.FirstOrDefaultAsync(t => t.TableNumber == payment.TableNumber, cancellationToken);
        }

        if (table != null)
        {
            table.Status = TableStatuses.Paid;
            table.LastPaymentStatus = PaymentStatuses.Success;
            table.CurrentBillAmount = 0m;
            table.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);

        // Real-time broadcast to all WPF POS screens
        var notify = new PaymentNotificationDto
        {
            PosOrderId = payment.PosOrderId,
            InvoiceId = payment.InvoiceId,
            TableNumber = payment.TableNumber,
            Amount = payment.Amount,
            PaidAmount = payment.PaidAmount,
            PaymentStatus = PaymentStatuses.Success,
            TransactionId = payment.TransactionId,
            PayerVpa = payment.PayerVpa,
            PaidAt = payment.PaidAt,
            Message = $"✓ Payment of ₹{payment.PaidAmount:N2} confirmed via UPI (UTR: {payment.TransactionId})!"
        };

        await _hubContext.Clients.All.SendAsync("PaymentUpdated", notify, cancellationToken);
        if (table != null)
        {
            await _hubContext.Clients.All.SendAsync("TableStatusUpdated", table, cancellationToken);
        }

        return payment;
    }

    public async Task<List<TablePaymentReportItem>> GetTableWisePaymentReportAsync(
        DateTime? startDate = null, 
        DateTime? endDate = null, 
        string? tableFilter = null, 
        string? statusFilter = null, 
        CancellationToken cancellationToken = default)
    {
        var start = (startDate ?? DateTime.UtcNow.Date).ToUniversalTime();
        var end = (endDate ?? DateTime.UtcNow.Date.AddDays(1)).ToUniversalTime();

        var query = _db.PaymentRecords
            .Where(p => p.CreatedAt >= start && p.CreatedAt <= end);

        if (!string.IsNullOrWhiteSpace(tableFilter) && !tableFilter.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(p => p.TableNumber == tableFilter);
        }

        if (!string.IsNullOrWhiteSpace(statusFilter) && !statusFilter.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(p => p.PaymentStatus == statusFilter);
        }

        var list = await query
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new TablePaymentReportItem
            {
                TableNumber = p.TableNumber,
                BillNumber = p.InvoiceId,
                OrderAmount = p.Amount,
                PaidAmount = p.PaidAmount,
                PaymentMode = p.PaymentMode,
                UpiProvider = p.Provider,
                TransactionId = p.TransactionId,
                PaymentStatus = p.PaymentStatus,
                PaymentTime = p.PaidAt ?? p.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return list;
    }
}
