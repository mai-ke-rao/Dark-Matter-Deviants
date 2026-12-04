using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace DMD.Core
{
    public sealed class Settings
    {
        public int Version { get; set; } = 1;
        public float MasterVolume { get; set; } = 0.8f;
        public float MusicVolume { get; set; } = 0.6f;
        public float SfxVolume { get; set; } = 0.75f;
        public bool Fullscreen { get; set; } = false;
        public int ResolutionIndex { get; set; } = -1; // -1 = pick best on first run
        public bool PixelPerfect { get; set; } = true;
        public bool VSync { get; set; } = true;
        public bool ScreenShake { get; set; } = true;
        public bool DamageNumbers { get; set; } = true;
        public bool ShowTips { get; set; } = true;
        public bool AlwaysShowRanges { get; set; } = false;
        public bool AutoCallWaves { get; set; } = false;
        public int Difficulty { get; set; } = 1; // 0 easy, 1 normal, 2 hard

        public static readonly (int w, int h)[] Resolutions =
        {
            (1280, 720), (1600, 900), (1920, 1080), (2560, 1440), (3840, 2160)
        };
        public static readonly string[] DifficultyNames = { "STORYTELLER", "DEVIANT", "ABYSSAL" };

        public Settings Clone() => (Settings)MemberwiseClone();
    }

    public sealed class Profile
    {
        public int Version { get; set; } = 1;
        public Dictionary<string, long> BestScore { get; set; } = new();
        public Dictionary<string, int> BestWave { get; set; } = new();
        public int RunsPlayed { get; set; }
        public long TotalKills { get; set; }
    }

    /// <summary>Settings, profile and the between-wave run save live under %APPDATA%/DarkMatterDeviants.</summary>
    public static class Storage
    {
        public static string Dir { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DarkMatterDeviants");

        static readonly JsonSerializerOptions Opt = new() { WriteIndented = true, IncludeFields = true };

        static string P(string f) => Path.Combine(Dir, f);

        public static T Load<T>(string file) where T : class, new()
        {
            try
            {
                var p = P(file);
                if (File.Exists(p)) return JsonSerializer.Deserialize<T>(File.ReadAllText(p), Opt) ?? new T();
            }
            catch { /* corrupt file: fall back to defaults */ }
            return new T();
        }

        public static void Save<T>(string file, T obj)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                var tmp = P(file + ".tmp");
                File.WriteAllText(tmp, JsonSerializer.Serialize(obj, Opt));
                File.Move(tmp, P(file), true);
            }
            catch { /* disk full / read-only: the game keeps running */ }
        }

        public static bool Exists(string file) => File.Exists(P(file));
        public static void Delete(string file) { try { File.Delete(P(file)); } catch { } }
    }
}
