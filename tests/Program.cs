// Copyright (c) 2018-2026 Cartheur Research B.V.
// SPDX-License-Identifier: GPL-3.0-only

using System.Diagnostics;
using System.Text;
using System.Text.Json;
using AAEIE;
using Cartheur.Presents.Emotion;

var root = new DirectoryInfo(AppContext.BaseDirectory);
while (root is not null && !File.Exists(Path.Combine(root.FullName, "voice-cli", "VoiceDetector.csproj")))
    root = root.Parent;
if (root is null) throw new InvalidOperationException("Repository root not found.");

var scratch = Path.Combine(Path.GetTempPath(), "aaeie-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(scratch);
try
{
    var training = Path.Combine(scratch, "training data");
    var empty = Path.Combine(scratch, "empty");
    var unlabeled = Path.Combine(scratch, "unlabeled");
    Directory.CreateDirectory(training);
    Directory.CreateDirectory(empty);
    Directory.CreateDirectory(unlabeled);
    var happy = Path.Combine(training, "03-01-03-01-01-01-01.wav");
    var sad = Path.Combine(training, "03-01-04-01-01-01-02.wav");
    var input = Path.Combine(scratch, "input sample.wav");
    WriteWav(happy, 440, 0.6);
    WriteWav(sad, 120, 0.1);
    WriteWav(input, 440, 0.6);
    WriteWav(Path.Combine(unlabeled, "unlabeled.wav"), 440, 0.6);

    var classifier = new Classifier();
    Throws<InvalidOperationException>(() => classifier.PredictEmotion(input), "prediction before training");
    Throws<InvalidOperationException>(() => classifier.LoadData(empty), "empty dataset");
    Throws<InvalidOperationException>(() => classifier.LoadData(unlabeled), "unlabeled dataset");
    classifier.LoadData(training);
    classifier.TrainModel();
    Check(classifier.PredictEmotion(input) == "happy", "separate matching input is classified as happy");
    Check(classifier.PredictEmotion(sad) == "sad", "different labeled sample is classified as sad");
    Throws<FileNotFoundException>(() => classifier.PredictEmotion(Path.Combine(scratch, "missing.wav")), "missing input");

    var project = Path.Combine(root.FullName, "voice-cli", "VoiceDetector.csproj");
    var bundles = Path.Combine(scratch, "bundles");
    var success = RunCli(project, "--train-dir", training, "--input-file", input, "--evidence-dir", bundles);
    Check(success.ExitCode == 0 && success.Output.Contains("Predicted emotion: happy", StringComparison.Ordinal), "CLI happy path");
    var bundle = Directory.GetDirectories(bundles).Single();
    using (var evidence = JsonDocument.Parse(File.ReadAllText(Path.Combine(bundle, "evidence.json"))))
    {
        var turn = evidence.RootElement.GetProperty("Turns")[0];
        Check(turn.GetProperty("Source").GetString() == "voice" && turn.GetProperty("UserEmotion").GetString() == "happy" &&
              turn.GetProperty("Confidence").ValueKind == JsonValueKind.Null && turn.GetProperty("EngagementScore").ValueKind == JsonValueKind.Null &&
              turn.GetProperty("Action").GetString() == "neutral" && turn.GetProperty("Reward").ValueKind == JsonValueKind.Null,
              "voice evidence preserves label and unavailable measurements");
        Check(evidence.RootElement.GetProperty("Episodes").GetInt32() == 0, "voice-only observation does not update policy");
    }
    Check(File.ReadAllText(Path.Combine(bundle, "diagram.svg")).Contains("unavailable", StringComparison.Ordinal), "diagram shows unavailable confidence");
    var viewer = Path.Combine(root.FullName, "viewer", "EmotionEvidence.Viewer.csproj");
    var report = RunCli(viewer, "--bundle", bundle, "--strict");
    Check(report.ExitCode == 0, "viewer verifies generated bundle");
    var html = File.ReadAllText(Path.Combine(bundle, "viewer-report.html"));
    Check(html.Contains("<td>voice</td>", StringComparison.Ordinal) && html.Contains("<td>happy</td>", StringComparison.Ordinal) &&
          html.Contains("<td>unavailable</td>", StringComparison.Ordinal) && html.Contains("<td>not applied</td>", StringComparison.Ordinal), "viewer displays voice observation and missing values");

    var session = new EmotionSession();
    session.ObserveText("I am sad");
    session.ConfirmActionApplied();
    session.ObserveVoice("happy");
    session.ConfirmActionApplied();
    session.ObserveText("I am happy");
    var mixed = session.Export(bundles);
    using (var evidence = JsonDocument.Parse(File.ReadAllText(Path.Combine(mixed, "evidence.json"))))
        Check(evidence.RootElement.GetProperty("Episodes").GetInt32() == 0, "mixed sources do not produce cross-source rewards");

    var textSession = new EmotionSession();
    textSession.ObserveText("I am sad");
    textSession.ConfirmActionApplied();
    textSession.ObserveText("I am happy");
    var textBundle = textSession.Export(bundles);
    using (var evidence = JsonDocument.Parse(File.ReadAllText(Path.Combine(textBundle, "evidence.json"))))
        Check(evidence.RootElement.GetProperty("Episodes").GetInt32() == 1 && evidence.RootElement.GetProperty("Turns")[1].GetProperty("Reward").ValueKind == JsonValueKind.Number,
              "eligible text observations apply a reward");

    var unconfirmed = new EmotionSession();
    unconfirmed.ObserveText("I am sad");
    unconfirmed.ObserveText("I am happy");
    var unconfirmedBundle = unconfirmed.Export(bundles);
    using (var evidence = JsonDocument.Parse(File.ReadAllText(Path.Combine(unconfirmedBundle, "evidence.json"))))
        Check(evidence.RootElement.GetProperty("Episodes").GetInt32() == 0, "unconfirmed suggestions do not update policy");

    var sessionPath = Path.Combine(scratch, "saved-session.json");
    var durable = new EmotionSession("person", "companion");
    durable.ObserveText("I am sad");
    durable.ConfirmActionApplied();
    durable.Save(sessionPath);
    var restored = EmotionSession.Load(sessionPath);
    restored.ObserveText("I am happy");
    restored.Save(sessionPath);
    var restoredBundle = EmotionSession.Load(sessionPath).Export(bundles);
    using (var evidence = JsonDocument.Parse(File.ReadAllText(Path.Combine(restoredBundle, "evidence.json"))))
        Check(evidence.RootElement.GetProperty("UserName").GetString() == "person" && evidence.RootElement.GetProperty("Episodes").GetInt32() == 1 &&
              evidence.RootElement.GetProperty("Turns").GetArrayLength() == 2 && evidence.RootElement.GetProperty("Turns")[0].GetProperty("ActionApplied").GetBoolean(),
              "session round trip preserves confirmed pending action and subsequent reward");
    var incomplete = Path.Combine(scratch, "invalid-session.json");
    File.WriteAllText(incomplete, "{}");
    Throws<InvalidDataException>(() => EmotionSession.Load(incomplete), "incomplete session rejected");
    var pending = new EmotionSession();
    pending.ObserveText("I am sad");
    pending.Save(sessionPath);
    var resumedPending = EmotionSession.Load(sessionPath);
    resumedPending.ObserveText("I am happy");
    var pendingBundle = resumedPending.Export(bundles);
    using (var evidence = JsonDocument.Parse(File.ReadAllText(Path.Combine(pendingBundle, "evidence.json"))))
        Check(evidence.RootElement.GetProperty("Episodes").GetInt32() == 0, "unconfirmed action stays unconfirmed across restart");

    var cliSession = Path.Combine(scratch, "voice-session.json");
    var firstVoice = RunCli(project, "--train-dir", training, "--input-file", input, "--session-file", cliSession);
    var secondVoice = RunCli(project, "--train-dir", training, "--input-file", input, "--session-file", cliSession, "--evidence-dir", bundles);
    Check(firstVoice.ExitCode == 0 && secondVoice.ExitCode == 0 && File.Exists(cliSession), "CLI resumes a voice session across runs");
    var cliBundle = secondVoice.Output.Split('\n').Single(line => line.StartsWith("Evidence bundle: ", StringComparison.Ordinal))["Evidence bundle: ".Length..].Trim();
    using (var evidence = JsonDocument.Parse(File.ReadAllText(Path.Combine(cliBundle, "evidence.json"))))
        Check(evidence.RootElement.GetProperty("Turns").GetArrayLength() == 2, "resumed CLI exports both observations");
    var corruptVoice = RunCli(project, "--train-dir", training, "--input-file", input, "--session-file", incomplete);
    Check(corruptVoice.ExitCode != 0 && File.ReadAllText(incomplete) == "{}", "CLI rejects a corrupt session without overwriting it");

    var evaluationData = Path.Combine(scratch, "evaluation-data");
    Directory.CreateDirectory(evaluationData);
    for (var actor = 1; actor <= 8; actor++)
    {
        WriteWav(Path.Combine(evaluationData, $"03-01-03-01-01-01-{actor:00}.wav"), 440, 0.6);
        WriteWav(Path.Combine(evaluationData, $"03-01-04-01-01-01-{actor:00}.wav"), 120, 0.1);
    }
    var evaluationProject = Path.Combine(root.FullName, "evaluation", "VoiceEvaluation.csproj");
    var evaluationReport = Path.Combine(scratch, "evaluation.json");
    var evaluation = RunCli(evaluationProject, evaluationData, evaluationReport);
    Check(evaluation.ExitCode == 0 && File.Exists(evaluationReport), "speaker-held-out evaluation runs");
    using (var result = JsonDocument.Parse(File.ReadAllText(evaluationReport)))
    {
        Check(result.RootElement.GetProperty("samples").GetInt32() == 16 && result.RootElement.GetProperty("folds").GetArrayLength() == 4,
              "evaluation accounts for each sample in four folds");
        foreach (var fold in result.RootElement.GetProperty("folds").EnumerateArray())
        {
            var trainingActors = fold.GetProperty("trainingActors").EnumerateArray().Select(x => x.GetInt32()).ToHashSet();
            Check(!fold.GetProperty("testActors").EnumerateArray().Any(x => trainingActors.Contains(x.GetInt32())), "evaluation separates training and test actors");
        }
    }

    var legacy = Path.Combine(scratch, "legacy");
    Directory.CreateDirectory(legacy);
    File.WriteAllText(Path.Combine(legacy, "evidence.json"), "{}");
    File.WriteAllText(Path.Combine(legacy, "timeline.csv"), "timestamp_utc,user_emotion,confidence,engagement,action,reward,input_length,output_length\n2026-01-01,Happy,0.8,0.5,neutral,0.1,2,3\n");
    File.WriteAllText(Path.Combine(legacy, "diagram.svg"), "<svg xmlns=\"http://www.w3.org/2000/svg\"></svg>");
    var legacyResult = RunCli(viewer, "--bundle", legacy);
    Check(legacyResult.ExitCode == 0 && File.ReadAllText(Path.Combine(legacy, "viewer-report.html")).Contains("unknown (legacy)", StringComparison.Ordinal), "viewer accepts legacy bundles");
    var missing = RunCli(project, "--train-dir", Path.Combine(scratch, "missing"), "--input-file", input);
    Check(missing.ExitCode != 0 && missing.Output.Contains("Training directory not found", StringComparison.Ordinal), "CLI missing dataset");
    var invalid = RunCli(project, "--train-dir", training, "--record-seconds", "0");
    Check(invalid.ExitCode != 0 && invalid.Output.Contains("positive integer", StringComparison.Ordinal), "CLI invalid recording duration");
    Console.WriteLine("All voice detector checks passed. Synthetic fixtures verify the workflow, not emotion recognition accuracy.");
    return 0;
}
finally
{
    Directory.Delete(scratch, recursive: true);
}

static void Check(bool condition, string description)
{
    if (!condition) throw new Exception("FAIL: " + description);
    Console.WriteLine("PASS: " + description);
}

static void Throws<T>(Action action, string description) where T : Exception
{
    try { action(); }
    catch (T) { Check(true, description); return; }
    throw new Exception("FAIL: " + description + " did not throw " + typeof(T).Name);
}

static void WriteWav(string path, double frequency, double amplitude)
{
    const int rate = 8000, samples = 4000;
    using var writer = new BinaryWriter(File.Create(path), Encoding.ASCII);
    writer.Write(Encoding.ASCII.GetBytes("RIFF"));
    writer.Write(36 + samples * 2);
    writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
    writer.Write(16); writer.Write((short)1); writer.Write((short)1);
    writer.Write(rate); writer.Write(rate * 2); writer.Write((short)2); writer.Write((short)16);
    writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write(samples * 2);
    for (var i = 0; i < samples; i++)
        writer.Write((short)(short.MaxValue * amplitude * Math.Sin(2 * Math.PI * frequency * i / rate)));
}

static (int ExitCode, string Output) RunCli(string project, params string[] arguments)
{
    var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true };
    foreach (var arg in new[] { "run", "--no-build", "--project", project, "--" }.Concat(arguments)) start.ArgumentList.Add(arg);
    using var process = Process.Start(start) ?? throw new Exception("Could not start CLI.");
    var stdout = process.StandardOutput.ReadToEndAsync();
    var stderr = process.StandardError.ReadToEndAsync();
    process.WaitForExit();
    return (process.ExitCode, stdout.GetAwaiter().GetResult() + stderr.GetAwaiter().GetResult());
}
