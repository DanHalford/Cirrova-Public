using System.Text;

namespace Cirrova.Infrastructure.Reporting;

internal static class CsvParser
{
    internal static (string[] Headers, List<string[]> Rows) Parse(string csvContent)
    {
        var allLines = csvContent.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (allLines.Length == 0)
            return ([], []);

        var headers = SplitLine(allLines[0].TrimEnd('\r'));
        var rows = allLines.Skip(1)
            .Select(l => l.TrimEnd('\r'))
            .Where(l => l.Length > 0)
            .Select(SplitLine)
            .ToList();

        return (headers, rows);
    }

    private static string[] SplitLine(string line)
    {
        var fields = new List<string>();
        var i = 0;
        while (i < line.Length)
        {
            if (line[i] == '"')
            {
                i++;
                var sb = new StringBuilder();
                while (i < line.Length)
                {
                    if (line[i] == '"' && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        sb.Append('"');
                        i += 2;
                    }
                    else if (line[i] == '"')
                    {
                        i++;
                        break;
                    }
                    else
                    {
                        sb.Append(line[i++]);
                    }
                }
                fields.Add(sb.ToString());
                if (i < line.Length && line[i] == ',') i++;
            }
            else
            {
                var end = line.IndexOf(',', i);
                if (end == -1) { fields.Add(line[i..]); break; }
                fields.Add(line[i..end]);
                i = end + 1;
            }
        }
        return [.. fields];
    }
}
