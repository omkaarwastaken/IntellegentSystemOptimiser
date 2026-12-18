using System.Collections.Generic;
using System.IO;
using System.Text;

namespace UtilitySuite.Shared.Common
{
    // Shared across all components: minimal parser for PowerShell's `ConvertTo-Csv -NoTypeInformation` output -
    // quoted fields, doubled quotes as escapes, commas allowed inside quotes. Every WMI-backed reader in this
    // suite goes through `Get-CimInstance ... | ConvertTo-Csv` + this parser rather than a System.Management
    // package reference, so none of the projects need a NuGet restore to build.
    public static class CsvUtil
    {
        public static List<string[]> Parse(string csvText)
        {
            var rows = new List<string[]>();
            using var reader = new StringReader(csvText);
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                if (string.IsNullOrEmpty(line) || line.StartsWith("#TYPE")) continue;
                rows.Add(ParseLine(line));
            }
            return rows;
        }

        private static string[] ParseLine(string line)
        {
            var fields = new List<string>();
            var current = new StringBuilder();
            var inQuotes = false;

            for (var i = 0; i < line.Length; i++)
            {
                var c = line[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"')
                        {
                            current.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        current.Append(c);
                    }
                }
                else if (c == '"')
                {
                    inQuotes = true;
                }
                else if (c == ',')
                {
                    fields.Add(current.ToString());
                    current.Clear();
                }
                else
                {
                    current.Append(c);
                }
            }

            fields.Add(current.ToString());
            return fields.ToArray();
        }
    }
}
