namespace Cirrova.Core.Models.Alerting;

/// <summary>Deserialized config for an Email-type <see cref="AlertChannel"/>.</summary>
public record EmailChannelConfig
{
    public EmailChannelRecipient[] Recipients { get; init; } = [];
}

public record EmailChannelRecipient(string Email, string? DisplayName = null);

/// <summary>Deserialized config for a Teams or Slack <see cref="AlertChannel"/>.</summary>
public record IncomingWebhookChannelConfig
{
    public string WebhookUrl { get; init; } = string.Empty;
}

/// <summary>Deserialized config for a custom Webhook <see cref="AlertChannel"/>.</summary>
public record WebhookChannelConfig
{
    public string Url { get; init; } = string.Empty;
    public string? SigningKey { get; init; }
    public Dictionary<string, string>? CustomHeaders { get; init; }
}
