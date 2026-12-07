using Cirrova.Core.Models.Licensing;

namespace Cirrova.Core.Interfaces;

public enum LicenceStatus
{
    /// <summary>Licence file is present, signature is valid, and the licence has not yet expired.</summary>
    Valid,

    /// <summary>Licence file was valid but the expiry date has passed.</summary>
    Expired,

    /// <summary>Licence file is present but the signature or claims are invalid.</summary>
    Invalid,

    /// <summary>A licence file path was configured but the file could not be read (missing or inaccessible).</summary>
    FileReadError,

    /// <summary>No licence file path or public key has been configured.</summary>
    NotConfigured,
}

public interface ILicenceService
{
    LicenceStatus Status { get; }

    /// <summary>
    /// The parsed claims from the licence file.
    /// Populated for <see cref="LicenceStatus.Valid"/> and <see cref="LicenceStatus.Expired"/>;
    /// null for <see cref="LicenceStatus.Invalid"/> and <see cref="LicenceStatus.NotConfigured"/>.
    /// </summary>
    LicenceClaims? Claims { get; }

    /// <summary>
    /// Describes where the licence token was loaded from.
    /// "KeyVault" when sourced from <c>Cirrova:Licence:Token</c> (inline config / Key Vault);
    /// the resolved file path when sourced from <c>Cirrova:Licence:FilePath</c>;
    /// null when <see cref="LicenceStatus.NotConfigured"/>.
    /// </summary>
    string? LicenceSource { get; }

    /// <summary>
    /// True when the licence was loaded from <c>Cirrova:Licence:Token</c> (Key Vault / inline config).
    /// False when loaded from a file path. Null when not configured.
    /// </summary>
    bool? IsKeyVaultSource { get; }
}
