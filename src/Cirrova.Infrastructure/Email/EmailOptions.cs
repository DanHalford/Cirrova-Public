using Microsoft.Extensions.Configuration;

namespace Cirrova.Infrastructure.Email;

/// <summary>
/// Outbound email, read from <c>Cirrova:Email</c>. Two transports are supported: SMTP
/// (<c>Cirrova:Email:Smtp:*</c>, the usual choice) and Microsoft Graph for Exchange Online
/// (<c>TenantId</c>, <c>ClientId</c>, <c>ClientSecret</c>). <see cref="Provider"/> picks one;
/// left empty, SMTP is used if its host is set, otherwise Graph if its credentials are set.
/// With neither, email is switched off and messages are discarded.
/// </summary>
public class EmailOptions
{
    public const string SectionName = "Cirrova:Email";

    /// <summary><c>Smtp</c>, <c>Graph</c>, or empty to choose automatically.</summary>
    public string? Provider { get; init; }

    public SmtpOptions Smtp { get; init; } = new();

    /// <summary>Microsoft Graph: Entra ID tenant of the app registration with <c>Mail.Send</c>.</summary>
    public string? TenantId { get; init; }
    public string? ClientId { get; init; }
    public string? ClientSecret { get; init; }

    public bool HasSmtp => !string.IsNullOrWhiteSpace(Smtp.Host);

    public bool HasGraph =>
        !string.IsNullOrWhiteSpace(TenantId) &&
        !string.IsNullOrWhiteSpace(ClientId) &&
        !string.IsNullOrWhiteSpace(ClientSecret);

    /// <summary>The transport to use, or <see cref="EmailProvider.None"/> when email is not configured.</summary>
    public EmailProvider ResolvedProvider => Provider?.Trim().ToLowerInvariant() switch
    {
        "smtp"  => HasSmtp ? EmailProvider.Smtp : EmailProvider.None,
        "graph" => HasGraph ? EmailProvider.Graph : EmailProvider.None,
        _       => HasSmtp ? EmailProvider.Smtp : HasGraph ? EmailProvider.Graph : EmailProvider.None,
    };

    public static EmailOptions FromConfiguration(IConfiguration configuration) =>
        configuration.GetSection(SectionName).Get<EmailOptions>() ?? new EmailOptions();
}

public enum EmailProvider
{
    None,
    Smtp,
    Graph,
}

/// <summary>SMTP relay settings, under <c>Cirrova:Email:Smtp</c>.</summary>
public class SmtpOptions
{
    public string? Host { get; init; }

    /// <summary>Default 587 (submission with STARTTLS).</summary>
    public int Port { get; init; } = 587;

    /// <summary>Leave empty for a relay that does not require authentication.</summary>
    public string? Username { get; init; }
    public string? Password { get; init; }

    /// <summary>
    /// <c>Auto</c> (default: implicit TLS on port 465, STARTTLS when offered otherwise),
    /// <c>StartTls</c> (required), <c>SslOnConnect</c> (implicit TLS) or <c>None</c>.
    /// </summary>
    public string Security { get; init; } = "Auto";
}

/// <summary>What the email transport is, for settings pages. Never holds secrets.</summary>
public sealed record EmailServiceInfo(EmailProvider Provider, string? Detail)
{
    public bool IsConfigured => Provider != EmailProvider.None;
}
