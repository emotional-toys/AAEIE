// Copyright (c) 2018-2026 Cartheur Research B.V.
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Cartheur.Interactive.Henry
{
    internal static class EmotionalDiagramExporter
    {
        public static bool ExportEvidenceBundle(string outputRootDirectory, EmotionalLearningSnapshot snapshot, out string bundleDirectory, out string errorMessage)
        {
            bundleDirectory = string.Empty;
            errorMessage = string.Empty;
            try
            {
                if (snapshot == null)
                {
                    errorMessage = "Snapshot is null.";
                    return false;
                }

                var root = string.IsNullOrWhiteSpace(outputRootDirectory)
                    ? Path.Combine(AppContext.BaseDirectory, "artifacts", "emotion-evidence")
                    : outputRootDirectory;
                Directory.CreateDirectory(root);

                var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                bundleDirectory = Path.Combine(root, "emotion-evidence-" + stamp + "-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(bundleDirectory);

                var jsonPath = Path.Combine(bundleDirectory, "evidence.json");
                var csvPath = Path.Combine(bundleDirectory, "timeline.csv");
                var svgPath = Path.Combine(bundleDirectory, "diagram.svg");
                var manifestPath = Path.Combine(bundleDirectory, "manifest.sha256.json");

                var json = JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(jsonPath, json, Encoding.UTF8);
                File.WriteAllText(csvPath, BuildCsv(snapshot), Encoding.UTF8);
                File.WriteAllText(svgPath, BuildObservationDiagram(snapshot), Encoding.UTF8);

                var manifest = new
                {
                    exportedAtUtc = DateTime.UtcNow,
                    user = snapshot.UserName,
                    personality = snapshot.Personality,
                    files = new Dictionary<string, string>
                    {
                        ["evidence.json"] = ComputeSha256Hex(jsonPath),
                        ["timeline.csv"] = ComputeSha256Hex(csvPath),
                        ["diagram.svg"] = ComputeSha256Hex(svgPath)
                    }
                };

                File.WriteAllText(manifestPath, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }

        private static string BuildCsv(EmotionalLearningSnapshot snapshot)
        {
            var sb = new StringBuilder();
            sb.AppendLine("timestamp_utc,user_emotion,confidence,engagement,action,reward,input_length,output_length,source,action_applied");
            foreach (var turn in snapshot.Turns)
            {
                sb.Append(turn.TimestampUtc.ToString("O", CultureInfo.InvariantCulture)).Append(',')
                  .Append(Escape(turn.UserEmotion)).Append(',')
                  .Append(turn.Confidence?.ToString("0.000", CultureInfo.InvariantCulture) ?? "").Append(',')
                  .Append(turn.EngagementScore?.ToString("0.000", CultureInfo.InvariantCulture) ?? "").Append(',')
                  .Append(Escape(turn.Action)).Append(',')
                  .Append(turn.Reward?.ToString("0.000", CultureInfo.InvariantCulture) ?? "").Append(',')
                  .Append(turn.UserInputLength.ToString(CultureInfo.InvariantCulture)).Append(',')
                  .Append(turn.OutputLength.ToString(CultureInfo.InvariantCulture)).Append(',')
                  .Append(Escape(turn.Source)).Append(',')
                  .Append(turn.ActionApplied ? "true" : "false")
                  .AppendLine();
            }
            return sb.ToString();
        }

        private static string BuildObservationDiagram(EmotionalLearningSnapshot snapshot)
        {
            var height = 125 + snapshot.Turns.Count * 32;
            var sb = new StringBuilder();
            sb.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"1100\" height=\"{height}\" viewBox=\"0 0 1100 {height}\">");
            sb.AppendLine("<rect width=\"100%\" height=\"100%\" fill=\"#f7f8fb\"/>");
            sb.AppendLine("<text x=\"24\" y=\"32\" font-family=\"Arial\" font-size=\"22\">Observation timeline</text>");
            sb.AppendLine("<text x=\"24\" y=\"56\" font-family=\"Arial\" font-size=\"13\">Estimates only; rewards refer to the preceding confirmed action and do not establish cause.</text>");
            sb.AppendLine("<text x=\"24\" y=\"90\" font-family=\"Arial\" font-size=\"14\" font-weight=\"bold\">Time (UTC)                     Source              Label              Confidence              Suggested action              Reward</text>");
            var y = 116;
            foreach (var turn in snapshot.Turns)
            {
                var confidence = turn.Confidence?.ToString("0.000", CultureInfo.InvariantCulture) ?? "unavailable";
                var reward = turn.Reward?.ToString("0.000", CultureInfo.InvariantCulture) ?? "not applied";
                sb.AppendLine($"<text x=\"24\" y=\"{y}\" font-family=\"monospace\" font-size=\"13\">{EscapeXml(turn.TimestampUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))}</text>");
                sb.AppendLine($"<text x=\"230\" y=\"{y}\" font-family=\"Arial\" font-size=\"13\">{EscapeXml(turn.Source ?? "unknown")}</text>");
                sb.AppendLine($"<text x=\"340\" y=\"{y}\" font-family=\"Arial\" font-size=\"13\">{EscapeXml(turn.UserEmotion)}</text>");
                sb.AppendLine($"<text x=\"470\" y=\"{y}\" font-family=\"Arial\" font-size=\"13\">{confidence}</text>");
                sb.AppendLine($"<text x=\"650\" y=\"{y}\" font-family=\"Arial\" font-size=\"13\">{EscapeXml(turn.Action)} ({(turn.ActionApplied ? "applied" : "suggested")})</text>");
                sb.AppendLine($"<text x=\"810\" y=\"{y}\" font-family=\"Arial\" font-size=\"13\">{reward}</text>");
                y += 32;
            }
            sb.AppendLine("</svg>");
            return sb.ToString();
        }

        private static string BuildSvg(EmotionalLearningSnapshot snapshot)
        {
            const int width = 1120;
            const int height = 620;
            const double pieCx = 230;
            const double pieCy = 280;
            const double pieR = 140;
            const double trendX = 430;
            const double trendY = 110;
            const double trendW = 600;
            const double trendH = 340;

            var happy = snapshot.EmotionCounts.TryGetValue("Happy", out var happyCount) ? happyCount : 0;
            var neutral = snapshot.EmotionCounts.TryGetValue("Neutral", out var neutralCount) ? neutralCount : 0;
            var sad = snapshot.EmotionCounts.TryGetValue("Sad", out var sadCount) ? sadCount : 0;
            var total = Math.Max(1, happy + neutral + sad);
            var happyPct = (100.0 * happy) / total;
            var neutralPct = (100.0 * neutral) / total;
            var sadPct = (100.0 * sad) / total;

            var sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
            sb.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {width} {height}\">");
            sb.AppendLine("<rect x=\"0\" y=\"0\" width=\"100%\" height=\"100%\" fill=\"#f7f8fb\"/>");
            sb.AppendLine("<text x=\"30\" y=\"40\" font-size=\"24\" font-family=\"Arial\" fill=\"#1a1a1a\">Emotional Experience Evidence Diagram</text>");
            sb.AppendLine($"<text x=\"30\" y=\"70\" font-size=\"14\" font-family=\"Arial\" fill=\"#505050\">User: {EscapeXml(snapshot.UserName)} | Personality: {EscapeXml(snapshot.Personality)} | Episodes: {snapshot.Episodes}</text>");

            var start = -90.0;
            start = AppendPieSlice(sb, pieCx, pieCy, pieR, start, 360.0 * happy / total, "#3cb371");
            start = AppendPieSlice(sb, pieCx, pieCy, pieR, start, 360.0 * neutral / total, "#5f9ea0");
            _ = AppendPieSlice(sb, pieCx, pieCy, pieR, start, 360.0 * sad / total, "#cc4c4c");

            sb.AppendLine($"<circle cx=\"{pieCx.ToString(CultureInfo.InvariantCulture)}\" cy=\"{pieCy.ToString(CultureInfo.InvariantCulture)}\" r=\"64\" fill=\"#f7f8fb\"/>");
            sb.AppendLine("<text x=\"110\" y=\"470\" font-size=\"14\" font-family=\"Arial\" fill=\"#3cb371\">Happy</text>");
            sb.AppendLine("<text x=\"200\" y=\"470\" font-size=\"14\" font-family=\"Arial\" fill=\"#5f9ea0\">Neutral</text>");
            sb.AppendLine("<text x=\"305\" y=\"470\" font-size=\"14\" font-family=\"Arial\" fill=\"#cc4c4c\">Sad</text>");
            sb.AppendLine($"<text x=\"110\" y=\"495\" font-size=\"13\" font-family=\"Arial\" fill=\"#303030\">Happy: {happy}  Neutral: {neutral}  Sad: {sad}</text>");
            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "<text x=\"110\" y=\"516\" font-size=\"12\" font-family=\"Arial\" fill=\"#505050\">Share: Happy {0:0.#}%  Neutral {1:0.#}%  Sad {2:0.#}%</text>",
                happyPct,
                neutralPct,
                sadPct));

            sb.AppendLine($"<rect x=\"{trendX}\" y=\"{trendY}\" width=\"{trendW}\" height=\"{trendH}\" fill=\"#ffffff\" stroke=\"#d7dce5\" stroke-width=\"1\"/>");
            sb.AppendLine($"<line x1=\"{trendX}\" y1=\"{trendY + trendH / 2}\" x2=\"{trendX + trendW}\" y2=\"{trendY + trendH / 2}\" stroke=\"#d1d1d1\" stroke-dasharray=\"4,4\"/>");
            sb.AppendLine($"<text x=\"{trendX}\" y=\"{trendY - 12}\" font-size=\"16\" font-family=\"Arial\" fill=\"#1a1a1a\">User Mood Trendline</text>");

            var trendCoordinates = BuildTrendCoordinates(snapshot, trendX, trendY, trendW, trendH);
            var points = BuildTrendPointsText(trendCoordinates);
            if (!string.IsNullOrWhiteSpace(points))
            {
                sb.AppendLine($"<polyline fill=\"none\" stroke=\"#2f5fd0\" stroke-width=\"2\" points=\"{points}\"/>");

                var valences = BuildValenceSeries(snapshot);
                var trendSegment = FindStrongestUpwardSegment(valences);
                var manifestationIndex = trendSegment.StartIndex >= 0
                    ? trendSegment.StartIndex
                    : Math.Min(
                        trendCoordinates.Count - 1,
                        Math.Max(0, (int)Math.Round((trendCoordinates.Count - 1) * 0.58, MidpointRounding.AwayFromZero)));
                var slopeIndex = trendSegment.AnchorIndex >= 0
                    ? trendSegment.AnchorIndex
                    : Math.Min(
                        trendCoordinates.Count - 1,
                        Math.Max(0, (int)Math.Round((trendCoordinates.Count - 1) * 0.72, MidpointRounding.AwayFromZero)));

                var manifestationPoint = trendCoordinates[manifestationIndex];
                var slopePoint = trendCoordinates[slopeIndex];
                var userX = Math.Max(trendX + 8.0, Math.Min(trendX + trendW - 62.0, slopePoint.X - 16.0));
                var userY = Math.Max(trendY + 8.0, Math.Min(trendY + trendH - 62.0, slopePoint.Y - 44.0));
                var supertoyX = trendX + 14.0;
                var supertoyY = trendY + trendH - 44.0;
                var arrowStartX = supertoyX + 34.0;
                var arrowY = supertoyY + 14.0;
                var arrowEndX = trendX + trendW - 20.0;
                var manifestationX = Math.Max(arrowStartX + 6.0, Math.Min(arrowEndX - 6.0, manifestationPoint.X));
                var userArrowStartX = userX + 30.0;
                var userArrowStartY = userY + 16.0;
                var userArrowEndX = userArrowStartX + 16.0;
                var userArrowEndY = userArrowStartY - 10.0;
                var correlation = ComputeRewardToValenceGainCorrelation(snapshot, valences);
                var correlationText = string.Format(CultureInfo.InvariantCulture, "r={0:0.00}", correlation);

                sb.AppendLine(BuildUserIconSvg(userX, userY, 0.85));
                sb.AppendLine(BuildSupertoyIconSvg(supertoyX, supertoyY, 0.85));
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "<line x1=\"{0:0.##}\" y1=\"{1:0.##}\" x2=\"{2:0.##}\" y2=\"{3:0.##}\" stroke=\"#607888\" stroke-width=\"2\" stroke-dasharray=\"5,4\"/>",
                    arrowStartX, arrowY, arrowEndX, arrowY));
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "<polygon points=\"{0:0.##},{1:0.##} {2:0.##},{3:0.##} {4:0.##},{5:0.##}\" fill=\"#607888\"/>",
                    arrowEndX, arrowY, arrowEndX - 8.0, arrowY - 4.0, arrowEndX - 8.0, arrowY + 4.0));
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "<line x1=\"{0:0.##}\" y1=\"{1:0.##}\" x2=\"{2:0.##}\" y2=\"{3:0.##}\" stroke=\"#6a7d8f\" stroke-width=\"1.6\" stroke-dasharray=\"2.5,3\"/>",
                    manifestationX, arrowY, manifestationX, manifestationPoint.Y));
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "<circle cx=\"{0:0.##}\" cy=\"{1:0.##}\" r=\"3.2\" fill=\"#ffffff\" stroke=\"#6a7d8f\" stroke-width=\"1.4\"/>",
                    manifestationPoint.X, manifestationPoint.Y));
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "<line x1=\"{0:0.##}\" y1=\"{1:0.##}\" x2=\"{2:0.##}\" y2=\"{3:0.##}\" stroke=\"#2f5fd0\" stroke-width=\"2\"/>",
                    userArrowStartX, userArrowStartY, userArrowEndX, userArrowEndY));
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "<polygon points=\"{0:0.##},{1:0.##} {2:0.##},{3:0.##} {4:0.##},{5:0.##}\" fill=\"#2f5fd0\"/>",
                    userArrowEndX, userArrowEndY, userArrowEndX - 7.0, userArrowEndY - 1.8, userArrowEndX - 4.1, userArrowEndY + 5.1));
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "<text x=\"{0:0.##}\" y=\"{1:0.##}\" font-size=\"10\" font-family=\"Arial\" fill=\"#5a6a77\">trend correlation {2}</text>",
                    trendX + 8.0,
                    trendY + trendH - 8.0,
                    EscapeXml(correlationText)));
            }

            var scaleLabelX = trendX + trendW - 84;
            sb.AppendLine($"<text x=\"{scaleLabelX}\" y=\"{trendY + 14}\" font-size=\"12\" font-family=\"Arial\" fill=\"#4b4b4b\">Happy (+1)</text>");
            sb.AppendLine($"<text x=\"{scaleLabelX}\" y=\"{trendY + (trendH / 2) + 4}\" font-size=\"12\" font-family=\"Arial\" fill=\"#4b4b4b\">Neutral (0)</text>");
            sb.AppendLine($"<text x=\"{scaleLabelX}\" y=\"{trendY + trendH - 6}\" font-size=\"12\" font-family=\"Arial\" fill=\"#4b4b4b\">Sad (-1)</text>");
            sb.AppendLine($"<text x=\"30\" y=\"575\" font-size=\"12\" font-family=\"Arial\" fill=\"#606060\">Generated: {snapshot.ExportedAtUtc:O}</text>");
            sb.AppendLine("</svg>");
            return sb.ToString();
        }

        private static double AppendPieSlice(StringBuilder sb, double cx, double cy, double radius, double startAngle, double sweepAngle, string color)
        {
            if (sweepAngle <= 0.0)
            {
                return startAngle;
            }

            var endAngle = startAngle + sweepAngle;
            var startRad = DegreesToRadians(startAngle);
            var endRad = DegreesToRadians(endAngle);
            var x1 = cx + radius * Math.Cos(startRad);
            var y1 = cy + radius * Math.Sin(startRad);
            var x2 = cx + radius * Math.Cos(endRad);
            var y2 = cy + radius * Math.Sin(endRad);
            var largeArc = sweepAngle > 180.0 ? 1 : 0;

            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "<path d=\"M {0:0.###} {1:0.###} L {2:0.###} {3:0.###} A {4:0.###} {4:0.###} 0 {5} 1 {6:0.###} {7:0.###} Z\" fill=\"{8}\" opacity=\"0.92\"/>",
                cx, cy, x1, y1, radius, largeArc, x2, y2, color));
            return endAngle;
        }

        private static List<(double X, double Y)> BuildTrendCoordinates(EmotionalLearningSnapshot snapshot, double x, double y, double width, double height)
        {
            if (snapshot.Turns.Count == 0)
            {
                return new List<(double X, double Y)>();
            }

            var coordinates = new List<(double X, double Y)>(snapshot.Turns.Count);
            var step = snapshot.Turns.Count > 1 ? width / (snapshot.Turns.Count - 1) : width;
            for (var i = 0; i < snapshot.Turns.Count; i++)
            {
                var valence = EmotionalStateTracker.ToValence(snapshot.Turns[i].UserEmotion);
                var normalized = MapValenceToTrendNormalizedY(valence);
                var px = x + (i * step);
                var py = y + (normalized * height);
                coordinates.Add((px, py));
            }

            return coordinates;
        }

        private static double MapValenceToTrendNormalizedY(double valence)
        {
            // Base mapping: +1 (happy) -> 0 (top), -1 (sad) -> 1 (bottom).
            var normalized = 1.0 - ((valence + 1.0) / 2.0);

            // Visual emphasis: push sad states lower and pull happy states slightly higher.
            var sadness = Math.Max(0.0, -valence);
            var happiness = Math.Max(0.0, valence);
            normalized += 0.18 * sadness * sadness;
            normalized -= 0.06 * happiness * happiness;

            return Math.Max(0.0, Math.Min(1.0, normalized));
        }

        private static List<double> BuildValenceSeries(EmotionalLearningSnapshot snapshot)
        {
            var values = new List<double>(snapshot.Turns.Count);
            for (var i = 0; i < snapshot.Turns.Count; i++)
            {
                values.Add(EmotionalStateTracker.ToValence(snapshot.Turns[i].UserEmotion));
            }

            return values;
        }

        private static (int StartIndex, int EndIndex, int AnchorIndex) FindStrongestUpwardSegment(List<double> valences)
        {
            if (valences == null || valences.Count < 3)
            {
                return (-1, -1, -1);
            }

            var bestScore = double.MinValue;
            var bestStart = -1;
            var bestEnd = -1;
            for (var start = 0; start <= valences.Count - 3; start++)
            {
                for (var end = start + 2; end < valences.Count; end++)
                {
                    var (slope, correlation) = ComputeRegression(valences, start, end);
                    if (slope <= 0.0 || correlation <= 0.0)
                    {
                        continue;
                    }

                    var length = (end - start) + 1;
                    var score = slope * correlation * length;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestStart = start;
                        bestEnd = end;
                    }
                }
            }

            if (bestStart < 0 || bestEnd <= bestStart)
            {
                return (-1, -1, -1);
            }

            var anchor = bestStart + (int)Math.Round((bestEnd - bestStart) * 0.65, MidpointRounding.AwayFromZero);
            anchor = Math.Min(bestEnd, Math.Max(bestStart, anchor));
            return (bestStart, bestEnd, anchor);
        }

        private static double ComputeRewardToValenceGainCorrelation(EmotionalLearningSnapshot snapshot, List<double> valences)
        {
            if (snapshot == null || snapshot.Turns == null || valences == null || snapshot.Turns.Count < 2 || valences.Count < 2)
            {
                return 0.0;
            }

            var length = Math.Min(snapshot.Turns.Count - 1, valences.Count - 1);
            if (length < 2)
            {
                return 0.0;
            }

            var rewards = new List<double>(length);
            var gains = new List<double>(length);
            for (var i = 0; i < length; i++)
            {
                rewards.Add(snapshot.Turns[i].Reward.GetValueOrDefault());
                gains.Add(valences[i + 1] - valences[i]);
            }

            return ComputeCorrelation(rewards, gains);
        }

        private static (double Slope, double Correlation) ComputeRegression(List<double> values, int start, int end)
        {
            var count = (end - start) + 1;
            if (count < 2)
            {
                return (0.0, 0.0);
            }

            var xSum = 0.0;
            var ySum = 0.0;
            var xySum = 0.0;
            var x2Sum = 0.0;
            var y2Sum = 0.0;
            for (var i = 0; i < count; i++)
            {
                var x = (double)i;
                var y = values[start + i];
                xSum += x;
                ySum += y;
                xySum += x * y;
                x2Sum += x * x;
                y2Sum += y * y;
            }

            var denominator = (count * x2Sum) - (xSum * xSum);
            if (Math.Abs(denominator) < 0.0000001)
            {
                return (0.0, 0.0);
            }

            var slope = ((count * xySum) - (xSum * ySum)) / denominator;
            var corrDenominator = Math.Sqrt(Math.Max(0.0000001, ((count * x2Sum) - (xSum * xSum)) * ((count * y2Sum) - (ySum * ySum))));
            var corr = corrDenominator > 0.0 ? (((count * xySum) - (xSum * ySum)) / corrDenominator) : 0.0;
            return (slope, corr);
        }

        private static double ComputeCorrelation(List<double> left, List<double> right)
        {
            if (left == null || right == null || left.Count != right.Count || left.Count < 2)
            {
                return 0.0;
            }

            var count = left.Count;
            var leftSum = 0.0;
            var rightSum = 0.0;
            var left2Sum = 0.0;
            var right2Sum = 0.0;
            var crossSum = 0.0;
            for (var i = 0; i < count; i++)
            {
                var x = left[i];
                var y = right[i];
                leftSum += x;
                rightSum += y;
                left2Sum += x * x;
                right2Sum += y * y;
                crossSum += x * y;
            }

            var denominator = Math.Sqrt(Math.Max(0.0000001, ((count * left2Sum) - (leftSum * leftSum)) * ((count * right2Sum) - (rightSum * rightSum))));
            if (denominator <= 0.0)
            {
                return 0.0;
            }

            var correlation = ((count * crossSum) - (leftSum * rightSum)) / denominator;
            return Math.Max(-1.0, Math.Min(1.0, correlation));
        }

        private static string BuildTrendPointsText(List<(double X, double Y)> coordinates)
        {
            if (coordinates == null || coordinates.Count == 0)
            {
                return string.Empty;
            }

            var points = new StringBuilder();
            for (var i = 0; i < coordinates.Count; i++)
            {
                if (i > 0)
                {
                    points.Append(' ');
                }

                points.AppendFormat(CultureInfo.InvariantCulture, "{0:0.##},{1:0.##}", coordinates[i].X, coordinates[i].Y);
            }

            return points.ToString();
        }

        private static string ComputeSha256Hex(string filePath)
        {
            using var stream = File.OpenRead(filePath);
            var hash = SHA256.HashData(stream);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        private static double DegreesToRadians(double degrees)
        {
            return (Math.PI / 180.0) * degrees;
        }

        private static string Escape(string value)
        {
            var safe = value ?? string.Empty;
            if (safe.Contains(',') || safe.Contains('"') || safe.Contains('\n') || safe.Contains('\r'))
            {
                return "\"" + safe.Replace("\"", "\"\"") + "\"";
            }
            return safe;
        }

        private static string EscapeXml(string value)
        {
            return (value ?? string.Empty)
                .Replace("&", "&amp;", StringComparison.Ordinal)
                .Replace("<", "&lt;", StringComparison.Ordinal)
                .Replace(">", "&gt;", StringComparison.Ordinal)
                .Replace("\"", "&quot;", StringComparison.Ordinal)
                .Replace("'", "&apos;", StringComparison.Ordinal);
        }

        private static string BuildUserIconSvg(double x, double y, double scale)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "<g transform=\"translate({0:0.###},{1:0.###}) scale({2:0.###})\">" +
                "<circle cx=\"16\" cy=\"14\" r=\"9\" fill=\"#f7c9a9\"/>" +
                "<circle cx=\"13\" cy=\"13\" r=\"1.2\" fill=\"#2a2a2a\"/>" +
                "<circle cx=\"19\" cy=\"13\" r=\"1.2\" fill=\"#2a2a2a\"/>" +
                "<path d=\"M12 18 Q16 21 20 18\" stroke=\"#8a4f3f\" stroke-width=\"1.6\" fill=\"none\"/>" +
                "</g>",
                x,
                y,
                scale);
        }

        private static string BuildSupertoyIconSvg(double x, double y, double scale)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "<g transform=\"translate({0:0.###},{1:0.###}) scale({2:0.###})\">" +
                "<circle cx=\"10\" cy=\"10\" r=\"6\" fill=\"#b9854b\"/>" +
                "<circle cx=\"30\" cy=\"10\" r=\"6\" fill=\"#b9854b\"/>" +
                "<circle cx=\"20\" cy=\"20\" r=\"14\" fill=\"#c8945a\"/>" +
                "<circle cx=\"15\" cy=\"18\" r=\"1.3\" fill=\"#2a2a2a\"/>" +
                "<circle cx=\"25\" cy=\"18\" r=\"1.3\" fill=\"#2a2a2a\"/>" +
                "<circle cx=\"20\" cy=\"22\" r=\"2\" fill=\"#4a3323\"/>" +
                "<path d=\"M14 26 Q20 30 26 26\" stroke=\"#4a3323\" stroke-width=\"1.7\" fill=\"none\"/>" +
                "</g>",
                x,
                y,
                scale);
        }
    }
}
