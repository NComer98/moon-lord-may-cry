#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace MoonLordMayCry.Sim;

public static class TraceCsvSerializer
{
    public const string Header = "tick,entity,x,y,vx,vy,onGround,state,flags";

    public static string Write(Trace trace)
    {
        ArgumentNullException.ThrowIfNull(trace);

        var sb = new StringBuilder();
        sb.Append(Header).Append('\n');

        foreach (TraceRow row in trace.Rows)
        {
            sb.Append(row.Tick.ToString(CultureInfo.InvariantCulture)).Append(',');
            sb.Append(row.Entity).Append(',');
            sb.Append(row.X.ToString("F4", CultureInfo.InvariantCulture)).Append(',');
            sb.Append(row.Y.ToString("F4", CultureInfo.InvariantCulture)).Append(',');
            sb.Append(row.Vx.ToString("F4", CultureInfo.InvariantCulture)).Append(',');
            sb.Append(row.Vy.ToString("F4", CultureInfo.InvariantCulture)).Append(',');
            sb.Append(row.OnGround ? '1' : '0').Append(',');
            sb.Append(row.State).Append(',');
            sb.Append(row.Flags).Append('\n');
        }

        return sb.ToString();
    }

    public static Trace Parse(string csv)
    {
        ArgumentNullException.ThrowIfNull(csv);

        string[] lines = csv.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
        var rows = new List<TraceRow>();
        bool headerRead = false;

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            if (!headerRead)
            {
                string trimmedHeader = line.TrimStart('\uFEFF').Trim();
                if (!string.Equals(trimmedHeader, Header, StringComparison.Ordinal))
                {
                    throw new FormatException(
                        $"Invalid trace CSV header on line {i + 1}: expected '{Header}', got '{trimmedHeader}'.");
                }

                headerRead = true;
                continue;
            }

            string[] parts = line.Split(',');
            if (parts.Length != 9)
            {
                throw new FormatException(
                    $"Invalid trace CSV row on line {i + 1}: expected 9 columns, got {parts.Length}.");
            }

            int tick = int.Parse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture);
            string entity = parts[1];
            float x = float.Parse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture);
            float y = float.Parse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture);
            float vx = float.Parse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture);
            float vy = float.Parse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture);
            bool onGround = parts[6] switch
            {
                "1" => true,
                "0" => false,
                _ => throw new FormatException($"Invalid onGround value '{parts[6]}' on line {i + 1}; expected '0' or '1'.")
            };
            string state = parts[7];
            string flags = parts[8];

            rows.Add(new TraceRow(tick, entity, x, y, vx, vy, onGround, state, flags));
        }

        if (!headerRead)
        {
            throw new FormatException("Trace CSV is empty or missing its header row.");
        }

        return new Trace(rows);
    }

    public static Trace ReadFromFile(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return Parse(File.ReadAllText(path));
    }
}
