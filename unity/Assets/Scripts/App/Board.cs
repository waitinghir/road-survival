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
        class CarView { public Transform T; public int Lane, Seed; public float From, To, Speed, Moved = 9, Start, Show; }
        class Bit { public Transform T; public Vector3 V, Spin; public float Life, Pull, Fall; }

        public const float StepTime = .2f;
        public const float Pavement = .16f; const int Beyond = 20, Behind = 8, Coming = 8; // how many cells of street to draw past the ends of the map, and how far away you see a car coming
        public Level L { get; private set; }
        public int Dir { get; private set; } = 1;
        Transform world, marks; Duckling you; Homecoming welcome; readonly List<Transform> things = new List<Transform>(), ropes = new List<Transform>(); readonly List<Duckling> kids = new List<Duckling>(); readonly List<Bounds> houses = new List<Bounds>();
        float side = 1, face; Transform ring, baby; Vector3 cot, slip; int pram = -1; Dictionary<Cell, int> danger = new Dictionary<Cell, int>(); bool met;
        readonly Dictionary<string, CarView> cars = new Dictionary<string, CarView>(); readonly Dictionary<int, int> seeds = new Dictionary<int, int>();
        readonly List<CarView> gone = new List<CarView>(); readonly List<Bit> bits = new List<Bit>(); readonly List<(Transform red, Transform green, char axis)> lamps = new List<(Transform, Transform, char)>();
        GameState was, now; float t = 1, bump = 1, after, rest; Move bumpWay; bool ended;
        public Vector3 GoalTop { get; private set; } Cell goal; public Cell Door => goal; public Vector3 LampTop { get; private set; } Street street; Critters critters;
        public Vector3 YouTop => you.T.position + Vector3.up * 1.76f;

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

        // show: it has just come out of the box, so there is paper in the air and you turn round once to show it
        float spin = 9;
        public void Dress(bool show = false) { you.Dress(Closet.Outfit); if (!show) return; spin = 0; foreach (float s in new[] { -.5f, .5f }) Burst(Bang.Paper, you.T.position + new Vector3(s, .6f, 0), 18); }

        public void Load(Level level, GameState s)
        {
            if (world && L.Data == level.Data) { seeds.Clear(); Snap(s); return; } // the same street again: it is still standing
            var clock = System.Diagnostics.Stopwatch.StartNew(); if (world) Destroy(world.gameObject);
            L = level; seeds.Clear(); cars.Clear(); gone.Clear(); bits.Clear(); lamps.Clear(); things.Clear(); kids.Clear();
            for (int x = 0; x < L.W; x++) for (int y = 0; y < L.H; y++) if (L.Tiles[x, y] == 'G') goal = new Cell(x, y);
            Dir = goal.X >= L.Start.X ? 1 : -1; ropes.Clear(); houses.Clear(); baby = null;
            side = Mathf.Abs(goal.Y - (L.H - 1) / 2f) < .6f ? 1 : Mathf.Sign(At(0, goal.Y).x); // the side with the shops
            world = Models.Group(transform, "level"); marks = Models.Group(world, "marks");
            var sun = FindFirstObjectByType<Light>(); if (sun) sun.transform.rotation = Quaternion.LookRotation(-new Vector3(-side * .62f, .72f, -.5f));
            street = new Street(this, world, side, houses, lamps); Goal(goal); foreach (var g in lamps) if (g.axis == 'v') LampTop = g.red.parent.localPosition + Vector3.up * 1.75f;
            foreach (var p in L.Parked) { var o = Models.Make(world, "scooter" + (p.At.X * 3 + p.At.Y * 5) % 8, false); o.localPosition = On(p.At); o.localRotation = Quaternion.Euler(0, Dir * 90 + (p.At.X * 37 + p.At.Y * 11) % 16 - 8, 0); o.localScale = Vector3.one * .92f; }
            foreach (var p in L.Pushables) { var parts = new Dictionary<string, Transform>(); things.Add(Models.Make(world, p.Kind == Kind.Stroller ? "stroller" : p.Kind == Kind.Sign ? "sign" : p.Kind == Kind.Bin ? "bin" : p.Kind == Kind.Cone ? "cone" : "plant", true, parts)); if (parts.TryGetValue("baby", out var child)) { baby = child; cot = child.localPosition; } }
            pram = L.Pushables.FindIndex(p => p.Kind == Kind.Stroller);
            foreach (var _ in L.Kids) { kids.Add(new Duckling(world, true, kids.Count + 1)); ropes.Add(Models.Make(world, "rope")); }
            you = new Duckling(world, false, 0); ring = Models.Mark(world, 5, Vector3.zero, 0, 1.3f);
            var free = new List<Vector3>(); for (int x = 0; x < L.W; x++) for (int y = 0; y < L.H; y++) { var c = new Cell(x, y); if (L.Tiles[x, y] == '.' && !L.IsParked(c) && !L.Pushables.Any(p => p.At == c)) free.Add(On(c)); }
            critters = new Critters(world, free, street.Bushes.Count > 0 ? street.Bushes : free, street.Cat);
            Snap(s); if (Sound.Testing) Debug.Log($"STREET {L.Data.id} built in {clock.ElapsedMilliseconds} ms");
        }

        // the house stands behind the green cell, with its door towards you
        void Goal(Cell c)
        {
            var from = new[] { new Cell(1, 0), new Cell(-1, 0), new Cell(0, 1), new Cell(0, -1) }.First(d => ".rZ^".IndexOf(L.Tile(c + d)) >= 0);
            Models.Mark(world, 6, On(c) + Vector3.up * .03f); bool metro = L.Data.goal == "捷運"; var home = Models.Make(world, metro ? L.HasStroller ? "lift" : "metro" : "home", false); float back = .5f + (metro ? .3f : Street.Back); home.localPosition = At(c.X - from.X * back, c.Y - from.Y * back); home.localRotation = Quaternion.Euler(0, Yaw(from.X, from.Y), 0);
            // the cat of the street sleeps where an exit now stands: then it lies on the roof
            if (metro && street.Cat && (street.Cat.localPosition - home.localPosition).magnitude < 1.6f) street.Cat.localPosition = home.localPosition + home.localRotation * new Vector3(.42f, Pavement + (L.HasStroller ? 1.35f : 1.285f), -.42f);
            var out_ = home.localRotation * Vector3.forward; doorSide = Mathf.Abs(out_.x) > .5f ? -Mathf.Sign(out_.x) : 0; welcome = new Homecoming(home, metro, L.HasStroller); GoalTop = home.localPosition + home.localRotation * new Vector3(0, 1.75f, -.1f);
        }

        // ---- home: where everybody stands, so that you see the baby, yourself and grandma, and nobody stands in the road ----
        float doorSide; Vector3 meetYou, meetGran, middle; float turn, half;
        Transform Pram => pram < 0 ? null : things[pram];
        bool Free(Vector3 p, float r)
        {
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })
            {
                var c = new Cell(Mathf.RoundToInt(Dir * (p.z + b * r) + (L.W - 1) / 2f), Mathf.RoundToInt(Dir * (p.x + a * r) + (L.H - 1) / 2f)); if (c.X < 0 || c.Y < 0 || c.X >= L.W || c.Y >= L.H) return false;
                if (".G".IndexOf(L.Tiles[c.X, c.Y]) < 0 || L.IsParked(c) || now.Pushables.Exists(q => q.Kind != Kind.Stroller && q.At == c)) return false;
            }
            return true;
        }
        // what stands within so much of the goal
        public Walls Around(float r) => new Walls(world, new Bounds(On(goal) + Vector3.up * 1.4f, new Vector3(r * 2, 2, r * 2)));
        void Meet()
        {
            if (met) return; met = true; // the sum takes a while
            var me = On(now.Player); var pram = L.HasStroller ? On(now.Pushables.Find(p => p.Kind == Kind.Stroller).At) : (Vector3?)null; var heart = pram ?? me; bool gran = welcome.HasGran; var kin = now.Kids.Select(On).ToList();
            var spots = new List<Vector3>(); for (float x = -1.6f; x < 1.7f; x += .16f) for (float z = -1.6f; z < 1.7f; z += .16f) { var p = heart + new Vector3(x, 0, z); if (Free(p, .22f) && kin.All(k => (k - p).magnitude > .55f)) spots.Add(p); }
            var yous = spots.Where(p => (p - me).magnitude < 1.2f && (pram == null || (p - heart).magnitude > .7f)).Append(me).ToList(); var grans = gran ? spots.Where(p => (p - heart).magnitude > .7f).Append(welcome.Door).ToList() : new List<Vector3> { heart };
            // nobody jumps up into an awning or the front of the station
            var walls = Around(2.6f); var mine = Walls.Eggs(you.T).Select(e => { if (e.Name == "head") e.M *= Matrix4x4.Scale(new Vector3(1.32f, 1.2f, 1.32f)); return e; }).ToList(); /* room for any hat */ var hers = gran ? Walls.Eggs(welcome.Gran) : null; var known = new Dictionary<(Vector3, bool), float>();
            float deep(List<Walls.Egg> eggs, Vector3 p, float up, float size, float tilt) { var m = Matrix4x4.TRS(p + Vector3.up * up, Quaternion.Euler(tilt, 0, 0) * Quaternion.Euler(0, 180, 0), Vector3.one * size); return eggs.Max(e => walls.Into(e, m, out _)); }
            float stuck(Vector3 p, bool me_) => known.TryGetValue((p, me_), out float v) ? v : known[(p, me_)] = me_ ? Mathf.Max(deep(mine, p, 0, Duckling.Size, 14), deep(mine, p, Duckling.Leap, Duckling.Size, 14)) : deep(hers, p, 0, 1, 12);
            float best = 1e9f, basic = doorSide != 0 ? -doorSide * .55f : -side * .16f;
            foreach (float da in new[] { 0, -.22f, .22f, -.44f, .44f, -.66f, .66f })
            {
                float a = basic + da, sin = Mathf.Sin(a), cos = Mathf.Cos(a);
                // how much one hides of the other, seen from the camera
                float over(Vector3 p, Vector3 q) { var d = q - p; float lat = Mathf.Abs(d.x * cos + d.z * sin), deep = Mathf.Abs(-d.x * sin + d.z * cos); return Mathf.Max(0, .82f - lat) * Mathf.Clamp01(2 - deep); }
                // houses between somebody and the camera; signs and water tanks stick out above the roof
                var seen = new Dictionary<Vector3, float>(); float veil(Vector3 p)
                {
                    if (seen.TryGetValue(p, out float v)) return v; var way = new Vector3(sin, .5f, -cos); for (float t = .4f; t < 7; t += .3f) { var q = p + Vector3.up * .45f + way * t; if (houses.Exists(b => q.x > b.min.x - .15f && q.x < b.max.x + .15f && q.z > b.min.z - .15f && q.z < b.max.z + .15f && q.y < b.max.y + .7f)) v += .5f; } return seen[p] = Mathf.Min(v, 3);
                }
                float family = veil(heart) * 3; foreach (var k in kin) family += veil(k);
                foreach (var y in yous)
                {
                    float c1 = family + veil(y) * 2 + Mathf.Abs(da) * .5f + (y - me).magnitude * .35f + (pram != null ? over(y, heart) * 10 : 0) + stuck(y, true) * 40; foreach (var k in kin) c1 += over(y, k) * 2; if (c1 >= best) continue;
                    foreach (var g in grans)
                    {
                        if (gran && (g - y).magnitude < .72f) continue; float c = c1; if (gran) { c += veil(g) + Mathf.Abs((g - heart).magnitude - .85f) * .8f + (g - welcome.Door).magnitude * .15f + over(g, y) * 4 + (pram != null ? over(g, heart) * 8 : 0) + (g == welcome.Door ? .6f : 0); if (c >= best) continue; c += stuck(g, false) * 40; foreach (var k in kin) c += over(g, k) * 6; }
                        if (c < best) { best = c; meetYou = y; meetGran = g; turn = a; }
                    }
                }
            }
            you.Low = 1; while (you.Low > .3f && deep(mine, meetYou, Duckling.Leap * you.Low, Duckling.Size, 14) > .02f) you.Low -= .2f; // little room above: jump lower
            // the middle of the family as the camera sees it, and how wide it is
            var all = new List<Vector3> { meetYou, heart }; if (gran) all.Add(meetGran); all.AddRange(kin); var across = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn)); var along = new Vector3(-across.z, 0, across.x); float x0 = all.Min(p => Vector3.Dot(p, across)), x1 = all.Max(p => Vector3.Dot(p, across)), z0 = all.Min(p => Vector3.Dot(p, along)), z1 = all.Max(p => Vector3.Dot(p, along));
            middle = across * (x0 + x1) / 2 + along * (z0 + z1) / 2; half = (x1 - x0) / 2; Duckling.Viewer = 180 - turn * Mathf.Rad2Deg; welcome.Meet(meetGran, heart, Duckling.Viewer);
        }
        // for the Tour: everybody who must not stick in a wall
        public IEnumerable<Transform> Folk { get { yield return you.T; foreach (var k in kids) yield return k.T; if (Pram) yield return Pram; if (welcome.HasGran && ended && now.Status == Status.Win && after > 1.2f) yield return welcome.Gran; } }
        public bool Gran(out Vector3 top) { bool on = welcome.HasGran && ended && now.Status == Status.Win && after > 1 && after < 2.8f; top = on ? welcome.GranTop : default; return on; }
        // what to name in the first steps: the pram, or else the nearest thing that can be pushed
        public bool Thing(out Vector3 top) { var o = Pram; if (!o && things.Count > 0) o = things.OrderBy(k => (k.position - you.T.position).sqrMagnitude).First(); top = o ? o.position + Vector3.up * 1.05f : default; return o; }
        public bool ThingInFront => Thing(out var top) && you.T.position.z - top.z > .5f && you.T.position.z - top.z < 1.8f && Mathf.Abs(you.T.position.x - top.x) < 1.2f;
        public Vector3 YouFeet => you.T.position + new Vector3(0, 0, -.62f);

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
        CarView NewCar(int lane, float at, int seed) { var v = new CarView { T = Models.Make(world, "car-" + new[] { "taxi", "sedan", "truck", "mini" }[seed % 4] + seed * 7 % 3), Lane = lane, From = at, To = at, Start = at, Show = at, Seed = seed }; return v; }

        // show a state at once: a new game, or after undo
        public void Snap(GameState s)
        {
            foreach (var c in cars.Values.Concat(gone)) Destroy(c.T.gameObject); cars.Clear(); gone.Clear(); foreach (var b in bits) Destroy(b.T.gameObject); bits.Clear();
            foreach (var k in CarsOf(s)) cars[k.Key] = NewCar(k.Value.lane, k.Value.at, k.Value.seed);
            was = now = s; t = 1; bump = 1; after = 0; ended = met = false; slip = Vector3.zero; shake = 0; Duckling.Viewer = 180; welcome.Hide(); street.Cables.SetActive(true);
            face = s.Steps == 0 ? 180 : Yaw(s.Facing); you.Snap(face); foreach (var d in kids) d.Snap(180);
            for (int i = 0; i < things.Count; i++) things[i].rotation = Quaternion.Euler(0, L.Pushables[i].Kind == Kind.Stroller ? Yaw(Dir > 0 ? Move.Right : Move.Left) : 180, 0);
            Marks(); Place(0);
        }

        public void Play(GameState from, GameState to)
        {
            slip = you.T.localPosition - On(from.Player); slip.y = 0; // a quick thumb: go on from where you are, no jump
            Settle(); was = from; now = to; t = 0; rest = 0; met = false; if (from.Player != to.Player) face = Yaw(to.Facing); after = 0; ended = false;
            foreach (var v in to.Cars) { string id = "c" + v.Id, g = "g" + v.Lane + ":" + from.Tick; if (!cars.ContainsKey(id) && cars.TryGetValue(g, out var c)) { cars.Remove(g); cars[id] = c; seeds[v.Id] = c.Seed; } }
            var next = CarsOf(to);
            foreach (var k in next) { if (!cars.TryGetValue(k.Key, out var c)) cars[k.Key] = c = NewCar(k.Value.lane, k.Value.at - L.Lanes[k.Value.lane].Speed, k.Value.seed); c.To = k.Value.at; if (c.To > c.From) { c.Moved = 0; c.Start = c.Show; } }
            foreach (var k in cars.Keys.Where(k => !next.ContainsKey(k)).ToList()) { var c = cars[k]; cars.Remove(k); if (k[0] == 'g') { Destroy(c.T.gameObject); continue; } c.From = c.To = c.Show; c.Speed = L.Lanes[c.Lane].Speed / StepTime * .8f; gone.Add(c); }
            if (to.Pushed >= 0) { var d = Rules.Delta(to.Facing); if (L.Pushables[to.Pushed].Kind == Kind.Stroller) { Burst(Bang.Heart, On(to.Pushables[to.Pushed].At) + Vector3.up * .95f, 2); you.Glad = .7f; } Burst(Bang.Dust, On(from.Pushables[to.Pushed].At) - (At(d.X, d.Y) - At(0, 0)) * .4f + Vector3.up * .06f, 5); }
            if (to.Pushed >= 0 && L.Pushables[to.Pushed].Kind == Kind.Stroller) things[to.Pushed].rotation = Quaternion.Euler(0, Yaw(to.Facing), 0);
            if (to.Status == Status.Crash && Gentle(to)) Brake(to); if (to.Status == Status.Play) Shave(); else Passed = 0;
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
        // you wave to whoever is playing: when you have just arrived, and when somebody taps you
        public bool Waving => you.Glad > .75f;
        public Transform You => you.T;
        public void Greet() { if (now.Status != Status.Play || Risk) return; you.Glad = 1.9f; foreach (var d in kids) d.Glad = 1.9f; Burst(Bang.Heart, you.T.position + Vector3.up * 1.35f, 3); }
        public void Bump(Move way) { Settle(); bump = 0; bumpWay = way; rest = 0; face = Yaw(way); }
        public void Settle() { t = 1; bump = 1; foreach (var c in cars.Values) c.From = c.To; Place(0); }
        public bool Moving => t < 1;

        void Marks()
        {
            foreach (Transform m in marks) Destroy(m.gameObject);
            if (now.Status == Status.Win) return;
            var red = danger = Rules.Danger(L, now, 2);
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

        // ---- cars are clay: they go one cell at a time, stretch as they set off and settle with a nod. The way itself is smooth ----
        const float Roll = .25f;
        static float Go(float k) { k = Mathf.Clamp01(k); float q = k - 1; return 1 + 1.7f * q * q * q + .7f * q * q; }
        static void Clay(CarView c, Vector3 at, float yaw, float k)
        {
            float go = k < 1 ? Mathf.Sin(Mathf.Max(0, k) * Mathf.PI) : 0, nod = k < 1 ? -Mathf.Sin(k * Mathf.PI * 2) * 3 : 0, tall = 1 - go * .06f + Mathf.Sin(Time.time * 5 + c.Seed) * .006f, wide = 1 / Mathf.Sqrt(tall);
            c.T.localPosition = at + Vector3.up * (Mathf.Abs(Mathf.Sin(Time.time * 9 + c.Seed * 2)) * .01f); c.T.localRotation = Quaternion.Euler(nod, yaw, 0); c.T.localScale = new Vector3(wide, tall, wide * (1 + go * .04f));
        }

        // ---- what there is to hear ----
        public bool Risk { get; private set; } // the next car would hit you
        public int Passed { get; private set; } // a car shaved past you: 1 to the right on the screen or up, -1 the other way
        public float Train { get; private set; } = 60;
        public bool OnRoad(Cell c) => Floor(c) == 0;
        public Vector3 Place(Cell c) => On(c);
        // the car closest to you, after the last move
        public bool Nearest(bool moving, out float far, out Vector3 at) { far = 99; at = On(now.Player); var me = at; foreach (var c in cars.Values) { if (moving && c.To <= c.From) continue; var p = LanePos(L.Lanes[c.Lane], c.To, out _); p.y = me.y; if ((p - me).magnitude < far) { far = (p - me).magnitude; at = p; } } return far < 99; }
        void Shave()
        {
            Passed = 0; var me = On(now.Player); foreach (var c in cars.Values.Concat(gone)) for (float i = c.From; i < c.To; i++)
            {
                var p = LanePos(L.Lanes[c.Lane], i + .5f, out float yaw); if (Mathf.Abs(Mathf.Abs(p.x - me.x) - 1) > .1f || Mathf.Abs(p.z - me.z) > .6f || !OnRoad(new Cell(now.Player.X, now.Player.Y + Dir * (p.x > me.x ? 1 : -1)))) continue;
                Passed = Mathf.Cos(yaw * Mathf.Deg2Rad) + Mathf.Sin(yaw * Mathf.Deg2Rad) > 0 ? 1 : -1; you.Scare = -.09f; shake = Mathf.Max(shake, .03f);
            }
        }

        void Place(float dt)
        {
            float c01 = Mathf.Clamp01(t), k = 1 - Mathf.Pow(1 - c01, 3), won = ended && now.Status == Status.Win ? Mathf.Max(after, .001f) : -1, hit = ended && now.Status == Status.Crash ? after : -1; bool play = now.Status == Status.Play, still = t >= 1 && bump >= 1;
            float away = won > 0 ? won * won * 3 : 0; // the street empties while you say hello
            foreach (var c in cars.Values)
            {
                c.Moved += dt; float q = c.Moved / Roll; c.Show = Mathf.LerpUnclamped(c.Start, c.To, Go(q)) + away; Clay(c, LanePos(L.Lanes[c.Lane], c.Show, out float turned), turned, q); if (away > 0) c.T.gameObject.SetActive(c.Show < L.Lanes[c.Lane].Cells.Length + Beyond - 2);
            }
            slip *= Mathf.Exp(-dt * 16);
            rest = still ? rest + dt : 0; bool bored = rest > 4.5f && play; bool red(Cell c) => still && play && danger.TryGetValue(c, out int n) && n == 1;
            bool risk = red(now.Player) || pram >= 0 && red(now.Pushables[pram].At) || now.Kids.Any(red); Risk = risk && still && play;
            var ahead = Rules.Delta(now.Facing); bool hold = now.Steps > 0 && pram >= 0 && now.Pushables[pram].At == now.Player + ahead;
            Vector3 at = Vector3.Lerp(On(was.Player), On(now.Player), k) + slip; if (bump < 1) { var d = Rules.Delta(bumpWay); at += (At(d.X, d.Y) - At(0, 0)) * (Mathf.Sin(bump * Mathf.PI) * .13f); } if (won > 0) at = Vector3.Lerp(at, meetYou, Mathf.SmoothStep(0, 1, won * 3));
            spin += dt; float yawNow = won > 0 ? Duckling.Viewer + (spin < 2.4f ? Mathf.SmoothStep(0, 360, spin / 2.4f) : 0) : bored || now.Steps == 0 && still && rest > 0 && bump >= 1 && face == 180 ? 180 : face, look = still && play && !bored && now.Steps > 0 ? Traffic(at, you.Face, out _) : 0;
            bool gentle = Gentle(now);
            you.Pose(new Duckling.Act { At = at, Yaw = yawNow, LookAt = look, Step = t, Won = won, Hit = hit, Dt = dt, Moved = was.Player != now.Player, Pushing = now.Pushed >= 0, Hold = hold, Risk = risk && still || hit >= 0 && gentle, Bored = bored });
            ring.gameObject.SetActive(won <= 0 && hit < 0); ring.localPosition = at + Vector3.up * .028f;
            var front = at; for (int i = 0; i < kids.Count; i++)
            {
                var p = Vector3.Lerp(On(was.Kids[i]), On(now.Kids[i]), k); var to = front - p; float yaw = won > 0 ? Duckling.Viewer : bored || now.Steps == 0 && still ? 180 : to.sqrMagnitude > .01f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : kids[i].Face;
                kids[i].Pose(new Duckling.Act { At = p, Yaw = yaw, Step = t, Won = won, Hit = hit, Dt = dt, Moved = was.Kids[i] != now.Kids[i], Risk = red(now.Kids[i]) || hit >= 0 && gentle, Bored = bored, HoldsRope = true });
                ropes[i].gameObject.SetActive(won <= 0); Vector3 a = kids[i].T.localPosition + Vector3.up * .3f, b = (i == 0 ? you.T : kids[i - 1].T).localPosition + Vector3.up * (i == 0 ? .42f : .3f); ropes[i].localPosition = a; if ((b - a).sqrMagnitude > .001f) ropes[i].localRotation = Quaternion.LookRotation(b - a); ropes[i].localScale = new Vector3(1, 1, (b - a).magnitude); front = p;
            }
            float back = 1 + 2.6f * Mathf.Pow(c01 - 1, 3) + 1.6f * Mathf.Pow(c01 - 1, 2);
            for (int i = 0; i < things.Count; i++)
            {
                bool on = now.Pushed == i && t < 1; Vector3 a = On(was.Pushables[i].At), b = On(now.Pushables[i].At), p = Vector3.LerpUnclamped(a, b, on ? back : 1); p.y = Mathf.Lerp(a.y, b.y, on ? c01 * 1.3f : 1);
                if (on) p += slip;
                if (still && play && Mathf.Abs(now.Pushables[i].At.X - now.Player.X) + Mathf.Abs(now.Pushables[i].At.Y - now.Player.Y) == 1) p.y += Mathf.Abs(Mathf.Sin(Time.time * 5)) * .045f; // next to you: it can be pushed
                things[i].localPosition = p; things[i].GetChild(0).localRotation = Quaternion.Euler(on ? Mathf.Sin(c01 * Mathf.PI * 3) * (1 - c01) * 7 : 0, 0, 0);
                if (i != pram || !baby) continue; if (won > 0) things[i].localRotation = Quaternion.Euler(9 * Mathf.Clamp01(won * 3), 0, 0) * Quaternion.Euler(0, Mathf.LerpAngle(Yaw(now.Facing), Duckling.Viewer, Mathf.SmoothStep(0, 1, won * 3)), 0);
                baby.localPosition = cot + Vector3.up * (Mathf.Sin(Time.time * 2.2f) * .012f + (won > 0 ? Mathf.Abs(Mathf.Sin(won * 8)) * .06f : 0)); baby.localRotation = Quaternion.Euler(on ? -Mathf.Sin(Mathf.PI * c01) * 18 : 0, 0, 0); // thrown back by a push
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
            if (L == null) return; float dt = Time.deltaTime; Train = (Time.time * 7 + 40) % 90 - 45; street.Train.localPosition = new Vector3(Train, street.Train.localPosition.y, street.Train.localPosition.z);
            if (t < 1) { t += dt / StepTime; if (t >= 1) foreach (var c in cars.Values) c.From = c.To; } if (bump < 1) bump += dt / .18f;
            Place(dt); critters.Move(dt, you.T.localPosition, cars.Values.Where(c => c.T.gameObject.activeSelf).Select(c => c.T.localPosition));
            for (int i = gone.Count - 1; i >= 0; i--) { var c = gone[i]; c.From += c.Speed * dt; if (c.From > L.Lanes[c.Lane].Cells.Length + Beyond - 2) { Destroy(c.T.gameObject); gone.RemoveAt(i); continue; } Clay(c, LanePos(L.Lanes[c.Lane], c.From, out float yaw), yaw, 1); }
            if (t >= 1 && now.Status != Status.Play) { if (!ended) { ended = true; if (now.Status == Status.Crash) { shake = .16f; if (!Gentle(now)) Burst(Bang.Star, (now.Hit == Hit.Stroller && Pram ? Pram : you.T).position + Vector3.up * .6f, 14); } else { Meet(); party = 0; } }
                after += dt; if (now.Status == Status.Win && (party == 0 && after > .55f || party == 1 && after > 1.5f)) { party++; foreach (float s in new[] { -.55f, .55f }) Burst(Bang.Paper, welcome.Door + new Vector3(doorSide == 0 ? s : 0, .5f, doorSide == 0 ? -.3f : s), 22); }
            }
            for (int i = bits.Count - 1; i >= 0; i--) { var b = bits[i]; b.Life -= dt; if (b.Life < 0) { Destroy(b.T.gameObject); bits.RemoveAt(i); continue; } b.V.y = Mathf.Max(b.V.y - b.Pull * dt, b.Fall); var q = b.T.localPosition + b.V * dt; q.y = Mathf.Max(q.y, .04f); b.T.localPosition = q; b.T.localScale = Vector3.one * Mathf.Clamp01(b.Life / .2f); b.T.Rotate(b.Spin * dt); }
        }

        enum Bang { Paper, Star, Dust, Heart } int party;
        static readonly Color[][] Colors = { new[] { Models.You, Models.Cream, Models.Hex("d98a6a"), Models.Goal, Models.Push }, new[] { Models.Hex("ffd25a"), Color.white, Models.Hex("ff8a5c") }, new[] { Models.Hex("d8cfbb"), Models.Hex("c4bba8") }, new[] { Models.Hex("ff9fa6"), Models.Hex("ffc4bd") } };
        readonly Dictionary<int, Transform> scraps = new Dictionary<int, Transform>();
        void Burst(Bang kind, Vector3 at, int n)
        {
            var c = Colors[(int)kind]; for (int i = 0; i < n; i++)
            {
                float a = Random.value * 6.28f, s = kind == Bang.Dust ? .7f : .6f + Random.value * 1.4f; var key = (int)kind * 10 + i % c.Length; if (!scraps.TryGetValue(key, out var one)) { one = scraps[key] = kind == Bang.Heart ? new Models.Kit().Ball(c[i % c.Length], Vector3.zero, new Vector3(.1f, .09f, .045f), .25f, d => new Vector3(d.x, d.y + Mathf.Abs(d.x) * .75f - .3f, d.z), 18, 12).Build(transform, "heart", "Moving", false, true) : new Models.Kit().Box(c[i % c.Length], Vector3.zero, kind == Bang.Paper ? new Vector3(.1f, .02f, .07f) : Vector3.one * (kind == Bang.Dust ? .07f : .1f)).Build(transform, "bit", "Moving", kind != Bang.Dust, true); one.gameObject.SetActive(false); }
                one.gameObject.SetActive(false); var o = Instantiate(one, world); o.gameObject.SetActive(true); o.localPosition = at;
                if (kind == Bang.Heart) { o.localPosition += new Vector3((i - (n - 1) / 2f) * .24f, i % 2 * .1f, 0); bits.Add(new Bit { T = o, V = new Vector3((i - (n - 1) / 2f) * .25f, .75f + i % 2 * .2f, 0), Life = 1.05f + i * .12f, Fall = -9 }); continue; }
                bits.Add(new Bit { T = o, V = new Vector3(Mathf.Cos(a) * s, kind == Bang.Dust ? .7f : 3 + Random.value * 2, Mathf.Sin(a) * s), Spin = Random.insideUnitSphere * 500, Life = kind == Bang.Paper ? 2 + Random.value : kind == Bang.Star ? .8f : .4f, Pull = kind == Bang.Paper ? 5 : kind == Bang.Star ? 8 : 1, Fall = kind == Bang.Paper ? -.9f : -9 });
            }
        }

        // ---- camera: low behind you, as if you looked at a small model. It goes along when you walk. Same numbers as fit() and camGoal() in game/template3d.html ----
        struct Shot { public Vector2 Look; public float D, Pitch, Tilt, Turn, Hy, R; }
        const float Ball = 24, Lens = 40, Close = .9f; // the size of the ball; how much nearer than on the web page
        Shot goalShot, shot; float off, shake; bool atHome;
        // the street is drawn on a ball that rolls along under the camera (see Bend in Art.hlsl): from the flat street to the picture, and back
        static Vector3 Wrap(Vector3 p, Shot s) { var c = s.Look; float R = s.R; var q = new Vector2(p.x, p.z) - c; float d = Mathf.Max(q.magnitude, 1e-4f), a = d / R, r = R + p.y; q /= d; return new Vector3(c.x + q.x * r * Mathf.Sin(a), r * Mathf.Cos(a) - R, c.y + q.y * r * Mathf.Sin(a)); }
        static Vector3 Unwrap(Vector3 p, Shot s) { var c = s.Look; float R = s.R; var v = new Vector3(p.x - c.x, p.y + R, p.z - c.y); float r = v.magnitude, a = Mathf.Acos(Mathf.Clamp(v.y / r, -1, 1)); var q = new Vector2(v.x, v.z).normalized * (a * R); return new Vector3(c.x + q.x, r - R, c.y + q.y); }
        public Vector3 Wrap(Vector3 p) => Wrap(p, shot);

        static Vector3 Eye(Shot s) { float c = Mathf.Cos(s.Pitch) * s.D; return new Vector3(s.Look.x + Mathf.Sin(s.Turn) * c, Mathf.Sin(s.Pitch) * s.D, s.Look.y - Mathf.Cos(s.Turn) * c); }
        static void Pose(Camera cam, Shot s) { var e = Eye(s); cam.fieldOfView = Lens; cam.transform.SetPositionAndRotation(e, Quaternion.LookRotation(new Vector3(s.Look.x, 0, s.Look.y) - e) * Quaternion.Euler(s.Tilt, 0, 0)); }
        static float Height(Camera cam, Shot s, Vector3 p) { Pose(cam, s); return cam.WorldToViewportPoint(Wrap(p, s)).y; }
        static float Horizon(Camera cam, Shot s) { float y = 0; for (float d = 4; d < 40; d += .5f) y = Mathf.Max(y, Height(cam, s, new Vector3(s.Look.x, 0, s.Look.y + d))); return y; }
        Vector2 LookFor(Vector3 p) => new Vector2(p.x * .46f, p.z * .55f + off);

        // bottom: how much of the screen the buttons or a card cover
        public void Frame(Camera cam, float bottom, bool now_ = false)
        {
            Vector3 keepP = cam.transform.position; Quaternion keepR = cam.transform.rotation; atHome = false; var me = On(now.Player); off = 0;
            float tan = Mathf.Tan(Lens * Mathf.Deg2Rad / 2), need = Mathf.Clamp(L.H + (L.H < 6 ? -.15f : .45f), 5.2f, 9);
            if (L.W <= 8 && (goal.Y == 0 || goal.Y == L.H - 1)) need += .8f; // the short levels of the path: a home at the side of the street must be in the picture
            goalShot = new Shot { R = Ball, D = Mathf.Clamp(need / (2 * tan * cam.aspect), 13, 26) * 1.13f * Close, Pitch = Mathf.Lerp(.76f, .88f, (L.H - 7) / 2f) - .07f, Turn = -side * .12f };
            // look down until the sky takes the top fifth
            while (goalShot.Tilt < 16 && Horizon(cam, goalShot) > .8f) goalShot.Tilt += .5f; goalShot.Hy = Horizon(cam, goalShot);
            if (bottom > .3f) for (off = 5; off > -9; off -= .1f) { goalShot.Look = LookFor(me); if (Height(cam, goalShot, me) > bottom + .13f) break; }
            else
            {
                // the nearest place you can walk to stays above the buttons
                // both when you stand there and when you stand one step before it
                var walk = new List<Vector3>(); for (int x = 0; x < L.W; x++) for (int y = 0; y < L.H; y++) if ("#HP".IndexOf(L.Tiles[x, y]) < 0) walk.Add(At(x, y)); float near = walk.Min(p => p.z); walk.RemoveAll(p => p.z > near + .1f);
                for (off = -2; off < 7; off += .1f) { goalShot.Look = LookFor(new Vector3(0, 0, near)); if (Height(cam, goalShot, new Vector3(0, 0, near)) < bottom + .07f) break; goalShot.Look = LookFor(new Vector3(0, 0, near + 1)); if (walk.Min(p => Height(cam, goalShot, p)) < bottom + .035f) break; }
            }
            goalShot.Look = LookFor(me); cam.transform.SetPositionAndRotation(keepP, keepR); if (now_ || shot.D == 0) shot = goalShot;
        }
        // you made it: come close, down to where the family stands
        public void FrameHome(Camera cam, float bottom, float top)
        {
            Vector3 keepP = cam.transform.position; Quaternion keepR = cam.transform.rotation; street.Cables.SetActive(false); atHome = true; Meet(); var me = middle;
            goalShot = new Shot { R = Ball, D = Mathf.Clamp((half + .85f) / (Mathf.Tan(Lens * Mathf.Deg2Rad / 2) * cam.aspect), 9.5f, 17), Pitch = .6f, Turn = turn, Look = new Vector2(me.x, me.z), Tilt = -5 };
            while (goalShot.Tilt < 18 && Height(cam, goalShot, me + Vector3.up * .55f) < (bottom + top) / 2) goalShot.Tilt += .5f;
            goalShot.Hy = Horizon(cam, goalShot); cam.transform.SetPositionAndRotation(keepP, keepR);
        }
        // fall: 1 high in the air under the clouds, 0 behind you in the street; grow: how far the street has popped up
        public void MoveCamera(Camera cam, float fall = 0, float grow = 99)
        {
            if (L == null) return;
            if (!atHome) goalShot.Look = LookFor(On(now.Player)); float k = 1 - Mathf.Exp(-Time.deltaTime * (atHome ? 4 : 5.5f)); shake = Mathf.Max(0, shake - Time.deltaTime * .4f);
            shot.Look = Vector2.Lerp(shot.Look, goalShot.Look, k); shot.D = Mathf.Lerp(shot.D, goalShot.D, k); shot.Pitch = Mathf.Lerp(shot.Pitch, goalShot.Pitch, k); shot.Tilt = Mathf.Lerp(shot.Tilt, goalShot.Tilt, k); shot.Turn = Mathf.Lerp(shot.Turn, goalShot.Turn, k); shot.Hy = Mathf.Lerp(shot.Hy, goalShot.Hy, k); shot.R = 1 / Mathf.Lerp(1 / shot.R, 1 / goalShot.R, k * .6f);
            var s = shot; if (fall > 0) { s.D *= Mathf.Pow(3.4f, fall); s.Pitch = Mathf.Lerp(s.Pitch, 1.12f, fall); s.Turn += fall * .5f; s.Tilt *= 1 - fall; s.R *= 1 + 9 * fall * fall; s.Hy = Mathf.Lerp(s.Hy, 1.2f, Mathf.Clamp01(fall * 4)); }
            cam.farClipPlane = 90 + fall * 70; cam.ResetProjectionMatrix(); Pose(cam, s); cam.transform.position += new Vector3(Mathf.Sin(Time.time * 71), Mathf.Sin(Time.time * 93), 0) * shake;
            Shader.SetGlobalVector("_Ball", new Vector4(s.Look.x, s.Look.y, s.R, 0)); Shader.SetGlobalFloat("_Hy", s.Hy); Shader.SetGlobalFloat("_Focus", s.D); Shader.SetGlobalFloat("_Fog", 1 - fall); Shader.SetGlobalFloat("_Grow", grow); Shader.SetGlobalVector("_Hero", you.T.position);
            cam.cullingMatrix = Matrix4x4.Perspective(75, Mathf.Max(1, cam.aspect * 1.6f), .3f, cam.farClipPlane) * cam.worldToCameraMatrix; // the ball brings things into view that would be outside it on a flat street
        }
        // for the Tour: does a house stand between the family and the camera?
        public bool Veiled()
        {
            var eye = Eye(goalShot); var all = new List<Vector3> { meetYou, Pram ? Pram.position : meetYou }; if (welcome.HasGran) all.Add(meetGran);
            return all.Any(p => { var a = Wrap(p + Vector3.up * .55f, goalShot); for (int i = 1; i < 60; i++) { var u = Unwrap(Vector3.Lerp(a, eye, i / 60f * .7f), goalShot); if (houses.Any(b => b.Contains(u))) return true; } return false; });
        }
        // for the Tour: cells within three steps of you that a house hides from the camera
        public List<Cell> Hidden()
        {
            var o = new List<Cell>(); var s = goalShot; s.Look = LookFor(On(now.Player)); var eye = Eye(s);
            for (int x = 0; x < L.W; x++) for (int y = 0; y < L.H; y++)
            {
                var c = new Cell(x, y); if ("#H".IndexOf(L.Tiles[x, y]) >= 0 || Mathf.Abs(x - now.Player.X) + Mathf.Abs(y - now.Player.Y) > 3) continue; var p = Wrap(On(c) + Vector3.up * .15f, s);
                for (int i = 1; i < 60; i++) { var u = Unwrap(Vector3.Lerp(p, eye, i / 60f * .4f), s); if (houses.Any(b => b.Contains(u))) { o.Add(c); break; } }
            }
            return o;
        }
    }
}
