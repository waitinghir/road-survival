using System.Collections.Generic;
using System.Linq;
using RoadLife.Core;
using UnityEngine;

namespace RoadLife.App
{
    // Draws one level and plays the change from one GameState to the next. It decides nothing about the game.
    // The street runs up the screen, so the map is turned a quarter: Dir says which end of it is up.
    public class Board : MonoBehaviour
    {
        class CarView { public Transform T; public int Lane, Seed; public float From, To, Speed; public bool Leaving; }
        class Bit { public Transform T; public Vector3 V, Spin; public float Life; }

        public const float StepTime = .2f;
        const int Beyond = 14, Coming = 8; // how many cells of street to draw past the ends of the map, and how far away you see a car coming
        public Level L { get; private set; }
        public int Dir { get; private set; } = 1;
        Transform world, marks, you; readonly List<Transform> things = new List<Transform>(), kids = new List<Transform>();
        readonly Dictionary<string, CarView> cars = new Dictionary<string, CarView>(); readonly Dictionary<int, int> seeds = new Dictionary<int, int>();
        readonly List<CarView> gone = new List<CarView>(); readonly List<Bit> bits = new List<Bit>(); readonly List<(Transform red, Transform green, char axis)> lamps = new List<(Transform, Transform, char)>();
        GameState was, now; float t = 1, bump = 1, after, rest; Move bumpWay; bool ended;
        Vector3 camAt, camLook, camAtGoal, camLookGoal; float shake;
        public Vector3 GoalTop { get; private set; }
        public Vector3 YouTop => you ? you.position + Vector3.up * 1.15f : Vector3.zero;

        // ---- where things are ----
        public Vector3 At(float x, float y, float up = 0) => new Vector3(Dir * (y - (L.H - 1) / 2f), up, Dir * (x - (L.W - 1) / 2f));
        float Floor(Cell c) => L.Tile(c) == '^' ? .2f : "rZI".IndexOf(L.Tile(c)) >= 0 ? 0 : .1f;
        Vector3 On(Cell c) => At(c.X, c.Y, Floor(c));
        float Yaw(float dx, float dy) => Mathf.Atan2(Dir * dy, Dir * dx) * Mathf.Rad2Deg;
        float Yaw(Move m) { var d = Rules.Delta(m); return Yaw(d.X, d.Y); }
        // which way to go for a swipe on the screen
        public Move FromSwipe(Vector2 v)
        {
            int up = Mathf.Abs(v.y) >= Mathf.Abs(v.x) ? (v.y > 0 ? 1 : -1) * Dir : 0, right = up != 0 ? 0 : (v.x > 0 ? 1 : -1) * Dir;
            return up > 0 ? Move.Right : up < 0 ? Move.Left : right > 0 ? Move.Down : Move.Up;
        }

        public void Load(Level level, GameState s)
        {
            if (world) Destroy(world.gameObject);
            L = level; seeds.Clear(); cars.Clear(); gone.Clear(); bits.Clear(); lamps.Clear(); things.Clear(); kids.Clear();
            Cell goal = default; for (int x = 0; x < L.W; x++) for (int y = 0; y < L.H; y++) if (L.Tiles[x, y] == 'G') goal = new Cell(x, y);
            Dir = goal.X >= L.Start.X ? 1 : -1;
            world = Models.Group(transform, "level"); marks = Models.Group(world, "marks");
            Ground(); Goal(goal);
            foreach (var p in L.Parked) Models.Thing(world, p.Kind, p.At.X * 3 + p.At.Y).localPosition = On(p.At);
            foreach (var p in L.Pushables) things.Add(Models.Thing(world, p.Kind, 0));
            foreach (var _ in L.Kids) kids.Add(Models.Duck(world, true));
            you = Models.Duck(world, false); Models.Disc(you, Models.You, 0, .012f, 0, .8f, .02f);
            Snap(s);
        }

