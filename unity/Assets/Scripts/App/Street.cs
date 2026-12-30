using System.Collections.Generic;
using System.Linq;
using RoadLife.Core;
using UnityEngine;

namespace RoadLife.App
{
    // Everything around the game that never moves: road, pavement, shops, poles and the town behind. The side with the way home gets the tall shops,
    // the other side is kept low (roofs, yards, vegetable plots) so that you can look in over it.
    public class Street
    {
        const int Beyond = 20, Behind = 9; const float SW = Board.Pavement;
        readonly Level L; readonly Transform world; readonly List<Bounds> houses; readonly float side, begin, end; readonly Models.Kit floor = new Models.Kit(), small = new Models.Kit(); readonly Board board;
        public const float Back = .26f; // the house fronts stand this far behind the edge of the pavement, so that no hood brushes an awning
        static Color C(string h) => Models.Hex(h);
        static float Hash(float a, float b) { float v = Mathf.Sin(a * 127.1f + b * 311.7f) * 43758.5453f; return v - Mathf.Floor(v); }
        static T Pick<T>(T[] a, float h) => a[Mathf.Min(a.Length - 1, (int)(h * a.Length))];
        static bool Road(char c) => c == 'r' || c == 'Z' || c == 'I';

        enum Row { Wall, Walk, Road, Median }
        readonly Row[] rows;
        int MapX(int i) => board.Dir > 0 ? i : L.W - 1 - i; // i counts up the screen, from 0 at the start of the map
        float Z(int i) => i - (L.W - 1) / 2f;
        float X(int y) => board.At(0, y).x;
        float Bridge => end + 8.5f; // a raised railway crosses the street, just past the crossing
        bool Crossing(float z) => new[] { begin - 6, end + 5, end + 18 }.Any(c => Mathf.Abs(z - c) < 1.5f);

        public Street(Board board, Transform world, float side, List<Bounds> houses, List<(Transform red, Transform green, char axis)> lamps)
        {
            this.board = board; this.world = world; this.side = side; this.houses = houses; L = board.L; end = (L.W - 1) / 2f; begin = -end; rows = Enumerable.Range(0, L.H).Select(Kind).ToArray();
            for (int i = -Behind; i < L.W + Beyond; i++) for (int y = 0; y < L.H; y++) Tile(i, y);
            // each side of the street stands on the outer edge of the map
            foreach (int y in new[] { 0, L.H - 1 }) Houses(y, X(y) < 0 ? -1 : 1);
            Cat = Stand("cat", new Vector3(side * (L.H / 2f - 1.4f), SW, end + 1.3f), side > 0 ? 205 : 155); Poles(); Paint(); Town(); Rails(); floor.Build(world, "ground", "Ground"); small.Build(world, "small things");
            foreach (var g in L.Data.signals ?? new SignalData[0])
            {
                var p = Models.Make(world, "signal", false); p.localPosition = board.At(g.x, g.y) + new Vector3(.3f, SW, 0); var red = Models.Make(p, "red"); red.localPosition = new Vector3(0, 1.56f, -.09f); var green = Models.Make(p, "green"); green.localPosition = new Vector3(0, 1.32f, -.09f);
                lamps.Add((red, green, g.axis == "h" ? 'h' : 'v'));
            }
        }

        Row Kind(int y)
        {
            int n(string t) => Enumerable.Range(0, L.W).Count(x => t.IndexOf(L.Tiles[x, y]) >= 0);
            return n("rZI") * 2 > L.W ? Row.Road : n("H") * 2 > L.W ? Row.Median : n("#PGr") == L.W ? Row.Wall : Row.Walk;
        }

