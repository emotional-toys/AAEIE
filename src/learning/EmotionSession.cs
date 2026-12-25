// Copyright (c) 2018-2026 Cartheur Research B.V.
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.IO;
using System.Text.Json;
using Cartheur.Interactive.Henry;

namespace AAEIE;

/// <summary>Collects experimental observations and exports an evidence bundle.</summary>
public sealed class EmotionSession
{
    private readonly EmotionalLearningRuntime runtime;
    private readonly string userName;
    private readonly string personality;
    private bool actionPending;
    private bool actionApplied;

    public EmotionSession(string userName = "", string personality = "")
    {
        runtime = new EmotionalLearningRuntime(new EmotionalLearningProfile());
        this.userName = userName ?? string.Empty;
        this.personality = personality ?? string.Empty;
    }

    private EmotionSession(SessionFile file)
    {
        userName = file.UserName;
        personality = file.Personality;
        runtime = new EmotionalLearningRuntime(file.Profile);
        actionPending = file.ActionPending;
        actionApplied = file.ActionApplied;
        if (actionPending) runtime.RestorePending(file.Profile.RecentTurns[^1]);
    }

    /// <summary>Saves a complete session, including any pending action, by replacing the target file.</summary>
    public void Save(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A session file path is required.", nameof(path));
        var target = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(target)!;
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, ".aaeie-session-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            var file = new SessionFile { UserName = userName, Personality = personality, Profile = runtime.Profile, ActionPending = actionPending, ActionApplied = actionApplied };
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                JsonSerializer.Serialize(stream, file, new JsonSerializerOptions { WriteIndented = true });
            File.Move(temporary, target, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    /// <summary>Restores a saved session. Invalid or unsupported files are rejected.</summary>
    public static EmotionSession Load(string path)
    {
        using var stream = File.OpenRead(path);
        using var document = JsonDocument.Parse(stream);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("Version", out _) ||
            !root.TryGetProperty("Profile", out _) || !root.TryGetProperty("ActionPending", out _) || !root.TryGetProperty("ActionApplied", out _))
            throw new InvalidDataException("Session file is incomplete.");
        var file = root.Deserialize<SessionFile>() ?? throw new InvalidDataException("Session file is empty.");
        if (file.Version != 1 || file.Profile == null || file.UserName == null || file.Personality == null ||
            file.Profile.Version != 1 || file.Profile.RecentTurns == null || file.Profile.ActionValues == null ||
            file.Profile.RecentTurns.Count > 300 || (file.ActionPending && file.Profile.RecentTurns.Count == 0) ||
            (file.ActionApplied && !file.ActionPending) ||
            (file.ActionPending && (file.Profile.RecentTurns[^1] == null || file.Profile.RecentTurns[^1].ActionApplied != file.ActionApplied)) ||
            !double.IsFinite(file.Profile.Alpha) || !double.IsFinite(file.Profile.Epsilon) || !double.IsFinite(file.Profile.MinConfidence) ||
            file.Profile.ActionValues.Any(kv => !double.IsFinite(kv.Value)) ||
            file.Profile.RecentTurns.Any(t => t == null || string.IsNullOrWhiteSpace(t.Action) || string.IsNullOrWhiteSpace(t.UserEmotion) || string.IsNullOrWhiteSpace(t.Source)))
            throw new InvalidDataException("Session file is invalid or has an unsupported version.");
        file.Profile.ActionValues = new System.Collections.Generic.Dictionary<string, double>(file.Profile.ActionValues, StringComparer.OrdinalIgnoreCase);
        return new EmotionSession(file);
    }

    private sealed class SessionFile
    {
        public int Version { get; set; } = 1;
        public string UserName { get; set; } = string.Empty;
        public string Personality { get; set; } = string.Empty;
        public EmotionalLearningProfile Profile { get; set; } = new EmotionalLearningProfile();
        public bool ActionPending { get; set; }
        public bool ActionApplied { get; set; }
    }

    /// <summary>Records a voice classifier label; its confidence and engagement are unavailable.</summary>
    public string ObserveVoice(string label)
    {
        if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("A voice label is required.", nameof(label));
        return Record(new EmotionalObservation { TimestampUtc = DateTime.UtcNow, Source = "voice", Emotion = label.Trim() });
    }

    /// <summary>Records the text tracker's heuristic observation.</summary>
    public string ObserveText(string input)
    {
        return Record(EmotionalStateTracker.DetectFromText(input));
    }

    public string Export(string outputRootDirectory)
    {
        if (string.IsNullOrWhiteSpace(outputRootDirectory)) throw new ArgumentException("An output directory is required.", nameof(outputRootDirectory));
        if (!EmotionalDiagramExporter.ExportEvidenceBundle(outputRootDirectory, runtime.BuildSnapshot(userName, personality), out var path, out var error))
            throw new InvalidOperationException("Evidence export failed: " + error);
        return path;
    }

    /// <summary>Confirms that the most recently suggested action was actually applied.</summary>
    public void ConfirmActionApplied()
    {
        if (!actionPending) throw new InvalidOperationException("There is no suggested action to confirm.");
        actionApplied = true;
        runtime.Profile.RecentTurns[^1].ActionApplied = true;
    }

    private string Record(EmotionalObservation observation)
    {
        var decision = runtime.StartTurn(observation, actionApplied);
        runtime.RecordTurn(observation, decision.Action, string.Empty, decision.RewardApplied ? decision.Reward : null);
        actionPending = true;
        actionApplied = false;
        return decision.Action;
    }
}
