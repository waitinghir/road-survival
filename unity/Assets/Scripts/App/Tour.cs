#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RoadLife.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RoadLife.App
{
    // Plays the whole app by itself the way a finger would: real taps on real buttons, real swipes. `npm run unity:tour` starts it.
    // It takes pictures on the way and fails when a button is missing or covered, a level can't be finished, or anything logs an error.
    public class Tour : MonoBehaviour
    {
        const string Key = "road.save.tour";
        static string dir; string at = "start"; int shots; RenderTexture rt; readonly Dictionary<int, string> way = new Dictionary<int, string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            dir = Environment.GetEnvironmentVariable("ROAD_TOUR"); if (string.IsNullOrEmpty(dir)) return;
            Save.Key = Key; PlayerPrefs.DeleteKey(Key); App.TestSafeArea = Rect.MinMaxRect(0, .04f, 1, .93f);
            Application.runInBackground = true; new GameObject("Tour").AddComponent<Tour>();
        }
        static App A => App.I; static bool Meeting => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ROAD_MEET")); // ROAD_MEET=1: also a picture of every homecoming

        void OnEnable() => Application.logMessageReceived += Log;
        void Log(string s, string stack, LogType t) { if (t != LogType.Log && t != LogType.Warning) Stop($"{t}: {s}\n{stack}"); }
        void Stop(string why) { Application.logMessageReceived -= Log; PlayerPrefs.DeleteKey(Key); Debug.Log(why == null ? "TOUR_OK" : $"TOUR_FAILED at {at}: {why}"); UnityEditor.EditorApplication.Exit(why == null ? 0 : 1); }
        // a Tour that hangs has failed too
        float seen; string last; void Update() { string now = at + shots + (A && A.State != null ? A.State.Steps : 0); if (now != last) { last = now; seen = Time.realtimeSinceStartup; } else if (Time.realtimeSinceStartup - seen > 25) Stop("stuck"); }
        void Must(bool ok, string what) { if (!ok) throw new Exception(what); }

        IEnumerator Start()
        {
            foreach (var l in File.ReadAllLines("Tests~/obj/solutions.txt")) { var p = l.Split('|'); way[int.Parse(p[0])] = p[1]; }
            yield return null; Size(1170, 2532); yield return Beat(.3f); Must(!Save.Data.tester, "strangers don't get the test buttons"); Save.Data.tester = true;

            // ROAD_HIT=30: only get hit and step back, that many times
            if (int.TryParse(Environment.GetEnvironmentVariable("ROAD_HIT"), out int hits))
            {
                Save.Data.all = true; for (int i = 0; i < hits; i++) { var d = Library.Road.First(l => l.id == 202); at = $"hit {i} on {d.id}"; A.Play(d); yield return Beat(.2f); yield return Tap("go"); yield return GetHit(); if (i < 60) yield return Shot("hit-" + d.id); yield return Tap("back"); Must(A.State.Status == Status.Play, "undo after a crash"); }
                Stop(null); yield break;
            }

            // ROAD_DIARY=<address> with ROAD_DIARY_TEST=1: what a stranger's first minutes write down
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ROAD_DIARY_TEST")))
            {
                at = "diary"; Must(Diary.Waiting > 0, "writes from the start"); A.Play(Library.Road[0]); yield return Tap("go"); yield return Solve(true);
                yield return Tap("home"); yield return Shot("home"); yield return Tap("settings"); yield return Shot("settings"); Must(GameObject.Find("all"), "the test buttons"); for (int i = 0; i < 7; i++) yield return Tap("version"); Must(!Save.Data.tester && !GameObject.Find("all"), "no test buttons for strangers"); yield return Shot("settings-stranger"); Save.Data.tester = true; yield return Tap("back");
                for (int i = 1; i < 5; i++) { A.Play(Library.Road[i]); yield return Tap("go"); if (i == 2) { yield return Tap("wait"); yield return Tap("undo"); yield return Tap("hint"); yield return Thought(); yield return Tap("menu"); yield return Tap("again"); } if (i == 3) { yield return GetHit(); yield return Tap("again"); } yield return Solve(true); }
                yield return Tap("open-gift"); yield return Beat(1.2f); yield return Tap("unwrap"); yield return Beat(5.5f); yield return Card(); yield return Tap("next"); yield return Tap("go"); yield return Tap("menu"); yield return Tap("home"); for (float t = 0; t < 25 && Diary.Waiting > 0; t += Time.deltaTime) yield return null; Debug.Log("DIARY_WAITING " + Diary.Waiting); Stop(null); yield break;
            }

            // ROAD_FILM=1: every frame of a short film for showing the game to strangers, and a list of what sounds when; game/tools/film.py cuts it
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ROAD_FILM")))
            {
                at = "film"; Size(1080, 1920); App.TestSafeArea = new Rect(0, .02f, 1, .95f); Save.Data.all = true; for (int i = 0; i < 24; i++) Save.Data.Record(Library.Road[i].id, Library.Road[i].par); Save.Data.wear.Clear(); UnityEngine.Random.InitState(5); Time.captureDeltaTime = 1 / 30f; Sound.Heard = Hear; StartCoroutine(Film()); LevelData level(int id) => Library.Road.First(l => l.id == id);
                A.Play(level(202)); while (!A.Landed) yield return null; yield return Tap("go"); yield return Beat(.7f); Roll("hit"); Caption("過馬路\n比你想的難", 54); yield return Beat(.7f); yield return GetHit(); rolling = false;
                A.Play(level(24)); while (!A.Landed) yield return null; yield return Tap("go"); yield return Beat(.7f); Roll("walk"); Caption("你走一步\n車才走一步", 54); yield return Solve(true); rolling = false;
                Save.Data.wear.Add("straw"); A.Play(level(213)); while (!A.Landed) yield return null; yield return Tap("go"); yield return Beat(.7f); Roll("kids"); Caption("牽好小朋友\n一起回家", 54); yield return Solve(true); rolling = false;
                Save.Data.wear.Clear(); A.Rehearsed = 3; A.Settings(); yield return Tap("rehearse"); Roll("gift"); Caption(null, 0); yield return Beat(1.5f); yield return Tap("unwrap"); yield return Beat(5.2f); rolling = false;
                Save.Data.wear.Add("crown"); A.Home(); yield return Beat(.4f); foreach (var i in FindObjectsByType<Image>(FindObjectsSortMode.None)) if (i.name == "card" || i.name == "city") i.gameObject.SetActive(false); Roll("end"); Caption("找人試玩中！", 58); caption.anchorMin = caption.anchorMax = new Vector2(.5f, .27f); yield return Beat(3.2f); rolling = false; Stop(null); yield break;
            }

            // ROAD_ICON=1: the app icon, the duck close up on a plain colour; pick one of the pictures and copy it to Assets/Icon.png
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ROAD_ICON")))
            {
                at = "icon"; A.Play(Library.Road[0]); while (!A.Landed) yield return null; yield return Beat(.2f); FindFirstObjectByType<Canvas>().gameObject.SetActive(false); var pic = new RenderTexture(1024, 1024, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
                for (int i = 0; i < 12; i++)
                {
                    foreach (var q in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (!q.transform.IsChildOf(A.Board.You)) q.enabled = false; A.Cam.clearFlags = CameraClearFlags.SolidColor; A.Cam.backgroundColor = Models.Hex("58b7ae");
                    if (!A.Board.Waving) A.Board.Greet(); yield return Beat(.13f); var cam = A.Cam; Vector3 face = A.Board.Wrap(A.Board.YouTop + Vector3.down * .74f), from = cam.transform.position; var way = from - face; way.y = 0; way = way.normalized; Quaternion rot = cam.transform.rotation; float lens = cam.fieldOfView;
                    cam.targetTexture = pic; cam.aspect = 1; cam.fieldOfView = 17.5f; cam.transform.position = face + way * 3.9f + Vector3.up * (1.2f + i % 3 * .7f); cam.transform.LookAt(face); Shader.SetGlobalFloat("_Focus", (cam.transform.position - face).magnitude); cam.Render(); RenderTexture.active = pic; var o = new Texture2D(1024, 1024, TextureFormat.RGB24, false); o.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0); RenderTexture.active = null; File.WriteAllBytes(Path.Combine(dir, $"icon-{i:00}.png"), o.EncodeToPNG());
                    cam.targetTexture = rt; cam.ResetAspect(); cam.fieldOfView = lens; cam.transform.SetPositionAndRotation(from, rot);
                }
                Stop(null); yield break;
            }

            // ROAD_WEAR=1: pictures of everything the duckling can wear
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ROAD_WEAR")))
            {
                at = "wearing"; A.Home(); yield return Tap("closet"); yield return Shot("closet-none"); yield return Tap("wear-crown"); yield return Shot("closet-locked"); yield return Tap("back"); foreach (var l in Library.Road.Take(20)) Save.Data.Record(l.id, l.par); A.Home(); yield return Shot("home-news"); yield return Tap("closet"); yield return Beat(1); yield return Shot("closet-half"); yield return Tap("back"); Save.Data.all = true;
                foreach (var (a, b) in new[] { ("straw", "satchel"), ("flowers", "scarf"), ("crown", "cape"), ("parasol", "satchel"), ("helmet", "cape") })
                {
                    A.Home(); yield return Tap("closet"); foreach (var id in new[] { a, b }) if (!Save.Data.wear.Contains(id)) yield return Tap("wear-" + id); yield return Beat(.8f); yield return Shot("closet-" + a); yield return Beat(2.4f); yield return Shot("closet-" + a + "-front"); yield return Glass("glass-" + a); yield return Tap("back"); A.Play(Library.Road[7]); while (!A.Landed) yield return null; yield return Tap("go"); yield return Beat(.6f); yield return Shot("play-" + a); yield return Swipe(Vector2.up); yield return Beat(.08f); yield return Shot("walk-" + a, 0); yield return Beat(.6f); yield return Shot("away-" + a);
                }
                Stop(null); yield break;
            }

            // ROAD_GIFT=1: opening every gift; the first one picture by picture
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ROAD_GIFT")))
            {
                at = "gifts"; Save.Data.all = true; foreach (var (w, h, name) in new[] { (rt.width, rt.height, "phone"), (750, 1334, "small"), (1536, 2048, "tablet") })
                {
                    if (name != "phone") Size(w, h); int from = name == "phone" ? 0 : 7; A.Home(); yield return Tap("settings"); yield return Tap("rehearse");
                    for (int i = from; i < 8; i++)
                    {
                        string id = Closet.All[name == "phone" ? i : name == "small" ? 0 : 1].Id; bool film = name == "phone" && (i == 0 || i == 7); if (film) { Time.captureDeltaTime = .05f; for (int k = 0; k < 30; k++) if (k % 5 == 4) yield return Shot($"{name}-{id}-film", 0); else yield return null; Time.captureDeltaTime = 0; } else yield return Beat(1.3f);
                        yield return Shot($"{name}-{id}-closed", 0); if (film) Time.captureDeltaTime = .05f; yield return Tap("unwrap"); if (film) { for (int k = 0; k < 90; k++) if (k % 5 == 4) yield return Shot($"{name}-{id}-film", 0); else yield return null; Time.captureDeltaTime = 0; } else { yield return Beat(2.1f); yield return Shot($"{name}-{id}-show", 0); yield return Beat(2.6f); }
                        yield return Beat(1); yield return Shot($"{name}-{id}-done"); if (i < 7) yield return Tap("more");
                    }
                    yield return Tap("enough"); Must(A.Page == "settings", "back to the settings");
                }
                Stop(null); yield break;
            }

            // ROAD_CLIP=1 (or 212,303): walks every level and lists who sticks in a house, a station or a sign, and how deep; every hat gets its turn
            var clip = Environment.GetEnvironmentVariable("ROAD_CLIP"); if (!string.IsNullOrEmpty(clip))
            {
                Save.Data.all = true; Size(585, 1266); Time.captureDeltaTime = .05f; int stuck = 0; foreach (var d in Library.Road.Concat(Library.Masters).Where(l => clip == "1" || clip.Split(',').Contains(l.id.ToString())))
                {
                    at = "clip " + d.id; A.Play(d); while (!A.Landed) yield return null; yield return null; var go = GameObject.Find("go"); if (go) yield return Tap("go"); var walls = A.Board.Around(99); int turn = 0; deep.Clear();
                    IEnumerator watch(int frames, string when) { for (int i = 0; i < frames; i++) { Save.Data.wear.Clear(); if (turn % 6 > 0) Closet.Put(Closet.All.Where(w => w.Head).ElementAt(turn % 6 - 1)); A.Board.Dress(); turn++; yield return null; Stuck(walls, when, deep); } }
                    foreach (char c in way[d.id]) { A.Act(c == '.' ? Move.Wait : c == 'U' ? Move.Up : c == 'D' ? Move.Down : c == 'L' ? Move.Left : Move.Right); yield return watch(5, "walk"); }
                    Must(A.State.Status == Status.Win, "the solution doesn't win"); yield return watch(44, "home"); yield return Shot("clip-" + d.id, 0);
                    foreach (var k in deep.OrderBy(k => k.Key)) { Debug.Log($"CLIP {d.id} {k.Key} {k.Value:0.000}"); if (k.Value > .11f) stuck++; }
                }
                Time.captureDeltaTime = 0; Debug.Log("CLIP_TOTAL " + stuck); Stop(stuck == 0 ? null : stuck + " stick in something"); yield break;
            }

            // ROAD_LOOK=212,303: only pictures of these levels, for working on the look
            var look = Environment.GetEnvironmentVariable("ROAD_LOOK"); if (!string.IsNullOrEmpty(look))
            {
                foreach (int id in look.Split(',').Select(int.Parse))
                {
                    var d = Library.Road.Concat(Library.Masters).First(l => l.id == id); at = "look at " + id; foreach (var l in Library.Road.TakeWhile(l => l != d)) Save.Data.Record(l.id, l.par); A.Home(); yield return Shot("home", .3f); A.Play(d); Time.captureDeltaTime = .05f; yield return Shot("dive-" + id, 0); for (int i = 0; !A.Landed; i++) if (i % 4 == 3) yield return Shot("dive-" + id, 0); else yield return null; Time.captureDeltaTime = 0; yield return Shot("card-" + id); yield return Tap("go"); yield return Beat(1.5f); yield return Shot("look-" + id); yield return Beat(1.2f); { var e = new PointerEventData(EventSystem.current) { position = A.Cam.WorldToScreenPoint(A.Board.Wrap(A.Board.YouTop + Vector3.down * 1.1f)) }; var pad = Under(e); Must(!A.Board.Waving, "still waving"); ExecuteEvents.Execute(pad, e, ExecuteEvents.pointerDownHandler); ExecuteEvents.Execute(pad, e, ExecuteEvents.pointerUpHandler); Must(A.Board.Waving, "tapped the duck, but it doesn't wave"); } yield return Beat(.35f); yield return Shot("look-" + id + "-wave", 0); for (int i = 0; i < 2000 && Mathf.Abs(A.Board.Train) > 2; i++) yield return null; yield return Shot("look-" + id + "-train", 0); Time.captureDeltaTime = 1 / 15f; A.Act(Move.Wait); for (int i = 0; i < 6; i++) yield return Shot("look-" + id + "-move", 0); Time.captureDeltaTime = 0; yield return Tap("undo"); var full = way[id]; way[id] = full.Substring(0, full.Length / 2); yield return Solve(true, false); yield return Shot("look-" + id + "-half");
                    way[id] = full.Substring(full.Length / 2); yield return Solve(true); yield return Shot("look-" + id + "-home"); way[id] = full; if (Library.Road.Contains(d) && Library.Gift(d)) { yield return Tap("open-gift"); yield return Beat(1.2f); yield return Tap("unwrap"); yield return Beat(4.8f); yield return Shot("look-" + id + "-gift"); }
                }
                Stop(null); yield break;
            }

            at = "first start"; Must(A.Page == "home", "no home page"); Debug.Log("FONTS " + string.Join(", ", Font.GetOSInstalledFontNames().Where(f => f.Contains("TC") || f.Contains("PingFang") || f.Contains("Hei")))); yield return Shot("home-first"); yield return Tap("play"); while (!A.Landed) yield return null;
            // the road, one level after the other, the way a new player gets there
            // ROAD_FROM=31: start at that level instead of the first
            int.TryParse(Environment.GetEnvironmentVariable("ROAD_FROM"), out int start); if (start > 1) { foreach (var l in Library.Road.Take(start - 1)) Save.Data.Record(l.id, l.par); A.Play(Library.Road[start - 1]); while (!A.Landed) yield return null; Time.timeScale = 3; }
            for (int i = Mathf.Max(0, start - 1); i < Library.Road.Length; i++)
            {
                var d = Library.Road[i]; at = $"road {i + 1}, {d.id} {d.name}"; Must(A.Def == d, "the road should go on here"); yield return Beat(.3f); yield return Shot("card-" + d.id); yield return Tap("go"); yield return Beat(.4f); yield return Shot("road-" + d.id);
                if (i == 3) yield return Hints(); if (d.id == 25) yield return Hopeless(); int had = Save.Data.hints; yield return Solve(true); Must(Save.Data.Best(d.id) == d.par && Library.Walked == i + 1, "record not kept"); Must(Save.Data.hints == had + (i % 5 == 4 ? 1 : 0), "every fifth level brings a hint"); if (i % 5 == 4 || i == 1) yield return Shot($"done-{d.id}"); if (i % 5 == 4) { yield return Tap("open-gift"); yield return Beat(1.2f); yield return Tap("unwrap"); yield return Beat(5.5f); yield return Card(); yield return Shot($"gift-{d.id}"); Must(Closet.Worn(Closet.From(d)) && Closet.All.Count(Closet.Owned) == i / 5 + 1, "the gift should be on the duckling"); }
                if (i == 1)
                {
                    yield return Tap("home"); Must(A.Stop == 2, "the front page should show level 3"); yield return Shot("home-road"); yield return Tap("levels"); yield return Shot("levels-road"); yield return Tap("level-5"); Must(A.Page == "home" && A.Stop == 4, "level 5 should be closed"); yield return Shot("home-closed"); yield return Tap("play"); yield return Tap("play"); while (!A.Landed) yield return null;
                    Must(A.Def == Library.Road[2], "back to level 3"); yield return Tap("go"); yield return Tap("menu"); yield return Tap("tip"); yield return Shot("menu"); yield return Tap("skip"); Must(A.Def == Library.Road[3], "one level can be left for later"); yield return Tap("go"); yield return Tap("menu"); yield return Tap("home"); yield return Tap("play"); while (!A.Landed) yield return null; Time.timeScale = 3;
                }
                else if (i == 21) { yield return Tap("home"); Must(A.Stop == 2, "level 23 is on the second round"); yield return Shot("home-second"); yield return Tap("levels"); yield return Shot("levels-second"); yield return Tap("back"); yield return Tap("play"); while (!A.Landed) yield return null; }
                else if (i == Library.Road.Length - 1) yield return Shot("road-end"); else yield return Tap("next");
            }
            Time.timeScale = 1;

            at = "sharing"; yield return Tap("share"); Must(GUIUtility.systemCopyBuffer.Contains(A.Def.name), "nothing to share"); yield return Tap("home"); yield return Shot("home-end"); yield return Tap("masters"); yield return Shot("levels-end"); yield return Tap("back");
            at = "the wardrobe"; yield return Tap("closet"); yield return Beat(1); yield return Shot("closet"); foreach (var w in Closet.All) { bool on = Closet.Worn(w); yield return Tap("wear-" + w.Id); Must(Closet.Worn(w) != on, w.Name + " should change"); if (on) yield return Tap("wear-" + w.Id); Must(Closet.Outfit.Count(o => o.Head) <= 1 && Closet.Outfit.Count(o => !o.Head) <= 1, "one on the head, one on the body"); } yield return Tap("back"); Must(!Closet.News, "everything has been seen");
            at = "saving"; int kept = Save.Data.hints; Save.Load(); Must(Library.Next == null && Save.Data.hints == kept, "progress lost after a restart");
            at = "settings"; yield return Tap("settings"); yield return Tap("hints"); Must(Save.Data.hints == 10, "ten hints"); yield return Shot("settings"); yield return Tap("back");
            at = "the map"; Must(A.Page == "home", "back on the island"); yield return Beat(.3f); foreach (int i in new[] { 12, 3, 19 }) { var e = new PointerEventData(EventSystem.current) { position = Vector2.Scale(A.StopOnScreen(i), new Vector2(rt.width, rt.height)) }; var top = Under(e); Must(top && top.GetComponent<TapPad>(), $"stop {i} is covered"); ExecuteEvents.Execute(top, e, ExecuteEvents.pointerClickHandler); yield return Beat(.3f); Must(A.Stop == i, $"tapped stop {i}, got {A.Stop}"); yield return Shot("map-" + i); }
            at = "getting hit"; A.Play(Library.Road.First(l => l.id == 202)); while (!A.Landed) yield return null; yield return Tap("go"); yield return GetHit(); yield return Shot("hit"); yield return Tap("back"); Must(A.State.Status == Status.Play, "undo after a crash");
            Time.timeScale = 4;
            foreach (var d in Library.Masters) { at = $"master {d.id} {d.name}"; A.Play(d); while (!A.Landed) yield return null; yield return Tap("go"); yield return Shot("level-" + d.id); yield return Solve(true); Must(Rules.Stars(d, A.State.Steps) == 3, "three stars"); }
            Time.timeScale = 1; at = "all solved"; yield return Shot("won-last"); yield return Tap("home"); yield return Tap("levels"); yield return Shot("levels-all");

            // other phones: nothing may sit under a button
            foreach (var (w, h, name) in new[] { (750, 1334, "small"), (1536, 2048, "tablet") }) { at = name; Size(w, h); App.TestSafeArea = new Rect(0, 0, 1, .97f); A.Home(); yield return Beat(.3f); yield return Shot("home-" + name); A.Play(Library.Road[29]); while (!A.Landed) yield return null; yield return Shot("card-" + name); yield return Tap("go"); yield return Beat(.6f); yield return Shot("play-" + name); Covered(); A.List(); yield return Beat(.2f); yield return Shot("levels-" + name); A.Wardrobe(); yield return Beat(.4f); yield return Shot("closet-" + name); }
            Stop(null);
        }

        // asks for the way and follows it, wanders off it once, and runs out of hints
        IEnumerator Hints()
        {
            float was = Time.timeScale; Time.timeScale = 1; int had = Save.Data.hints; yield return Tap("hint"); yield return Thought(); yield return Shot("hint"); Must(Save.Data.hints == had - 1, "a hint should cost one");
            yield return Tap("hint"); Must(Save.Data.hints == had - 1, "asking again while it shows the way costs nothing"); yield return Tap("wait"); yield return Thought(); yield return Shot("hint-next"); Must(Save.Data.hints == had - 1, "wandering off costs nothing"); for (int i = 0; i < 12 && A.Showing != null && A.State.Status == Status.Play; i++) { var m = A.Showing.Value; if (m == Move.Wait) yield return Tap("wait"); else yield return Swipe(SwipeFor(m)); yield return Beat(.25f); yield return Thought(); }
            Must(A.Showing == null, "the hint should end"); yield return Shot("hint-end"); if (A.State.Status == Status.Play) { Save.Data.hints = 0; yield return Tap("hint"); yield return Thought(); yield return Shot("shop"); yield return Tap("buy-5"); Must(Save.Data.hints == 5, "five hints"); }
            Save.Data.hints = had; yield return Tap("menu"); yield return Tap("again"); Must(A.State.Steps == 0, "start over"); Time.timeScale = was;
        }
        // pushes a sign where it can't come back from, and asks
        IEnumerator Hopeless()
        {
            float was = Time.timeScale; Time.timeScale = 1; int had = Save.Data.hints; var ask = new Solver(A.Board.L); List<Move> lost = null;
            for (int seed = 0; seed < 200 && lost == null; seed++) { var random = new System.Random(seed); var s = A.State; var made = new List<Move>(); for (int i = 0; i < 25; i++) { var m = (Move)random.Next(5); var n = Rules.Step(A.Board.L, s, m); if (n == null || n.Status != Status.Play) continue; s = n; made.Add(m); if (ask.Find(s, 60000, out _) == Solver.Answer.Dead) { lost = made; break; } } }
            Must(lost != null, "no way to get stuck"); foreach (var m in lost) { if (m == Move.Wait) yield return Tap("wait"); else yield return Swipe(SwipeFor(m)); yield return Beat(.25f); }
            Must(ask.Find(A.State, 60000, out _) == Solver.Answer.Dead, "still not stuck"); int steps = A.State.Steps; yield return Tap("hint"); yield return Thought(); yield return Shot("stuck"); yield return Tap("rescue"); yield return Thought(); yield return Shot("rescued"); Must(A.State.Steps < steps && ask.Find(A.State, 60000, out _) == Solver.Answer.Found && Save.Data.hints == had, "the rescue should lead back to where it can be won, for nothing");
            yield return Beat(2.2f); yield return Tap("menu"); yield return Tap("again"); Time.timeScale = was;
        }
        IEnumerator Thought() { yield return null; while (A.Thinking) yield return null; yield return Beat(.3f); }

        void Size(int w, int h) { var old = rt; rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 }; A.Cam.targetTexture = rt; if (old) old.Release(); }
        // the mirror as a phone draws it, where the street has fewer dots than the screen (see App.Sharp)
        IEnumerator Glass(string name)
        {
            var urp = UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset; float scale = urp.renderScale; urp.renderScale = .73f; yield return null; yield return null; urp.renderScale = scale;
            var g = Mirror.Glass; var was = RenderTexture.active; RenderTexture.active = g; var t = new Texture2D(g.width, g.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, g.width, g.height), 0, 0); RenderTexture.active = was; File.WriteAllBytes(Path.Combine(dir, $"{shots++:00}-{name}.jpg"), t.EncodeToJPG(95)); Destroy(t);
        }
        bool rolling; int frame; RectTransform caption; readonly List<string> heard = new List<string>();
        void Roll(string name) { heard.Add($"{frame}|cut|{name}"); rolling = true; }
        void Caption(string s, int size) { if (caption) Destroy(caption.gameObject); if (s == null) return; caption = Ui.Shout(FindFirstObjectByType<Canvas>().transform, s, Models.Hex("1f6158"), size); caption.anchorMin = caption.anchorMax = new Vector2(.5f, .76f); }
        void Hear(string name, AudioClip c, float vol, float pan, float wait) { if (!rolling) return; heard.Add(FormattableString.Invariant($"{frame}|{name}|{vol}|{pan}|{wait}")); string f = Path.Combine(dir, name + ".raw"); if (File.Exists(f)) return; var d = new float[c.samples * 2]; c.GetData(d, 0); var b = new byte[d.Length * 4]; Buffer.BlockCopy(d, 0, b, 0, b.Length); File.WriteAllBytes(f, b); }
        IEnumerator Film()
        {
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            while (true)
            {
                yield return null; if (!rolling) continue; if (caption && A.Page == "play" && A.State.Status != Status.Play) Caption(null, 0); A.Cam.Render(); var was = RenderTexture.active; RenderTexture.active = rt; t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); RenderTexture.active = was;
                File.WriteAllBytes(Path.Combine(dir, $"f{frame++:00000}.jpg"), t.EncodeToJPG(93)); File.WriteAllLines(Path.Combine(dir, "film.txt"), heard); shots++;
            }
        }
        IEnumerator Beat(float secs) { for (float t = 0; t < secs; t += Time.deltaTime) yield return null; yield return null; yield return null; }

        IEnumerator Shot(string name, float beat = .12f)
        {
            if (beat > 0) yield return Beat(beat); else yield return null; A.Cam.Render(); // there is no end-of-frame moment without a window
            var was = RenderTexture.active; RenderTexture.active = rt; var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); RenderTexture.active = was;
            File.WriteAllBytes(Path.Combine(dir, $"{shots++:00}-{name}.jpg"), t.EncodeToJPG(85)); Destroy(t);
        }

        // what a finger at this spot would touch
        GameObject Under(PointerEventData e) { var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(e, hits); e.pointerCurrentRaycast = hits.FirstOrDefault(); return hits.Count > 0 ? hits[0].gameObject : null; }
        // the card after a gift comes later on a busy computer
        IEnumerator Card() { for (float t = 0; t < 30 && !GameObject.Find("again") && !GameObject.Find("enough"); t += Time.unscaledDeltaTime) yield return null; yield return Beat(.6f); }
        IEnumerator Tap(string name)
        {
            yield return Beat(.12f); var b = FindObjectsByType<Button>(FindObjectsSortMode.None).FirstOrDefault(x => x.name == name && x.interactable); Must(b, "no button " + name);
            var r = (RectTransform)b.transform; var list = b.GetComponentInParent<ScrollRect>();
            if (list) { float y = -list.content.InverseTransformPoint(r.TransformPoint(r.rect.center)).y, room = list.content.rect.height - list.viewport.rect.height; list.content.anchoredPosition = new Vector2(0, Mathf.Clamp(y - list.viewport.rect.height / 2, 0, Mathf.Max(0, room))); yield return null; }
            var e = new PointerEventData(EventSystem.current) { position = A.Cam.WorldToScreenPoint(r.TransformPoint(r.rect.center)) }; var top = Under(e);
            Must(top && ExecuteEvents.GetEventHandler<IPointerClickHandler>(top) == b.gameObject, $"button {name} is covered by {(top ? top.name : "nothing")} at {e.position}, {string.Join(" > ", FindObjectsByType<Button>(FindObjectsSortMode.None).Select(q => q.name + (Vector2)A.Cam.WorldToScreenPoint(q.transform.position) + q.isActiveAndEnabled + " depth " + q.image.depth + " cull " + q.image.canvasRenderer.cull + ((RectTransform)q.transform).rect))}"); ExecuteEvents.Execute(b.gameObject, e, ExecuteEvents.pointerClickHandler); yield return Beat(.12f); if (name == "go" || name == "learn") while (!A.Landed) yield return null; // the way down
        }
        IEnumerator Swipe(Vector2 way)
        {
            var e = new PointerEventData(EventSystem.current) { position = new Vector2(rt.width * .5f, rt.height * .4f) }; var pad = Under(e); Must(pad && pad.GetComponent<SwipePad>(), "the board can't be swiped");
            ExecuteEvents.Execute(pad, e, ExecuteEvents.pointerDownHandler); e.position += way * rt.width * .12f; ExecuteEvents.Execute(pad, e, ExecuteEvents.dragHandler); ExecuteEvents.Execute(pad, e, ExecuteEvents.pointerUpHandler); yield return null;
        }

        readonly Dictionary<string, float> deep = new Dictionary<string, float>();
        static void Stuck(Walls walls, string when, Dictionary<string, float> deep)
        {
            walls.Doors(); foreach (var who in A.Board.Folk) foreach (var egg in Walls.Eggs(who)) { float into = walls.Into(egg, who.localToWorldMatrix, out var what); if (into < .03f) continue; string key = $"{when} {who.name}/{egg.Name} in {what}"; if (!deep.TryGetValue(key, out float was) || into > was) deep[key] = into; }
        }

        // the swipe that means this move, found by asking the board
        static Vector2 SwipeFor(Move m) => new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right }.First(v => A.Board.FromSwipe(v) == m);
        readonly HashSet<string> noted = new HashSet<string>(); // ROAD_MEET: one picture of everything that is said on the way
        IEnumerator Solve(bool allSwiped, bool toEnd = true)
        {
            foreach (char c in way[A.Def.id])
            {
                int n = A.State.Steps; if (c == '.') yield return Tap("wait"); else yield return Swipe(SwipeFor(c == 'U' ? Move.Up : c == 'D' ? Move.Down : c == 'L' ? Move.Left : Move.Right));
                Must(A.State.Steps == n + 1, $"move {n + 1} ({c}) did nothing"); Covered(); if (Meeting && A.Note != "" && noted.Add(A.Note)) yield return Shot("note", .2f); yield return Beat(Board.StepTime * .6f);
            }
            if (!toEnd) yield break; Must(A.State.Status == Status.Win, "the solution doesn't win"); if (Meeting) { yield return Beat(2.2f); Must(!A.Board.Veiled(), "a house hides the family"); yield return Shot("meet-" + A.Def.id, 0); yield return Beat(1.8f); } else { yield return Beat(1); Must(!A.Board.Veiled(), "a house hides the family"); yield return Beat(3); }
        }
        // stand in the road until something comes
        IEnumerator GetHit()
        {
            for (int i = 0; i < 60 && A.State.Status == Status.Play; i++)
            {
                var L = A.Board.L; var red = Rules.Danger(L, A.State, 1); Move go = Move.Wait;
                foreach (var m in new[] { Move.Up, Move.Down, Move.Left, Move.Right }) { var s = Rules.Step(L, A.State, m); if (s == null) continue; if (s.Status == Status.Crash) { go = m; break; } if (go == Move.Wait && L.LaneCells.Contains(s.Player) && !L.LaneCells.Contains(A.State.Player)) go = m; }
                if (go == Move.Wait && !L.LaneCells.Contains(A.State.Player)) go = new[] { Move.Down, Move.Up, Move.Right, Move.Left }[UnityEngine.Random.Range(0, 4)];
                if (go == Move.Wait) yield return Tap("wait"); else yield return Swipe(SwipeFor(go)); yield return Beat(Board.StepTime * 1.2f);
            }
            Must(A.State.Status == Status.Crash, "nothing hit us"); yield return Beat(.3f); if (Meeting) yield return Shot("bang", 0); yield return Beat(1.7f);
        }
        // you, and every cell you could step to, must be on screen and clear of the buttons
        void Covered()
        {
            var L = A.Board.L; if (A.State.Status != Status.Play) return; var behind = A.Board.Hidden(); Must(behind.Count == 0, "cells behind a house: " + string.Join(" ", behind));
            foreach (var m in new[] { Move.Wait, Move.Up, Move.Down, Move.Left, Move.Right })
            {
                var s = Rules.Step(L, A.State, m); if (s == null) continue; var e = new PointerEventData(EventSystem.current) { position = A.Cam.WorldToScreenPoint(A.Board.Wrap(A.Board.At(s.Player.X, s.Player.Y, .1f))) }; var top = Under(e);
                Must(top && top.GetComponent<SwipePad>(), $"cell {s.Player} is hidden by {(top ? top.name : "the edge of the screen")}");
            }
        }
    }
}
#endif