        void Tile(int i, int y)
        {
            int x = MapX(i); bool inside = x >= 0 && x < L.W, edge = y == 0 || y == L.H - 1; float px = X(y), z = Z(i), s = px < 0 ? -1 : 1; char t = inside ? L.Tiles[x, y] : rows[y] == Row.Road ? 'r' : rows[y] == Row.Median ? 'H' : rows[y] == Row.Wall ? '#' : '.'; var at = new Vector3(px, 0, z);
            if (!inside && Crossing(z)) { floor.Box(C("76736c"), at + Vector3.down * .05f, new Vector3(1.002f, .1f, 1.002f), 1); return; }
            if (Road(t))
            {
                floor.Box(C(Hash(x, y) > .5f ? "76736c" : "74716a"), at + Vector3.down * .05f, new Vector3(1.002f, .1f, 1.002f), 1);
                bool zebra = t == 'Z' || !inside && (Crossing(z - 1) || Crossing(z + 1));
                if (zebra) for (int b = 0; b < 4; b++) floor.Box(C("dedacb"), at + new Vector3(-.375f + b * .25f, .005f, 0), new Vector3(.13f, .012f, .94f), 1);
                else if (rows[y] == Row.Road && y + 1 < L.H && rows[y + 1] == Row.Road && (x & 1) != 0) floor.Box(C("d9d5c6"), new Vector3((px + X(y + 1)) / 2, .005f, z), new Vector3(.07f, .012f, .6f), 1);
                if (edge && inside) for (int e = 1; e < 6; e++) floor.Box(C("76736c"), at + new Vector3(s * e, -.05f, 0), new Vector3(1.002f, .1f, 1.002f), 1); // a side street
                return;
            }
            if (rows[y] == Row.Median)
            {
                bool way = t == '.'; floor.Box(C(way ? "a09a90" : "8d8371"), at + Vector3.up * SW / 2, new Vector3(1, SW, 1), way ? .4f : .3f);
                if (!way) { string bush = "bush" + (x * 3 + y & 3); small.Add(bush, at + Vector3.up * SW, Hash(x, y) * 360, .95f); if (inside) { small.Flowers(bush, at + Vector3.up * SW, Hash(x, y) * 360, .95f, x * 3 + y); Bushes.Add(at); } } Kerb(i, y, at, inside); return;
            }
            if (rows[y] == Row.Wall && t == '#') { floor.Box(C("a09a90"), at + Vector3.up * (SW - .02f) / 2, new Vector3(1, SW - .02f, 1), .3f); foreach (int b in new[] { -1, 1 }) floor.Box(C("a8a196"), at + new Vector3(-s * (.5f - Back / 2), SW - .025f, b * .25f), new Vector3(Back + .02f, .05f, .488f), .4f); return; }
            // pavement: four slabs to a cell
            floor.Box(C("a09a90"), at + Vector3.up * (SW - .02f) / 2, new Vector3(1, SW - .02f, 1), .4f);
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) floor.Box(C(Pick(new[] { "b3aca1", "aba59b", "b9b2a7" }, Hash(x * 2 + a, y * 2 + b))), at + new Vector3(a * .25f, SW - .025f, b * .25f), new Vector3(.488f, .05f, .488f), .4f);
            if (t == 'P') { floor.Box(C("8f8778"), at + Vector3.up * (SW + .005f), new Vector3(.86f, .02f, .86f), .2f); if (rows[y] == Row.Wall) Stand("nook", new Vector3(px + s * .5f, 0, z), -s * 90); }
            Kerb(i, y, at, inside);
            if (t == '^')
            {
                small.Box(C("bdb4a0"), at + Vector3.up * (SW + .1f), new Vector3(1, .2f, .66f));
                foreach (int e in new[] { -1, 1 }) small.Box(C("a89f8c"), at + new Vector3(0, SW + .05f, e * .41f), new Vector3(1, .1f, .17f)).Box(C("d9d5c6"), at + new Vector3(0, SW + .205f, e * .3f), new Vector3(1, .025f, .05f));
            }
            if (t == '#' || t == 'H') { string bed = "bed" + (x + y * 3 & 3); small.Add(bed, at + Vector3.up * SW).Flowers(bed, at + Vector3.up * SW, 0, 1, x * 5 + y * 3); if (inside) Bushes.Add(at); }
            if (!inside && Hash(x, y * 3) > .72f && (i < -1 || i > L.W + 1)) { var o = Models.Make(world, "scooter" + (int)(Hash(x, y) * 7.99f), false); o.localPosition = at + Vector3.up * SW; o.localRotation = Quaternion.Euler(0, s * 90 + (Hash(x, 5) - .5f) * 26, 0); }
        }
        void Kerb(int i, int y, Vector3 at, bool inside)
        {
            foreach (int d in new[] { -1, 1 })
            {
                int n = y + d; if (n < 0 || n >= L.H) continue; if (!(inside ? Road(L.Tiles[MapX(i), n]) : rows[n] == Row.Road)) continue;
                floor.Box(C("c9c2b0"), at + new Vector3(Mathf.Sign(X(n) - at.x) * .46f, SW / 2, 0), new Vector3(.1f, SW + .015f, .985f), .3f);
            }
        }
        Transform Stand(string model, Vector3 at, float yaw) { var o = Models.Make(world, model, false); o.localPosition = at; o.localRotation = Quaternion.Euler(0, yaw, 0); return o; }

