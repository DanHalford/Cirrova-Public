namespace Cirrova.Api.Models.Requests
{
    /// <summary>Request body for DELETE /api/runs/{id}.</summary>
    public sealed class DeleteRunRequest
    {
        /// <summary>Whether to force the deletion of the run regardless of state.</summary>
        public bool? Force { get; init; } = false;

        /// <summary>Whether to also delete run from database</summary>
        public bool? Purge { get; init; } = false;
    }
}
