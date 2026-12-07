namespace Cirrova.Core.Models.Identity;

/// <summary>
/// Singleton row that stores platform-wide settings.
/// Only one row ever exists (Id = 1).
/// </summary>
public class PlatformSettings
{
    /// <summary>Always 1 — enforced as the singleton key.</summary>
    public int Id { get; set; } = 1;

    /// <summary>
    /// The email address used in the <em>From</em> field of all outbound emails sent by
    /// this Cirrova instance. Must be a licensed Exchange Online mailbox that the
    /// Cirrova app registration has <c>Mail.Send</c> access to.
    /// </summary>
    public string? EmailSenderAddress { get; set; }

    /// <summary>Display name shown alongside <see cref="EmailSenderAddress"/> in the From field.</summary>
    public string? EmailSenderDisplayName { get; set; }
}
