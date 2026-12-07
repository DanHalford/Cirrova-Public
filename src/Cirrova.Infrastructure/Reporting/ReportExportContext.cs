namespace Cirrova.Infrastructure.Reporting;

/// <summary>
/// Data required to render a report as PDF or Excel.
/// </summary>
public record ReportExportContext(
    string OrganisationName,
    byte[]? LogoData,
    string ReportName,
    string GeneratedBy,
    DateTime GeneratedAt,
    string[] Headers,
    List<string[]> Rows);
