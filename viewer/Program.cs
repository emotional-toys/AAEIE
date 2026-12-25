// Copyright (c) 2018-2026 Cartheur Research B.V.
// SPDX-License-Identifier: GPL-3.0-only

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

internal static class Program
{
    private const string ViewerName = "Cartheur Presents - Emotion Evidence Viewer";
    private static int Main(string[] args)
    {
        try
        {
            if (!TryParseArgs(args, out var bundlePath, out var outputPath, out var strict))
            {
                PrintUsage();
                return 2;
            }

            if (!Directory.Exists(bundlePath))
            {
                Console.Error.WriteLine("Bundle directory not found: " + bundlePath);
                return 2;
            }

            var evidenceJsonPath = Path.Combine(bundlePath, "evidence.json");
            var timelineCsvPath = Path.Combine(bundlePath, "timeline.csv");
            var diagramSvgPath = Path.Combine(bundlePath, "diagram.svg");
            var manifestPath = Path.Combine(bundlePath, "manifest.sha256.json");

            if (!File.Exists(evidenceJsonPath) || !File.Exists(timelineCsvPath) || !File.Exists(diagramSvgPath))
            {
                Console.Error.WriteLine("Bundle is missing one or more required files: evidence.json, timeline.csv, diagram.svg");
                return 2;
            }

            var verification = VerifyManifest(manifestPath, bundlePath);
            if (strict && !verification.AllMatched)
            {
                Console.Error.WriteLine("Manifest verification failed in strict mode.");
                PrintVerification(verification);
                return 3;
            }

            var evidence = ReadEvidenceSummary(evidenceJsonPath);
            var turns = ReadTurnsSummary(timelineCsvPath);
            var svg = File.ReadAllText(diagramSvgPath, Encoding.UTF8);
            var html = BuildHtml(bundlePath, evidence, turns, verification, svg);

            var target = string.IsNullOrWhiteSpace(outputPath)
                ? Path.Combine(bundlePath, "viewer-report.html")
                : Path.GetFullPath(outputPath);

            var outputDirectory = Path.GetDirectoryName(target);
            if (!string.IsNullOrWhiteSpace(outputDirectory))
            {
                Directory.CreateDirectory(outputDirectory);
            }

            File.WriteAllText(target, html, Encoding.UTF8);

            Console.WriteLine("Viewer report created: " + target);
            PrintVerification(verification);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Viewer failed: " + ex.Message);
            return 1;
        }
    }

    private static bool TryParseArgs(string[] args, out string bundlePath, out string outputPath, out bool strict)
    {
        bundlePath = string.Empty;
        outputPath = string.Empty;
        strict = false;
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg == "--bundle" && i + 1 < args.Length)
            {
                bundlePath = Path.GetFullPath(args[++i]);
                continue;
            }

            if (arg == "--out" && i + 1 < args.Length)
            {
                outputPath = args[++i];
                continue;
            }

