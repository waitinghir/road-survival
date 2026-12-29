using System;
using System.Collections.Generic;
using System.Linq;
using RoadLife.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RoadLife.App
{
    // The whole app: which screen is showing, and the game being played. Buying hints is only pretend in this prototype.
    public class App : MonoBehaviour
    {
        public static App I;
        public static Rect? TestSafeArea; // 0..1, for the automatic play-through
        public Camera Cam;
        public Board Board { get; private set; }
        public Sound Sound { get; private set; }
        public GameState State { get; private set; }
        public LevelData Def { get; private set; }
        // the goal is a front door across the street, or a metro exit at the end of the pavement (its lift, when you push a pram)
        bool Metro => Def.goal == "捷運"; string GoalName => Metro && level.HasStroller ? "捷運電梯" : Def.goal;
        public string Page { get; private set; }

        Level level; readonly List<GameState> past = new List<GameState>();
        Canvas canvas; RectTransform root, page, sheet;
        Text steps, lamp, hintCount; Image bubble, ruleTag, goalBox, lightBox, youTag, pushTag, carTag, granTag, flash; RectTransform shout; Button undo, hintCoin;
        float bubbleTime, endTime, aspect; bool ended; Vector2 frame;
        Isle isle; bool title; float fly = 1; bool hurry; int stop; RectTransform card; Image cityTag; // the island, and where on the way down into the street you are (1: there)
        public int Stop => stop; public Vector2 StopOnScreen(int i) => isle.OnScreen(Cam, i);
        public bool Landed => !title && fly >= 1;
        const string FailCar = "被撞了。紅色的地方，車子下一步就會到。", FailPram = "嬰兒車被撞了。推下馬路前，先看紅色到哪裡。", FailKids = "車子緊急煞住，差點撞到你們。整隊都要離開紅色的格子。";

        void Awake()
        {
            I = this; Application.targetFrameRate = 60; QualitySettings.vSyncCount = 0; Save.Load(); Library.Load(); Diary.Begin();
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
            Mirror.Close(); sheet = null; steps = null; lamp = null; lightBox = null; undo = null; goalBox = null; bubble = null; ruleTag = null; StopGuide(); shout = null; flash = null;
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
        void Begin(LevelData d) { Def = d; level = new Level(d); solver = null; State = Rules.Begin(level); past.Clear(); ended = false; endTime = 0; Board.Load(level, State); Board.Dress(); }
        void Frame(float bottom, float top, bool glide = false) { frame = new Vector2(bottom, top); aspect = Cam.aspect; Board.Frame(Cam, bottom, !glide); }

        // ---- home: the island. The road goes round it: 20 stops, so level 21 is the second time at the first stop ----
        static int StopOf(LevelData d) { int i = Library.At(d); return (i >= 0 ? i : d.id * 7) % Isle.Count; }
        static int Lap(LevelData d) => Mathf.Max(0, Library.At(d)) / Isle.Count;
        LevelData shown;
        public void Home() { Leaving(); Save.Write(); Home(Library.Now); if (Diary.Ask) MayWe(); }
        void Leaving() { if (Page == "play" && State != null && State.Status != Status.Win) Diary.Put("quit", Def, State.Steps); }
        void Home(LevelData pick)
        {
            var d = Save.Data; Open("home"); title = true; shown = pick; stop = StopOf(pick); int at = Library.At(pick), best = d.Best(pick.id); bool first = Library.Walked == 0 && at == 0, open = Library.Open(pick);
            var map = Ui.Panel(page, "map", new Color(0, 0, 0, 0)); map.rectTransform.Fill(); map.gameObject.AddComponent<TapPad>().Tapped = Choose;
            var logo = Ui.Rect(Safe(), "logo").gameObject.AddComponent<Image>(); var art = Resources.Load<Texture2D>("Art/logo"); logo.sprite = Sprite.Create(art, new Rect(0, 0, art.width, art.height), Vector2.one / 2); logo.color = Models.Hex("f6efdf"); logo.raycastTarget = false; logo.preserveAspect = true; logo.rectTransform.Pin(.5f, 1, 0, -14, 300, 74);
            cityTag = Ui.Tag(page, "city", first ? "從這裡開始" : pick == Library.Next ? "你在這裡" : $"第 {at + 1} 關", Models.You, Ui.Ink); var c = Card(page);
            var row = Ui.Row(c, "title", 8); Ui.Label(row, $"第 {at + 1} 關　{pick.name}", 23, Ui.Ink, true).rectTransform.Size(-1, -1); if (best > 0) Ui.Stars(row, Rules.Stars(pick, best), 22); else if (!open) Ui.Pic(row, "lock", Ui.Soft, 22);
            Progress(c, at, at);
            Ui.Label(c, !open ? "先走完前面的關卡，才會走到這裡。" : best > 0 ? $"你的紀錄 {best} 步，最少 {pick.par} 步。" : first ? "你走一步，車子才走一步。慢慢想，不用急。" : Promise(at), 16, Ui.Soft, false, TextAnchor.MiddleCenter);
            if (Library.Next == null && pick == Library.Now) Ui.Button(c, "masters", "整條路走完了！去大師關", List, true, 58); else
            Ui.Button(c, "play", !open ? $"回到第 {Library.At(Library.Now) + 1} 關" : best > 0 ? "再走一次" : first ? "出發" : $"走第 {at + 1} 關", () => Play(pick), true, 58);
            var more = Ui.Row(c, "more", 10); Ui.Button(more, "levels", "選關卡", List); var dress = Ui.Button(more, "closet", "換裝", Wardrobe); if (Closet.News) Ui.Dot(dress.transform); Ui.Button(more, "settings", "設定", Settings);
        }
        static void Progress(Transform c, int at, int on) { int from = at / Library.Five * Library.Five; Ui.Five(c, from, on, i => Library.Solved(Library.Road[i]), Library.Hard(Library.Road[from + Library.Five - 1])); }
        // what waits at the end of these five
        static string Promise(int at)
        {
            int left = Library.Five - 1 - at % Library.Five; bool hard = Library.Hard(Library.Road[at + left]); if (left == 0) return hard ? "挑戰關：比較難，過關有新造型和提示。" : "過了這一關，送你新造型和提示。";
            return hard ? $"再走 {left} 關，就到挑戰關。" : $"再走 {left} 關，就到有禮物的那一關。";
        }
        // the stop closest to the finger
        void Choose(Vector2 at)
        {
            var size = ((RectTransform)canvas.transform).rect.size; int best = -1; float near = 44; for (int i = 0; i < Isle.Count; i++) { float q = Vector2.Scale(isle.OnScreen(Cam, i) - at, size).magnitude; if (q < near) { near = q; best = i; } }
            if (best < 0) return; var pick = Library.Road[Mathf.Min(Lap(shown) * Isle.Count + best, Library.Road.Length - 1)]; if (pick == shown) return; Sound.Tap(); Home(pick);
        }

        // ---- playing ----
        public void Play(LevelData d)
        {
            if (!Library.Open(d)) { Home(Library.Now); return; }
            Leaving(); bool dive = Page != "play"; Open("play"); Begin(d); Diary.Put("start", d); greeted = false; if (dive) { fly = 0; hurry = true; stop = StopOf(d); Sound.Dive(); } Frame(.44f, .83f);
            var pad = Ui.Panel(page, "pad", new Color(0, 0, 0, 0)); pad.rectTransform.Fill(); var swipe = pad.gameObject.AddComponent<SwipePad>(); swipe.Swiped = v => Act(Board.FromSwipe(v));
            swipe.Tapped = p => { Vector2 you = Cam.WorldToScreenPoint(Board.Wrap(Board.YouTop + Vector3.down * 1.1f)); if (!sheet && fly >= .94f && State.Status == Status.Play && !Board.Risk && (you - p).magnitude < Screen.width * .13f) { Board.Greet(); Sound.Hello(); } }; // tap the duck
            goalBox = Ui.Tag(page, "goal", GoalName, Models.Goal, Color.white, true); youTag = Ui.Tag(page, "you", "你", Models.You, Ui.Ink); pushTag = Ui.Tag(page, "push", level.HasStroller ? Metro ? "推我去電梯" : "推我回家" : "推得動", Models.Push, Color.white); carTag = Ui.Tag(page, "car", "車來了！", Models.Red, Color.white); granTag = Ui.Tag(page, "gran", "回來啦！", Models.Goal, Color.white); ruleTag = Ui.Tag(page, "rule", "嬰兒車過不去", Ui.Paper, Ui.Ink);
            flash = Ui.Panel(page, "flash", new Color(1, 1, 1, 0), 0, false); flash.rectTransform.Fill();

            var safe = Safe(); Ui.IconButton(safe, "menu", "menu", Ui.Paper, Menu).image.rectTransform.Pin(0, 1, 14, -8, 48, 48);
            var box = Ui.Panel(safe, "steps", Ui.Paper, 16, false); box.rectTransform.Pin(1, 1, -14, -8, 148, 48); steps = Ui.Label(box.transform, "", 14, Ui.Ink, true, TextAnchor.MiddleCenter); steps.rectTransform.Fill();
            if (d.light != null && d.light.g > 0) { lightBox = Ui.Tag(page, "light", "可以走 99", Models.Goal, Color.white, true); lamp = lightBox.GetComponentInChildren<Text>(true); }
            undo = Ui.Coin(safe, "undo", "復原", 0, 66, 15, Undo); Ui.Coin(safe, "wait", "等一步", 1, 92, 19, () => Act(Move.Wait));

            hintCoin = Ui.HintCoin(safe, Hint, out hintCount); Hud(); Intro();
        }

        // before every level, right above the button you have to press anyway: what is new here
        void Intro()
        {
            var c = Sheet(true); Ui.Label(c, Library.Title(Def) + (Library.At(Def) >= 0 && Library.Hard(Def) ? "・挑戰關" : ""), 15, Ui.Soft, true); Ui.Label(c, Def.name, 26, Ui.Ink, true); Ui.Label(c, Def.intro, 18, Ui.Ink); var key = Ui.Row(c, "key", 6);
            foreach (var (col, s) in new[] { (Models.You, "你"), (Models.Push, "推得動"), (Models.Red, "會撞到"), (Models.Goal, "終點") }) { var k = Ui.Row(key, "k", 6); Ui.Panel(k, "dot", col, 8, false).rectTransform.Size(16, 16); Ui.Label(k, s, 14, Ui.Soft).horizontalOverflow = HorizontalWrapMode.Overflow; Ui.Rect(k, "gap").Size(6, 24); }
            Ui.Button(c, "go", "出發", () => { hurry = true; Close(); Frame(.17f, .81f, true); }, true, 56);
        }

        // the buttons step aside while you come home
        void Clear(bool on) { foreach (var i in page.GetComponentsInChildren<Image>(true)) if (Array.IndexOf(new[] { "steps", "menu", "light", "undo", "undo-edge", "wait", "wait-edge", "hint", "hint-edge" }, i.name) >= 0) i.gameObject.SetActive(on); if (!on) Hush(); }
        int frames; float since; // how smooth it runs, only written down in tests
        public void Act(Move m)
        {
            if (Page != "play" || sheet || State.Status != Status.Play || fly < .94f) return;
            var n = Rules.Step(level, State, m); if (n == null) { Sound.Bump(); Board.Bump(m); Why(m); return; }
            Hush(); past.Add(State); Board.Play(State, n); State = n; ended = false; endTime = 0;
            if (m == Move.Wait) Sound.Wait(); else Sound.Step(Board.OnRoad(n.Player)); if (n.Pushed >= 0) { var kind = level.Pushables[n.Pushed].Kind; Sound.Push(kind == Kind.Stroller, kind == Kind.Bin, past.Count(p => p.Pushed == n.Pushed), Side(Board.Place(n.Pushables[n.Pushed].At))); }
            if (m != Move.Wait && n.Kids.Count > 0) Sound.Hum(n.Steps - 1); if (Board.Nearest(true, out float far, out var at)) Sound.Car(far, Side(at)); if (Board.Passed != 0 && n.Status == Status.Play) Sound.Whoosh(Board.Passed > 0);
            Hud(); if (n.Status != Status.Play) return; if (guideLeft > 0) Follow(m); else Notice();
        }
        void Undo() { if (past.Count == 0) return; Diary.Undone(); Sound.Back(); StopGuide(); var s = past[past.Count - 1]; past.RemoveAt(past.Count - 1); Return(s); }
        void Again() { Diary.Put("again", Def, State.Steps); StopGuide(); past.Clear(); Return(Rules.Begin(level)); }
        void Return(GameState s) { State = s; ended = false; endTime = 0; Close(); if (Page == "play") { Clear(true); if (shout) Destroy(shout.gameObject); flash.color = Color.clear; Hush(); Frame(.17f, .81f, true); } Board.Snap(s); Hud(); }

        // why you can't go there, when it isn't obvious
        void Why(Move m)
        {
            Cell to = State.Player + Rules.Delta(m), b = to + Rules.Delta(m); bool thing = State.Pushables.Exists(p => p.At == to); string s = "";
            if (State.Kids.Contains(to)) s = "不能踩到小朋友";
            else if (thing && State.Kids.Contains(b)) s = "後面有小朋友";
            else if (thing && level.Tile(b) == '^') s = State.Pushables.Exists(p => p.At == to && p.Kind == Kind.Stroller) ? "嬰兒車過不了台階\n要繞別條路" : "台階上推不過去";
            else if (thing && level.LaneCells.Contains(b)) s = "雜物不能\n推到馬路上";
            else if (thing) s = "後面擋住了，推不動";
            else if (level.IsParked(to)) s = "違停的車推不動";
            else if (level.Tile(to) == 'G' && Outside) s = "整隊都離開馬路\n才能進門";
            if (s != "") Say(s, 2.4f);
        }
        // nobody goes in at the door while one of you is still on the road
        bool Outside { get { if (State.Kids.Count == 0 || level.HasStroller) return false; if (level.LaneCells.Contains(State.Player)) return true; for (int i = 0; i < State.Kids.Count - 1; i++) if (level.LaneCells.Contains(State.Kids[i])) return true; return false; } }
        // everything the game has to tell you while you play is said next to the duck, because that is where you are looking
        void Say(string s, float secs, bool help = false) { Hush(); bubble = Ui.Bubble(page, s, help ? Models.Push : Ui.Paper, help ? Color.white : Ui.Ink); bubbleTime = secs; }
        public string Note => bubble && bubble.gameObject.activeSelf ? bubble.GetComponentInChildren<Text>().text : ruleTag && ruleTag.gameObject.activeSelf ? "rule" : goalBox && goalBox.GetComponentInChildren<Text>(true).text.StartsWith("等") ? "door" : ""; // for the Tour
        void Hush() { if (bubble) Destroy(bubble.gameObject); bubble = null; }
        bool InDanger { get { var red = Rules.Danger(level, State, 1); return red.ContainsKey(State.Player) || State.Kids.Exists(red.ContainsKey) || State.Pushables.Exists(p => p.Kind == Kind.Stroller && red.ContainsKey(p.At)); } } // a hint never leaves anybody there
        // somebody else than you is standing where the next car goes
        void Notice()
        {
            var red = Rules.Danger(level, State, 1); if (red.ContainsKey(State.Player)) return;
            if (State.Kids.Exists(red.ContainsKey)) Say("小朋友在紅色上\n快帶他們離開", 2.6f); else if (level.HasStroller && red.ContainsKey(State.Pushables.Find(p => p.Kind == Kind.Stroller).At)) Say("嬰兒車在紅色上\n快推開", 2.6f);
        }

        // ---- hints: the way home from where you stand, a few steps at a time ----
        const int GuideSteps = 6, Look = 150000; Solver solver; List<Move> guide; int guideLeft, asked; bool thinking; public bool Thinking => thinking; public Move? Showing => guideLeft > 0 && guide != null ? guide[0] : (Move?)null;
        void StopGuide() { guideLeft = 0; guide = null; asked++; thinking = false; Coin(); }
        void Coin()
        {
            if (!hintCoin) return; int n = guide == null ? 0 : Mathf.Min(guideLeft, guide.Count);
            if (n > 0) Ui.HintSays(hintCoin, hintCount, "帶路中", $"再 {n} 步", true); else Ui.HintSays(hintCoin, hintCount, "提示", $"剩 {Save.Data.hints} 個", false);
        }
        async void Think(Action<Solver.Answer, List<Move>> then)
        {
            int mine = ++asked; thinking = true; var from = State; var l = level; var s = solver; Say("想一想……", 60);
            var got = await System.Threading.Tasks.Task.Run(() => { var q = s ?? new Solver(l); var a = q.Find(from, Look, out var p); return (q, a, p); });
            if (!this || mine != asked) return; thinking = false; solver = got.q; Hush(); then(got.a, got.p);
        }
        void Hint()
        {
            if (guideLeft > 0 && !thinking && !sheet) { Point(); return; } if (sheet || thinking || State.Status != Status.Play || fly < .94f) return;
            Think((a, p) =>
            {
                if (a != Solver.Answer.Found) { Stuck(a); return; } if (Save.Data.hints <= 0) { Shop(); return; }
                Save.Data.hints--; Save.Write(); Diary.Put("hint", Def, State.Steps); guide = p; guideLeft = GuideSteps; Hud(); Point(true); // paid for only when there is something to show
            });
        }
        void Point(bool begin = false) { Coin(); var m = guide[0]; string way = Way(m); Say((begin ? $"帶你走 {Mathf.Min(guideLeft, guide.Count)} 步\n先" : "") + (m == Move.Wait ? "按「等一步」" : $"往{way}{(State.Pushables.Exists(p => p.At == State.Player + Rules.Delta(m)) ? "推" : "走")}"), 1e9f, true); }
        // the street is turned a quarter on the screen, so the board knows which way is up
        string Way(Move m) => Board.FromSwipe(Vector2.up) == m ? "上" : Board.FromSwipe(Vector2.down) == m ? "下" : Board.FromSwipe(Vector2.left) == m ? "左" : "右";
        void Follow(Move done)
        {
            if (guide.Count > 1 && guide[0] == done) { guide.RemoveAt(0); if (--guideLeft == 0 && InDanger) guideLeft = 1; if (guideLeft > 0) Point(); else { StopGuide(); Say("接下來換你！", 1.8f); } return; }
            Think((a, p) => { if (a == Solver.Answer.Found) { guide = p; Point(); } else { StopGuide(); Stuck(a); } }); // went another way: show it from there, for nothing
        }
        // no way home from here. Saying so costs nothing, and neither does going back to where there still was one
        void Stuck(Solver.Answer a)
        {
            Diary.Put("stuck", Def, State.Steps); bool dead = a == Solver.Answer.Dead; var c = Sheet(); Ui.Label(c, dead ? "這樣走，到不了終點了" : "這裡有點複雜", 24, Ui.Ink, true);
            Ui.Label(c, dead ? "有東西卡住了，再走也到不了。退回還走得通的地方，再試一次。這次不會用掉提示。" : "從這裡看不出好走法。多退幾步再按提示，這次不會用掉提示。", 17, Ui.Ink);
            if (dead) Ui.Button(c, "rescue", "退回走得通的地方", Rescue, true, 56); else Ui.Button(c, "again", "從頭來", Again, true, 56); Ui.Button(c, "back", "我再想想", Close);
        }
        async void Rescue()
        {
            Close(); int mine = ++asked; thinking = true; Say("想一想……", 60); var all = past.ToArray(); var l = level; var s = solver;
            // once it is hopeless it stays hopeless, so look for the last good moment by halves
            int good = await System.Threading.Tasks.Task.Run(() => { var q = s ?? new Solver(l); int lo = 0, hi = all.Length; while (hi - lo > 1) { int mid = (lo + hi) / 2; if (q.Find(all[mid], Look, out _) == Solver.Answer.Found) lo = mid; else hi = mid; } return lo; });
            if (!this || mine != asked) return; thinking = false; Hush(); if (all.Length == 0) return; int back = past.Count - good; var to = past[good]; past.RemoveRange(good, back); Sound.Back(); Return(to); Say($"退回了 {back} 步", 2);
        }

        void Hud()
        {
            steps.text = $"{Library.Title(Def)}\n{State.Steps} 步・最少 {Def.par}"; Coin(); undo.interactable = past.Count > 0; if (!lamp) return;
            bool g = level.Green(State.Tick, 'v'); int n = 1; while (n < 99 && level.Green(State.Tick + n, 'v') == g) n++;
            lamp.text = (g ? "可以走 " : "紅燈 ") + n; foreach (var i in lightBox.GetComponentsInChildren<Image>(true)) i.color = g ? Models.Goal : Models.Red;
        }

        void Menu()
        {
            if (sheet || State.Status != Status.Play) return;
            var c = Sheet(); Ui.Label(c, $"{Library.Title(Def)}　{Def.name}", 24, Ui.Ink, true); var text = Ui.Label(c, Def.intro, 17, Ui.Ink);
            Button t = null; t = Ui.Button(c, "tip", "看這關的訣竅（免費）", () => { text.text = Def.tip.Replace("紅框", "紅色"); t.gameObject.SetActive(false); });
            int at = Library.At(Def); if (at >= 0 && !Library.Solved(Def) && at + 1 < Library.Road.Length && Library.Open(Library.Road[at + 1])) Ui.Button(c, "skip", "先跳過，等一下再回來", () => { Diary.Put("skip", Def, State.Steps); Play(Library.Road[at + 1]); });
            var r = Ui.Row(c, "row", 10); Ui.Button(r, "again", "重來", Again); Ui.Button(r, "home", "回首頁", Home); Ui.Button(c, "back", "繼續走", Close, true, 56);
        }

        void Lost()
        {
            Sound.Lose(); Frame(.36f, .81f, true); var c = Sheet(); Ui.Label(c, "差一點！", 26, Ui.Ink, true); Ui.Label(c, Board.Gentle(State) ? FailKids : State.Hit == Hit.Stroller ? FailPram : FailCar, 16, Ui.Ink);
            Ui.Button(c, "back", "退回上一步", Undo, true, 56); var r = Ui.Row(c, "row", 10); Ui.Button(r, "again", "重來", Again); Ui.Button(r, "home", "回首頁", Home);
        }
        void Won()
        {
            int n = State.Steps, st = Rules.Stars(Def, n), at = Library.At(Def), old = Save.Data.Record(Def.id, n), left = n - Def.par; bool gift = old == 0 && at >= 0 && Library.Gift(Def); if (gift) Save.Data.hints++; Save.Write(); var next = Library.After(Def);
            Board.FrameHome(Cam, .5f, .88f); var c = Sheet(true); Ui.Stars(c, st, 46); var row = c.Find("stars"); for (int i = 0; i < st; i++) { int k = i; var pop = row.GetChild(i).gameObject.AddComponent<Pop>(); pop.Wait = .3f + i * .26f; pop.Then = () => Sound.Star(k); } Ui.Label(c, $"平安到{(Metro ? "捷運站" : Def.goal)}！", 26, Ui.Ink, true, TextAnchor.MiddleCenter);
            string s = $"用了 {n} 步，最少可以 {Def.par} 步。" + (left <= 0 ? "最短走法！" : left <= 2 ? $"只差 {left} 步！" : "") + (old > n ? $"\n比上次少 {old - n} 步" : ""); Ui.Label(c, s, 16, Ui.Ink, false, TextAnchor.MiddleCenter);
            if (!string.IsNullOrEmpty(Def.fact)) { var f = Ui.Panel(c, "fact", Ui.Plain, 14, false).transform; Ui.Flow(f, true, 0, new RectOffset(14, 14, 11, 12)); Ui.Label(f, Def.fact, 14, Ui.Soft); }
            if (at >= 0) Progress(c, at, -1); if (gift) Ui.Button(c, "open-gift", "打開禮物", () => Present(n, st, at, next), true, 56); else Onward(c, n, st, at, next);
        }
        // every fifth level: a box you open yourself, with something new to wear in it, and a hint
        public void Present(int n, int st, int at, LevelData next)
        {
            var w = Closet.From(Def); var before = Closet.Outfit.ToList(); Closet.Put(w); Closet.See(w); Save.Write(); Diary.Put("gift", Def); Board.Dress(); Unpack(w, before, c => { Ui.OneMore(c, Save.Data.hints, $"卡住時按「提示」，\n會帶你走 {GuideSteps} 步。"); Onward(c, n, st, at, next); });
        }
        Party party;
        void Unpack(Closet.Wear w, List<Closet.Wear> before, Action<Transform> rest)
        {
            Close(); before.Remove(w); var after = before.Where(o => o.Head != w.Head).Append(w).ToList(); var mine = sheet = Ui.Rect(page, "sheet").Fill(); var glass = Ui.Rect(sheet, "party").Fill().gameObject.AddComponent<RawImage>(); party = Party.Open(glass, Cam.pixelWidth, Cam.pixelHeight, before, after, w); var p = party;
            var title = Ui.Shout(sheet, "送你禮物！", Models.Hex("1f6158")); title.GetComponent<Pop>().Wait = .5f;
            var tag = Ui.Bubble(sheet, "點一下打開", Models.Hex("1f6158"), Color.white); tag.rectTransform.anchorMin = tag.rectTransform.anchorMax = new Vector2(.5f, .17f); tag.GetComponent<Pop>().Wait = 1; Ui.Flip(tag, true); var white = Ui.Panel(sheet, "white", new Color(1, .97f, .88f, 0), 0, false); white.rectTransform.Fill(); flash = white;
            var hand = Ui.Panel(sheet, "unwrap", new Color(0, 0, 0, 0)); hand.rectTransform.Fill(); var b = hand.gameObject.AddComponent<Button>(); b.targetGraphic = hand; b.transition = Selectable.Transition.None; b.navigation = new Navigation { mode = Navigation.Mode.None }; // anywhere will do
            b.onClick.AddListener(() => { p.Tap(); if (tag && p.Tapped) Destroy(tag.gameObject); });
            p.Opened = () => { Sound.Burst(); white.color = new Color(1, .97f, .88f, .95f); Destroy(title.gameObject); title = Ui.Shout(sheet, w.Name + "！", Models.Hex("1f6158")); title.anchorMin = title.anchorMax = new Vector2(.5f, .87f); title.GetComponent<Pop>().Wait = .4f; };
            p.Worn = () => Sound.Worn();
            p.Ready = () =>
            {
                var c = Card(mine); c.gameObject.AddComponent<Rise>(); int have = Closet.All.Count(Closet.Owned); Ui.Label(c, $"穿上新造型了！收集到 {have}／{Closet.All.Length} 件", 20, Ui.Ink, true, TextAnchor.MiddleCenter); Ui.Label(c, "想換的時候，到首頁按「換裝」。", 15, Ui.Soft, false, TextAnchor.MiddleCenter);
                rest(c);
            };
        }
        // for trying it out: open every gift again, one after the other. Nothing is given
        public int Rehearsed; void Rehearse() { var w = Closet.All[Rehearsed++ % Closet.All.Length]; Unpack(w, Closet.Outfit.ToList(), c => { Ui.Button(c, "more", "再拆下一個", Rehearse, true, 56); Ui.Button(c, "enough", "回設定", Settings); }); }
        void Onward(Transform c, int n, int st, int at, LevelData next)
        {
            if (next != null) Ui.Button(c, "next", (Library.At(next) >= 0 && Library.Hard(next) ? "挑戰關：" : Library.At(next) < at ? "回到跳過的：" : "下一關：") + next.name, () => Play(next), true, 56);
            else { Ui.Label(c, at >= 0 ? "整條路都走完了！還想更難，就去大師關。" : "大師關全部走完了，太厲害了！", 16, Ui.Ink, false, TextAnchor.MiddleCenter); Ui.Button(c, "more", "選關卡", List, true, 56); }
            var r = Ui.Row(c, "row", 8); Ui.Button(r, "again", "再走一次", Again); Text share = null;
            share = Ui.Button(r, "share", "分享", () => { GUIUtility.systemCopyBuffer = $"馬路求生記 {Library.Title(Def)}「{Def.name}」\n{new string('★', st)}{new string('☆', 3 - st)} {n} 步（最少 {Def.par} 步）\n你要幾步？"; share.text = "已複製"; }).GetComponentInChildren<Text>();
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

        public void List()
        {
            var c = Paper("list", "選關卡", Home); void head(string s, string note) { Ui.Rect(c, "gap").Size(-1, 2); Ui.Label(c, s, 18, Ui.Ink, true); Ui.Label(c, note, 14, Ui.Soft); }
            void rows(LevelData[] set, bool road, int nr)
            {
                for (int i = 0; i < set.Length; i += Library.Five)
                {
                    var r = Ui.Row(c, "stops", 8); for (int k = i; k < i + Library.Five; k++)
                    {
                        if (k >= set.Length) { Ui.Rect(r, "none").Size(-1, 64).GetComponent<LayoutElement>().preferredWidth = 0; continue; }
                        var l = set[k]; bool open = Library.Open(l), here = road && l == Library.Next; var b = Ui.Button(r, "level-" + l.id, null, () => { if (Library.Open(l)) Play(l); else if (road) Home(l); }, here, 64); b.GetComponent<LayoutElement>().preferredWidth = 0; if (open && !here) b.image.color = Color.white;
                        var t = Ui.Col(b.transform, "col", 1, 7).Fill(); Ui.Label(t, (nr + k + 1).ToString(), 18, open ? Ui.Ink : Ui.Soft, true, TextAnchor.MiddleCenter);
                        if (here) Ui.Label(t, "你在這", 12, Ui.Ink, true, TextAnchor.MiddleCenter); else if (!open) Ui.Pic(b.transform, "lock", Ui.Soft, 13).rectTransform.Pin(.5f, 0, 0, 11, 13, 13); else Ui.Stars(t, Library.Solved(l) ? Rules.Stars(l, Save.Data.Best(l.id)) : 0, 13);
                        if (road && Library.Gift(l)) { var m = Ui.Panel(b.transform, "mark", Library.Hard(l) ? Models.Red : Models.Goal, 10, false); m.rectTransform.Pin(1, 1, 4, 5, 20, 20); Ui.Pic(m.transform, Library.Hard(l) ? "star" : "gift", Color.white, 12).rectTransform.Pin(.5f, .5f, 0, 0, 12, 12); }
                    }
                }
            }
            Ui.Label(c, $"走完 {Library.Walked} 關，共 {Library.Road.Length} 關", 15, Ui.Soft);
            head($"第 1～{Library.Lessons} 關　學會走路", "每 5 關有 1 份禮物：小鴨的新造型和提示"); rows(Library.Road.Take(Library.Lessons).ToArray(), true, 0);
            head($"第 {Library.Lessons + 1}～{Library.Road.Length} 關　真正上路", "每 5 關有 1 個比較難的挑戰關"); rows(Library.Road.Skip(Library.Lessons).ToArray(), true, Library.Lessons);
            head("大師關", Library.MastersOpen ? "非常難，想挑戰再來，不影響前面的路" : $"非常難。走完前 {Library.Lessons} 關就會打開"); rows(Library.Masters, false, 0);
            // open where you are: that stop, or the hardest ones when the road is done
            var col = (RectTransform)c; LayoutRebuilder.ForceRebuildLayoutImmediate(col); var on = Library.Next == null ? null : col.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == "level-" + Library.Next.id); var view = (RectTransform)col.parent; float most = Mathf.Max(0, col.rect.height - view.rect.height);
            float down = on == null ? most : -col.InverseTransformPoint(on.transform.position).y - view.rect.height * .5f; col.anchoredPosition = new Vector2(0, Mathf.Clamp(down, 0, most));
        }

        // out of hints. Nothing here is ever needed to go on: the tips are free, a level can be left for later, and every fifth level brings a hint
        void Shop()
        {
            Diary.Put("shop", Def, State.Steps); var c = Sheet(); Ui.Label(c, "提示用完了", 24, Ui.Ink, true); Ui.Label(c, $"1 個提示會帶你走 {GuideSteps} 步。每走 5 關送 1 個，現在就想要的話：", 16, Ui.Ink);
            foreach (int k in new[] { 5, 20 }) { var b = Ui.Button(c, "buy-" + k, null, () => { Save.Data.hints += k; Save.Write(); Sound.Unlock(); Close(); Hud(); Say($"多了 {k} 個提示", 2); }, false, 60); var r = Ui.Row(b.transform, "row", 8, 16).Fill(); Ui.Label(r, $"{k} 個提示", 18, Ui.Ink, true).rectTransform.Size(-1, -1); Ui.Label(r, "價格未定", 15, Ui.Soft, false, TextAnchor.MiddleRight).rectTransform.Size(100, 28); }
            Ui.Label(c, "測試版：不會真的收費。", 14, Ui.Soft, false, TextAnchor.MiddleCenter); Ui.Button(c, "back", "先不用，我自己想", Close, true, 56);
        }

        // the mirror, and everything there is to wear; what you don't have yet says where it waits
        public void Wardrobe()
        {
            Open("closet"); Ui.Panel(page, "paper", Ui.Paper).rectTransform.Fill(); var safe = Safe(); Ui.IconButton(safe, "back", "left", Ui.Plain, Home).image.rectTransform.Pin(0, 1, 14, -8, 48, 48);
            var t = Ui.Label(safe, "換裝", 20, Ui.Ink, true, TextAnchor.MiddleCenter).rectTransform; t.anchorMin = new Vector2(0, 1); t.anchorMax = Vector2.one; t.offsetMin = new Vector2(70, -56); t.offsetMax = new Vector2(-70, -8);
            var glass = Ui.Rect(Ui.Rect(safe, "hold").Fill(0, 304, 0, 58), "mirror").gameObject.AddComponent<RawImage>(); glass.raycastTarget = false; glass.texture = Mirror.Open(Ui.Paper); var fit = glass.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectRatio = 1; fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            var area = Ui.Rect(safe, "area"); area.anchorMin = Vector2.zero; area.anchorMax = new Vector2(1, 0); area.pivot = new Vector2(.5f, 0); area.offsetMin = new Vector2(18, 12); area.offsetMax = new Vector2(-18, 304);
            var col = Ui.Col(area, "col", 10).Fill(); var note = Ui.Label(col, Closet.All.Any(Closet.Owned) ? "點一下穿上，再點一下脫掉" : $"走完第 {Library.Five} 關，就會拿到第一件", 15, Ui.Soft, false, TextAnchor.MiddleCenter); note.rectTransform.Size(-1, 24); var rows = Ui.Col(col, "rows", 8);
            void fill()
            {
                foreach (Transform o in rows) Destroy(o.gameObject);
                for (int i = 0; i < Closet.All.Length; i += 4)
                {
                    var r = Ui.Row(rows, "row", 8); foreach (var w in Closet.All.Skip(i).Take(4))
                    {
                        bool own = Closet.Owned(w), on = Closet.Worn(w); var back = on ? Ui.Main : own ? Color.white : Ui.Plain; var b = Ui.Button(r, "wear-" + w.Id, null, () =>
                        {
                            if (!own) { note.text = $"走完第 {Closet.Level(w)} 關，就會拿到{w.Name}"; return; }
                            if (on) Closet.Take(w); else { Closet.Put(w); Sound.Unlock(); } Save.Write(); Mirror.Dress(!on, !w.Head); note.text = "點一下穿上，再點一下脫掉"; fill();
                        }, on, 118); b.GetComponent<LayoutElement>().preferredWidth = 0; b.image.color = back;
                        var pic = Ui.Rect(b.transform, "picture").gameObject.AddComponent<RawImage>(); pic.raycastTarget = false; pic.texture = Mirror.Picture(w, back); pic.color = new Color(1, 1, 1, own ? 1 : .38f); pic.rectTransform.Pin(.5f, 1, 0, -6, 74, 74);
                        var name = Ui.Label(b.transform, own ? w.Name : $"第 {Closet.Level(w)} 關", 14, own ? Ui.Ink : Ui.Soft, true, TextAnchor.MiddleCenter).rectTransform; name.anchorMin = Vector2.zero; name.anchorMax = new Vector2(1, 0); name.offsetMin = new Vector2(2, 8); name.offsetMax = new Vector2(-2, 32);
                        if (!own) Ui.Pic(b.transform, "lock", Ui.Soft, 16).rectTransform.Pin(1, 1, -7, -7, 16, 16); else if (!Save.Data.seen.Contains(w.Id)) Ui.Dot(b.transform);
                    }
                }
            }
            fill(); foreach (var w in Closet.All) if (Closet.Owned(w)) Closet.See(w); Save.Write();
        }

        const string DiarySays = "只記玩到哪一關、走幾步、被撞幾次、在哪裡停下來。沒有名字、帳號或位置，也不會拿去做廣告。關掉就不再記錄。";
        // asked once, before anything is written down
        void MayWe()
        {
            var c = Sheet(); Ui.Label(c, "可以幫忙讓遊戲變好玩嗎？", 24, Ui.Ink, true); Ui.Label(c, "這是測試版。想知道大家在哪一關卡住，所以想請你分享匿名的遊玩紀錄。", 17, Ui.Ink); Ui.Label(c, DiarySays + "到「設定」隨時可以改。", 14, Ui.Soft);
            Ui.Button(c, "diary-yes", "好，可以記", () => { Diary.Answer(true); Home(); }, true, 56); Ui.Button(c, "diary-no", "不要記", () => { Diary.Answer(false); Home(); }, false, 56);
        }

        public void Settings()
        {
            var c = Paper("settings", "設定", Home); var d = Save.Data; string sound() => d.muted ? "聲音：關" : "聲音：開"; Text t = null;
            t = Ui.Button(c, "sound", sound(), () => { d.muted = !d.muted; t.text = sound(); Save.Write(); }).GetComponentInChildren<Text>();
            if (Diary.Exists) { Ui.Button(c, "diary", Diary.On ? "匿名遊玩紀錄：開" : "匿名遊玩紀錄：關", () => { Diary.Answer(!Diary.On); Settings(); }); Ui.Label(c, DiarySays, 14, Ui.Soft); }
            if (d.tester)
            {
                Ui.Rect(c, "gap").Size(-1, 8); Ui.Label(c, "原型測試用", 17, Ui.Ink, true); Ui.Label(c, "正式版不會有這些按鈕。", 14, Ui.Soft);
                Ui.Button(c, "all", d.all ? "改回照順序打開關卡" : "打開全部關卡", () => { d.all = !d.all; Save.Write(); Settings(); }); Ui.Button(c, "hints", $"提示加到 10 個（現在 {d.hints} 個）", () => { d.hints = 10; Save.Write(); Settings(); });
                Ui.Button(c, "rehearse", "看拆禮物的畫面（不會多送）", Rehearse);
                Ui.Button(c, "reset", "清除所有進度", () =>
                {
                    var s = Sheet(); Ui.Label(s, "清除所有進度？", 24, Ui.Ink, true); Ui.Label(s, "每一關的紀錄都會刪掉，不能復原。", 16, Ui.Ink);
                    var r = Ui.Row(s, "row", 10); Ui.Button(r, "keep", "保留", Close, true, 56); Ui.Button(r, "wipe", "清除", () => { Save.Reset(); Home(); }, false, 56);
                });
            }
            // seven taps on the version show or hide the buttons for trying things out
            int taps = 0; Ui.Rect(c, "gap").Size(-1, 8); var v = Ui.Panel(c, "version", new Color(0, 0, 0, 0)); v.rectTransform.Size(-1, 44); Ui.Label(v.transform, Diary.Version, 14, Ui.Soft, false, TextAnchor.MiddleCenter).rectTransform.Fill(); var b = v.gameObject.AddComponent<Button>(); b.targetGraphic = v; b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { if (++taps < 7) return; d.tester = !d.tester; if (!d.tester) d.all = false; Save.Write(); Sound.Tap(); Settings(); });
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
                if (!ended) { ended = true; Diary.Put(won ? "win" : "hit", Def, State.Steps); if (won) Sound.Win(Rules.Stars(Def, State.Steps), Def.goal == "捷運", State.Kids.Count > 0 || level.Pushables.Exists(p => p.Kind == Kind.Stroller)); else Sound.Crash(Board.Gentle(State), Side(Board.Place(State.Player))); }
                // first the family, then the numbers; a tap goes on sooner
                float was = endTime; endTime += Time.deltaTime; bool at(float secs) => was <= secs && endTime > secs;
                if (won && was == 0) { Board.FrameHome(Cam, .12f, .7f); Clear(false); } if (won && !sheet && at(.55f)) shout = Ui.Shout(page, $"到{(Metro ? "捷運站" : Def.goal)}了！", Models.Goal);
                if (!won && was == 0) { shout = Ui.Shout(page, "叭！", Models.Red); flash.color = new Color(1, .97f, .9f, .4f); }
                if (!sheet && (endTime > (won ? 3 : 1.4f) || won && endTime > .9f && Input.GetMouseButtonDown(0))) { if (shout) Destroy(shout.gameObject); if (!won) Lost(); else Won(); }
            }
            if (flash && flash.color.a > 0) { var c = flash.color; c.a = Mathf.Max(0, c.a - Time.deltaTime * 1.2f); flash.color = c; }
            if (bubble && (bubbleTime -= Time.deltaTime) < 0) { if (guideLeft > 0 && !thinking) Point(); else Hush(); }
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
            if (first > 0) { isle.Cloud(first > 3 ? .4f : a); Cam.cullingMask = ~(1 << Isle.Layer | 1 << Mirror.Layer); Board.MoveCamera(Cam); if (--first == 0) Destroy(cover.gameObject); return; }
            if (party) { Cam.cullingMask = 1 << 5; party.Card = party.Showing && card ? Mathf.Clamp(card.rect.height / screen.y, 0, .6f) : 0; return; } // the street isn't seen now
            if (Isle.Above(a))
            {
                Cam.cullingMask = 1 << Isle.Layer | 1 << 1 | 1 << 5; isle.Pose(Cam, a, stop, card ? Mathf.Clamp(card.rect.height / screen.y, .1f, .6f) : .3f, i => { int k = (shown == null ? 0 : Lap(shown)) * Isle.Count + i; return k < Library.Road.Length && Library.Solved(Library.Road[k]); });
                if (cityTag) { var v = isle.OnScreen(Cam, stop); cityTag.gameObject.SetActive(card && card.rect.height > 1); float half = cityTag.rectTransform.sizeDelta.x / 2 + 8; cityTag.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(v.x * screen.x, half, screen.x - half), v.y * screen.y + 20 + bob); }
            }
            else { Cam.cullingMask = ~(1 << Isle.Layer | 1 << Mirror.Layer); Board.MoveCamera(Cam, Isle.Fall(a), Isle.Grow(a)); }
            if (!goalBox) return;
            bool play = !sheet && State.Status == Status.Play && a > .9f, fresh = play && State.Steps < 2 && !Board.Risk;
            var g = Follow(goalBox, play, Board.GoalTop, 10 + bob); var y = Follow(youTag, fresh && !bubble, Board.YouTop, 10 + bob); Follow(carTag, play && Board.Risk && !bubble, Board.YouTop, 10); Rule(play); if (lamp) Follow(lightBox, play, Board.LampTop, 4); if (bubble) Follow(bubble, !sheet, Board.YouTop, 10);
            bool thing = Board.Thing(out var top); var q = Follow(pushTag, fresh && thing && !ruleTag.gameObject.activeSelf, top, 10 - bob); if (!fresh || !thing) { Follow(granTag, Board.Gran(out top), top, 10); return; }
            // the thing stands in front of you: its plate goes under it, or it would cover your face
            bool under = Board.ThingInFront; Ui.Flip(pushTag, under); if (under) { q = Follow(pushTag, !ruleTag.gameObject.activeSelf, top + new Vector3(0, -1.05f, -.55f), -10 - pushTag.rectTransform.sizeDelta.y + bob); }
            // name plates that would cover each other: the thing goes above you, or gives way to the goal
            if (!under && Mathf.Abs(q.x - y.x) < (pushTag.rectTransform.sizeDelta.x + youTag.rectTransform.sizeDelta.x) / 2 && Mathf.Abs(q.y - y.y) < 42) pushTag.rectTransform.anchoredPosition = q = new Vector2(q.x, Mathf.Max(q.y, y.y + 42));
            if (Mathf.Abs(q.x - g.x) < 80 && Mathf.Abs(q.y - g.y) < 44) pushTag.gameObject.SetActive(false);
        }
        // rules that belong to a place are written on that place: the step a pram can't cross, the door that waits for everybody
        void Rule(bool play)
        {
            var door = Board.Door; Ui.Rename(goalBox, !bubble && Outside && Math.Abs(State.Player.X - door.X) + Math.Abs(State.Player.Y - door.Y) <= 2 ? "等小朋友上來" : GoalName);
            Cell? step = null; if (play && !bubble && !Board.Risk && level.HasStroller) { var b = State.Pushables.Find(p => p.Kind == Kind.Stroller).At; foreach (var m in new[] { Move.Up, Move.Down, Move.Left, Move.Right }) if (level.Tile(b + Rules.Delta(m)) == '^') step = b + Rules.Delta(m); }
            Follow(ruleTag, step != null, step != null ? Board.Place(step.Value) + Vector3.up * .3f : default, 8);
        }
        Vector2 Follow(Image tag, bool on, Vector3 at, float up)
        {
            if (tag.gameObject.activeSelf != on) tag.gameObject.SetActive(on); if (!on) return default; var v = Cam.WorldToViewportPoint(Board.Wrap(at)); var size = ((RectTransform)canvas.transform).rect.size; float w = tag.rectTransform.sizeDelta.x / 2 + 8;
            return tag.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(v.x * size.x, w, size.x - w), Mathf.Min(v.y * size.y + up, size.y * SafeArea.yMax - 100));
        }
        void OnApplicationPause(bool p) { if (!p) return; Save.Write(); Diary.Put("away", Page == "play" ? Def : null, Page == "play" ? State.Steps : 0); }
    }
}