        // ---- the street ----
        void Ground()
        {
            Color road = Models.Hex("5b5e62"), pave = Models.Hex("bdb09c"), pave2 = Models.Hex("b3a692"), curb = Models.Hex("d5cbb8"), leaf = Models.Hex("7d8458"), line = Models.Hex("cfcabd");
            float len = L.W + 2 * Beyond, mid = (L.W - 1) / 2f;
            for (int y = 0; y < L.H; y++)
            {
                var row = Enumerable.Range(0, L.W).Select(x => L.Tiles[x, y]).ToList(); bool isRoad = row.Count(c => c == 'r' || c == 'Z') > L.W / 2, median = !isRoad && row.Contains('H');
                bool wall = row.Count(c => c == '#') > L.W / 2;
                // past the ends of the map the street simply goes on
                foreach (int side in new[] { -1, 1 })
                {
                    float x = side < 0 ? -(Beyond + 1) / 2f : L.W - 1 + (Beyond + 1) / 2f; var at = At(x, y);
                    if (isRoad) Models.Box(world, road, at.x, -.1f, at.z, 1, .2f, Beyond, .001f);
                    else { Models.Box(world, median ? curb : pave, at.x, 0, at.z, 1, .2f, Beyond, .001f); if (median) for (int k = 0; k < Beyond; k++) { var b = At(side < 0 ? -1 - k : L.W + k, y); Models.Ball(world, leaf, b.x, .22f, b.z, .7f, .5f, .8f); } }
                }
                for (int x = 0; x < L.W; x++)
                {
                    char c = L.Tiles[x, y]; var at = At(x, y);
                    if (c == 'r' || c == 'I' || c == 'Z') { Models.Box(world, road, at.x, -.1f, at.z, 1, .2f, 1, .001f); if (c == 'Z') for (int i = 0; i < 3; i++) Models.Paint(world, line, at.x, .004f, at.z - .33f + i * .33f, .86f, .17f); continue; }
                    bool low = c == 'H'; Models.Box(world, low ? curb : (x + y) % 2 == 0 ? pave : pave2, at.x, 0, at.z, 1, .2f, 1, .015f);
                    if (low) { Models.Ball(world, leaf, at.x - .1f, .24f, at.z + .15f, .66f, .56f, .6f); Models.Ball(world, Models.Hex("8d9163"), at.x + .14f, .2f, at.z - .2f, .5f, .44f, .5f); }
                    else if (c == '^') { Models.Box(world, Models.Hex("d8c9ad"), at.x, .1f, at.z, .98f, .2f, .56f, .03f); Models.Box(world, Models.Hex("cbbb9d"), at.x, .07f, at.z, .98f, .14f, .96f, .03f); for (int s = -1; s <= 1; s += 2) Models.Paint(world, Models.Hex("8a6a55"), at.x, .2f, at.z + s * .25f, .9f, .05f); }
                    else if (c == 'P') Models.Paint(world, Models.Hex("8d7f6c"), at.x, .1f, at.z, .84f, .84f);
                    else if (c == '#')
                    {
                        if (wall) Models.House(world, new Vector3(at.x, .1f, at.z), At(0, y).x < 0 ? 90 : -90, .42f, x * 7 + y);
                        else { Models.Box(world, Models.Hex("a89c8a"), at.x, .2f, at.z, .96f, .22f, .5f, .04f); Models.Ball(world, leaf, at.x - .2f, .36f, at.z, .5f, .3f, .42f); Models.Ball(world, leaf, at.x + .2f, .36f, at.z, .5f, .3f, .42f); }
                    }
                }
                // the line between two lanes of cars
                if (isRoad && y + 1 < L.H && L.Tiles[mid > 1 ? 1 : 0, y + 1] == 'r' && Enumerable.Range(0, L.W).Count(x => "rZ".IndexOf(L.Tiles[x, y + 1]) >= 0) > L.W / 2)
                    for (int k = -Beyond; k < L.W + Beyond; k++) { if (k >= 0 && k < L.W && L.Tiles[k, y] == 'Z') continue; var a = At(k, y + .5f); Models.Paint(world, line, a.x, .004f, a.z, .05f, .5f); }
            }
            // the houses on both sides; a side street stays open
            for (int side = 0; side < 2; side++)
                for (int k = -Beyond; k < L.W + Beyond; k++)
                {
                    int edge = side == 0 ? 0 : L.H - 1; bool open = k >= 0 && k < L.W && L.Tiles[k, edge] == 'r', street = Enumerable.Range(0, L.W).Count(x => L.Tiles[x, edge] == 'r') > L.W / 2;
                    if (open && !street) { var r = At(k, side == 0 ? -3 : L.H + 2); Models.Box(world, road, r.x, -.1f, r.z, 5, .2f, 1, .001f); continue; }
                    var h = At(k, side == 0 ? -1 : L.H); int seed = (k + Beyond) * 5 + side * 3; float tall = 1.3f + seed * 7 % 5 * .28f; bool beside = k >= 0 && k < L.W && L.Tiles[k, edge] == 'G';
                    Models.Box(world, pave, h.x, 0, h.z, 1, .2f, 1, .001f); if (!beside) Models.House(world, new Vector3(h.x, .1f, h.z), h.x < 0 ? 90 : -90, tall, seed);
                    var far = At(k, side == 0 ? -2.5f : L.H + 1.5f); Models.Box(world, Models.Hex("b5a48c"), far.x, .4f, far.z, 2, .8f, 1, .001f);
                }
            foreach (var g in L.Data.signals ?? new SignalData[0])
            {
                var p = Models.Group(world, "signal", At(g.x, g.y) + new Vector3(.3f, .1f, 0)); Models.Disc(p, Models.Dark, 0, .55f, 0, .07f, 1.1f); Models.Box(p, Models.Dark, 0, 1.2f, 0, .3f, .5f, .2f, .05f);
                lamps.Add((Models.Ball(p, Models.Hex("e0604c"), 0, 1.32f, -.09f, .17f, .17f, .1f).transform, Models.Ball(p, Models.Hex("8fd19a"), 0, 1.1f, -.09f, .17f, .17f, .1f).transform, g.axis == "h" ? 'h' : 'v'));
            }
        }

