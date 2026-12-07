using Azure.Identity;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using Microsoft.Graph.Users.Item.SendMail;

namespace Cirrova.Infrastructure.Email;

/// <summary>Sends email from an Exchange Online mailbox through Microsoft Graph (<c>Mail.Send</c> application permission).</summary>
public class GraphEmailService : IEmailService
{
    private readonly GraphServiceClient _graphClient;

    public GraphEmailService(EmailOptions options)
    {
        var credential = new ClientSecretCredential(
            options.TenantId,
            options.ClientId,
            options.ClientSecret);

        _graphClient = new GraphServiceClient(credential, ["https://graph.microsoft.com/.default"]);
    }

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
        var message = new Message
        {
            Subject = subject,
            Body = new ItemBody
            {
                ContentType = BodyType.Html,
                Content = htmlBody
            },
            From = new Recipient
            {
                EmailAddress = new EmailAddress
                {
                    Address = fromAddress,
                    Name = fromDisplayName
                }
            },
            ToRecipients =
            [
                new Recipient
                {
                    EmailAddress = new EmailAddress
                    {
                        Address = toAddress,
                        Name = toDisplayName
                    }
                }
            ]
        };

        if (attachments?.Count > 0)
        {
            message.Attachments = attachments.Select(a => (Attachment)new FileAttachment
            {
                Name = a.FileName,
                ContentType = a.ContentType,
                ContentBytes = a.Data
            }).ToList();
        }

        var requestBody = new SendMailPostRequestBody
        {
            Message = message,
            SaveToSentItems = false
        };

        await _graphClient.Users[fromAddress]
            .SendMail
            .PostAsync(requestBody, cancellationToken: cancellationToken);
    }
}
