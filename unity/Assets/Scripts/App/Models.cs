using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RoadLife.App
{
    // The models of the street-corner look. They are made by game/tools/unity-models.js and read from Resources/Art/models.bytes.
    // Yellow = you, blue = can be pushed, red = will be hit, green = the way home; nothing else may use those colours loudly. Every model faces +z and stands on y = 0.
    public static class Models
    {
        public static readonly Color You = Hex("f4b90a"), Push = Hex("2f78c4"), Red = Hex("c9301c"), Goal = Hex("35835a"), Cream = Hex("f3ecdc"), Dark = Hex("2f2a24");
        public static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }

        // ---- the file ----
#pragma warning disable 0649
        [Serializable] class Part { public int count, tris; public bool wide; public float scale; public int[] at; }
        [Serializable] class Node { public string name; public int parent; public float x, y, z, sx, sy, sz; public Part solid, print; [NonSerialized] public Mesh SolidMesh, PrintMesh; [NonSerialized] public Vector3[] V, N; [NonSerialized] public List<Vector3> U; [NonSerialized] public Color32[] C; [NonSerialized] public int[] T; }
        [Serializable] class Model { public string name; public Node[] nodes; }
        [Serializable] class File { public Model[] models; }
#pragma warning restore 0649
        static Dictionary<string, Model> models; static byte[] data; static int start;
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        static Model Get(string name)
        {
            if (models == null)
            {
                data = Resources.Load<TextAsset>("Art/models").bytes; int n = BitConverter.ToInt32(data, 0); start = 4 + (n + 3) / 4 * 4;
                models = JsonUtility.FromJson<File>(System.Text.Encoding.UTF8.GetString(data, 4, n)).models.ToDictionary(m => m.name);
            }
            return models.TryGetValue(name, out var o) ? o : throw new Exception("no model " + name);
        }
        static T[] Read<T>(int at, int n, int size) { var a = new T[n]; Buffer.BlockCopy(data, start + at, a, 0, n * size); return a; }
        static Mesh Unpack(Part p, string name)
        {
            if (p == null || p.count == 0) return null;
            var pos = Read<short>(p.at[0], p.count * 3, 2); var nor = Read<sbyte>(p.at[1], p.count * 4, 1); var col = Read<byte>(p.at[2], p.count * 4, 1); var uv = Read<ushort>(p.at[3], p.count * 2, 2);
            var v = new Vector3[p.count]; var n = new Vector3[p.count]; var c = new Color32[p.count]; var u = new Vector3[p.count];
            bool clay = name.StartsWith("car-"); // cars are not lacquered but clay, with thumb marks
            for (int i = 0; i < p.count; i++)
            {
                v[i] = new Vector3(pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]) * p.scale; n[i] = new Vector3(nor[i * 4], nor[i * 4 + 1], nor[i * 4 + 2]) / 127f; c[i] = new Color32(col[i * 4], col[i * 4 + 1], col[i * 4 + 2], 255);
                int e = col[i * 4 + 3] - 128; if (e == -7 && clay) e = 0; u[i] = new Vector3(uv[i * 2] / 65535f, uv[i * 2 + 1] / 65535f, e < 0 ? e : e / 40f);
            }
            var m = new Mesh { name = name }; m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, u);
            if (p.wide) { m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; m.SetIndices(Read<int>(p.at[4], p.tris, 4), MeshTopology.Triangles, 0); } else m.SetIndices(Read<ushort>(p.at[4], p.tris, 2), MeshTopology.Triangles, 0);
            return m;
        }
        static Mesh SolidOf(Model m, Node n) { if (n.SolidMesh) return n.SolidMesh; var o = Unpack(n.solid, m.name); if (o && (m.name == "you" || m.name.StartsWith("kid") || n.name == "baby")) Cute(o, n.name); return n.SolidMesh = o; }
        // larger eyes with a second light in them, rounder cheeks
        static void Cute(Mesh m, string part)
        {
            var v = m.vertices; var c = m.colors32;
            void grow(Predicate<int> which, float s) { foreach (int q in new[] { -1, 1 }) { Vector3 lo = Vector3.one * 9, hi = -lo; for (int i = 0; i < v.Length; i++) if (v[i].x * q > 0 && which(i)) { lo = Vector3.Min(lo, v[i]); hi = Vector3.Max(hi, v[i]); } var o = (lo + hi) / 2; for (int i = 0; i < v.Length; i++) if (v[i].x * q > 0 && which(i)) v[i] = o + (v[i] - o) * s; } }
            if (part == "eyes") { grow(i => true, 1.3f); grow(i => c[i].r > 200, 1.45f); } else if (part == "head") { grow(i => c[i].r > 240 && Mathf.Abs(c[i].g - 156) < 8 && Mathf.Abs(c[i].b - 134) < 8, 1.35f); } else if (part == "baby") grow(i => c[i].r < 90 && c[i].g < 80 && v[i].z > .05f, 1.5f); else return; m.vertices = v; m.RecalculateBounds();
        }
        // the mouth when nothing is the matter: a small smile
        static Mesh smile; public static Mesh Smile(Mesh dot)
        {
            if (smile) return smile; smile = UnityEngine.Object.Instantiate(dot); var v = smile.vertices; for (int i = 0; i < v.Length; i++) { float x = v[i].x / .02f; v[i] = new Vector3(x * .036f, v[i].y * .36f * (1.15f - x * x * .5f) + x * x * .017f - .008f, v[i].z); } smile.vertices = v; smile.RecalculateBounds(); return smile;
        }
        static Mesh PrintOf(Model m, Node n) => n.PrintMesh ? n.PrintMesh : n.PrintMesh = Unpack(n.print, m.name + " lettering");

        // unpack everything while you look at the island, a little every frame, so that no street and no car has to wait for it
        public static System.Collections.IEnumerator Warm() { Get("you"); foreach (var m in models.Values) { foreach (var n in m.nodes) { SolidOf(m, n); PrintOf(m, n); } yield return null; } }

        // Street (houses), Moving (its texture stays on the object), Ground, Print (lettering), Mark1..6, Sky: made once by the editor (ProjectTools)
        public static Material Mat(string name) => mats.TryGetValue(name, out var m) && m ? m : mats[name] = Resources.Load<Material>("Art/" + name);

        // ---- putting them in the world ----
        public static Transform Group(Transform p, string name, Vector3 at = default) { var g = new GameObject(name).transform; g.SetParent(p, false); g.localPosition = at; return g; }
        static void Show(Transform t, Mesh mesh, Material mat, bool shadow = true)
        {
            if (!mesh) return; t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }
        public static Transform Make(Transform p, string name, bool moves = true, Dictionary<string, Transform> parts = null)
        {
            var m = Get(name); var g = Group(p, name); var ts = new List<Transform>();
            foreach (var n in m.nodes)
            {
                var t = Group(n.parent < 0 ? g : ts[n.parent], n.name, new Vector3(n.x, n.y, n.z)); t.localScale = new Vector3(n.sx, n.sy, n.sz); ts.Add(t); if (parts != null) parts[n.name] = t;
                Show(t, SolidOf(m, n), Mat(moves ? "Moving" : "Street")); if (n.print != null && n.print.count > 0) Show(Group(t, "lettering"), PrintOf(m, n), Mat("Print"), false);
            }
            return g;
        }

        // something painted flat on the ground, one cell large
        static Mesh quad;
        public static Transform Mark(Transform p, int kind, Vector3 at, float yaw = 0, float size = 1)
        {
            if (!quad) { quad = new Mesh { name = "mark" }; quad.SetVertices(new[] { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f), new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f) }); quad.SetUVs(0, new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }); quad.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0); }
            var t = Group(p, "mark" + kind, at); t.localRotation = Quaternion.Euler(0, yaw, 0); t.localScale = new Vector3(size, 1, size); Show(t, quad, Mat("Mark" + kind), false); return t;
        }

        // many small things that never move, baked into one mesh
        public class Kit
        {
            readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(), u = new List<Vector3>(); readonly List<Color32> c = new List<Color32>(); readonly List<int> t = new List<int>();
            static readonly Vector3[] Faces = { Vector3.up, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
            // e is the material code, see Street.shader
            public Kit Box(Color col, Vector3 at, Vector3 size, float e = 0, Quaternion? turn = null)
            {
                var q = turn ?? Quaternion.identity; Vector3 h = size / 2;
                foreach (var f in Faces)
                {
                    Vector3 a = f.y != 0 ? Vector3.right : Vector3.up, b = Vector3.Cross(f, a); int i = v.Count;
                    foreach (var (x, y) in new[] { (-1, -1), (-1, 1), (1, 1), (1, -1) }) { v.Add(at + q * Vector3.Scale(f + a * x + b * y, h)); n.Add(q * f); u.Add(new Vector3(0, 0, e)); c.Add(col); }
                    t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                }
                return this;
            }
            // a round thing; bend turns the ball into something else, such as a heart
            public Kit Ball(Color col, Vector3 at, Vector3 r, float e = 0, Func<Vector3, Vector3> bend = null, int around = 14, int up = 9)
            {
                int i = v.Count; for (int y = 0; y <= up; y++) for (int x = 0; x <= around; x++)
                {
                    float a = x * Mathf.PI * 2 / around, b = y * Mathf.PI / up; var d = new Vector3(Mathf.Sin(b) * Mathf.Cos(a), Mathf.Cos(b), Mathf.Sin(b) * Mathf.Sin(a));
                    v.Add(at + Vector3.Scale(bend == null ? d : bend(d), r)); n.Add(new Vector3(d.x / r.x, d.y / r.y, d.z / r.z).normalized); u.Add(new Vector3(0, 0, e)); c.Add(col); if (x == around || y == up) continue; int p = i + y * (around + 1) + x, q = p + around + 1; t.AddRange(new[] { p, p + 1, q, q, p + 1, q + 1 });
                }
                return this;
            }
            // a triangle that faces the way its corners do
            void Face(int a, int b, int d) { bool ok = Vector3.Dot(Vector3.Cross(v[b] - v[a], v[d] - v[a]), n[a] + n[b] + n[d]) >= 0; t.Add(a); t.Add(ok ? b : d); t.Add(ok ? d : b); }
            void Grid(int from, int rows, int cols) { for (int y = 0; y < rows; y++) for (int x = 0; x < cols; x++) { int p = from + y * (cols + 1) + x, q = p + cols + 1; Face(p, p + 1, q); Face(q, p + 1, q + 1); } }
            // a box with soft edges, like something pressed out of clay
            public Kit Block(Color col, Vector3 at, Vector3 size, float r, float e = 0)
            {
                const int A = 16, B = 9; int i = v.Count; var h = size / 2 - Vector3.one * r;
                for (int row = -1; row <= B + 1; row++) for (int x = 0; x <= A; x++)
                {
                    int y = Mathf.Clamp(row, 0, B); bool cap = y != row; // the flat top and bottom run to one point in the middle
                    float a = (x + .5f) * Mathf.PI * 2 / A, b = y * Mathf.PI / B, s = Mathf.Max(0, Mathf.Sin(b)); var d = new Vector3(s * Mathf.Cos(a), Mathf.Cos(b), s * Mathf.Sin(a));
                    v.Add(at + new Vector3(cap ? 0 : Mathf.Sign(Mathf.Cos(a)) * h.x, y * 2 < B ? h.y : -h.y, cap ? 0 : Mathf.Sign(Mathf.Sin(a)) * h.z) + d * r); n.Add(d); u.Add(new Vector3(0, 0, e)); c.Add(col);
                }
                Grid(i, B + 2, A); return this;
            }
            // a round slab with a soft rim; at is the middle of its underside
            public Kit Lathe(Color col, Vector3 at, float radius, float tall, float r, float e = 0)
            {
                const int A = 72; var line = new List<(float x, float y, float nx, float ny)> { (0, tall, 0, 1) }; for (int k = 0; k <= 5; k++) { float b = k * Mathf.PI / 10; line.Add((radius - r + Mathf.Sin(b) * r, tall - r + Mathf.Cos(b) * r, Mathf.Sin(b), Mathf.Cos(b))); } line.Add((radius, 0, 1, 0));
                int i = v.Count; foreach (var (x, y, nx, ny) in line) for (int k = 0; k <= A; k++) { float a = k * Mathf.PI * 2 / A; v.Add(at + new Vector3(Mathf.Cos(a) * x, y, Mathf.Sin(a) * x)); n.Add(new Vector3(Mathf.Cos(a) * nx, ny, Mathf.Sin(a) * nx)); u.Add(new Vector3(0, 0, e)); c.Add(col); }
                Grid(i, line.Count - 1, A); return this;
            }
            // a ring standing up, wider than it is tall: one loop of a bow
            public Kit Ring(Color col, float wide, float tall, float r, float e = 0)
            {
                const int A = 28, B = 10; int i = v.Count; for (int y = 0; y <= A; y++) for (int x = 0; x <= B; x++)
                {
                    float a = y * Mathf.PI * 2 / A, b = x * Mathf.PI * 2 / B; var o = new Vector3(Mathf.Cos(a) / wide, Mathf.Sin(a) / tall, 0).normalized; var d = o * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                    v.Add(new Vector3(Mathf.Cos(a) * wide, Mathf.Sin(a) * tall, 0) + d * r); n.Add(d); u.Add(new Vector3(0, 0, e)); c.Add(col);
                }
                Grid(i, A, B); return this;
            }
            // little flowers on the upper side of a bush
            public Kit Flowers(string name, Vector3 at, float yaw, float s, int seed)
            {
                var q = Quaternion.Euler(0, yaw, 0); var col = Hex(new[] { "ffc9c4", "fff4e6", "ffb3a6" }[seed % 3]);
                foreach (var part in Get(name).nodes)
                {
                    var mesh = SolidOf(Get(name), part); if (!mesh) continue; var pv = mesh.vertices; var pn = mesh.normals; var pc = mesh.colors32; var put = new List<Vector3>();
                    for (int k = 0; k < 160 && put.Count < 7; k++)
                    {
                        int o = (seed * 131 + k * 37) % pv.Length; var w = pv[o]; if (pn[o].y < .35f || pc[o].g <= pc[o].r + 12 || pc[o].g <= pc[o].b + 12 || put.Exists(z => (z - w).sqrMagnitude < .02f)) continue; put.Add(w);
                        Vector3 up = q * pn[o], m = at + q * (w * s) + up * .012f; Vector3 a = Vector3.Cross(up, Vector3.right).normalized, b = Vector3.Cross(up, a); for (int f = 0; f < 5; f++) { float g = f * 1.2566f + k; Ball(col, m + (a * Mathf.Cos(g) + b * Mathf.Sin(g)) * .03f, new Vector3(.022f, .014f, .022f), .1f, null, 6, 4); } Ball(Hex("ffe9b0"), m + up * .014f, Vector3.one * .015f, .1f, null, 6, 4);
                    }
                }
                return this;
            }
            public Kit Add(string name, Vector3 at, float yaw = 0, float s = 1, float tall = 1, Color? tint = null)
            {
                var m = Get(name); var q = Quaternion.Euler(0, yaw, 0); var size = new Vector3(s, s * tall, s); var k = tint ?? Color.white;
                foreach (var part in m.nodes)
                {
                    var mesh = SolidOf(m, part); if (!mesh) continue; int i = v.Count; if (part.V == null) { part.V = mesh.vertices; part.N = mesh.normals; part.C = mesh.colors32; part.T = mesh.triangles; part.U = new List<Vector3>(); mesh.GetUVs(0, part.U); }
                    foreach (var p in part.V) v.Add(at + q * Vector3.Scale(p, size)); foreach (var p in part.N) n.Add(q * p); u.AddRange(part.U); foreach (var o in part.C) c.Add(tint == null ? o : (Color32)((Color)o * k)); foreach (int o in part.T) t.Add(i + o);
                }
                return this;
            }
            public Transform Build(Transform p, string name, string mat = "Street", bool shadow = true, bool keep = false)
            {
                var g = Group(p, name); if (v.Count == 0) return g; var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, u); m.SetTriangles(t, 0); Show(g, m, Mat(mat), shadow);
                if (!keep) g.gameObject.AddComponent<OwnMesh>().Mesh = m; return g;
            }
        }
        // a baked mesh goes away together with the street it was made for
        class OwnMesh : MonoBehaviour { public Mesh Mesh; void OnDestroy() { Destroy(Mesh); } }
    }
}