        // neighbouring lots become one building of one to three cells
        void Houses(int y, int s)
        {
            float front = X(y) - s * (.5f - Back); string[] order = { "noodle", "house", "tools", "moto", "closed" }; int count = Mathf.Abs(L.Data.id) % 5, low = L.Data.id % 4;
            bool inside(int i) => i >= 0 && i < L.W; bool free(int i) => i < L.W + Beyond && !(inside(i) ? rows[y] != Row.Wall || L.Tiles[MapX(i), y] != '#' : Crossing(Z(i)) || Mathf.Abs(Z(i) - Bridge) < 1.2f);
            // a doorway or an empty shop front in this row must not be hidden by the building in front of it
            bool open(int i) => inside(i) && "PGr".IndexOf(L.Tiles[MapX(i), y]) >= 0; bool flat(int i) => i > -4 && i < L.W + 5 && s != side || open(i + 1) || open(i + 2) || open(i + 3);
            for (int i = -Behind; i < L.W + Beyond;)
            {
                if (!free(i)) { i++; continue; }
                int want = new[] { 2, 3, 2, 2, 1, 3 }[(int)(Hash(i * 31 + y, L.Data.id) * 5.99f)], n = 1; bool f = flat(i); while (n < want && free(i + n) && flat(i + n) == f) n++;
                float z = Z(i) + (n - 1) / 2f, h; string name; float r = Hash(i + 40, y + L.Data.id);
                if (f) { low = (low + 1 + (int)(r * 2.99f)) % 4; name = low == 0 ? $"low-roof{(n > 1 ? (int)(r * 4.99f) : 3 + (int)(r * 1.99f))}-{n}" : $"low-{new[] { "", "plot", "tin", "yard" }[low]}-{n}"; h = .5f; }
                else { int tall = r < .5f ? 0 : 1; string kind = n < 2 ? (r < .4f ? "house" : "closed") : order[count++ % 5]; name = $"shop-{kind}-{n}-{tall}"; h = tall == 0 ? 2 : 2.76f; }
                // a head leans back up the street: the shop behind a doorway leaves some room for it
                float gap = open(i - 1) ? .36f : 0; z += gap / 2; Stand(name, new Vector3(front, 0, z), -s * 90).localScale = new Vector3((n - gap) / n, 1, 1); houses.Add(new Bounds(new Vector3(front + s * 1, h / 2, z), new Vector3(1.6f, h, n - gap))); i += n;
            }
        }

        // poles stand in the line of house fronts, with cables along the street
        public GameObject Cables { get; private set; }
        void Poles()
        {
            var cable = new Models.Kit();
            float x = side * (L.H / 2f - 1.02f); var zs = new[] { begin - 3.3f, end + 2.3f, end + 6.9f };
            foreach (float z in zs) Stand("pole", new Vector3(x, 0, z), side > 0 ? 180 : 0);
            for (int i = 0; i + 1 < zs.Length; i++) foreach (var (a, h, sag) in new[] { (-.09f, 3.1f, .22f), (.09f, 3.1f, .3f), (.04f, 2.82f, .2f) })
            {
                Vector3 p(float q) => new Vector3(x + a, h - sag * 4 * q * (1 - q) * Mathf.Min(2, (zs[i + 1] - zs[i]) / 7), Mathf.Lerp(zs[i], zs[i + 1], q));
                for (int j = 0; j < 9; j++) { Vector3 u = p(j / 9f), v = p((j + 1) / 9f); cable.Box(C("3b3834"), (u + v) / 2, new Vector3(.012f, .012f, (v - u).magnitude), 0, Quaternion.LookRotation(v - u)); }
            }
            Cables = cable.Build(world, "cables").gameObject;
        }
        void Paint()
        {
            var roads = Enumerable.Range(0, L.H).Where(y => rows[y] == Row.Road).ToList(); if (roads.Count == 0) return;
            // written for whoever drives there
            foreach (int y in roads) { var lane = L.Lanes.FirstOrDefault(l => l.Cells[0].Y == y && l.Cells[1].Y == y); bool away = lane == null || board.At(lane.Cells[1].X, y).z > board.At(lane.Cells[0].X, y).z; foreach (float z in new[] { end + 1.7f, begin - 2.6f }) Stand("slow", new Vector3(X(y), .014f, z), away ? 180 : 0); }
            foreach (var (x, z) in new[] { (X(roads[0]) + .2f, end + 10), (X(roads[0]) - .15f, begin - 1.4f), (X(roads[roads.Count - 1]) + .1f, end + 3.2f) }) Stand("manhole", new Vector3(x, .006f, z), 0);
        }

