using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RoadLife.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace RoadLife.App
{
    // What happens while strangers try the game out: which level, how many times hit, where they stop. No name, no account, no place, nothing typed:
    // only a number made up on this phone, so that one player's levels can be put in a row. Nothing is written down before the player has said yes,
    // and nothing at all while Resources/diary.txt has no address (see game/tools/diary.sql and game/tools/diary-report.js).
    public class Diary : MonoBehaviour
    {
        [Serializable] class Line { public string id, player, visit, what; public int build, level, nr, steps, secs, count, hints; public bool open; }
        [Serializable] class Book { public string player = ""; public int yes; public List<string> lines = new List<string>(); } // yes: 0 not asked, 1 yes, 2 no
        const int Most = 500, Batch = 50; static Diary it; static string key = "road.diary.1", url, pass; static Book book = new Book();
        string visit; float secs, soon = 20; bool sending; int undone;

        public static bool Exists => !string.IsNullOrEmpty(url); public static bool On => Exists && book.yes == 1; public static bool Ask => Exists && book.yes == 0;
        public static int Waiting => book.lines.Count;

        public static void Begin()
        {
            var a = Resources.Load<TextAsset>("diary"); var lines = a ? a.text.Split('\n').Select(l => l.Trim()).Where(l => l != "" && l[0] != '#').ToArray() : new string[0]; url = lines.ElementAtOrDefault(0); pass = lines.ElementAtOrDefault(1);
#if UNITY_EDITOR
            string to = Environment.GetEnvironmentVariable("ROAD_DIARY"); if (to != "file") { url = to; pass = "test"; } // "file": the real one, to see that it arrives
            if (Sound.Testing) { key = "road.diary.tour"; PlayerPrefs.DeleteKey(key); } // otherwise the editor never writes to the real one
#endif
            if (!Exists) return; it = new GameObject("Diary").AddComponent<Diary>(); it.visit = Guid.NewGuid().ToString("N"); try { book = PlayerPrefs.HasKey(key) ? JsonUtility.FromJson<Book>(PlayerPrefs.GetString(key)) ?? new Book() : new Book(); } catch (ArgumentException) { book = new Book(); }
            Put("open");
        }
        // no also forgets what was waiting and the number
        public static void Answer(bool yes) { if (!Exists) return; if (yes) { book.yes = 1; if (book.player == "") book.player = Guid.NewGuid().ToString("N"); Keep(); Put("open"); } else { book = new Book { yes = 2 }; Keep(); } }
        static void Keep() { PlayerPrefs.SetString(key, JsonUtility.ToJson(book)); PlayerPrefs.Save(); }

        public static void Undone() { if (it) it.undone++; }
        // start, again, hit, win, quit, skip, hint, stuck, shop, gift, away. count: the undos since the level began
        public static void Put(string what, LevelData d = null, int steps = 0)
        {
            if (!On) return; if (what == "start") { it.secs = 0; it.undone = 0; }
            book.lines.Add(JsonUtility.ToJson(new Line { id = Guid.NewGuid().ToString("N"), player = book.player, visit = it.visit, what = what, build = Build, level = d?.id ?? 0, nr = d == null ? 0 : Library.At(d) + 1, steps = steps, secs = Mathf.RoundToInt(it.secs), count = it.undone, hints = Save.Data.hints, open = Save.Data.all || Save.Data.tester }));
            if (book.lines.Count > Most) book.lines.RemoveRange(0, book.lines.Count - Most); Keep(); if (what == "win" || what == "away" || what == "quit") it.Send();
        }
        static int Build => int.TryParse(Number(), out int n) ? n : 0;
        public static string Version => $"版本 {Application.version}（{Build}）";
#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int RoadBuild(); static string Number() => RoadBuild().ToString();
#else
        static string Number() => "0";
#endif

        void Update() { float dt = Mathf.Min(Time.unscaledDeltaTime, 1); secs += dt; if ((soon -= dt) < 0) { soon = 20; Send(); } }
        void Send() { if (!sending && On && book.lines.Count > 0) StartCoroutine(Post()); }
        // what didn't arrive waits for the next time. A line can arrive twice; the report goes by its id
        IEnumerator Post()
        {
            sending = true; var some = book.lines.Take(Batch).ToArray(); var mine = book;
            using (var q = new UnityWebRequest(url, "POST"))
            {
                q.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes("[" + string.Join(",", some) + "]")); q.downloadHandler = new DownloadHandlerBuffer(); q.timeout = 15; q.SetRequestHeader("Content-Type", "application/json"); q.SetRequestHeader("Prefer", "return=minimal"); if (!string.IsNullOrEmpty(pass)) q.SetRequestHeader("apikey", pass);
                yield return q.SendWebRequest();
                if (q.result == UnityWebRequest.Result.Success && book == mine) { var gone = new HashSet<string>(some); book.lines.RemoveAll(gone.Contains); Keep(); }
            }
            sending = false; if (book.lines.Count >= Batch) soon = Mathf.Min(soon, 1);
        }
    }
}
