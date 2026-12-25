using System.Diagnostics;
using System.Globalization;
using Cartheur.Presents.Emotion;

try
{
    string? input = null;
    string? trainingDirectory = null;
    var seconds = 2;
    for (var i = 0; i < args.Length; i++)
    {
        string Value()
        {
            if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException($"Missing value for {args[i]}.");
            return args[++i];
        }

        switch (args[i])
        {
            case "--help":
            case "-h":
                Console.WriteLine("Usage: dotnet run --project voice-cli/VoiceDetector.csproj -- --train-dir <directory> [--input-file <wav> | --record-seconds <seconds>]");
                Console.WriteLine("Omit --input-file to record from a Linux microphone with arecord (default: 2 seconds).");
                return 0;
            case "--train-dir": trainingDirectory = Path.GetFullPath(Value()); break;
            case "--input-file": input = Path.GetFullPath(Value()); break;
            case "--record-seconds":
                if (!int.TryParse(Value(), NumberStyles.Integer, CultureInfo.InvariantCulture, out seconds) || seconds <= 0)
                    throw new ArgumentException("--record-seconds must be a positive integer.");
                break;
            default: throw new ArgumentException($"Unknown argument: {args[i]}");
        }
    }

    if (trainingDirectory is null)
        throw new ArgumentException("Specify a labeled WAV dataset with --train-dir. Use --help for usage.");
    if (!Directory.Exists(trainingDirectory))
        throw new DirectoryNotFoundException($"Training directory not found: {trainingDirectory}");
    if (input is not null && !File.Exists(input))
        throw new FileNotFoundException($"Input audio file not found: {input}");

    Console.WriteLine($"Training data: {trainingDirectory}");
    var classifier = new Classifier();
    classifier.LoadData(trainingDirectory);
    classifier.TrainModel();

    string? recording = null;
    try
    {
        if (input is null)
        {
            recording = Path.Combine(Path.GetTempPath(), $"aaeie-voice-{Guid.NewGuid():N}.wav");
            Console.WriteLine($"Recording {seconds} seconds from microphone...");
            var start = new ProcessStartInfo("arecord") { UseShellExecute = false };
            foreach (var argument in new[] { "-q", "-r", "16000", "-c", "1", "-f", "S16_LE", "-d", seconds.ToString(CultureInfo.InvariantCulture), recording })
                start.ArgumentList.Add(argument);
            using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start arecord.");
            process.WaitForExit();
            if (process.ExitCode != 0)
                throw new InvalidOperationException("Recording failed. Check arecord and microphone access.");
            input = recording;
        }

        Console.WriteLine($"Input audio : {input}");
        Console.WriteLine($"Predicted emotion: {classifier.PredictEmotion(input)}");
        return 0;
    }
    finally
    {
        if (recording is not null && File.Exists(recording)) File.Delete(recording);
    }
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Error: {ex.Message}");
    return 1;
}