        // the house stands on the far side of the green cell, with its door towards you
        void Goal(Cell c)
        {
            var from = new[] { new Cell(1, 0), new Cell(-1, 0), new Cell(0, 1), new Cell(0, -1) }.First(d => ".rZ^".IndexOf(L.Tile(c + d)) >= 0);
            var at = On(c); Models.Paint(world, Models.Goal, at.x, at.y + .006f, at.z, .92f, .92f); Models.Paint(world, Models.Cream, at.x, at.y + .012f, at.z, .62f, .62f); Models.Paint(world, Models.Goal, at.x, at.y + .018f, at.z, .5f, .5f);
            var home = Models.Home(world, L.Data.goal == "捷運"); home.localPosition = At(c.X - from.X * .96f, c.Y - from.Y * .96f, .1f); home.localRotation = Quaternion.Euler(0, Yaw(from.X, from.Y), 0);
            GoalTop = home.localPosition + Vector3.up * 1.35f;
        }

        // ---- states ----
        // where along its lane a car is; before the first cell and after the last it keeps going straight
        Vector3 LanePos(Lane lane, float i, out float yaw)
        {
            var c = lane.Cells; int a = Mathf.Clamp(Mathf.FloorToInt(i), 0, c.Length - 2); Cell p = c[a], q = c[a + 1]; float k = i - a; yaw = Yaw(q.X - p.X, q.Y - p.Y);
            // ease round a corner
            if (a + 2 < c.Length && k > .5f) { Cell n = c[a + 2]; yaw = Mathf.LerpAngle(yaw, Yaw(n.X - q.X, n.Y - q.Y), k - .5f); } else if (a > 0 && k < .5f) { Cell o = c[a - 1]; yaw = Mathf.LerpAngle(yaw, Yaw(p.X - o.X, p.Y - o.Y), .5f - k); }
            return At(p.X + (q.X - p.X) * k, p.Y + (q.Y - p.Y) * k);
        }

        // every car in this state, and the ones still on their way to the map: those come from the same timetable the rules use
        Dictionary<string, (int lane, float at, int seed)> CarsOf(GameState s)
        {
            var d = new Dictionary<string, (int, float, int)>();
            foreach (var v in s.Cars) d["c" + v.Id] = (v.Lane, v.Index, seeds.TryGetValue(v.Id, out int o) ? o : v.Id * 3);
            foreach (var lane in L.Lanes) if (!string.IsNullOrEmpty(lane.Spawn)) for (int k = 1; k * lane.Speed <= Coming; k++) if (lane.Spawn[(s.Tick + k - 1) % lane.Spawn.Length] != '0') d["g" + lane.Id + ":" + (s.Tick + k - 1)] = (lane.Id, -k * lane.Speed, (s.Tick + k - 1) * 3 + lane.Id);
            return d;
        }
        CarView NewCar(int lane, float at, int seed) { var v = new CarView { T = Models.Group(world, "car"), Lane = lane, From = at, To = at, Seed = seed }; Models.Car(v.T, seed); return v; }

