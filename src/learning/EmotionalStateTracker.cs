//
// This autonomous intelligent system software is the property of Cartheur Research B.V. Copyright 2018 - 2026, all rights reserved.
//
using System;

namespace Cartheur.Interactive.Henry
{
    internal static class EmotionalStateTracker
    {
        public static EmotionalObservation DetectFromText(string userInput)
        {
            var normalized = (userInput ?? string.Empty).Trim().ToLowerInvariant();
            var observation = new EmotionalObservation
            {
                TimestampUtc = DateTime.UtcNow,
                UserInput = userInput ?? string.Empty,
                Emotion = "Neutral",
                Confidence = 0.50,
                EngagementScore = ComputeEngagementScore(normalized)
            };

            if (string.IsNullOrWhiteSpace(normalized))
            {
                observation.Confidence = 0.25;
                return observation;
            }

            var sadHits = CountHits(normalized, "sad", "upset", "angry", "frustrated", "tired", "depressed", "anxious", "stressed", "lonely", "bad");
            var happyHits = CountHits(normalized, "happy", "great", "good", "joy", "excited", "awesome", "better", "thanks", "thank you", "love");

            if (sadHits > happyHits)
            {
                observation.Emotion = "Sad";
                observation.Confidence = Math.Clamp(0.55 + (sadHits - happyHits) * 0.08, 0.55, 0.92);
            }
            else if (happyHits > sadHits)
            {
                observation.Emotion = "Happy";
                observation.Confidence = Math.Clamp(0.55 + (happyHits - sadHits) * 0.08, 0.55, 0.92);
            }

            return observation;
        }

        public static int ToValence(string emotion)
        {
            if (string.Equals(emotion, "Happy", StringComparison.OrdinalIgnoreCase))
            {
                return 1;
            }

            if (string.Equals(emotion, "Sad", StringComparison.OrdinalIgnoreCase))
            {
                return -1;
            }

            return 0;
        }

        private static int CountHits(string text, params string[] tokens)
        {
            var hits = 0;
            foreach (var token in tokens)
            {
                if (text.Contains(token, StringComparison.Ordinal))
                {
                    hits++;
                }
            }
            return hits;
        }

        private static double ComputeEngagementScore(string normalizedInput)
        {
            if (string.IsNullOrWhiteSpace(normalizedInput))
            {
                return 0.0;
            }

            var lengthFactor = Math.Clamp(normalizedInput.Length / 120.0, 0.05, 1.0);
            var questionFactor = normalizedInput.Contains("?") ? 0.20 : 0.0;
            var words = normalizedInput.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
            var wordsFactor = Math.Clamp(words / 16.0, 0.05, 1.0);
            var score = (lengthFactor * 0.45) + (wordsFactor * 0.45) + questionFactor;
            return Math.Clamp(score, 0.0, 1.0);
        }
    }
}
