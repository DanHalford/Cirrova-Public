using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Cirrova.Infrastructure.Email;

/// <summary>Sends email through an SMTP relay with MailKit. A connection is opened per message.</summary>
public class SmtpEmailService(EmailOptions options) : IEmailService
{
    private readonly SmtpOptions _smtp = options.Smtp;
    private readonly string _host = options.Smtp.Host
        ?? throw new InvalidOperationException("Cirrova:Email:Smtp:Host is required for SMTP email.");

    public async Task SendAsync(
        string fromAddress,
        string fromDisplayName,
        string toAddress,
        string toDisplayName,
        string subject,
        string htmlBody,
        IReadOnlyList<EmailAttachment>? attachments = null,
        CancellationToken cancellationToken = default)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(fromDisplayName, fromAddress));
        message.To.Add(new MailboxAddress(toDisplayName, toAddress));
        message.Subject = subject;

        var body = new BodyBuilder { HtmlBody = htmlBody };
        if (attachments is not null)
        {
            foreach (var a in attachments)
                body.Attachments.Add(a.FileName, a.Data, ContentType.Parse(a.ContentType));
        }
        message.Body = body.ToMessageBody();

        using var client = new SmtpClient();
        await client.ConnectAsync(_host, _smtp.Port, ParseSecurity(_smtp.Security), cancellationToken);
        if (!string.IsNullOrEmpty(_smtp.Username))
            await client.AuthenticateAsync(_smtp.Username, _smtp.Password ?? string.Empty, cancellationToken);
        await client.SendAsync(new SendRequest(message), cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);
    }

    internal static SecureSocketOptions ParseSecurity(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "none"         => SecureSocketOptions.None,
        "starttls"     => SecureSocketOptions.StartTls,
        "sslonconnect" => SecureSocketOptions.SslOnConnect,
        _              => SecureSocketOptions.Auto,
    };
}
