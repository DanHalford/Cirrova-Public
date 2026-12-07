using Cirrova.Core.Models;

namespace Cirrova.Core.Interfaces;

/// <summary>Resolves an Azure TokenCredential from stored tenancy credential configuration.</summary>
public interface ICredentialResolver
{
    /// <summary>Returns an <c>Azure.Core.TokenCredential</c> cast as object to keep Core free of the Azure SDK dependency.</summary>
    object Resolve(TenancyCredential credential);
}