        // show a state at once: a new game, or after undo
        public void Snap(GameState s)
        {
            foreach (var c in cars.Values.Concat(gone)) Destroy(c.T.gameObject); cars.Clear(); gone.Clear(); foreach (var b in bits) Destroy(b.T.gameObject); bits.Clear();
            foreach (var k in CarsOf(s)) cars[k.Key] = NewCar(k.Value.lane, k.Value.at, k.Value.seed);
            was = now = s; t = 1; bump = 1; after = 0; ended = false; shake = 0; you.rotation = Quaternion.Euler(0, Yaw(s.Steps == 0 ? Rules.Delta(Move.Right).X * Dir > 0 ? Move.Right : Move.Left : s.Facing), 0);
            for (int i = 0; i < kids.Count; i++) kids[i].rotation = you.rotation;
            for (int i = 0; i < things.Count; i++) things[i].rotation = Quaternion.Euler(0, L.Pushables[i].Kind == Kind.Stroller ? Yaw(Dir > 0 ? Move.Right : Move.Left) : 180, 0);
            Marks(); Place();
        }

        public void Play(GameState from, GameState to)
        {
            Settle(); was = from; now = to; t = 0; after = 0; ended = false;
            foreach (var v in to.Cars) { string id = "c" + v.Id, g = "g" + v.Lane + ":" + from.Tick; if (!cars.ContainsKey(id) && cars.TryGetValue(g, out var c)) { cars.Remove(g); cars[id] = c; seeds[v.Id] = c.Seed; } }
            var next = CarsOf(to);
            foreach (var k in next) { if (!cars.TryGetValue(k.Key, out var c)) cars[k.Key] = c = NewCar(k.Value.lane, k.Value.at - L.Lanes[k.Value.lane].Speed, k.Value.seed); c.To = k.Value.at; }
            foreach (var k in cars.Keys.Where(k => !next.ContainsKey(k)).ToList()) { var c = cars[k]; cars.Remove(k); if (k[0] == 'g') { Destroy(c.T.gameObject); continue; } c.Leaving = true; c.Speed = L.Lanes[c.Lane].Speed / StepTime * .8f; gone.Add(c); }
            if (to.Pushed >= 0 && L.Pushables[to.Pushed].Kind == Kind.Stroller) things[to.Pushed].rotation = Quaternion.Euler(0, Yaw(to.Facing), 0);
            if (to.Status == Status.Crash && Gentle(to)) Brake(to);
            Marks();
        }
        // nobody runs over a child here: the car stops just short of the line, and so does whoever is behind it
        public static bool Gentle(GameState s) => s.Kids.Count > 0 && s.Hit != Hit.Stroller;
        void Brake(GameState s)
        {
            foreach (var lane in L.Lanes)
            {
                float stop = float.MaxValue;
                foreach (var c in cars.Values.Where(v => v.Lane == lane.Id).OrderByDescending(v => v.To))
                {
                    int hit = -1; for (int i = Mathf.Max(0, (int)c.From); i <= c.To && i < lane.Cells.Length && hit < 0; i++) if (s.Player == lane.Cells[i] || s.Kids.Contains(lane.Cells[i])) hit = i;
                    if (hit >= 0) stop = hit - .95f; else if (stop < 999) stop -= 1.2f; else continue;
                    c.To = Mathf.Min(c.To, Mathf.Max(stop, c.From - .2f));
                }
            }
        }
        public void Bump(Move way) { Settle(); bump = 0; bumpWay = way; }
        public void Settle() { t = 1; bump = 1; foreach (var c in cars.Values) c.From = c.To; Place(); }
        public bool Moving => t < 1;

        void Marks()
        {
            foreach (Transform m in marks) Destroy(m.gameObject);
            if (now.Status == Status.Win) return;
            foreach (var k in Rules.Danger(L, now, 2)) { var p = On(k.Key); if (k.Value == 1) Models.Paint(marks, new Color(.86f, .2f, .14f, .8f), p.x, p.y + .008f, p.z, .92f, .92f); else Models.Paint(marks, new Color(.86f, .32f, .2f, .5f), p.x, p.y + .008f, p.z, .34f, .34f); }
        }

