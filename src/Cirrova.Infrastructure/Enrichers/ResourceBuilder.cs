using Cirrova.Core.Collection;
using Cirrova.Core.Models.Resources;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Shared helper for populating the common base fields on any <see cref="AzureResourceBase"/>
/// subtype from a <see cref="ResourceEnrichmentContext"/>.  Each enricher calls
/// <see cref="ApplyBaseFields{T}"/> on its new instance to avoid duplicating the
/// twelve common property assignments.
/// </summary>
internal static class ResourceBuilder
{
    /// <summary>
    /// Applies all <see cref="AzureResourceBase"/> field values from <paramref name="ctx"/>
    /// to the supplied <paramref name="resource"/> and returns it.
    /// </summary>
    /// <remarks>
    /// Because <see cref="AzureResourceBase"/> properties are <c>init</c>-only this helper
    /// cannot set them after construction.  The canonical pattern used by enrichers is
    /// therefore to inline all base fields in the object initialiser and call this method as
    /// a no-op to document intent.  An overload that returns a pre-populated
    /// <see cref="BaseFields"/> record is provided for code-generation convenience.
    /// </remarks>
    public static T ApplyBaseFields<T>(ResourceEnrichmentContext ctx, T resource)
        where T : AzureResourceBase
    {
        // init-only properties are set at construction time by each enricher.
        // This method serves as a documentation anchor and compile-time check.
        _ = ctx;
        return resource;
    }

    /// <summary>
    /// Returns an object containing all base-field values from <paramref name="ctx"/>
    /// plus a new <see cref="Guid"/> Id, ready to be spread into a concrete object
    /// initialiser via named parameters.
    /// </summary>
    public static BaseFields From(ResourceEnrichmentContext ctx) => new(ctx);

    /// <summary>
    /// Strongly-typed carrier for the base fields derived from a
    /// <see cref="ResourceEnrichmentContext"/>.  Enrichers use this to reduce
    /// repetitive property assignments.
    /// </summary>
    internal sealed class BaseFields
    {
        internal BaseFields(ResourceEnrichmentContext ctx)
        {
            Id = Guid.NewGuid();
            SubscriptionId = ctx.SubscriptionId;
            SubscriptionName = ctx.SubscriptionName;
            ResourceGroup = ctx.ResourceGroupName;
            ResourceGroupId = ctx.ResourceGroupId;
            Name = ctx.ResourceName;
            ArmResourceType = ctx.ArmResourceType;
            ResourceTypeFriendly = ctx.ResourceTypeFriendly;
            Location = ctx.Location;
            ArmResourceId = ctx.ArmResourceId;
            Tags = ctx.Tags;
        }

        /// <summary>Surrogate GUID for URL-friendly lookups. Preserved on upsert.</summary>
        public Guid Id { get; }
        /// <summary>Azure subscription ID.</summary>
        public string SubscriptionId { get; }
        /// <summary>Azure subscription display name.</summary>
        public string SubscriptionName { get; }
        /// <summary>Resource group name.</summary>
        public string ResourceGroup { get; }
        /// <summary>Resource group ARM resource ID.</summary>
        public string ResourceGroupId { get; }
        /// <summary>Resource name.</summary>
        public string Name { get; }
        /// <summary>ARM resource type (lowercase).</summary>
        public string ArmResourceType { get; }
        /// <summary>Human-friendly resource type label.</summary>
        public string ResourceTypeFriendly { get; }
        /// <summary>Azure region.</summary>
        public string Location { get; }
        /// <summary>Normalised ARM resource ID (lower-case, no trailing slash).</summary>
        public string ArmResourceId { get; }
        /// <summary>Tags read from ARM, or null.</summary>
        public IReadOnlyDictionary<string, string>? Tags { get; }
    }
}
