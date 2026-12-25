//
// This autonomous intelligent system software is the property of Cartheur Research B.V. Copyright 2018 - 2026, all rights reserved.
//
using System;
using System.IO;

namespace Cartheur.Boagaphish.Analytics
{
    public class DetectEmotion
    {
        public static double[] Left { get; set; }
        public static double[] Right { get; set; }
        // The ravdess dataset: 01 = neutral, 02 = calm, 03 = happy, 04 = sad, 05 = angry, 06 = fearful, 07 = disgust, 08 = surprised
        public enum Emotions { Neutral, Calm, Happy, Sad, Angry, Fearful, Disgust, Surprised }
        public Emotions DetectedEmotion { get; set; }

        public DetectEmotion(object audioFile, string platform)
        {
            DetectedEmotion = Emotions.Neutral;
            Left = Array.Empty<double>();
            Right = Array.Empty<double>();

            try
            {
                // Always parse the waveform when a valid file path is available.
                // The "platform" argument is kept for compatibility with existing callers.
                _ = platform;
                ReturnNumericWaveform(audioFile);
                DetermineParticipantEmotion();
            }
            catch
            {
                DetectedEmotion = Emotions.Neutral;
            }
        }

        static void ReturnNumericWaveform(object audioFile)
        {
            var fileName = audioFile?.ToString();
            if (string.IsNullOrWhiteSpace(fileName) || !File.Exists(fileName))
            {
                Left = Array.Empty<double>();
                Right = Array.Empty<double>();
                return;
            }

            Helpers.ReturnWaveData(fileName, out double[] left, out double[] right);
            Left = left;
            Right = right ?? Array.Empty<double>();
        }

        /// <summary>
        /// Computes a coarse emotion estimate from waveform intensity and voicing activity.
        /// </summary>
        public void DetermineParticipantEmotion()
        {
            var mono = BuildMonoSignal();
            if (mono.Length < 256)
            {
                DetectedEmotion = Emotions.Neutral;
                return;
            }

            var rms = 0.0;
            var peak = 0.0;
            var zeroCrossings = 0;

            var previous = mono[0];
            for (var i = 0; i < mono.Length; i++)
            {
                var sample = mono[i];
                var abs = Math.Abs(sample);
                rms += sample * sample;
                if (abs > peak)
                {
                    peak = abs;
                }
                if (i > 0 && ((sample >= 0 && previous < 0) || (sample < 0 && previous >= 0)))
                {
                    zeroCrossings++;
                }
                previous = sample;
            }

            rms = Math.Sqrt(rms / mono.Length);
            var zcr = zeroCrossings / (double)(mono.Length - 1);

            if (rms < 0.010)
            {
                DetectedEmotion = Emotions.Neutral;
            }
            else if (rms < 0.030 && zcr < 0.055)
            {
                DetectedEmotion = Emotions.Calm;
            }
            else if (rms > 0.120 || (peak > 0.55 && zcr > 0.090))
            {
                DetectedEmotion = Emotions.Angry;
            }
            else if (zcr > 0.120 && rms > 0.050)
            {
                DetectedEmotion = Emotions.Happy;
            }
            else if (rms < 0.050 && zcr < 0.070)
            {
                DetectedEmotion = Emotions.Sad;
            }
            else
            {
                DetectedEmotion = Emotions.Calm;
            }
        }

        private static double[] BuildMonoSignal()
        {
            if (Left == null || Left.Length == 0)
            {
                return Array.Empty<double>();
            }

            if (Right == null || Right.Length == 0)
            {
                return Left;
            }

            var count = Math.Min(Left.Length, Right.Length);
            var mono = new double[count];
            for (var i = 0; i < count; i++)
            {
                mono[i] = (Left[i] + Right[i]) * 0.5;
            }

            return mono;
        }
    }
}
