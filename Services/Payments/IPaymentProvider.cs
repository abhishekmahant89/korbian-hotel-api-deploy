using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyApi.Models;

namespace MyApi.Services.Payments;

/// <summary>
/// Provider abstraction interface for dynamic UPI and digital QR payments.
/// Decouples POS and billing architecture from specific payment gateways.
/// </summary>
public interface IPaymentProvider
{
    string ProviderName { get; }

    /// <summary>
    /// Generates a unique Dynamic QR code for a specific bill and amount.
    /// </summary>
    Task<CreateDynamicQrResult> CreateDynamicQrAsync(CreateDynamicQrRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Queries the payment provider's official Transaction Status API.
    /// </summary>
    Task<PaymentStatusResult> GetPaymentStatusAsync(string providerOrderId, string? transactionId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Processes and verifies incoming payment provider webhooks.
    /// </summary>
    Task<WebhookProcessResult> ProcessWebhookAsync(string payload, IDictionary<string, string> headers, CancellationToken cancellationToken = default);

    /// <summary>
    /// Issues a refund for a previously successful transaction.
    /// </summary>
    Task<RefundResult> RefundAsync(RefundRequest request, CancellationToken cancellationToken = default);
}
