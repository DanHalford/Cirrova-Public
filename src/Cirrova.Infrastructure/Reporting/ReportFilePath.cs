namespace Cirrova.Infrastructure.Reporting;

internal static class ReportFilePath
{
    public static string For(Guid organisationId, Guid reportId, Guid runId) =>
        $"{organisationId}/{reportId}/{runId}.csv";
}