            if (arg == "--strict")
            {
                strict = true;
            }
        }

        return !string.IsNullOrWhiteSpace(bundlePath);
    }

    private static void PrintUsage()
    {
        Console.WriteLine(ViewerName);
        Console.WriteLine("Usage:");
        Console.WriteLine("  dotnet run --project viewer/EmotionEvidence.Viewer.csproj -- --bundle <path> [--out <html path>] [--strict]");
    }

    private static ManifestVerification VerifyManifest(string manifestPath, string bundlePath)
    {
        var result = new ManifestVerification();
        if (!File.Exists(manifestPath))
        {
            result.MissingManifest = true;
            return result;
        }

        using var stream = File.OpenRead(manifestPath);
        using var doc = JsonDocument.Parse(stream);
        if (!doc.RootElement.TryGetProperty("files", out var filesElement) || filesElement.ValueKind != JsonValueKind.Object)
        {
            result.MalformedManifest = true;
            return result;
        }

        foreach (var fileEntry in filesElement.EnumerateObject())
        {
            var fileName = fileEntry.Name;
            var expectedHash = fileEntry.Value.GetString() ?? string.Empty;
            var filePath = Path.Combine(bundlePath, fileName);
            if (!File.Exists(filePath))
            {
                result.FileResults.Add(new FileVerification(fileName, expectedHash, string.Empty, false, true));
                continue;
            }

            var actualHash = ComputeSha256Hex(filePath);
            var matched = string.Equals(expectedHash, actualHash, StringComparison.OrdinalIgnoreCase);
            result.FileResults.Add(new FileVerification(fileName, expectedHash, actualHash, matched, false));
        }

        return result;
    }

    private static string ComputeSha256Hex(string path)
    {
        using var stream = File.OpenRead(path);
        var hash = SHA256.HashData(stream);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static EvidenceSummary ReadEvidenceSummary(string evidenceJsonPath)
    {
        using var stream = File.OpenRead(evidenceJsonPath);
        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;
        var summary = new EvidenceSummary();
        summary.UserName = ReadString(root, "UserName");
        summary.Personality = ReadString(root, "Personality");
        summary.Episodes = ReadInt(root, "Episodes");
        summary.LastAction = ReadString(root, "LastAction");
        summary.LastReward = ReadDouble(root, "LastReward");
        summary.ExportedAtUtc = ReadString(root, "ExportedAtUtc");

        if (root.TryGetProperty("EmotionCounts", out var emotionCounts) && emotionCounts.ValueKind == JsonValueKind.Object)
        {
            foreach (var kv in emotionCounts.EnumerateObject())
            {
                summary.EmotionCounts[kv.Name] = kv.Value.GetInt32();
            }
        }

        return summary;
    }

    private static TurnsSummary ReadTurnsSummary(string timelineCsvPath)
    {
        var lines = File.ReadAllLines(timelineCsvPath, Encoding.UTF8);
        var summary = new TurnsSummary();
        if (lines.Length <= 1)
        {
            return summary;
        }

        var rewardSum = 0.0;
        var confidenceSum = 0.0;
        var engagementSum = 0.0;
        var rewardCount = 0;
        var confidenceCount = 0;
        var engagementCount = 0;

        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var parts = SplitCsv(line);
            if (parts.Count < 8)
            {
                continue;
            }

            summary.Turns++;
            summary.Records.Add(new TimelineRecord(parts[0], parts[1], parts.Count > 8 && !string.IsNullOrWhiteSpace(parts[8]) ? parts[8] : "unknown (legacy)",
                string.IsNullOrWhiteSpace(parts[2]) ? "unavailable" : parts[2], parts[4],
                string.IsNullOrWhiteSpace(parts[5]) ? "not applied" : parts[5],
                parts.Count > 9 ? (parts[9].Equals("true", StringComparison.OrdinalIgnoreCase) ? "yes" : "no") : "unknown (legacy)"));

            if (double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var confidence))
            {
                confidenceSum += confidence;
                confidenceCount++;
            }
            if (double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var engagement))
            {
                engagementSum += engagement;
                engagementCount++;
            }
            if (double.TryParse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture, out var reward))
            {
                rewardSum += reward;
                rewardCount++;
            }
        }

        summary.AverageConfidence = confidenceCount > 0 ? confidenceSum / confidenceCount : null;
        summary.AverageEngagement = engagementCount > 0 ? engagementSum / engagementCount : null;
        summary.AverageReward = rewardCount > 0 ? rewardSum / rewardCount : null;
        return summary;
    }

    private static List<string> SplitCsv(string line)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"' && (i + 1 >= line.Length || line[i + 1] != '"'))
            {
                inQuotes = !inQuotes;
                continue;
            }
            if (c == '"' && i + 1 < line.Length && line[i + 1] == '"')
            {
                current.Append('"');
                i++;
                continue;
            }
            if (c == ',' && !inQuotes)
            {
                result.Add(current.ToString());
                current.Clear();
                continue;
            }
            current.Append(c);
        }
        result.Add(current.ToString());
        return result;
    }

    private static string BuildHtml(string bundlePath, EvidenceSummary evidence, TurnsSummary turns, ManifestVerification verification, string svg)
    {
        var escapedBundle = Html(bundlePath);
        var verificationState = verification.AllMatched ? "PASS" : "CHECK";
        var verificationClass = verification.AllMatched ? "ok" : "warn";
        var builder = new StringBuilder();
        builder.AppendLine("<!doctype html>");
        builder.AppendLine("<html lang=\"en\"><head><meta charset=\"utf-8\">");
        builder.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        builder.AppendLine("<title>" + ViewerName + "</title>");
        builder.AppendLine("<style>");
        builder.AppendLine("body{font-family:Segoe UI,Arial,sans-serif;background:#f3f6fb;color:#1d2633;margin:0;padding:24px}");
        builder.AppendLine(".panel{background:#fff;border:1px solid #dce3ef;border-radius:12px;padding:16px;margin-bottom:16px}");
        builder.AppendLine(".row{display:flex;gap:12px;flex-wrap:wrap}");
        builder.AppendLine(".chip{padding:8px 12px;border-radius:999px;background:#edf2ff;border:1px solid #d6e0ff}");
        builder.AppendLine(".ok{color:#0a7a2f}.warn{color:#955f00}");
        builder.AppendLine("table{border-collapse:collapse;width:100%}th,td{border:1px solid #e4e8f1;padding:8px;text-align:left}");
        builder.AppendLine("h1,h2{margin:0 0 12px 0}");
        builder.AppendLine("</style></head><body>");
        builder.AppendLine("<div class=\"panel\"><h1>" + ViewerName + "</h1>");
        builder.AppendLine("<div>Bundle: <code>" + escapedBundle + "</code></div>");
        builder.AppendLine("<div class=\"" + verificationClass + "\">Manifest Verification: " + verificationState + "</div></div>");

        builder.AppendLine("<div class=\"panel\"><h2>Session Summary</h2><div class=\"row\">");
        builder.AppendLine("<div class=\"chip\">User: " + Html(evidence.UserName) + "</div>");
        builder.AppendLine("<div class=\"chip\">Personality: " + Html(evidence.Personality) + "</div>");
        builder.AppendLine("<div class=\"chip\">Episodes: " + evidence.Episodes + "</div>");
        builder.AppendLine("<div class=\"chip\">Last Action: " + Html(evidence.LastAction) + "</div>");
        builder.AppendLine("<div class=\"chip\">Last Reward: " + (evidence.Episodes > 0 ? evidence.LastReward.ToString("0.000", CultureInfo.InvariantCulture) : "not applied") + "</div>");
        builder.AppendLine("<div class=\"chip\">Turns: " + turns.Turns + "</div>");
        builder.AppendLine("</div></div>");

        builder.AppendLine("<div class=\"panel\"><h2>Averages</h2><div class=\"row\">");
        builder.AppendLine("<div class=\"chip\">Confidence: " + FormatAverage(turns.AverageConfidence) + "</div>");
        builder.AppendLine("<div class=\"chip\">Engagement: " + FormatAverage(turns.AverageEngagement) + "</div>");
        builder.AppendLine("<div class=\"chip\">Reward: " + FormatAverage(turns.AverageReward) + "</div>");
        builder.AppendLine("</div></div>");

        builder.AppendLine("<div class=\"panel\"><h2>Observation timeline</h2><p>Labels are estimates; suggested actions do not establish an effect on later observations. Rewards on a row refer to the preceding confirmed action.</p><table><thead><tr><th>Time (UTC)</th><th>Source</th><th>Label</th><th>Confidence</th><th>Suggested action</th><th>Action applied</th><th>Reward applied</th></tr></thead><tbody>");
        foreach (var turn in turns.Records)
        {
            builder.AppendLine("<tr><td>" + Html(turn.Timestamp) + "</td><td>" + Html(turn.Source) + "</td><td>" + Html(turn.Emotion) + "</td><td>" + Html(turn.Confidence) + "</td><td>" + Html(turn.Action) + "</td><td>" + Html(turn.ActionApplied) + "</td><td>" + Html(turn.Reward) + "</td></tr>");
        }
        builder.AppendLine("</tbody></table></div>");

        builder.AppendLine("<div class=\"panel\"><h2>Emotion Counts</h2><div class=\"row\">");
        foreach (var kv in evidence.EmotionCounts.OrderBy(k => k.Key))
        {
            builder.AppendLine("<div class=\"chip\">" + Html(kv.Key) + ": " + kv.Value + "</div>");
        }
        builder.AppendLine("</div></div>");

        builder.AppendLine("<div class=\"panel\"><h2>Integrity Detail</h2><table><thead><tr><th>File</th><th>Expected SHA256</th><th>Actual SHA256</th><th>Status</th></tr></thead><tbody>");
        foreach (var file in verification.FileResults)
        {
            var status = file.IsMissing ? "Missing" : file.Matched ? "Match" : "Mismatch";
            builder.AppendLine("<tr><td>" + Html(file.FileName) + "</td><td><code>" + Html(file.ExpectedHash) + "</code></td><td><code>" + Html(file.ActualHash) + "</code></td><td>" + status + "</td></tr>");
        }
        builder.AppendLine("</tbody></table></div>");

        builder.AppendLine("<div class=\"panel\"><h2>Diagram</h2>");
        builder.AppendLine(svg);
        builder.AppendLine("</div>");
        builder.AppendLine("</body></html>");
        return builder.ToString();
    }

    private static void PrintVerification(ManifestVerification verification)
    {
        if (verification.MissingManifest)
        {
            Console.WriteLine("Manifest: missing");
            return;
        }
        if (verification.MalformedManifest)
        {
            Console.WriteLine("Manifest: malformed");
            return;
        }
        foreach (var file in verification.FileResults)
        {
            var status = file.IsMissing ? "missing" : file.Matched ? "match" : "mismatch";
            Console.WriteLine(file.FileName + ": " + status);
        }
    }

    private static string ReadString(JsonElement root, string propertyName)
    {
        return root.TryGetProperty(propertyName, out var element) ? (element.GetString() ?? string.Empty) : string.Empty;
    }

    private static int ReadInt(JsonElement root, string propertyName)
    {
        return root.TryGetProperty(propertyName, out var element) && element.TryGetInt32(out var value) ? value : 0;
    }

    private static double ReadDouble(JsonElement root, string propertyName)
    {
        return root.TryGetProperty(propertyName, out var element) && element.TryGetDouble(out var value) ? value : 0.0;
    }

    private static string Html(string text)
    {
        return (text ?? string.Empty)
            .Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal)
            .Replace("'", "&#39;", StringComparison.Ordinal);
    }

    private static string FormatAverage(double? value) => value.HasValue ? value.Value.ToString("0.000", CultureInfo.InvariantCulture) : "unavailable";

    private sealed class EvidenceSummary
    {
        public string UserName { get; set; } = string.Empty;
        public string Personality { get; set; } = string.Empty;
        public int Episodes { get; set; }
        public string LastAction { get; set; } = string.Empty;
        public double LastReward { get; set; }
        public string ExportedAtUtc { get; set; } = string.Empty;
        public Dictionary<string, int> EmotionCounts { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class TurnsSummary
    {
        public int Turns { get; set; }
        public double? AverageConfidence { get; set; }
        public double? AverageEngagement { get; set; }
        public double? AverageReward { get; set; }
        public List<TimelineRecord> Records { get; } = new();
    }

    private sealed record TimelineRecord(string Timestamp, string Emotion, string Source, string Confidence, string Action, string Reward, string ActionApplied);

    private sealed class ManifestVerification
    {
        public bool MissingManifest { get; set; }
        public bool MalformedManifest { get; set; }
        public List<FileVerification> FileResults { get; } = new List<FileVerification>();
        public bool AllMatched
        {
            get
            {
                if (MissingManifest || MalformedManifest || FileResults.Count == 0)
                {
                    return false;
                }
                return FileResults.All(x => x.Matched && !x.IsMissing);
            }
        }
    }

    private sealed class FileVerification
    {
        public FileVerification(string fileName, string expectedHash, string actualHash, bool matched, bool isMissing)
        {
            FileName = fileName;
            ExpectedHash = expectedHash;
            ActualHash = actualHash;
            Matched = matched;
            IsMissing = isMissing;
        }

        public string FileName { get; }
        public string ExpectedHash { get; }
        public string ActualHash { get; }
        public bool Matched { get; }
        public bool IsMissing { get; }
    }
}