        public Transform Cat { get; private set; } public readonly List<Vector3> Bushes = new List<Vector3>();
        public Transform Train { get; private set; }
        void Rails()
        {
            float half = L.H / 2f + .75f, z = Bridge; Color deck = C("b0aa9b"), wall = C("98917f"); var k = new Models.Kit();
            for (int i = -34; i <= 34; i++)
            {
                k.Box(deck, new Vector3(i, 2.35f, z), new Vector3(1.01f, .22f, 1.3f), -5); foreach (int s in new[] { -1, 1 }) k.Box(wall, new Vector3(i, 2.56f, z + s * .62f), new Vector3(1.01f, .22f, .07f), -5);
                if (Mathf.Abs(i) > half && i % 4 == 0) k.Box(wall, new Vector3(i, 1.15f, z), new Vector3(.34f, 2.3f, .5f), -5);
            }
            foreach (int s in new[] { -1, 1 }) k.Box(wall, new Vector3(s * half, 1.15f, z), new Vector3(.36f, 2.3f, .6f), -5); k.Build(world, "bridge");
            // three carriages of clay
            var t = new Models.Kit(); for (int i = 0; i < 12; i++)
            {
                bool gap = i % 4 == 3; float x = i - 5.5f; t.Box(C(gap ? "8d897d" : "ddd9cb"), new Vector3(x, .42f, 0), new Vector3(gap ? .9f : 1.01f, .62f, gap ? .7f : .86f)).Box(Models.Hex("6f8f86"), new Vector3(x, .24f, 0), new Vector3(1.01f, .09f, .88f)).Box(C("b9b5a8"), new Vector3(x, .75f, 0), new Vector3(gap ? .5f : 1.01f, .06f, .6f)); if (gap) continue;
                foreach (int s in new[] { -1, 1 }) foreach (float a in new[] { -.25f, .25f }) t.Box(C("4a5552"), new Vector3(x + a, .52f, s * .43f), new Vector3(.36f, .24f, .02f), -7);
            }
            Train = t.Build(world, "train", "Moving"); Train.localPosition = new Vector3(-60, 2.42f, z);
        }

        // the rest of the town: blocks of flats and trees behind the houses, on ground that is cut small enough to bend with the street
        void Town()
        {
            float w = L.H / 2f; for (float z = begin - Behind; z < end + Beyond + 4; z += 2) foreach (int s in new[] { -1, 1 }) for (int k = 0; k < 3; k++) floor.Box(C("9a9582"), new Vector3(s * (w + 3 + k * 6), -.12f, z), new Vector3(6, .1f, 2.01f), 2);
            foreach (float c in new[] { begin - 6, end + 5, end + 18 }) foreach (int s in new[] { -1, 1 }) floor.Box(C("76736c"), new Vector3(s * (w + 8), -.05f, c), new Vector3(16, .1f, 3), 1);
            for (float z = begin - Behind + 1; z < end + Beyond + 3; z += 2.1f) foreach (int s in new[] { -1, 1 }) for (int k = 0; k < 5; k++)
            {
                float r = Hash(z * 3.1f + k, s * 7 + L.Data.id), x = s * (w + 1.9f + k * 2.1f); if (Crossing(z) || Crossing(z - .8f) || Crossing(z + .8f) || Mathf.Abs(z - Bridge) < 1.7f) continue;
                if (r < .16f) { small.Add("town8", new Vector3(x, -.05f, z), r * 2000, 1.2f); continue; }
                float tall = (s == side ? 1.5f : .8f) + Hash(r * 99, 3) * 1.4f; small.Add("town" + (int)(Hash(r * 55, 2) * 3.99f), new Vector3(x, -.02f, z), (Hash(r, 4) - .5f) * 4, 1, tall, C(Pick(new[] { "ffffff", "f3ece0", "e6e6dc", "f0e0d0" }, Hash(r, 6))));
            }
        }
    }
}
