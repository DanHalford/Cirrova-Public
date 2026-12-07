using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;

namespace Cirrova.Infrastructure.Email;

/// <summary>
/// No-op email service used when email credentials are not configured.
/// Silently discards all send requests.
/// </summary>
internal sealed class NullEmailService : IEmailService
{
    public Task SendAsync(
        string fromAddress,
        string fromDisplayName,
        string toAddress,
        string toDisplayName,
        string subject,
        string htmlBody,
        IReadOnlyList<EmailAttachment>? attachments = null,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
