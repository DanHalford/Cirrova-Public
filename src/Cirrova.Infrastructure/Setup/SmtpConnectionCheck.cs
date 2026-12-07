using Cirrova.Infrastructure.Email;
using MailKit.Net.Smtp;

namespace Cirrova.Infrastructure.Setup;

/// <summary>Connects (and signs in, when credentials are given) to an SMTP server without sending anything.</summary>
public static class SmtpConnectionCheck
{
    /// <returns>Null on success, otherwise what went wrong.</returns>
    public static async Task<string?> RunAsync(
        string host, int port, string? username, string? password, string? security, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(host)) return "Enter the SMTP server's host name.";
        if (port is < 1 or > 65535)         return "The port must be between 1 and 65535.";

        using var client = new SmtpClient { Timeout = 15_000 };
        try
        {
            await client.ConnectAsync(host.Trim(), port, SmtpEmailService.ParseSecurity(security), ct);
            if (!string.IsNullOrEmpty(username))
                await client.AuthenticateAsync(username, password ?? string.Empty, ct);
            await client.DisconnectAsync(quit: true, ct);
            return null;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }
}
