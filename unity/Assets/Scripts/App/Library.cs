using System;
using System.Collections.Generic;
using System.Linq;
using RoadLife.Core;
using UnityEngine;

namespace RoadLife.App
{
    // What the player keeps between visits. On this phone only: there is no account and no server yet.
    [Serializable]
    public class SaveData
    {
        public List<int> ids = new List<int>(), best = new List<int>(); // fewest steps per level
        public bool taught, premium, muted;
        public int dayShift; // prototype only: pretend it is this many days later

        public int Best(int id) { int i = ids.IndexOf(id); return i < 0 ? 0 : best[i]; }
        // returns the old record (0: none)
        public int Record(int id, int steps)
        {
            int i = ids.IndexOf(id), old = Best(id);
            if (i < 0) { ids.Add(id); best.Add(steps); } else if (steps < old) best[i] = steps;
            return old;
        }
    }

    public static class Save
    {
        public static string Key = "road.save.1"; // the automatic play-through uses its own, so it never touches real progress
        public static SaveData Data = new SaveData();
        public static void Load() { Data = PlayerPrefs.HasKey(Key) ? JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(Key)) : new SaveData(); }
        public static void Write() { PlayerPrefs.SetString(Key, JsonUtility.ToJson(Data)); PlayerPrefs.Save(); }
        public static void Reset() { Data = new SaveData { muted = Data.muted }; Write(); }
    }

    // Which level belongs to which day, and who may play it. Placeholder rules: the levels take turns, and everybody gets the same one.
    public static class Library
    {
        public const int FreeDays = 3;
        static readonly DateTime Epoch = new DateTime(2026, 12, 24);
        static readonly int[] PremiumOnly = { 214, 215, 216 };
        public static LevelData[] Tutorial, Daily, Premium, All; // All: in the order of the stops on the island

        public static void Load()
        {
            LevelData[] read(string f) => JsonUtility.FromJson<LevelBook>(Resources.Load<TextAsset>(f).text).levels;
            var all = read("levels"); Tutorial = read("tutorial");
            All = all; Daily = all.Where(l => !PremiumOnly.Contains(l.id)).ToArray(); Premium = all.Where(l => PremiumOnly.Contains(l.id)).ToArray();
        }

        public static DateTime Today => DateTime.Today.AddDays(Save.Data.dayShift);
        // 0 = today, 1 = yesterday ... The list goes back until the first level would come round again.
        public static LevelData DaysAgo(int n) { int k = (Today - Epoch).Days - n, c = Daily.Length; return Daily[(k % c + c) % c]; }
        public static bool IsTutorial(LevelData d) => Tutorial.Contains(d);
        public static bool Open(LevelData d)
        {
            if (Save.Data.premium || IsTutorial(d)) return true;
            for (int i = 0; i < FreeDays; i++) if (DaysAgo(i) == d) return true;
            return false;
        }
        // what to play after this one: the next lesson, or else the newest open level that isn't solved yet
        public static LevelData After(LevelData d)
        {
            int t = Array.IndexOf(Tutorial, d); if (t >= 0) return t + 1 < Tutorial.Length ? Tutorial[t + 1] : null;
            for (int i = 0; i < Daily.Length; i++) { var l = DaysAgo(i); if (l != d && Open(l) && Save.Data.Best(l.id) == 0) return l; }
            return Premium.FirstOrDefault(l => l != d && Open(l) && Save.Data.Best(l.id) == 0);
        }
        // when it was its turn
        public static string When(LevelData d) { for (int i = 0; i < Daily.Length; i++) if (DaysAgo(i) == d) return DayName(i); return "付費專屬"; }
        public static string DayName(int ago) => ago == 0 ? "今天" : ago == 1 ? "昨天" : ago == 2 ? "前天" : Today.AddDays(-ago).ToString("M月d日");
    }
}
