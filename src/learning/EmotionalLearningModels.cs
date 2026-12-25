// Copyright (c) 2018-2026 Cartheur Research B.V.
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;

namespace Cartheur.Interactive.Henry
{
    internal sealed class EmotionalObservation
    {
        public DateTime TimestampUtc { get; set; }
        public string Emotion { get; set; } = "Neutral";
        public string Source { get; set; } = "text";
        public double? Confidence { get; set; }
        public double? EngagementScore { get; set; }
        public string UserInput { get; set; } = string.Empty;
    }

    internal sealed class EmotionalTurnRecord
    {
        public DateTime TimestampUtc { get; set; }
        public string UserEmotion { get; set; } = "Neutral";
        public string Source { get; set; } = "text";
        public double? Confidence { get; set; }
        public double? EngagementScore { get; set; }
        public string Action { get; set; } = "neutral";
        public bool ActionApplied { get; set; }
        public double? Reward { get; set; }
        public int UserInputLength { get; set; }
        public int OutputLength { get; set; }
    }

    internal sealed class EmotionalLearningProfile
    {
        public int Version { get; set; } = 1;
        public DateTime SavedAtUtc { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string Personality { get; set; } = string.Empty;
        public int Episodes { get; set; }
        public double Epsilon { get; set; } = 0.18;
        public double Alpha { get; set; } = 0.35;
        public double MinConfidence { get; set; } = 0.45;
        public string LastAction { get; set; } = "neutral";
        public double LastReward { get; set; }
        public Dictionary<string, double> ActionValues { get; set; } = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
        {
            ["neutral"] = 0.0,
            ["comfort"] = 0.0,
            ["playful"] = 0.0,
            ["coach"] = 0.0
        };
        public List<EmotionalTurnRecord> RecentTurns { get; set; } = new List<EmotionalTurnRecord>();
    }

    internal sealed class EmotionalLearningSnapshot
    {
        public DateTime ExportedAtUtc { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string Personality { get; set; } = string.Empty;
        public int Episodes { get; set; }
        public string LastAction { get; set; } = "neutral";
        public double LastReward { get; set; }
        public Dictionary<string, double> ActionValues { get; set; } = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        public List<EmotionalTurnRecord> Turns { get; set; } = new List<EmotionalTurnRecord>();
        public Dictionary<string, int> EmotionCounts { get; set; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    }
}