        void Place()
        {
            float k = 1 - Mathf.Pow(1 - Mathf.Clamp01(t), 3), hop = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI); bool walked = was.Player != now.Player;
            Transform walker(Transform d, Cell a, Cell b, float h) { d.localPosition = Vector3.Lerp(On(a), On(b), k) + Vector3.up * (a == b ? 0 : hop * h); if (a != b) d.localRotation = Quaternion.Slerp(d.localRotation, Quaternion.Euler(0, Yaw(b.X - a.X, b.Y - a.Y), 0), t >= 1 ? 1 : .35f); return d.GetChild(0); }
            var body = walker(you, was.Player, now.Player, .14f); body.localRotation = Quaternion.Euler(walked && now.Pushed >= 0 ? hop * 16 : 0, 0, 0); body.localScale = new Vector3(1, 1 + (walked ? hop * .06f : 0), 1);
            if (now.Status == Status.Play && Rules.Danger(L, now, 1).ContainsKey(now.Player)) body.localPosition = new Vector3(Mathf.Sin(Time.time * 40) * .012f, 0, 0); else body.localPosition = Vector3.zero;
            rest = t < 1 || bump < 1 ? 0 : rest + Time.deltaTime; if (rest > 3 && now.Status == Status.Play) you.localRotation = Quaternion.Slerp(you.localRotation, Quaternion.Euler(0, 180, 0), .12f); // nothing to do: looks at you
            if (bump < 1) { var d = Rules.Delta(bumpWay); you.localPosition += (At(d.X, d.Y) - At(0, 0)) * (Mathf.Sin(bump * Mathf.PI) * .13f); you.localRotation = Quaternion.Euler(0, Yaw(bumpWay), 0); }
            for (int i = 0; i < kids.Count; i++) { bool moved = was.Kids[i] != now.Kids[i]; walker(kids[i], was.Kids[i], now.Kids[i], .1f); if (!moved && !ended) kids[i].GetChild(0).localPosition = Vector3.up * (Mathf.Abs(Mathf.Sin(Time.time * 2.4f + i)) * .025f); }
            for (int i = 0; i < things.Count; i++) things[i].localPosition = Vector3.Lerp(On(was.Pushables[i].At), On(now.Pushables[i].At), k);
            foreach (var c in cars.Values) { c.T.localPosition = LanePos(L.Lanes[c.Lane], Mathf.Lerp(c.From, c.To, Mathf.Clamp01(t)), out float yaw); c.T.localRotation = Quaternion.Euler(0, yaw, 0); }
            foreach (var g in lamps) { bool green = L.Green(now.Tick, g.axis); g.green.localScale = Vector3.one * (green ? .2f : .07f); g.red.localScale = Vector3.one * (green ? .07f : .2f); }
        }

        void Update()
        {
            if (L == null) return; float dt = Time.deltaTime;
            if (t < 1) { t += dt / StepTime; if (t >= 1) foreach (var c in cars.Values) c.From = c.To; } if (bump < 1) bump += dt / .18f;
            Place();
            for (int i = gone.Count - 1; i >= 0; i--) { var c = gone[i]; c.From += c.Speed * dt; if (c.From > L.Lanes[c.Lane].Cells.Length + Beyond - 2) { Destroy(c.T.gameObject); gone.RemoveAt(i); continue; } c.T.localPosition = LanePos(L.Lanes[c.Lane], c.From, out float yaw); c.T.localRotation = Quaternion.Euler(0, yaw, 0); }
            if (t >= 1 && now.Status != Status.Play) { if (!ended) { ended = true; if (now.Status == Status.Crash) shake = .16f; else Confetti(); } after += dt; End(); }
            for (int i = bits.Count - 1; i >= 0; i--) { var b = bits[i]; b.Life -= dt; if (b.Life < 0) { Destroy(b.T.gameObject); bits.RemoveAt(i); continue; } b.V.y = Mathf.Max(b.V.y - 6 * dt, -1.1f); b.T.localPosition += b.V * dt; b.T.Rotate(b.Spin * dt); }
        }

