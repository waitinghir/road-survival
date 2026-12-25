using System;
using System.Collections.Generic;
using System.Linq;
using RoadLife.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RoadLife.App
{
    // The whole app: which screen is showing, and the game being played. Buying is only pretend in this prototype.
    public class App : MonoBehaviour
    {
        public static App I;
        public static Rect? TestSafeArea; // 0..1, for the automatic play-through
        public Camera Cam;
        public Board Board { get; private set; }
        public Sound Sound { get; private set; }
        public GameState State { get; private set; }
        public LevelData Def { get; private set; }
        public string Page { get; private set; }

        Level level; readonly List<GameState> past = new List<GameState>();
        Canvas canvas; RectTransform root, page, sheet;
        Text steps, lamp, toast; Image toastBox, goalBox, lightBox, youTag, pushTag, carTag, granTag, flash; RectTransform shout; Button undo;
        float toastTime, endTime, aspect; bool ended; Vector2 frame; LevelData wanted; string plan = "year";
        Isle isle; bool title; float fly = 1; bool hurry; int stop; RectTransform card; Image cityTag; // the island, and where on the way down into the street you are (1: there)
        public int Stop => stop; public Vector2 StopOnScreen(int i) => isle.OnScreen(Cam, i);
        public bool Landed => !title && fly >= 1;
        const string FailCar = "被撞了。紅色的地方，車子下一步就會到。", FailPram = "嬰兒車被撞了。推下馬路前，先看紅色到哪裡。", FailKids = "車子緊急煞住，差點撞到你們。整隊都要離開紅色的格子。";

        void Awake()
        {
            I = this; Application.targetFrameRate = 60; QualitySettings.vSyncCount = 0; Save.Load(); Library.Load();
            Board = new GameObject("Board").AddComponent<Board>(); Sound = gameObject.AddComponent<Sound>();
            var c = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)); c.layer = 5;
            canvas = c.GetComponent<Canvas>(); canvas.sortingOrder = 10;
            // the street is drawn with fewer dots than the phone has, the words with all of them. The Tour takes its pictures through the camera
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ROAD_TOUR"))) canvas.renderMode = RenderMode.ScreenSpaceOverlay; else { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = Cam; canvas.planeDistance = 1; }
            var s = c.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(390, 760); s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            if (!FindFirstObjectByType<EventSystem>()) new GameObject("Events", typeof(EventSystem), typeof(StandaloneInputModule));
            root = Ui.Rect(c.transform, "root").Fill(); isle = new Isle(Cam); StartCoroutine(Models.Warm()); Sharp(1);
        }
        // The phone stops for a second the first time it draws a street. So that happens now, behind a plain sheet, and not on the way down from the island
        void Start()
        {
            Begin(Library.Now); Frame(.4f, .81f); Home();
            cover = Ui.Panel(canvas.transform, "cover", Models.Hex("5f929b")); cover.rectTransform.Fill();
        }
        Image cover; int first = 5; bool greeted;

        // ---- the parts every page uses ----
        void Open(string name)
        {
            Page = name; title = false; cityTag = null; foreach (Transform t in root) Destroy(t.gameObject);
            sheet = null; steps = null; lamp = null; undo = null; goalBox = null; toastBox = null; shout = null; flash = null;
            page = Ui.Rect(root, name).Fill();
        }
        static Rect SafeArea => TestSafeArea ?? new Rect(Screen.safeArea.x / Screen.width, Screen.safeArea.y / Screen.height, Screen.safeArea.width / Screen.width, Screen.safeArea.height / Screen.height);
        // keeps clear of the notch and the home bar
        RectTransform Safe()
        {
            var r = Ui.Rect(page, "safe"); r.anchorMin = SafeArea.min; r.anchorMax = SafeArea.max; r.offsetMin = r.offsetMax = Vector2.zero; return r;
        }
        // a paper card along the bottom edge; returns the column to fill
        Transform Card(Transform p)
        {
            var r = Ui.Panel(p, "card", Ui.Paper, 14).rectTransform;
            r.anchorMin = Vector2.zero; r.anchorMax = new Vector2(1, 0); r.pivot = new Vector2(.5f, 0); r.anchoredPosition = new Vector2(0, -26); r.sizeDelta = Vector2.zero;
            Ui.Flow(r, true, 11, new RectOffset(22, 22, 22, 26 + Mathf.RoundToInt(Mathf.Max(SafeArea.y * 844, 16))));
            r.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize; card = r; return r;
        }
        // glad: the street stays bright and the buttons above it go away
        Transform Sheet(bool glad = false)
        {
            Close(); if (glad) foreach (var i in page.GetComponentsInChildren<Image>()) if (i.name == "steps" || i.name == "menu" || i.name == "light") { i.gameObject.SetActive(false); hid.Add(i.gameObject); }
            sheet = Ui.Rect(page, "sheet").Fill(); Ui.Panel(sheet, "dim", new Color(.13f, .11f, .1f, glad ? 0 : .42f)).rectTransform.Fill(); return Card(sheet);
        }
        readonly List<GameObject> hid = new List<GameObject>();
        void Close() { if (sheet) Destroy(sheet.gameObject); sheet = null; foreach (var g in hid) if (g) g.SetActive(true); hid.Clear(); }
        void Begin(LevelData d) { Def = d; level = new Level(d); State = Rules.Begin(level); past.Clear(); ended = false; endTime = 0; Board.Load(level, State); }
        void Frame(float bottom, float top, bool glide = false) { frame = new Vector2(bottom, top); aspect = Cam.aspect; Board.Frame(Cam, bottom, !glide); }

        // ---- home: the island, with a stop for every level of the path; a daily level is somewhere on it too ----
        static int StopOf(LevelData d) { int i = Array.IndexOf(Library.Path, d); return i >= 0 ? i : d.id * 7 % Isle.Count; }
        LevelData shown;
        public void Home() { Save.Write(); Home(Library.Now); }
        void Home(LevelData pick)
        {
            var d = Save.Data; Open("home"); title = true; shown = pick; stop = StopOf(pick); int nr = Array.IndexOf(Library.Path, pick) + 1; bool path = nr > 0, first = Library.Walked == 0 && nr == 1;
            var map = Ui.Panel(page, "map", new Color(0, 0, 0, 0)); map.rectTransform.Fill(); map.gameObject.AddComponent<TapPad>().Tapped = Choose;
            var logo = Ui.Rect(Safe(), "logo").gameObject.AddComponent<Image>(); var art = Resources.Load<Texture2D>("Art/logo"); logo.sprite = Sprite.Create(art, new Rect(0, 0, art.width, art.height), Vector2.one / 2); logo.color = Models.Hex("f6efdf"); logo.raycastTarget = false; logo.preserveAspect = true; logo.rectTransform.Pin(.5f, 1, 0, -14, 300, 74);
            cityTag = Ui.Tag(page, "city", first ? "從這裡開始" : path ? $"{nr} {Isle.Name(stop)}" : Isle.Name(stop), Models.You, Ui.Ink); var c = Card(page);
            bool open = Library.Open(pick); int best = d.Best(pick.id); Ui.Label(c, path ? $"新手路線・第 {nr} 關，共 {Library.Path.Length} 關" : pick == Library.DaysAgo(0) ? Library.Today.ToString("M月d日") + "・今天的關卡" : Library.When(pick) + (Library.Premium.Contains(pick) ? "" : "的關卡"), 14, Ui.Soft, true);
            var row = Ui.Row(c, "title", 8); Ui.Label(row, pick.name, 24, Ui.Ink, true).rectTransform.Size(-1, -1); if (best > 0) Ui.Stars(row, Rules.Stars(pick, best), 22); else if (!open) Ui.Pic(row, "lock", Ui.Soft, 22);
            Ui.Label(c, best > 0 ? $"你的紀錄 {best} 步，最少 {pick.par} 步" : first ? "你走一步，車子才走一步。先看清楚，再走下一步。" : path && !open ? "先走完前面的關卡，才會走到這裡。" : $"最少 {pick.par} 步可以走完。", 16, Ui.Soft);
            Ui.Button(c, "play", path && !open ? $"先走第 {Array.IndexOf(Library.Path, Library.Next) + 1} 關" : !open ? "解鎖這一關" : best > 0 ? "再挑戰一次" : $"從{Isle.Name(stop)}出發", () => Play(pick), true, 58);
            var more = Ui.Row(c, "more", 10); if (path) Ui.Button(more, "daily", "今天的關卡", () => Home(Library.DaysAgo(0))); else if (Library.Next != null) Ui.Button(more, "path", "新手路線", () => Home(Library.Next)); Ui.Button(more, "levels", "所有關卡", List); Ui.Button(more, "settings", "設定", Settings);
        }
        // the stop closest to the finger
        void Choose(Vector2 at)
        {
            var size = ((RectTransform)canvas.transform).rect.size; int best = -1; float near = 44; for (int i = 0; i < Library.Path.Length; i++) { float q = Vector2.Scale(isle.OnScreen(Cam, i) - at, size).magnitude; if (q < near) { near = q; best = i; } }
            if (best < 0 || Library.Path[best] == shown) return; Sound.Tap(); Home(Library.Path[best]);
        }

        // ---- playing ----
        public void Play(LevelData d)
        {
            bool lesson = Library.OnPath(d); if (!Library.Open(d)) { if (lesson) Home(Library.Next); else Paywall(d); return; }
            bool dive = title || !lesson; Open("play"); Begin(d); greeted = false; if (dive) { fly = 0; hurry = lesson; stop = StopOf(d); Sound.Dive(); } Frame(lesson ? .17f : .4f, lesson ? .72f : .81f);
            var pad = Ui.Panel(page, "pad", new Color(0, 0, 0, 0)); pad.rectTransform.Fill(); var swipe = pad.gameObject.AddComponent<SwipePad>(); swipe.Swiped = v => Act(Board.FromSwipe(v));
            swipe.Tapped = p => { Vector2 you = Cam.WorldToScreenPoint(Board.Wrap(Board.YouTop + Vector3.down * 1.1f)); if (!sheet && fly >= .94f && State.Status == Status.Play && !Board.Risk && (you - p).magnitude < Screen.width * .13f) { Board.Greet(); Sound.Hello(); } }; // tap the duck
            goalBox = Ui.Tag(page, "goal", d.goal, Models.Goal, Color.white, true); youTag = Ui.Tag(page, "you", "你", Models.You, Ui.Ink); pushTag = Ui.Tag(page, "push", level.HasStroller ? "推我回家" : "推得動", Models.Push, Color.white); carTag = Ui.Tag(page, "car", "車來了！", Models.Red, Color.white); granTag = Ui.Tag(page, "gran", "回來啦！", Models.Goal, Color.white);
            flash = Ui.Panel(page, "flash", new Color(1, 1, 1, 0), 0, false); flash.rectTransform.Fill();

            var safe = Safe(); Ui.IconButton(safe, "menu", "menu", Ui.Paper, Menu).image.rectTransform.Pin(0, 1, 14, -8, 48, 48);
            var box = Ui.Panel(safe, "steps", Ui.Paper, 16, false); box.rectTransform.Pin(1, 1, -14, -8, 148, 48); steps = Ui.Label(box.transform, "", 16, Ui.Ink, true, TextAnchor.MiddleCenter); steps.rectTransform.Fill();
            if (d.light != null && d.light.g > 0) { lightBox = Ui.Panel(safe, "light", Ui.Paper, 16, false); lightBox.rectTransform.Pin(0, 1, 70, -8, 112, 48); lamp = Ui.Label(lightBox.transform, "", 15, Ui.Ink, true, TextAnchor.MiddleCenter); lamp.rectTransform.Fill(); }
            undo = Ui.Coin(safe, "undo", "復原", 0, 66, 15, Undo); Ui.Coin(safe, "wait", "等一步", 1, 92, 19, () => Act(Move.Wait));

            toastBox = Ui.Panel(safe, "toast", Ui.Paper, 16, false); var r = toastBox.rectTransform; r.anchorMin = new Vector2(0, 1); r.anchorMax = Vector2.one; r.pivot = new Vector2(.5f, 1); r.sizeDelta = new Vector2(-28, 0); r.anchoredPosition = new Vector2(0, -66);
            Ui.Flow(r, true, 0, new RectOffset(16, 16, 12, 13)); r.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize; toast = Ui.Label(r, "", 16, Ui.Ink); toastBox.gameObject.SetActive(false);
            note = lesson ? $"<b>{Array.IndexOf(Library.Path, d) + 1}／{Library.Path.Length}　{d.name}</b>\n{d.intro}" : null; if (lesson) Say(note, 1e9f); else Intro();
            Hud();
        }

        string note; // what the path level teaches: stays at the top all the time
        void Intro()
        {
            var c = Sheet(true); Ui.Label(c, Def.name, 24, Ui.Ink, true); Ui.Label(c, Def.intro, 16, Ui.Ink); var key = Ui.Row(c, "key", 6);
            foreach (var (col, s) in new[] { (Models.You, "你"), (Models.Push, "推得動"), (Models.Red, "會撞到"), (Models.Goal, "終點") }) { var k = Ui.Row(key, "k", 6); Ui.Panel(k, "dot", col, 8, false).rectTransform.Size(16, 16); Ui.Label(k, s, 14, Ui.Soft).horizontalOverflow = HorizontalWrapMode.Overflow; Ui.Rect(k, "gap").Size(6, 24); }
            Ui.Button(c, "go", "出發", () => { hurry = true; Close(); Frame(.17f, .81f, true); }, true, 56);
        }

        // the buttons step aside while you come home
        void Clear(bool on) { foreach (var i in page.GetComponentsInChildren<Image>(true)) if (Array.IndexOf(new[] { "steps", "menu", "light", "undo", "undo-edge", "wait", "wait-edge" }, i.name) >= 0) i.gameObject.SetActive(on); if (!on) toastBox.gameObject.SetActive(false); }
        int frames; float since; // how smooth it runs, only written down in tests
        public void Act(Move m)
        {
            if (Page != "play" || sheet || State.Status != Status.Play || fly < .94f) return;
            var n = Rules.Step(level, State, m); if (n == null) { Sound.Bump(); Board.Bump(m); Why(m); return; }
            past.Add(State); Board.Play(State, n); State = n; ended = false; endTime = 0;
            if (m == Move.Wait) Sound.Wait(); else Sound.Step(Board.OnRoad(n.Player)); if (n.Pushed >= 0) { var kind = level.Pushables[n.Pushed].Kind; Sound.Push(kind == Kind.Stroller, kind == Kind.Bin, past.Count(p => p.Pushed == n.Pushed), Side(Board.Place(n.Pushables[n.Pushed].At))); }
            if (m != Move.Wait && n.Kids.Count > 0) Sound.Hum(n.Steps - 1); if (Board.Nearest(true, out float far, out var at)) Sound.Car(far, Side(at)); if (Board.Passed != 0 && n.Status == Status.Play) Sound.Whoosh(Board.Passed > 0);
            Hud();
        }
        void Undo() { if (past.Count == 0) return; Sound.Back(); var s = past[past.Count - 1]; past.RemoveAt(past.Count - 1); Return(s); }
        void Again() { past.Clear(); Return(Rules.Begin(level)); }
        void Return(GameState s) { State = s; ended = false; endTime = 0; Close(); if (Page == "play") { Clear(true); if (shout) Destroy(shout.gameObject); flash.color = Color.clear; Frame(.17f, note != null ? .72f : .81f, true); if (note != null) Say(note, 1e9f); } Board.Snap(s); Hud(); }

        // why you can't go there, when it isn't obvious
        void Why(Move m)
        {
            Cell to = State.Player + Rules.Delta(m), b = to + Rules.Delta(m); bool thing = State.Pushables.Exists(p => p.At == to); string s = "";
            if (State.Kids.Contains(to)) s = "不能踩到小朋友";
            else if (thing && State.Kids.Contains(b)) s = "後面有小朋友";
            else if (thing && level.Tile(b) == '^') s = "台階上推不過去";
            else if (thing && level.LaneCells.Contains(b)) s = "雜物不能推到馬路上";
            else if (thing) s = "後面擋住了，推不動";
            else if (level.IsParked(to)) s = "違停的車推不動";
            else if (level.Tile(to) == 'G') s = "等大家都離開馬路";
            if (s != "") Say(s, 1.8f);
        }
        void Say(string s, float secs) { toast.text = s; toastTime = secs; toastBox.gameObject.SetActive(true); }

        void Hud()
        {
            steps.text = $"{State.Steps} 步　最少 {Def.par}"; undo.interactable = past.Count > 0; if (!lamp) return;
            bool g = level.Green(State.Tick, 'v'); int n = 1; while (n < 99 && level.Green(State.Tick + n, 'v') == g) n++;
            lamp.text = (g ? "可以走 " : "紅燈 ") + n; lightBox.color = Models.Hex(g ? "cfe6d2" : "f1cfc6");
        }

        void Menu()
        {
            if (sheet || State.Status != Status.Play) return;
            var c = Sheet(); Ui.Label(c, Def.name, 24, Ui.Ink, true); var tip = Ui.Label(c, Def.tip.Replace("紅框", "紅色"), 16, Ui.Ink); tip.gameObject.SetActive(false);
            Button t = null; t = Ui.Button(c, "tip", "看提示", () => { tip.gameObject.SetActive(true); t.gameObject.SetActive(false); });
            var r = Ui.Row(c, "row", 10); Ui.Button(r, "again", "重來", Again); Ui.Button(r, "home", "回首頁", Home); Ui.Button(c, "back", "繼續走", Close, true, 56);
        }

        void Lost()
        {
            Sound.Lose(); Frame(.36f, .81f, true); var c = Sheet(); Ui.Label(c, "差一點！", 26, Ui.Ink, true); Ui.Label(c, Board.Gentle(State) ? FailKids : State.Hit == Hit.Stroller ? FailPram : FailCar, 16, Ui.Ink);
            Ui.Button(c, "back", "退回上一步", Undo, true, 56); var r = Ui.Row(c, "row", 10); Ui.Button(r, "again", "重來", Again); Ui.Button(r, "home", "回首頁", Home);
        }
        void Won()
        {
            int n = State.Steps, st = Rules.Stars(Def, n), old = Save.Data.Record(Def.id, n), left = n - Def.par; Save.Write(); var next = Library.After(Def); bool all = Save.Data.premium;
            Board.FrameHome(Cam, .5f, .88f); var c = Sheet(true); Ui.Stars(c, st, 46); var row = c.Find("stars"); for (int i = 0; i < st; i++) { int k = i; var pop = row.GetChild(i).gameObject.AddComponent<Pop>(); pop.Wait = .3f + i * .26f; pop.Then = () => Sound.Star(k); } Ui.Label(c, $"平安到{Def.goal}！", 26, Ui.Ink, true, TextAnchor.MiddleCenter);
            string s = $"用了 {n} 步，最少可以 {Def.par} 步。" + (left <= 0 ? "最短走法！" : left <= 2 ? $"只差 {left} 步！" : "") + (old > n ? $"\n比上次少 {old - n} 步" : ""); Ui.Label(c, s, 16, Ui.Ink, false, TextAnchor.MiddleCenter);
            if (!string.IsNullOrEmpty(Def.fact)) { var f = Ui.Panel(c, "fact", Ui.Plain, 14, false).transform; Ui.Flow(f, true, 0, new RectOffset(14, 14, 11, 12)); Ui.Label(f, Def.fact, 14, Ui.Soft); }
            bool path = Library.OnPath(Def); if (path && next == null) { Ui.Label(c, "新手路線走完了！之後每天都有新關卡。", 16, Ui.Ink, false, TextAnchor.MiddleCenter); Ui.Button(c, "next", "玩今天的關卡", () => Play(Library.DaysAgo(0)), true, 56); }
            else if (next != null) Ui.Button(c, "next", "下一關：" + next.name, () => Play(next), true, 56); else Ui.Button(c, "more", all ? "選關卡" : "看更多關卡", List, true, 56);
            var r = Ui.Row(c, "row", 8); Ui.Button(r, "again", "再走一次", Again); Text share = null;
            share = Ui.Button(r, "share", "分享", () => { GUIUtility.systemCopyBuffer = $"馬路求生記「{Def.name}」\n{new string('★', st)}{new string('☆', 3 - st)} {n} 步（最少 {Def.par} 步）\n你要幾步？"; share.text = "已複製"; }).GetComponentInChildren<Text>();
            Ui.Button(r, "home", "首頁", Home);
        }

        // ---- full pages with a list ----
        Transform Paper(string name, string title, Action back)
        {
            Open(name); Ui.Panel(page, "paper", Ui.Paper).rectTransform.Fill(); var safe = Safe(); Ui.IconButton(safe, "back", "left", Ui.Plain, back).image.rectTransform.Pin(0, 1, 14, -8, 48, 48);
            var t = Ui.Label(safe, title, 20, Ui.Ink, true, TextAnchor.MiddleCenter).rectTransform; t.anchorMin = new Vector2(0, 1); t.anchorMax = Vector2.one; t.offsetMin = new Vector2(70, -56); t.offsetMax = new Vector2(-70, -8);
            var view = Ui.Panel(page, "view", new Color(0, 0, 0, 0)).rectTransform; view.Fill(0, 0, 0, 66); view.anchorMax = new Vector2(1, SafeArea.yMax); view.offsetMax = new Vector2(0, -66); view.gameObject.AddComponent<RectMask2D>();
            var col = Ui.Rect(view, "col"); col.anchorMin = new Vector2(0, 1); col.anchorMax = Vector2.one; col.pivot = new Vector2(.5f, 1); col.sizeDelta = Vector2.zero;
            Ui.Flow(col, true, 10, new RectOffset(18, 18, 6, 60)); col.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var s = view.gameObject.AddComponent<ScrollRect>(); s.content = col; s.viewport = view; s.horizontal = false; s.scrollSensitivity = 30; return col;
        }

        void Entry(Transform col, LevelData d, string when)
        {
            bool open = Library.Open(d); int best = Save.Data.Best(d.id); var b = Ui.Button(col, "level-" + d.id, null, () => Play(d), false, 72); b.image.color = open ? Color.white : Ui.Plain;
            var r = Ui.Row(b.transform, "row", 10, 14).Fill(); var t = Ui.Col(r, "texts", 2).Size(-1, -1); Ui.Label(t, when, 13, Ui.Soft); Ui.Label(t, d.name, 18, open ? Ui.Ink : Ui.Soft, true);
            if (!open) Ui.Pic(r, "lock", Ui.Soft, 22);
            else if (best > 0) { var e = Ui.Col(r, "best", 3).Size(76, -1); Ui.Stars(e, Rules.Stars(d, best), 20); Ui.Label(e, best + " 步", 13, Ui.Soft, false, TextAnchor.MiddleCenter); }
            else Ui.Label(r, "還沒走過", 14, Ui.Soft, false, TextAnchor.MiddleRight).rectTransform.Size(76, -1);
        }
        public void List()
        {
            var c = Paper("list", "所有關卡", Home); bool all = Save.Data.premium;
            void head(string s, string note) { Ui.Rect(c, "gap").Size(-1, 2); Ui.Label(c, s, 17, Ui.Ink, true); if (note != null) Ui.Label(c, note, 14, Ui.Soft); }
            head("新手路線", $"{Library.Path.Length} 關，由簡單到難，永遠免費。走完 {Library.Walked} 關了");
            for (int i = 0, wide = 5; i < Library.Path.Length; i += wide)
            {
                var r = Ui.Row(c, "stops", 8); foreach (var d in Library.Path.Skip(i).Take(wide))
                {
                    var l = d; bool open = Library.Open(d); var b = Ui.Button(r, "level-" + d.id, null, () => { if (Library.Open(l)) Play(l); else Home(l); }, l == Library.Next, 60); if (open && l != Library.Next) b.image.color = Color.white;
                    var t = Ui.Col(b.transform, "col", 1, 7).Fill(); Ui.Label(t, (Array.IndexOf(Library.Path, d) + 1).ToString(), 18, open ? Ui.Ink : Ui.Soft, true, TextAnchor.MiddleCenter); if (!open) Ui.Pic(b.transform, "lock", Ui.Soft, 13).rectTransform.Pin(.5f, 0, 0, 9, 13, 13); else Ui.Stars(t, Save.Data.Best(d.id) > 0 ? Rules.Stars(d, Save.Data.Best(d.id)) : 0, 13);
                }
            }
            head("最近三天", all ? null : "免費玩，每天換一關"); for (int i = 0; i < Library.FreeDays; i++) Entry(c, Library.DaysAgo(i), Library.DayName(i));
            if (!all) Ui.Button(c, "unlock", "解鎖全部關卡", () => Paywall(null), true, 56);
            head("之前的關卡", null); for (int i = Library.FreeDays; i < Library.Daily.Length; i++) Entry(c, Library.DaysAgo(i), Library.DayName(i));
            head("付費專屬", "帶著小朋友走更難的路"); foreach (var d in Library.Premium) Entry(c, d, "放學路隊特輯");
        }

        public void Paywall(LevelData want)
        {
            wanted = want; var c = Paper("pay", "解鎖全部關卡", List); Ui.Label(c, want != null ? $"「{want.name}」要解鎖才能玩" : "想走多久，就走多久", 24, Ui.Ink, true);
            foreach (var s in new[] { $"所有之前的關卡，現在有 {Library.Daily.Length} 關", $"付費專屬的「放學路隊特輯」，{Library.Premium.Length} 關", "之後每天的新關卡，錯過了也能補玩" }) { var r = Ui.Row(c, "good", 10); Ui.Pic(r, "star", Ui.Star, 18); Ui.Label(r, s, 16, Ui.Ink).rectTransform.Size(-1, -1); }
            Ui.Rect(c, "gap").Size(-1, 4); var plans = new List<(string id, Image box)>(); void pick(string id) { plan = id; foreach (var p in plans) p.box.color = p.id == plan ? Models.Hex("f3dfa8") : Ui.Plain; }
            foreach (var (id, name) in new[] { ("year", "一年"), ("month", "一個月") })
            {
                var b = Ui.Button(c, "plan-" + id, null, () => pick(id), false, 64); var r = Ui.Row(b.transform, "row", 8, 16).Fill();
                Ui.Label(r, name, 18, Ui.Ink, true).rectTransform.Size(-1, -1); Ui.Label(r, "價格未定", 16, Ui.Soft, false, TextAnchor.MiddleRight).rectTransform.Size(100, 32); plans.Add((id, b.image));
            }
            pick(plan); Ui.Button(c, "buy", "模擬購買", () => { Save.Data.premium = true; Save.Write(); Sound.Unlock(); Thanks(); }, true, 58);
            Ui.Label(c, "這是產品原型：不會真的收費，也不會連到 App Store。", 14, Ui.Soft, false, TextAnchor.MiddleCenter); Ui.Button(c, "later", "先不用", List);
        }
        void Thanks()
        {
            var c = Sheet(); var w = wanted; Ui.Label(c, "全部解鎖了！", 26, Ui.Ink, true); Ui.Label(c, "這是模擬購買，可以在設定裡取消。", 16, Ui.Soft);
            Ui.Button(c, "go-on", w != null ? $"玩「{w.name}」" : "選關卡", () => { if (w != null) Play(w); else List(); }, true, 56);
        }

        public void Settings()
        {
            var c = Paper("settings", "設定", Home); var d = Save.Data; string sound() => d.muted ? "聲音：關" : "聲音：開"; Text t = null;
            t = Ui.Button(c, "sound", sound(), () => { d.muted = !d.muted; t.text = sound(); Save.Write(); }).GetComponentInChildren<Text>();
            Ui.Rect(c, "gap").Size(-1, 8); Ui.Label(c, "原型測試用", 17, Ui.Ink, true); Ui.Label(c, "正式版不會有這些按鈕。現在的日期：" + Library.Today.ToString("yyyy年M月d日"), 14, Ui.Soft);
            Ui.Button(c, "tomorrow", "跳到明天", () => { d.dayShift++; Save.Write(); Settings(); }); if (d.dayShift != 0) Ui.Button(c, "today", "回到真正的今天", () => { d.dayShift = 0; Save.Write(); Settings(); });
            Ui.Button(c, "premium", d.premium ? "取消模擬付費" : "直接解鎖全部", () => { d.premium = !d.premium; Save.Write(); Settings(); });
            Ui.Button(c, "reset", "清除所有進度", () =>
            {
                var s = Sheet(); Ui.Label(s, "清除所有進度？", 24, Ui.Ink, true); Ui.Label(s, "每一關的紀錄和模擬付費都會刪掉，不能復原。", 16, Ui.Ink);
                var r = Ui.Row(s, "row", 10); Ui.Button(r, "keep", "保留", Close, true, 56); Ui.Button(r, "wipe", "清除", () => { Save.Reset(); Home(); }, false, 56);
            });
        }

        // ---- every frame ----
        void Update()
        {
            if (Page == "play" && !sheet)
            {
                if (Input.GetKeyDown(KeyCode.UpArrow)) Act(Board.FromSwipe(Vector2.up)); else if (Input.GetKeyDown(KeyCode.DownArrow)) Act(Board.FromSwipe(Vector2.down));
                else if (Input.GetKeyDown(KeyCode.LeftArrow)) Act(Board.FromSwipe(Vector2.left)); else if (Input.GetKeyDown(KeyCode.RightArrow)) Act(Board.FromSwipe(Vector2.right));
                else if (Input.GetKeyDown(KeyCode.Space)) Act(Move.Wait); else if (Input.GetKeyDown(KeyCode.Z)) Undo(); else if (Input.GetKeyDown(KeyCode.R)) Again();
            }
            if (Page == "play" && State.Status != Status.Play && !Board.Moving)
            {
                bool won = State.Status == Status.Win;
                if (!ended) { ended = true; if (won) Sound.Win(Rules.Stars(Def, State.Steps), Def.goal == "捷運", State.Kids.Count > 0 || level.Pushables.Exists(p => p.Kind == Kind.Stroller)); else Sound.Crash(Board.Gentle(State), Side(Board.Place(State.Player))); }
                // first the family, then the numbers; a tap goes on sooner
                float was = endTime; endTime += Time.deltaTime; bool at(float secs) => was <= secs && endTime > secs;
                if (won && was == 0) { Board.FrameHome(Cam, .12f, .7f); Clear(false); } if (won && !sheet && at(.55f)) shout = Ui.Shout(page, $"到{Def.goal}了！", Models.Goal);
                if (!won && was == 0) { shout = Ui.Shout(page, "叭！", Models.Red); flash.color = new Color(1, .97f, .9f, .4f); }
                if (!sheet && (endTime > (won ? 3 : 1.4f) || won && endTime > .9f && Input.GetMouseButtonDown(0))) { if (shout) Destroy(shout.gameObject); if (!won) Lost(); else Won(); }
            }
            if (flash && flash.color.a > 0) { var c = flash.color; c.a = Mathf.Max(0, c.a - Time.deltaTime * 1.2f); flash.color = c; }
            if (toastBox && toastBox.gameObject.activeSelf && (toastTime -= Time.deltaTime) < 0) { if (note != null) Say(note, 1e9f); else toastBox.gameObject.SetActive(false); }
        }
        // -1 left of the screen, 1 right
        float Side(Vector3 p) => Mathf.Clamp((Cam.WorldToViewportPoint(Board.Wrap(p)).x - .5f) * 1.5f, -.85f, .85f);
        float afraid = -1, beat; // how long you have been standing where the next car goes
        void Listen()
        {
            Sound.Place(Time.deltaTime, title || Isle.Above(fly) ? 90 : Board.Train); if (Page != "play" || sheet || !Board.Risk) { afraid = -1; return; }
            if (afraid < 0) { afraid = 0; beat = .26f; Board.Nearest(false, out _, out var at); Sound.Warn(Side(at)); return; }
            afraid += Time.deltaTime; if ((beat -= Time.deltaTime) < 0 && afraid < 9) { beat = .82f; Sound.Heart(); }
        }
        // how sharp the street is drawn: about 1.7 million dots, as on the web page, and fewer when the phone can't keep up. The words stay sharp
        float sharp = 1, slow; int counted;
        void Sharp(float q) { sharp = q; var urp = UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset; if (urp && canvas.renderMode == RenderMode.ScreenSpaceOverlay) urp.renderScale = Mathf.Clamp(Mathf.Sqrt(1.7e6f / (Screen.width * (float)Screen.height)), .5f, 1) * q; }
        void KeepUp()
        {
            float raw = Time.unscaledDeltaTime; if (Sound.Testing) { frames++; worst = Mathf.Max(worst, raw); if (Time.unscaledTime - since > 5) { Debug.Log($"FPS {frames / (Time.unscaledTime - since):0}, worst frame {worst * 1000:0} ms, sharp {sharp:0.00}, {Page}"); since = Time.unscaledTime; frames = 0; worst = 0; } }
            if (!Landed && !title || raw > .25f) return; slow += raw; if (++counted < 60) return; if (slow / counted > .024f && sharp > .6f) Sharp(sharp * .87f); slow = 0; counted = 0;
        }
        float worst;
        void LateUpdate()
        {
            Listen(); KeepUp(); var screen = ((RectTransform)canvas.transform).rect.size; float bob = Mathf.Sin(Time.time * 3) * 3;
            if (!title && fly < 1) fly = Mathf.Min(1, fly + Mathf.Min(Time.deltaTime, .05f) / 2.9f * (hurry ? 1.8f : 1)); if (!title && !greeted && fly >= 1 && Landed && State.Steps == 0 && !sheet) { greeted = true; Board.Greet(); } float a = title ? 0 : fly; isle.Cloud(a);
            if (!title && Mathf.Abs(Cam.aspect - aspect) > .001f && Board.L != null) Frame(frame.x, frame.y); // the window changed shape
            if (first > 0) { isle.Cloud(first > 3 ? .4f : a); Cam.cullingMask = ~(1 << Isle.Layer); Board.MoveCamera(Cam); if (--first == 0) Destroy(cover.gameObject); return; }
            if (Isle.Above(a))
            {
                Cam.cullingMask = 1 << Isle.Layer | 1 << 1 | 1 << 5; isle.Pose(Cam, a, stop, card ? Mathf.Clamp(card.rect.height / screen.y, .1f, .6f) : .3f, i => Save.Data.Best(Library.Path[i].id) > 0);
                if (cityTag) { var v = isle.OnScreen(Cam, stop); cityTag.gameObject.SetActive(card && card.rect.height > 1); float half = cityTag.rectTransform.sizeDelta.x / 2 + 8; cityTag.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(v.x * screen.x, half, screen.x - half), v.y * screen.y + 20 + bob); }
            }
            else { Cam.cullingMask = ~(1 << Isle.Layer); Board.MoveCamera(Cam, Isle.Fall(a), Isle.Grow(a)); }
            if (!goalBox) return;
            bool play = !sheet && State.Status == Status.Play && a > .9f, fresh = play && State.Steps < 2 && !Board.Risk;
            var g = Follow(goalBox, play, Board.GoalTop, 10 + bob); var y = Follow(youTag, fresh, Board.YouTop, 10 + bob); Follow(carTag, play && Board.Risk, Board.YouTop, 10);
            bool thing = Board.Thing(out var top); var q = Follow(pushTag, fresh && thing, top, 10 - bob); if (!fresh || !thing) { Follow(granTag, Board.Gran(out top), top, 10); return; }
            // the thing stands in front of you: its plate goes under it, or it would cover your face
            bool under = Board.ThingInFront; Ui.Flip(pushTag, under); if (under) { q = Follow(pushTag, true, top + new Vector3(0, -1.05f, -.55f), -10 - pushTag.rectTransform.sizeDelta.y + bob); }
            // name plates that would cover each other: the thing goes above you, or gives way to the goal
            if (!under && Mathf.Abs(q.x - y.x) < (pushTag.rectTransform.sizeDelta.x + youTag.rectTransform.sizeDelta.x) / 2 && Mathf.Abs(q.y - y.y) < 42) pushTag.rectTransform.anchoredPosition = q = new Vector2(q.x, Mathf.Max(q.y, y.y + 42));
            if (Mathf.Abs(q.x - g.x) < 80 && Mathf.Abs(q.y - g.y) < 44) pushTag.gameObject.SetActive(false);
        }
        Vector2 Follow(Image tag, bool on, Vector3 at, float up)
        {
            if (tag.gameObject.activeSelf != on) tag.gameObject.SetActive(on); if (!on) return default; var v = Cam.WorldToViewportPoint(Board.Wrap(at)); var size = ((RectTransform)canvas.transform).rect.size; float w = tag.rectTransform.sizeDelta.x / 2 + 8;
            return tag.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(v.x * size.x, w, size.x - w), Mathf.Min(v.y * size.y + up, size.y * SafeArea.yMax - 100 - (note != null && toastBox.gameObject.activeSelf ? toastBox.rectTransform.rect.height + 4 : 0)));
        }
        void OnApplicationPause(bool p) { if (p) Save.Write(); }
    }
}
