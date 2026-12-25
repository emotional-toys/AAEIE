// Copyright (c) 2018-2026 Cartheur Research B.V.
// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NAudio.Wave;

namespace Cartheur.Presents.Emotion
{
    public class Classifier
    {
        private const int KNearestNeighbors = 7;
        private const double Epsilon = 1e-9;

        private readonly List<string> audioFiles;
        private readonly Dictionary<string, string> emotionLabels;
        private readonly List<TrainingSample> trainingSamples;
        private double[] featureMeans = Array.Empty<double>();
        private double[] featureStdDevs = Array.Empty<double>();

        public Classifier()
        {
            audioFiles = new List<string>();
            emotionLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            trainingSamples = new List<TrainingSample>();
        }

        public void LoadData(string directoryPath)
        {
            if (!Directory.Exists(directoryPath))
            {
                throw new DirectoryNotFoundException($"The directory {directoryPath} does not exist.");
            }

            LoadFiles(Directory.GetFiles(directoryPath, "*.wav", SearchOption.AllDirectories));
        }

        /// <summary>Loads an explicit training set, allowing speaker-disjoint evaluation.</summary>
        public void LoadFiles(IEnumerable<string> files)
        {
            if (files == null) throw new ArgumentNullException(nameof(files));
            audioFiles.Clear();
            emotionLabels.Clear();
            trainingSamples.Clear();
            featureMeans = Array.Empty<double>();
            featureStdDevs = Array.Empty<double>();

            audioFiles.AddRange(files.Distinct(StringComparer.OrdinalIgnoreCase));
            if (audioFiles.Count == 0)
            {
                throw new InvalidOperationException("No wav files were provided for training.");
            }

            LoadEmotionLabels();
        }

        private void LoadEmotionLabels()
        {
            foreach (var file in audioFiles)
            {
                var fileName = Path.GetFileNameWithoutExtension(file);
                var parts = fileName.Split('-');
                if (parts.Length == 7)
                {
                    var emotionCode = parts[2];
                    var emotion = GetEmotionFromCode(emotionCode);
                    if (!string.Equals(emotion, "unknown", StringComparison.OrdinalIgnoreCase))
                    {
                        emotionLabels[file] = emotion;
                    }
                }
            }

            if (emotionLabels.Count == 0)
            {
                throw new InvalidOperationException("No labeled files were detected. Expected RAVDESS-style filenames.");
            }
        }

        private static string GetEmotionFromCode(string code)
        {
            return code switch
            {
                "01" => "neutral",
                "02" => "calm",
                "03" => "happy",
                "04" => "sad",
                "05" => "angry",
                "06" => "fearful",
                "07" => "disgust",
                "08" => "surprised",
                _ => "unknown"
            };
        }

        public void TrainModel()
        {
            trainingSamples.Clear();

            var rawSamples = new List<TrainingSample>();

            foreach (var file in audioFiles)
            {
                if (!emotionLabels.TryGetValue(file, out var emotion))
                {
                    continue;
                }

                var features = ExtractFeatures(file);
                rawSamples.Add(new TrainingSample(features, emotion));
            }

            if (rawSamples.Count == 0)
            {
                throw new InvalidOperationException("Training failed because no labeled training samples were available.");
            }

            ComputeFeatureScaling(rawSamples.Select(sample => sample.Features).ToList());
            foreach (var sample in rawSamples)
            {
                trainingSamples.Add(new TrainingSample(Normalize(sample.Features), sample.Emotion));
            }
        }

