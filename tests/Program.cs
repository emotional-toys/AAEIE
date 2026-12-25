using System.Diagnostics;
using System.Text;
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
    var success = RunCli(project, "--train-dir", training, "--input-file", input);
    Check(success.ExitCode == 0 && success.Output.Contains("Predicted emotion: happy", StringComparison.Ordinal), "CLI happy path");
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
