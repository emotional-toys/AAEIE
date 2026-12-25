// Copyright (c) 2018-2026 Cartheur Research B.V.
// SPDX-License-Identifier: GPL-3.0-only

using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using Cartheur.Presents.Emotion;

try
{
    if (args.Length != 2)
    {
        Console.Error.WriteLine("Usage: dotnet run --project evaluation/VoiceEvaluation.csproj -- <ravdess-directory> <new-report.json>");
        return 2;
    }
    var labels = new[] { "neutral", "calm", "happy", "sad", "angry", "fearful", "disgust", "surprised" };
    var files = Directory.EnumerateFiles(args[0], "*.wav", SearchOption.AllDirectories).Select(path =>
    {
        var parts = Path.GetFileNameWithoutExtension(path).Split('-');
        if (parts.Length != 7 || parts[0] != "03" || parts[1] != "01" ||
            !int.TryParse(parts[2], out var emotion) || emotion < 1 || emotion > 8 ||
            !int.TryParse(parts[6], out var actor) || actor < 1 || actor > 24)
            throw new InvalidDataException($"Expected RAVDESS audio-only speech filename: {path}");
        return new Sample(path, actor, labels[emotion - 1]);
    }).OrderBy(x => x.Path, StringComparer.Ordinal).ToArray();
    if (files.Length == 0) throw new InvalidDataException("No WAV files found.");
    var actors = files.Select(x => x.Actor).Distinct().Order().ToArray();
    if (actors.Length < 4) throw new InvalidDataException("At least four distinct actors are required for four folds.");
    static int FoldForActor(int actor) => ((actor - 1) + (actor - 1) / 2) % 4;
    if (actors.Select(FoldForActor).Distinct().Count() != 4) throw new InvalidDataException("The selected actors do not populate all four folds.");
    if (files.GroupBy(x => Path.GetFileName(x.Path), StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
        throw new InvalidDataException("Duplicate RAVDESS filenames found; remove duplicates before evaluation.");

    using var fingerprint = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    foreach (var sample in files.OrderBy(x => Path.GetFileName(x.Path), StringComparer.Ordinal))
    {
        fingerprint.AppendData(Encoding.UTF8.GetBytes(Path.GetFileName(sample.Path) + "\n"));
        using var audio = File.OpenRead(sample.Path);
        fingerprint.AppendData(SHA256.HashData(audio));
    }
    var datasetFingerprint = Convert.ToHexString(fingerprint.GetHashAndReset()).ToLowerInvariant();

    var confusion = labels.ToDictionary(x => x, _ => labels.ToDictionary(x => x, _ => 0));
    var actorResults = new List<object>();
    var folds = new List<object>();
    var totalCorrect = 0;
    var total = 0;
    for (var fold = 0; fold < 4; fold++)
    {
        var heldOut = actors.Where(actor => FoldForActor(actor) == fold).ToHashSet();
        var train = files.Where(x => !heldOut.Contains(x.Actor)).ToArray();
        var test = files.Where(x => heldOut.Contains(x.Actor)).ToArray();
        Console.WriteLine($"Fold {fold + 1}/4: training {train.Length}, testing {test.Length}; actors {string.Join(", ", heldOut.Order())}");
        var classifier = new Classifier();
        classifier.LoadFiles(train.Select(x => x.Path));
        classifier.TrainModel();
        var byActor = new Dictionary<int, (int Total, int Correct)>();
        foreach (var sample in test)
        {
            var prediction = classifier.PredictEmotion(sample.Path);
            confusion[sample.Label][prediction]++;
            var correct = sample.Label == prediction;
            if (correct) totalCorrect++;
            total++;
            var stats = byActor.GetValueOrDefault(sample.Actor);
            byActor[sample.Actor] = (stats.Total + 1, stats.Correct + (correct ? 1 : 0));
        }
        foreach (var (actor, stats) in byActor.OrderBy(x => x.Key))
            actorResults.Add(new { actor, stats.Total, stats.Correct, accuracy = stats.Correct / (double)stats.Total });
        folds.Add(new { fold = fold + 1, trainingActors = actors.Except(heldOut).ToArray(), testActors = heldOut.Order().ToArray(), trainingSamples = train.Length, testSamples = test.Length });
    }
    var perClass = labels.Select(label =>
    {
        var support = confusion[label].Values.Sum();
        var predicted = labels.Sum(actual => confusion[actual][label]);
        var tp = confusion[label][label];
        return new { label, support, predicted, precision = predicted == 0 ? (double?)null : tp / (double)predicted, recall = support == 0 ? (double?)null : tp / (double)support };
    }).ToArray();
    var recalls = perClass.Where(x => x.recall.HasValue).Select(x => x.recall!.Value).ToArray();
    var report = new { protocol = "Four deterministic actor-disjoint folds; fold = ((actor - 1) + floor((actor - 1) / 2)) mod 4", dataset = Path.GetFullPath(args[0]), datasetFingerprint = "sha256 of sorted filename + newline + raw file sha256 for each WAV: " + datasetFingerprint, samples = total, actors, folds, accuracy = totalCorrect / (double)total, macroRecall = recalls.Average(), perClass, perActor = actorResults, confusion, limitations = "Acted RAVDESS speech; not a measure of everyday or clinical performance. No independent external validation." };
    using var output = new FileStream(args[1], FileMode.CreateNew, FileAccess.Write);
    JsonSerializer.Serialize(output, report, new JsonSerializerOptions { WriteIndented = true });
    Console.WriteLine($"Accuracy: {report.accuracy:P2}; macro recall: {report.macroRecall:P2}; report: {Path.GetFullPath(args[1])}");
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine("Evaluation failed: " + ex.Message);
    return 1;
}

internal sealed record Sample(string Path, int Actor, string Label);
