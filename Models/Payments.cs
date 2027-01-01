using System;
using System.Collections.Generic;

namespace MyApi.Models;

public static class PaymentStatuses
{
    public const string Pending = "Pending";
    public const string Processing = "Processing";
    public const string Success = "Success";
    public const string Failed = "Failed";
    public const string Expired = "Expired";
    public const string Cancelled = "Cancelled";
    public const string Unknown = "Unknown";
}

public static class TableStatuses
{
    public const string Available = "Available";
    public const string Occupied = "Occupied";
    public const string Billed = "Billed";
    public const string Paid = "Paid";
}

public class PaymentRecord
{
    public int Id { get; set; }
    public string PosOrderId { get; set; } = string.Empty;
    public int? OrderId { get; set; }
    public string InvoiceId { get; set; } = string.Empty;
    public int? TableId { get; set; }
    public string TableNumber { get; set; } = "Counter";
    public string Provider { get; set; } = "Paytm";
    public string? ProviderQrId { get; set; }
    public string ProviderOrderId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal PaidAmount { get; set; }
    public string? TransactionId { get; set; }
    public string PaymentStatus { get; set; } = PaymentStatuses.Pending;
    public string PaymentMode { get; set; } = "UPI";
    public string? PayerVpa { get; set; }
    public string? QrDataString { get; set; }
    public string? QrImageBase64 { get; set; }
    public string? RawResponse { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PaidAt { get; set; }
    public DateTime ExpiresAt { get; set; }
}

public class RestaurantTable
{
    public int Id { get; set; }
    public string TableNumber { get; set; } = string.Empty;
    public int Capacity { get; set; } = 4;
    public string Status { get; set; } = TableStatuses.Available;
    public int? CurrentOrderId { get; set; }
    public decimal CurrentBillAmount { get; set; } = 0m;
    public string LastPaymentStatus { get; set; } = "None";
    public string? ActiveOrderJson { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class CreateDynamicQrRequest
{
    public string PosOrderId { get; set; } = string.Empty;
    public int? OrderId { get; set; }
    public string InvoiceId { get; set; } = string.Empty;
    public int? TableId { get; set; }
    public string TableNumber { get; set; } = "Counter";
    public decimal Amount { get; set; }
    public string? CustomerPhone { get; set; }
    public string? Description { get; set; }
    public int ExpiryMinutes { get; set; } = 10;
}

public class CreateDynamicQrResult
{
    public bool Success { get; set; }
    public string PosOrderId { get; set; } = string.Empty;
    public string ProviderOrderId { get; set; } = string.Empty;
    public string? ProviderQrId { get; set; }
    public string? QrDataString { get; set; }
    public string? QrImageBase64 { get; set; }
    public decimal Amount { get; set; }
    public string Status { get; set; } = PaymentStatuses.Pending;
    public DateTime ExpiresAt { get; set; }
    public string? ErrorMessage { get; set; }
}

public class PaymentStatusResult
{
    public bool Success { get; set; }
    public string Status { get; set; } = PaymentStatuses.Unknown;
    public string PosOrderId { get; set; } = string.Empty;
    public string ProviderOrderId { get; set; } = string.Empty;
    public string? TransactionId { get; set; }
    public decimal Amount { get; set; }
    public decimal PaidAmount { get; set; }
    public string? PayerVpa { get; set; }
    public DateTime? PaidAt { get; set; }
    public string? RawResponse { get; set; }
    public string? ErrorMessage { get; set; }
}

public class WebhookProcessResult
{
    public bool IsValid { get; set; }
    public string Status { get; set; } = PaymentStatuses.Unknown;
    public string PosOrderId { get; set; } = string.Empty;
    public string ProviderOrderId { get; set; } = string.Empty;
    public string? TransactionId { get; set; }
    public decimal Amount { get; set; }
    public decimal PaidAmount { get; set; }
    public string? PayerVpa { get; set; }
    public DateTime? PaidAt { get; set; }
    public string? ErrorMessage { get; set; }
    public bool IsDuplicate { get; set; }
}

public class RefundRequest
{
    public string PosOrderId { get; set; } = string.Empty;
    public string ProviderOrderId { get; set; } = string.Empty;
    public string TransactionId { get; set; } = string.Empty;
    public decimal RefundAmount { get; set; }
    public string Reason { get; set; } = "Customer requested cancellation";
}

public class RefundResult
{
    public bool Success { get; set; }
    public string RefundId { get; set; } = string.Empty;
    public decimal RefundAmount { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? ErrorMessage { get; set; }
}

public class TablePaymentReportItem
{
    public string TableNumber { get; set; } = string.Empty;
    public string BillNumber { get; set; } = string.Empty;
    public decimal OrderAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public string PaymentMode { get; set; } = "UPI";
    public string UpiProvider { get; set; } = "Paytm";
    public string? TransactionId { get; set; }
    public string PaymentStatus { get; set; } = string.Empty;
    public DateTime? PaymentTime { get; set; }
}

public class PaymentNotificationDto
{
    public string PosOrderId { get; set; } = string.Empty;
    public string InvoiceId { get; set; } = string.Empty;
    public string TableNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal PaidAmount { get; set; }
    public string PaymentStatus { get; set; } = string.Empty;
    public string? TransactionId { get; set; }
    public string? PayerVpa { get; set; }
    public DateTime? PaidAt { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class TableTransferRequest
{
    public string FromTable { get; set; } = string.Empty;
    public string ToTable { get; set; } = string.Empty;
    public string? Reason { get; set; } = "Customer shifted table";
    public bool NotifyKitchen { get; set; } = true;
}

public class TableTransferResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string FromTable { get; set; } = string.Empty;
    public string ToTable { get; set; } = string.Empty;
    public decimal TransferredAmount { get; set; }
    public string NewStatus { get; set; } = string.Empty;
    public DateTime TransferredAt { get; set; } = DateTime.UtcNow;
}
