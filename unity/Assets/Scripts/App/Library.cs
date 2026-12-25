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
        public bool premium, muted;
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

    // The beginners' path (20 levels, from easy to hard, always free) and the daily levels: which one belongs to which day, and who may play it.
    // Placeholder rules for the daily ones: they take turns, and everybody gets the same one.
    public static class Library
    {
        public const int FreeDays = 3;
        static readonly DateTime Epoch = new DateTime(2026, 12, 24);
        static readonly int[] PremiumOnly = { 214, 215, 216 };
        // Easy, medium, hard, over and over (measured with game/tools/review.js), so that the three free days always have one of each
        static readonly int[] Turns = { 201, 202, 211, 212, 213, 207, 204, 206, 208, 203, 205, 210 };
        public static LevelData[] Path, Daily, Premium;

        public static void Load()
        {
            LevelData[] read(string f) => JsonUtility.FromJson<LevelBook>(Resources.Load<TextAsset>(f).text).levels;
            var all = read("levels"); Path = read("path"); int turn(LevelData l) { int i = Array.IndexOf(Turns, l.id); return i < 0 ? 999 : i; }
            Daily = all.Where(l => !PremiumOnly.Contains(l.id)).OrderBy(turn).ToArray(); Premium = all.Where(l => PremiumOnly.Contains(l.id)).ToArray();
        }

        public static DateTime Today => DateTime.Today.AddDays(Save.Data.dayShift);
        // 0 = today, 1 = yesterday ... The list goes back until the first level would come round again.
        public static LevelData DaysAgo(int n) { int k = (Today - Epoch).Days - n, c = Daily.Length; return Daily[(k % c + c) % c]; }
        public static bool OnPath(LevelData d) => Path.Contains(d);
        static bool Solved(LevelData d) => Save.Data.Best(d.id) > 0;
        public static int Walked => Path.Count(Solved);
        // where you are on the path; null when all of it is done
        public static LevelData Next => Path.FirstOrDefault(l => !Solved(l));
        // what the front page shows first
        public static LevelData Now => Next ?? DaysAgo(0);
        public static bool Open(LevelData d)
        {
            // one level may be left for later, so that nobody is stuck for good
            int at = Array.IndexOf(Path, d); if (at >= 0) return Solved(d) || Path.Take(at).Count(l => !Solved(l)) <= 1;
            if (Save.Data.premium) return true;
            for (int i = 0; i < FreeDays; i++) if (DaysAgo(i) == d) return true;
            return false;
        }
        // what to play after this one: the next on the path (then the one you left), or else the newest open level that isn't solved yet
        public static LevelData After(LevelData d)
        {
            int t = Array.IndexOf(Path, d); if (t >= 0) return t + 1 < Path.Length && Open(Path[t + 1]) ? Path[t + 1] : Next;
            for (int i = 0; i < Daily.Length; i++) { var l = DaysAgo(i); if (l != d && Open(l) && Save.Data.Best(l.id) == 0) return l; }
            return Premium.FirstOrDefault(l => l != d && Open(l) && Save.Data.Best(l.id) == 0);
        }
        // when it was its turn
        public static string When(LevelData d) { for (int i = 0; i < Daily.Length; i++) if (DaysAgo(i) == d) return DayName(i); return "付費專屬"; }
        public static string DayName(int ago) => ago == 0 ? "今天" : ago == 1 ? "昨天" : ago == 2 ? "前天" : Today.AddDays(-ago).ToString("M月d日");
    }
}
