//
// This autonomous intelligent system software is the property of Cartheur Research B.V. Copyright 2018 - 2026, all rights reserved.
//
using System;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Cartheur.Interactive.Henry
{
    internal static class EmotionalLearningStorage
    {
        public static string ResolveProfilePath(string settingsPath, string userName, string personality)
        {
            var configDirectory = Path.GetDirectoryName(settingsPath);
            var profileName = "EmotionalLearningProfile-" + SanitizeSegment(userName) + "-" + SanitizeSegment(personality) + ".json";
            if (!string.IsNullOrWhiteSpace(configDirectory))
            {
                return Path.Combine(configDirectory, profileName);
            }

            return Path.Combine(AppContext.BaseDirectory, profileName);
        }

        public static bool SaveProfile(string targetPath, EmotionalLearningProfile profile, out string errorMessage)
        {
            errorMessage = string.Empty;
            try
            {
                if (profile == null)
                {
                    errorMessage = "Profile is null.";
                    return false;
                }

                var directory = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                profile.SavedAtUtc = DateTime.UtcNow;
                var json = JsonSerializer.Serialize(profile, new JsonSerializerOptions { WriteIndented = true });
                var tempPath = targetPath + ".tmp";
                File.WriteAllText(tempPath, json, Encoding.UTF8);
                File.Move(tempPath, targetPath, true);
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }

        public static bool LoadProfile(string targetPath, out EmotionalLearningProfile profile, out string errorMessage)
        {
            errorMessage = string.Empty;
            profile = new EmotionalLearningProfile();
            try
            {
                if (!File.Exists(targetPath))
                {
                    errorMessage = "Profile file does not exist.";
                    return false;
                }

                var json = File.ReadAllText(targetPath, Encoding.UTF8);
                var restored = JsonSerializer.Deserialize<EmotionalLearningProfile>(json);
                if (restored == null)
                {
                    errorMessage = "Profile json could not be deserialized.";
                    return false;
                }

                profile = restored;
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }

        private static string SanitizeSegment(string value)
        {
            var source = string.IsNullOrWhiteSpace(value) ? "default" : value.Trim();
            foreach (var invalid in Path.GetInvalidFileNameChars())
            {
                source = source.Replace(invalid, '_');
            }
            return source.Replace(' ', '_');
        }
    }
}
