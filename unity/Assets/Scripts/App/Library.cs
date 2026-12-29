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
        public bool muted;
        public List<string> wear = new List<string>(), seen = new List<string>(); // what the duckling has on, and which things you have looked at (see Closet)
        public int hints = 3; // how many times you can still be shown the way
        public bool all; // prototype only: every level is open
        public bool tester; // shows the buttons for trying things out; such a phone does not count in the diary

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
        public static void Reset() { Data = new SaveData { muted = Data.muted, tester = Data.tester }; Write(); }
    }

    // One road for everybody, from the first step to the last level, easy to hard in waves: four levels to enjoy, then a harder one with a hint as the reward.
    // Beside it a few very hard ones for those who want them. There is no level of the day until levels can come from a server.
    public static class Library
    {
        public const int Five = 5, Lessons = 20;
        // after the 20 lessons, in the order they are played (measured with game/tools/review.js); every fifth is the hard one
        static readonly int[] After20 = { 21, 22, 212, 201, 202, 23, 24, 25, 203, 213, 26, 27, 28, 204, 215, 29, 30, 31, 205, 206 };
        static readonly int[] Hardest = { 207, 214, 208, 216, 210, 211 };
        public static LevelData[] Road, Masters;

        public static void Load()
        {
            LevelData[] read(string f) => JsonUtility.FromJson<LevelBook>(Resources.Load<TextAsset>(f).text).levels;
            var all = read("path").Concat(read("levels")).ToDictionary(l => l.id); Road = Enumerable.Range(1, Lessons).Concat(After20).Select(i => all[i]).ToArray(); Masters = Hardest.Select(i => all[i]).ToArray();
        }

        public static int At(LevelData d) => Array.IndexOf(Road, d); // -1: not on the road
        public static bool Solved(LevelData d) => Save.Data.Best(d.id) > 0;
        public static bool Gift(LevelData d) => At(d) % Five == Five - 1; // the first time home brings a hint
        public static bool Hard(LevelData d) => At(d) < 0 || Gift(d) && At(d) >= Lessons - 1; // and from the end of the lessons on these are hard as well
        public static string Title(LevelData d) => At(d) >= 0 ? $"第 {At(d) + 1} 關" : $"大師關 {Array.IndexOf(Masters, d) + 1}";
        public static int Walked => Road.Count(Solved);
        // where you are on the road; null when all of it is done
        public static LevelData Next => Road.FirstOrDefault(l => !Solved(l));
        public static LevelData Now => Next ?? Road[Road.Length - 1];
        public static bool MastersOpen => Save.Data.all || Road.Take(Lessons).All(Solved);
        public static bool Open(LevelData d)
        {
            if (Save.Data.all || Solved(d)) return true; int at = At(d); if (at < 0) return MastersOpen;
            return Road.Take(at).Count(l => !Solved(l)) <= 1; // one level may be left for later, so that nobody is stuck for good
        }
        // what to play after this one: the next on the road that isn't solved (then the one you left)
        public static LevelData After(LevelData d)
        {
            int t = At(d); if (t < 0) return Masters.FirstOrDefault(l => l != d && !Solved(l));
            if (t + 1 < Road.Length && Open(Road[t + 1])) return Road[t + 1]; return Next;
        }
    }
}