        private static double[] ExtractFeatures(string filePath)
        {
            using var reader = new WaveFileReader(filePath);
            var sampleProvider = reader.ToSampleProvider();
            var buffer = new float[reader.WaveFormat.SampleRate * reader.WaveFormat.Channels];

            var sampleCount = 0L;
            var sumSquares = 0.0;
            var sum = 0.0;
            var sumAbs = 0.0;
            var peak = 0.0;
            var zeroCrossings = 0L;
            var previous = 0.0;

            int read;
            while ((read = sampleProvider.Read(buffer, 0, buffer.Length)) > 0)
            {
                for (var i = 0; i < read; i++)
                {
                    var sample = (double)buffer[i];
                    var abs = Math.Abs(sample);
                    if (abs > peak)
                    {
                        peak = abs;
                    }

                    sumSquares += sample * sample;
                    sum += sample;
                    sumAbs += abs;
                    if (sampleCount > 0 && Math.Sign(sample) != Math.Sign(previous))
                    {
                        zeroCrossings++;
                    }

                    previous = sample;
                    sampleCount++;
                }
            }

            if (sampleCount == 0)
            {
                return new[] { 0.0, 0.0, 0.0, 0.0, 0.0, 0.0 };
            }

            var mean = sum / sampleCount;
            var rms = Math.Sqrt(sumSquares / sampleCount);
            var stdDev = Math.Sqrt(Math.Max(0.0, (sumSquares / sampleCount) - (mean * mean)));
            var zeroCrossingRate = (double)zeroCrossings / sampleCount;
            var meanAbs = sumAbs / sampleCount;
            var duration = reader.TotalTime.TotalSeconds;

            return new[]
            {
                rms,
                peak,
                zeroCrossingRate,
                meanAbs,
                stdDev,
                duration
            };
        }

        public string PredictEmotion(string audioFilePath)
        {
            if (!File.Exists(audioFilePath))
            {
                throw new FileNotFoundException($"The file {audioFilePath} does not exist.");
            }

            if (trainingSamples.Count == 0)
            {
                throw new InvalidOperationException("Model is not trained. Call TrainModel() before PredictEmotion().");
            }

            var normalizedFeatures = Normalize(ExtractFeatures(audioFilePath));
            var nearest = trainingSamples
                .Select(sample => new
                {
                    sample.Emotion,
                    Distance = EuclideanDistance(normalizedFeatures, sample.Features)
                })
                .OrderBy(x => x.Distance)
                .Take(Math.Min(KNearestNeighbors, trainingSamples.Count));

            var votes = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in nearest)
            {
                var weight = 1.0 / (item.Distance + Epsilon);
                if (!votes.ContainsKey(item.Emotion))
                {
                    votes[item.Emotion] = 0.0;
                }

                votes[item.Emotion] += weight;
            }

            if (votes.Count == 0)
            {
                return "unknown";
            }

            return votes
                .OrderByDescending(kvp => kvp.Value)
                .ThenBy(kvp => kvp.Key, StringComparer.OrdinalIgnoreCase)
                .First()
                .Key;
        }

        private void ComputeFeatureScaling(IReadOnlyList<double[]> samples)
        {
            var dimension = samples[0].Length;
            featureMeans = new double[dimension];
            featureStdDevs = new double[dimension];

            foreach (var sample in samples)
            {
                for (var i = 0; i < dimension; i++)
                {
                    featureMeans[i] += sample[i];
                }
            }

            for (var i = 0; i < dimension; i++)
            {
                featureMeans[i] /= samples.Count;
            }

            foreach (var sample in samples)
            {
                for (var i = 0; i < dimension; i++)
                {
                    var diff = sample[i] - featureMeans[i];
                    featureStdDevs[i] += diff * diff;
                }
            }

            for (var i = 0; i < dimension; i++)
            {
                featureStdDevs[i] = Math.Sqrt(featureStdDevs[i] / samples.Count);
                if (featureStdDevs[i] < Epsilon)
                {
                    featureStdDevs[i] = 1.0;
                }
            }
        }

        private double[] Normalize(double[] features)
        {
            var normalized = new double[features.Length];
            for (var i = 0; i < features.Length; i++)
            {
                normalized[i] = (features[i] - featureMeans[i]) / featureStdDevs[i];
            }

            return normalized;
        }

        private static double EuclideanDistance(double[] a, double[] b)
        {
            var length = Math.Min(a.Length, b.Length);
            var sum = 0.0;
            for (var i = 0; i < length; i++)
            {
                var diff = a[i] - b[i];
                sum += diff * diff;
            }

            return Math.Sqrt(sum);
        }

        private sealed class TrainingSample
        {
            public TrainingSample(double[] features, string emotion)
            {
                Features = features;
                Emotion = emotion;
            }

            public double[] Features { get; }
            public string Emotion { get; }
        }
    }
}