        void End()
        {
            if (now.Status == Status.Win) { you.GetChild(0).localPosition = Vector3.up * (Mathf.Abs(Mathf.Sin(after * 7)) * .22f); you.localRotation = Quaternion.Slerp(you.localRotation, Quaternion.Euler(0, 180, 0), .1f); foreach (var d in kids) { d.GetChild(0).localPosition = Vector3.up * (Mathf.Abs(Mathf.Sin(after * 7 + 1)) * .2f); d.localRotation = Quaternion.Slerp(d.localRotation, Quaternion.Euler(0, 180, 0), .1f); } return; }
            float k = Mathf.Clamp01(after / .55f), up = Mathf.Sin(k * Mathf.PI);
            if (Gentle(now)) { foreach (var d in kids.Append(you)) d.GetChild(0).localPosition = Vector3.up * up * .3f; return; }
            var hit = now.Hit == Hit.Stroller ? things[L.Pushables.FindIndex(p => p.Kind == Kind.Stroller)] : you; // bounced aside, a little dizzy
            hit.localPosition += new Vector3(hit.localPosition.x > 0 ? -.5f * k : .5f * k, up * .9f, .35f * k); hit.localRotation = Quaternion.Euler(-80 * k, hit.localEulerAngles.y, 0);
        }
        void Confetti()
        {
            var c = new[] { Models.You, Models.Cream, Models.Hex("d98a6a"), Models.Goal, Models.Push };
            for (int i = 0; i < 46; i++) { float a = Random.value * 6.28f, s = .5f + Random.value * 1.3f; var o = Models.Box(world, c[i % 5], 0, 0, 0, .1f, .02f, .07f, .005f).transform; o.localPosition = you.localPosition + Vector3.up; bits.Add(new Bit { T = o, V = new Vector3(Mathf.Cos(a) * s, 3 + Random.value * 2, Mathf.Sin(a) * s), Spin = Random.insideUnitSphere * 500, Life = 1.6f + Random.value }); }
        }

        // ---- camera: the whole map between two heights of the screen (0 bottom, 1 top) ----
        public void Frame(Camera cam, float bottom, float top, bool now_ = false)
        {
            Vector3 keepP = cam.transform.position; Quaternion keepR = cam.transform.rotation; var pts = new List<Vector3>();
            for (int x = 0; x < L.W; x++) for (int y = 0; y < L.H; y++) if (L.Tiles[x, y] != '#') foreach (var o in new[] { new Vector2(-.5f, -.5f), new Vector2(.5f, .5f), new Vector2(-.5f, .5f), new Vector2(.5f, -.5f) }) pts.Add(At(x + o.x, y + o.y));
            pts.Add(GoalTop); Vector3 back = Quaternion.Euler(57, 0, 0) * Vector3.back, look = Vector3.zero;
            for (float d = 9; d < 60; d += .4f)
            {
                Rect box = default;
                for (int i = 0; i < 6; i++)
                {
                    cam.transform.SetPositionAndRotation(look + back * d, Quaternion.Euler(57, 0, 0)); var v = pts.Select(p => cam.WorldToViewportPoint(p)).ToList();
                    box = Rect.MinMaxRect(v.Min(p => p.x), v.Min(p => p.y), v.Max(p => p.x), v.Max(p => p.y));
                    float h = 2 * d * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2); look += new Vector3((box.center.x - .5f) * h * cam.aspect, 0, (box.center.y - (bottom + top) / 2) * h / Mathf.Sin(57 * Mathf.Deg2Rad));
                }
                if (box.width <= .93f && box.height <= top - bottom) { camLookGoal = look; camAtGoal = look + back * d; RenderSettings.fogStartDistance = d + L.W * .34f; RenderSettings.fogEndDistance = d + L.W * .34f + 9; break; }
            }
            cam.transform.SetPositionAndRotation(keepP, keepR); if (now_) { camAt = camAtGoal; camLook = camLookGoal; }
        }
        public void MoveCamera(Camera cam)
        {
            float k = 1 - Mathf.Exp(-Time.deltaTime * 7); camAt = Vector3.Lerp(camAt, camAtGoal, k); shake = Mathf.Max(0, shake - Time.deltaTime * .4f);
            cam.transform.SetPositionAndRotation(camAt + new Vector3(Mathf.Sin(Time.time * 71), Mathf.Sin(Time.time * 93), 0) * shake, Quaternion.Euler(57, 0, 0));
        }
    }
}
