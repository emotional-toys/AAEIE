//
// This autonomous intelligent system software is the property of Cartheur Research B.V. Copyright 2018 - 2026, all rights reserved.
//
using System;
using System.Collections.Generic;

namespace Cartheur.Interactive.Henry
{
    internal sealed class EmotionalTurnDecision
    {
        public string Action { get; set; } = "neutral";
        public bool RewardApplied { get; set; }
        public double Reward { get; set; }
    }

    internal sealed class EmotionalLearningRuntime
    {
        private static readonly string[] ActionSet = { "neutral", "comfort", "playful", "coach" };
        private readonly Random _random = new Random();
        private EmotionalLearningProfile _profile;
        private string _lastObservedEmotion = "Neutral";
        private string _pendingAction = string.Empty;

        public EmotionalLearningRuntime(EmotionalLearningProfile profile)
        {
            _profile = profile ?? new EmotionalLearningProfile();
            EnsureActionValues();
        }

        public EmotionalLearningProfile Profile => _profile;

        public EmotionalTurnDecision StartTurn(EmotionalObservation observation)
        {
            var decision = new EmotionalTurnDecision { Action = "neutral" };
            if (observation == null)
            {
                return decision;
            }

            if (!string.IsNullOrWhiteSpace(_pendingAction))
            {
                var reward = ComputeReward(_lastObservedEmotion, observation.Emotion, observation.Confidence, observation.EngagementScore);
                var alpha = Math.Clamp(_profile.Alpha, 0.05, 0.95);
                var previous = _profile.ActionValues.TryGetValue(_pendingAction, out var value) ? value : 0.0;
                _profile.ActionValues[_pendingAction] = previous + alpha * (reward - previous);
                _profile.LastReward = reward;
                _profile.LastAction = _pendingAction;
                _profile.Episodes++;
                decision.RewardApplied = true;
                decision.Reward = reward;
            }

            var nextAction = SelectAction(observation);
            _pendingAction = nextAction;
            _lastObservedEmotion = observation.Emotion;
            decision.Action = nextAction;
            return decision;
        }

        public string AdaptOutput(string output, string action, string personality)
        {
            var baseOutput = output ?? string.Empty;
            if (string.IsNullOrWhiteSpace(baseOutput))
            {
                return baseOutput;
            }

            if (string.Equals(action, "comfort", StringComparison.OrdinalIgnoreCase))
            {
                return "I'm here with you. " + baseOutput;
            }

            if (string.Equals(action, "playful", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(personality, "Samantha", StringComparison.OrdinalIgnoreCase))
                {
                    return baseOutput + " Let's keep it bright together.";
                }
                return baseOutput + " We can keep this light and fun.";
            }

            if (string.Equals(action, "coach", StringComparison.OrdinalIgnoreCase))
            {
                return baseOutput + " Let's take it one step at a time.";
            }

            return baseOutput;
        }

        public void RecordTurn(EmotionalObservation observation, string action, string output)
        {
            if (observation == null)
            {
                return;
            }

            _profile.RecentTurns.Add(new EmotionalTurnRecord
            {
                TimestampUtc = observation.TimestampUtc,
                UserEmotion = observation.Emotion,
                Confidence = observation.Confidence,
                EngagementScore = observation.EngagementScore,
                Action = string.IsNullOrWhiteSpace(action) ? "neutral" : action,
                Reward = _profile.LastReward,
                UserInputLength = (observation.UserInput ?? string.Empty).Length,
                OutputLength = (output ?? string.Empty).Length
            });

            const int maxTurns = 300;
            if (_profile.RecentTurns.Count > maxTurns)
            {
                _profile.RecentTurns.RemoveRange(0, _profile.RecentTurns.Count - maxTurns);
            }
        }

        public void Reset()
        {
            _profile.Episodes = 0;
            _profile.LastAction = "neutral";
            _profile.LastReward = 0.0;
            _profile.RecentTurns.Clear();
            EnsureActionValues(resetValues: true);
            _pendingAction = string.Empty;
            _lastObservedEmotion = "Neutral";
        }

        public EmotionalLearningSnapshot BuildSnapshot(string userName, string personality)
        {
            var snapshot = new EmotionalLearningSnapshot
            {
                ExportedAtUtc = DateTime.UtcNow,
                UserName = userName ?? string.Empty,
                Personality = personality ?? string.Empty,
                Episodes = _profile.Episodes,
                LastAction = _profile.LastAction,
                LastReward = _profile.LastReward,
                Turns = new List<EmotionalTurnRecord>(_profile.RecentTurns),
                ActionValues = new Dictionary<string, double>(_profile.ActionValues, StringComparer.OrdinalIgnoreCase),
                EmotionCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            };

            foreach (var turn in snapshot.Turns)
            {
                var key = string.IsNullOrWhiteSpace(turn.UserEmotion) ? "Unknown" : turn.UserEmotion;
                if (!snapshot.EmotionCounts.ContainsKey(key))
                {
                    snapshot.EmotionCounts[key] = 0;
                }
                snapshot.EmotionCounts[key]++;
            }

            return snapshot;
        }

        private string SelectAction(EmotionalObservation observation)
        {
            var confidence = Math.Clamp(observation.Confidence, 0.0, 1.0);
            if (confidence < _profile.MinConfidence)
            {
                return "neutral";
            }

            var emotion = observation.Emotion ?? "Neutral";
            var valence = EmotionalStateTracker.ToValence(emotion);
            if (valence < 0 && _random.NextDouble() < 0.70)
            {
                return "comfort";
            }
            if (valence > 0 && _random.NextDouble() < 0.55)
            {
                return "playful";
            }

            var epsilon = Math.Clamp(_profile.Epsilon, 0.01, 0.60);
            if (_random.NextDouble() < epsilon)
            {
                return ActionSet[_random.Next(ActionSet.Length)];
            }

            var bestAction = "neutral";
            var bestValue = double.MinValue;
            foreach (var pair in _profile.ActionValues)
            {
                if (pair.Value > bestValue)
                {
                    bestValue = pair.Value;
                    bestAction = pair.Key;
                }
            }
            return bestAction;
        }

        private static double ComputeReward(string previousEmotion, string currentEmotion, double confidence, double engagementScore)
        {
            var previousValence = EmotionalStateTracker.ToValence(previousEmotion);
            var currentValence = EmotionalStateTracker.ToValence(currentEmotion);
            var moodShift = currentValence - previousValence;
            var confidenceWeight = Math.Clamp(confidence, 0.10, 1.00);
            var engagement = Math.Clamp(engagementScore, 0.0, 1.0);
            var reward = (0.75 * moodShift) + (0.25 * engagement);
            reward *= confidenceWeight;
            return Math.Clamp(reward, -1.0, 1.0);
        }

        private void EnsureActionValues(bool resetValues = false)
        {
            if (_profile.ActionValues == null)
            {
                _profile.ActionValues = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            }

            foreach (var action in ActionSet)
            {
                if (!_profile.ActionValues.ContainsKey(action))
                {
                    _profile.ActionValues[action] = 0.0;
                }
                else if (resetValues)
                {
                    _profile.ActionValues[action] = 0.0;
                }
            }
        }
    }
}
