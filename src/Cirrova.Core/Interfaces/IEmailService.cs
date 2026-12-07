using Cirrova.Core.Models;

namespace Cirrova.Core.Interfaces;

public interface IEmailService
{
    Task SendAsync(
        string fromAddress,
        string fromDisplayName,
        string toAddress,
        string toDisplayName,
        string subject,
        string htmlBody,
        IReadOnlyList<EmailAttachment>? attachments = null,
        CancellationToken cancellationToken = default);
}
