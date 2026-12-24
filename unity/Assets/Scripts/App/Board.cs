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
        public const float Pavement = .16f; const int Beyond = 20, Behind = 8, Coming = 8; // how many cells of street to draw past the ends of the map, and how far away you see a car coming
        public Level L { get; private set; }
        public int Dir { get; private set; } = 1;
        Transform world, marks; Duckling you; Homecoming welcome; readonly List<Transform> things = new List<Transform>(), ropes = new List<Transform>(); readonly List<Duckling> kids = new List<Duckling>(); readonly List<Bounds> houses = new List<Bounds>();
        const float Pitch = 52; float side = 1, face; Quaternion View => Quaternion.Euler(Pitch, -side * 5, 0);
        readonly Dictionary<string, CarView> cars = new Dictionary<string, CarView>(); readonly Dictionary<int, int> seeds = new Dictionary<int, int>();
        readonly List<CarView> gone = new List<CarView>(); readonly List<Bit> bits = new List<Bit>(); readonly List<(Transform red, Transform green, char axis)> lamps = new List<(Transform, Transform, char)>();
        GameState was, now; float t = 1, bump = 1, after, rest; Move bumpWay; bool ended;
        Vector3 camAt, camLook, camAtGoal, camLookGoal; float shake;
        public Vector3 GoalTop { get; private set; } Vector3 homeEdge; Cell goal; Street street;
        public Vector3 YouTop => you != null ? you.T.position + Vector3.up * 1.15f : Vector3.zero;

        // ---- where things are ----
        public Vector3 At(float x, float y, float up = 0) => new Vector3(Dir * (y - (L.H - 1) / 2f), up, Dir * (x - (L.W - 1) / 2f));
        float Floor(Cell c) => L.Tile(c) == '^' ? Pavement + .2f : "rZI".IndexOf(L.Tile(c)) >= 0 ? 0 : Pavement;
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
            if (world && L.Data == level.Data) { seeds.Clear(); Snap(s); return; } // the same street again: it is still standing
            var clock = System.Diagnostics.Stopwatch.StartNew(); if (world) Destroy(world.gameObject);
            L = level; seeds.Clear(); cars.Clear(); gone.Clear(); bits.Clear(); lamps.Clear(); things.Clear(); kids.Clear();
            for (int x = 0; x < L.W; x++) for (int y = 0; y < L.H; y++) if (L.Tiles[x, y] == 'G') goal = new Cell(x, y);
            Dir = goal.X >= L.Start.X ? 1 : -1; ropes.Clear(); houses.Clear();
            side = Mathf.Abs(goal.Y - (L.H - 1) / 2f) < .6f ? 1 : Mathf.Sign(At(0, goal.Y).x); // the side with the shops
            world = Models.Group(transform, "level"); marks = Models.Group(world, "marks");
            var sun = FindFirstObjectByType<Light>(); if (sun) sun.transform.rotation = Quaternion.LookRotation(-new Vector3(-side * .62f, .72f, -.5f));
            float end = (L.W - 1) / 2f; Shader.SetGlobalVector("_Bend", new Vector4(end + 1.6f, .03f, end + 2, 13));
            street = new Street(this, world, side, houses, lamps); Goal(goal);
            foreach (var p in L.Parked) { var o = Models.Make(world, "scooter" + (p.At.X * 3 + p.At.Y * 5) % 8, false); o.localPosition = On(p.At); o.localRotation = Quaternion.Euler(0, Dir * 90 + (p.At.X * 37 + p.At.Y * 11) % 24 - 12, 0); }
            foreach (var p in L.Pushables) things.Add(Models.Make(world, p.Kind == Kind.Stroller ? "stroller" : p.Kind == Kind.Sign ? "sign" : p.Kind == Kind.Bin ? "bin" : p.Kind == Kind.Cone ? "cone" : "plant"));
            foreach (var _ in L.Kids) { kids.Add(new Duckling(world, true, kids.Count + 1)); ropes.Add(Models.Make(world, "rope")); }
            you = new Duckling(world, false, 0);
            Snap(s); if (Sound.Testing) Debug.Log($"STREET {L.Data.id} built in {clock.ElapsedMilliseconds} ms");
        }

        // the house stands behind the green cell, with its door towards you
        void Goal(Cell c)
        {
            var from = new[] { new Cell(1, 0), new Cell(-1, 0), new Cell(0, 1), new Cell(0, -1) }.First(d => ".rZ^".IndexOf(L.Tile(c + d)) >= 0);
            Models.Mark(world, 6, On(c) + Vector3.up * .03f); bool metro = L.Data.goal == "捷運"; var home = Models.Make(world, metro ? "metro" : "home", false); home.localPosition = At(c.X - from.X * .5f, c.Y - from.Y * .5f); home.localRotation = Quaternion.Euler(0, Yaw(from.X, from.Y), 0);
            var out_ = home.localRotation * Vector3.forward; bool atSide = Mathf.Abs(out_.x) > .5f; homeEdge = home.localPosition - out_ * (atSide ? .45f : 0);
            // grandma steps out to the side where there is room for her
            var right = home.localRotation * Vector3.right; int down = right.x * Dir > 0 ? 1 : -1; float to = (atSide ? right.z < 0 : c.Y + down > 0 && c.Y + down < L.H - 1) ? 1 : -1;
            welcome = new Homecoming(home, metro, atSide ? new Vector3(to * .95f, 0, 1.4f) : L.H < 4 ? new Vector3(-.62f, 0, .75f) : new Vector3(to * .8f, 0, -.12f)); GoalTop = home.localPosition + home.localRotation * new Vector3(0, 1.75f, -.1f);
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
        CarView NewCar(int lane, float at, int seed) { var v = new CarView { T = Models.Make(world, "car-" + new[] { "taxi", "sedan", "truck", "mini" }[seed % 4] + seed * 7 % 3), Lane = lane, From = at, To = at, Seed = seed }; return v; }

        // show a state at once: a new game, or after undo
        public void Snap(GameState s)
        {
            foreach (var c in cars.Values.Concat(gone)) Destroy(c.T.gameObject); cars.Clear(); gone.Clear(); foreach (var b in bits) Destroy(b.T.gameObject); bits.Clear();
            foreach (var k in CarsOf(s)) cars[k.Key] = NewCar(k.Value.lane, k.Value.at, k.Value.seed);
            was = now = s; t = 1; bump = 1; after = 0; ended = false; shake = 0; welcome.Hide(); street.Cables.SetActive(true);
            face = s.Steps == 0 ? 180 : Yaw(s.Facing); you.Snap(face); foreach (var d in kids) d.Snap(180);
            for (int i = 0; i < things.Count; i++) things[i].rotation = Quaternion.Euler(0, L.Pushables[i].Kind == Kind.Stroller ? Yaw(Dir > 0 ? Move.Right : Move.Left) : 180, 0);
            Marks(); Place(0);
        }

        public void Play(GameState from, GameState to)
        {
            Settle(); was = from; now = to; t = 0; rest = 0; if (from.Player != to.Player) face = Yaw(to.Facing); after = 0; ended = false;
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
        public void Bump(Move way) { Settle(); bump = 0; bumpWay = way; rest = 0; face = Yaw(way); }
        public void Settle() { t = 1; bump = 1; foreach (var c in cars.Values) c.From = c.To; Place(0); }
        public bool Moving => t < 1;

        void Marks()
        {
            foreach (Transform m in marks) Destroy(m.gameObject);
            if (now.Status == Status.Win) return;
            var red = Rules.Danger(L, now, 2);
            foreach (var k in red) { float yaw = 0; foreach (var lane in L.Lanes) { int i = System.Array.IndexOf(lane.Cells, k.Key); if (i < 0) continue; Cell a = lane.Cells[Mathf.Min(i, lane.Cells.Length - 2)], b = lane.Cells[Mathf.Min(i, lane.Cells.Length - 2) + 1]; yaw = Yaw(b.X - a.X, b.Y - a.Y); break; } Models.Mark(marks, k.Value == 1 ? 1 : 2, On(k.Key) + Vector3.up * .02f, yaw); }
            if (now.Status != Status.Play) return;
            // a blue arrow where something would go if you pushed it now, a dot where you can step
            foreach (Move m in new[] { Move.Up, Move.Down, Move.Left, Move.Right })
            {
                var next = Rules.Step(L, now, m); if (next == null || next.Player == now.Player) continue;
                if (next.Pushed >= 0) Models.Mark(marks, 4, On(next.Pushables[next.Pushed].At) + Vector3.up * .035f, Yaw(m)); else if (!red.TryGetValue(next.Player, out int d) || d != 1) Models.Mark(marks, 3, On(next.Player) + Vector3.up * .03f);
            }
        }

        // which way the nearest car is, seen from someone who looks towards yaw
        float Traffic(Vector3 at, float yaw, out float near) { near = 5; float a = 0; foreach (var c in cars.Values) { var d = c.T.localPosition - at; d.y = 0; if (d.magnitude < near) { near = d.magnitude; a = Mathf.DeltaAngle(yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); } } return near < 5 ? a : 0; }

        void Place(float dt)
        {
            float c01 = Mathf.Clamp01(t), k = 1 - Mathf.Pow(1 - c01, 3), won = ended && now.Status == Status.Win ? Mathf.Max(after, .001f) : -1, hit = ended && now.Status == Status.Crash ? after : -1; bool play = now.Status == Status.Play, still = t >= 1 && bump >= 1;
            foreach (var c in cars.Values) { c.T.localPosition = LanePos(L.Lanes[c.Lane], Mathf.Lerp(c.From, c.To, c01), out float yaw) + Vector3.up * (Mathf.Abs(Mathf.Sin(Time.time * 9 + c.Seed)) * .012f); c.T.localRotation = Quaternion.Euler(c.To > c.From && t < 1 ? -Mathf.Sin(k * Mathf.PI * 2) * 2 : 0, yaw, 0); }
            rest = still ? rest + dt : 0; bool bored = rest > 4.5f && play; var danger = still && play ? Rules.Danger(L, now, 1) : null; bool red(Cell c) => danger != null && danger.TryGetValue(c, out int n) && n == 1;
            int pram = L.Pushables.FindIndex(p => p.Kind == Kind.Stroller); bool risk = red(now.Player) || pram >= 0 && red(now.Pushables[pram].At) || now.Kids.Any(red);
            var ahead = Rules.Delta(now.Facing); bool hold = now.Steps > 0 && pram >= 0 && now.Pushables[pram].At == now.Player + ahead;
            Vector3 at = Vector3.Lerp(On(was.Player), On(now.Player), k); if (bump < 1) { var d = Rules.Delta(bumpWay); at += (At(d.X, d.Y) - At(0, 0)) * (Mathf.Sin(bump * Mathf.PI) * .13f); }
            float yawNow = won > 0 || bored || now.Steps == 0 && still && rest > 0 && bump >= 1 && face == 180 ? 180 : face, look = still && play && !bored && now.Steps > 0 ? Traffic(at, you.Face, out _) : 0;
            bool gentle = Gentle(now);
            you.Pose(new Duckling.Act { At = at, Yaw = yawNow, LookAt = look, Step = t, Won = won, Hit = hit, Dt = dt, Moved = was.Player != now.Player, Pushing = now.Pushed >= 0, Hold = hold, Risk = risk && still || hit >= 0 && gentle, Bored = bored });
            var front = at; for (int i = 0; i < kids.Count; i++)
            {
                var p = Vector3.Lerp(On(was.Kids[i]), On(now.Kids[i]), k); var to = front - p; float yaw = won > 0 || bored || now.Steps == 0 && still ? 180 : to.sqrMagnitude > .01f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : kids[i].Face;
                kids[i].Pose(new Duckling.Act { At = p, Yaw = yaw, Step = t, Won = won, Hit = hit, Dt = dt, Moved = was.Kids[i] != now.Kids[i], Risk = red(now.Kids[i]) || hit >= 0 && gentle, Bored = bored, HoldsRope = true });
                ropes[i].gameObject.SetActive(won <= 0); Vector3 a = kids[i].T.localPosition + Vector3.up * .3f, b = (i == 0 ? you.T : kids[i - 1].T).localPosition + Vector3.up * (i == 0 ? .42f : .3f); ropes[i].localPosition = a; if ((b - a).sqrMagnitude > .001f) ropes[i].localRotation = Quaternion.LookRotation(b - a); ropes[i].localScale = new Vector3(1, 1, (b - a).magnitude); front = p;
            }
            float back = 1 + 2.6f * Mathf.Pow(c01 - 1, 3) + 1.6f * Mathf.Pow(c01 - 1, 2);
            for (int i = 0; i < things.Count; i++)
            {
                bool on = now.Pushed == i && t < 1; Vector3 a = On(was.Pushables[i].At), b = On(now.Pushables[i].At), p = Vector3.LerpUnclamped(a, b, on ? back : 1); p.y = Mathf.Lerp(a.y, b.y, on ? c01 * 1.3f : 1);
                if (still && play && Mathf.Abs(now.Pushables[i].At.X - now.Player.X) + Mathf.Abs(now.Pushables[i].At.Y - now.Player.Y) == 1) p.y += Mathf.Abs(Mathf.Sin(Time.time * 5)) * .045f; // next to you: it can be pushed
                things[i].localPosition = p; things[i].GetChild(0).localRotation = Quaternion.Euler(on ? Mathf.Sin(c01 * Mathf.PI * 3) * (1 - c01) * 7 : 0, 0, 0);
            }
            foreach (var g in lamps) { bool green = L.Green(now.Tick, g.axis); g.green.localScale = Vector3.one * (green ? 1 : .3f); g.red.localScale = Vector3.one * (green ? .3f : 1); }
            if (won > 0) welcome.Pose(won);
            if (hit >= 0 && !gentle)
            {
                // bounced up and aside, turning over once; it always looks more surprised than hurt
                float h = Mathf.Min(hit, .62f); var v = now.Hit == Hit.Stroller && pram >= 0 ? things[pram] : you.T; Vector3 way = Vector3.forward; float near = 9; foreach (var c in cars.Values) { float q = (c.T.localPosition - v.localPosition).sqrMagnitude; if (q < near) { near = q; way = c.T.localRotation * Vector3.forward; } } way.y = 0;
                v.localPosition += way.normalized * (1.5f * h) + Vector3.up * Mathf.Max(.05f - v.localPosition.y, 4.2f * h - 7 * h * h); v.localRotation = Quaternion.Euler(0, 0, h * 137) * v.localRotation;
            }
        }

        void Update()
        {
            if (L == null) return; float dt = Time.deltaTime;
            if (t < 1) { t += dt / StepTime; if (t >= 1) foreach (var c in cars.Values) c.From = c.To; } if (bump < 1) bump += dt / .18f;
            Place(dt);
            for (int i = gone.Count - 1; i >= 0; i--) { var c = gone[i]; c.From += c.Speed * dt; if (c.From > L.Lanes[c.Lane].Cells.Length + Beyond - 2) { Destroy(c.T.gameObject); gone.RemoveAt(i); continue; } c.T.localPosition = LanePos(L.Lanes[c.Lane], c.From, out float yaw); c.T.localRotation = Quaternion.Euler(0, yaw, 0); }
            if (t >= 1 && now.Status != Status.Play) { if (!ended) { ended = true; if (now.Status == Status.Crash) shake = .16f; else Confetti(); } after += dt; }
            for (int i = bits.Count - 1; i >= 0; i--) { var b = bits[i]; b.Life -= dt; if (b.Life < 0) { Destroy(b.T.gameObject); bits.RemoveAt(i); continue; } b.V.y = Mathf.Max(b.V.y - 6 * dt, -1.1f); b.T.localPosition += b.V * dt; b.T.Rotate(b.Spin * dt); }
        }

        void Confetti()
        {
            var c = new[] { Models.You, Models.Cream, Models.Hex("d98a6a"), Models.Goal, Models.Push };
            for (int i = 0; i < 46; i++) { float a = Random.value * 6.28f, s = .5f + Random.value * 1.3f; var o = new Models.Kit().Box(c[i % 5], Vector3.zero, new Vector3(.1f, .02f, .07f)).Build(world, "paper", "Moving"); o.localPosition = you.T.localPosition + Vector3.up; bits.Add(new Bit { T = o, V = new Vector3(Mathf.Cos(a) * s, 3 + Random.value * 2, Mathf.Sin(a) * s), Spin = Random.insideUnitSphere * 500, Life = 1.6f + Random.value }); }
        }

        // ---- camera: the whole map between two heights of the screen (0 bottom, 1 top) ----
        public void Frame(Camera cam, float bottom, float top, bool now_ = false)
        {
            var pts = new List<Vector3>();
            for (int x = 0; x < L.W; x++) for (int y = 0; y < L.H; y++) if (L.Tiles[x, y] != '#') foreach (var o in new[] { new Vector2(-.5f, -.5f), new Vector2(.5f, .5f), new Vector2(-.5f, .5f), new Vector2(.5f, -.5f) }) pts.Add(At(x + o.x, y + o.y));
            pts.Add(GoalTop); pts.Add(homeEdge); Fit(cam, pts, bottom, top, now_);
        }
        // you made it: come closer, to the front door
        public void FrameHome(Camera cam, float bottom, float top)
        {
            street.Cables.SetActive(false); var o = On(goal); Fit(cam, new List<Vector3> { GoalTop, o + new Vector3(-1.35f, 0, -.9f), o + new Vector3(1.35f, 0, -.9f), o + new Vector3(-1.35f, 1.2f, .3f), o + new Vector3(1.35f, 1.2f, .3f) }, bottom, top, false);
        }
        void Fit(Camera cam, List<Vector3> pts, float bottom, float top, bool now_)
        {
            Vector3 keepP = cam.transform.position; Quaternion keepR = cam.transform.rotation; var turn = View; Vector3 back = turn * Vector3.back, right = turn * Vector3.right, ahead = Vector3.Cross(right, Vector3.up), look = Vector3.zero;
            for (float d = 6; d < 60; d += .3f)
            {
                Rect box = default;
                for (int i = 0; i < 6; i++)
                {
                    cam.transform.SetPositionAndRotation(look + back * d, turn); var v = pts.Select(p => cam.WorldToViewportPoint(p)).ToList();
                    box = Rect.MinMaxRect(v.Min(p => p.x), v.Min(p => p.y), v.Max(p => p.x), v.Max(p => p.y));
                    float h = 2 * d * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2); look += right * ((box.center.x - .5f) * h * cam.aspect) + ahead * ((box.center.y - (bottom + top) / 2) * h / Mathf.Sin(Pitch * Mathf.Deg2Rad));
                }
                if (box.width <= .93f && box.height <= top - bottom) { camLookGoal = look; camAtGoal = look + back * d; break; }
            }
            cam.transform.SetPositionAndRotation(keepP, keepR); if (now_) { camAt = camAtGoal; camLook = camLookGoal; }
        }
        public void MoveCamera(Camera cam)
        {
            float k = 1 - Mathf.Exp(-Time.deltaTime * 7); camAt = Vector3.Lerp(camAt, camAtGoal, k); shake = Mathf.Max(0, shake - Time.deltaTime * .4f);
            cam.transform.SetPositionAndRotation(camAt + new Vector3(Mathf.Sin(Time.time * 71), Mathf.Sin(Time.time * 93), 0) * shake, View);
        }
        // for the Tour: cells that a house hides from the camera
        public List<Cell> Hidden()
        {
            var o = new List<Cell>(); for (int x = 0; x < L.W; x++) for (int y = 0; y < L.H; y++) { if ("#H".IndexOf(L.Tiles[x, y]) >= 0) continue; var c = new Cell(x, y); var p = On(c) + Vector3.up * .15f; var ray = new Ray(p, camAtGoal - p); if (houses.Any(b => b.IntersectRay(ray))) o.Add(c); }
            return o;
        }
    }
}
