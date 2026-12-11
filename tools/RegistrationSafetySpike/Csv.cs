using System.Text;

namespace RegistrationSafetySpike;

/// <summary>A tiny RFC-4180 CSV reader (quoted fields may hold commas, quotes and line breaks).</summary>
public static class Csv
{
    /// <summary>Reads a CSV file into rows keyed by the header row's column names.</summary>
    /// <param name="path">The file.</param>
    /// <returns>One dictionary per data row (a short row's missing cells read as empty).</returns>
    /// <exception cref="IOException">The file cannot be read.</exception>
    public static List<Dictionary<string, string>> ReadTable(string path)
    {
        var rows = Parse(File.ReadAllText(path, Encoding.UTF8));
        var table = new List<Dictionary<string, string>>();
        if (rows.Count == 0) return table;
        var header = rows[0];
        for (int r = 1; r < rows.Count; r++)
        {
            if (rows[r].Count == 1 && rows[r][0].Length == 0) continue;
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int c = 0; c < header.Count; c++) d[header[c]] = c < rows[r].Count ? rows[r][c] : "";
            table.Add(d);
        }
        return table;
    }

    /// <summary>Splits CSV text into rows of cells.</summary>
    /// <param name="text">The whole file (a leading byte-order mark is ignored).</param>
    /// <returns>The rows.</returns>
    public static List<List<string>> Parse(string text)
    {
        if (text.Length > 0 && text[0] == '﻿') text = text[1..];
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (quoted)
            {
                if (ch == '"') { if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; } else quoted = false; }
                else cell.Append(ch);
            }
            else if (ch == '"') quoted = true;
            else if (ch == ',') { row.Add(cell.ToString()); cell.Clear(); }
            else if (ch == '\n' || ch == '\r')
            {
                if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(cell.ToString()); cell.Clear();
                rows.Add(row); row = [];
            }
            else cell.Append(ch);
        }
        if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row); }
        return rows;
    }
}
