using System.Collections.Generic;
using RoadLife.Core;
using UnityEngine;

namespace RoadLife.App
{
    // Stand-in models made of simple shapes. Yellow = you, blue = can be pushed, red = will be hit, green = the way home; nothing else may use those colours.
    public static class Models
    {
        public static readonly Color You = Hex("f7c531"), Push = Hex("2f7fd0"), Red = Hex("d9402f"), Goal = Hex("3f9f5f"), Cream = Hex("f4ead6"), Dark = Hex("33302e");
        static readonly Dictionary<Color, Material> solid = new Dictionary<Color, Material>(), flat = new Dictionary<Color, Material>();
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        public static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }

        static Material Mat(Dictionary<Color, Material> from, string file, Color c)
        {
            if (!from.TryGetValue(c, out var m) || !m) { m = new Material(Resources.Load<Material>(file)); m.SetColor("_BaseColor", c); from[c] = m; }
            return m;
        }

        // a box with soft edges, made once per size
        static Mesh BoxMesh(Vector3 s, float r)
        {
            r = Mathf.Min(r, s.x / 2, s.y / 2, s.z / 2); string key = s.ToString("F3") + r.ToString("F3"); if (meshes.TryGetValue(key, out var m) && m) return m;
            const int n = 3; var v = new List<Vector3>(); var nn = new List<Vector3>(); var t = new List<int>(); Vector3 inner = s / 2 - Vector3.one * r;
            foreach (var f in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                Vector3 a = f.y != 0 ? Vector3.right : Vector3.up, b = Vector3.Cross(f, a); int start = v.Count, w = 2 * (n + 1);
                // two groups of points per side: one round each corner, with the flat part in between
                for (int i = 0; i < w; i++) for (int j = 0; j < w; j++)
                {
                    float at(int k) => k <= n ? -45f + 45f * k / n : 45f * (k - n - 1) / n; float side(int k) => k <= n ? -1 : 1;
                    Vector3 d = (f + a * Mathf.Tan(at(i) * Mathf.Deg2Rad) + b * Mathf.Tan(at(j) * Mathf.Deg2Rad)).normalized;
                    v.Add(Vector3.Scale(f + a * side(i) + b * side(j), inner) + d * r); nn.Add(d);
                }
                for (int i = 0; i < w - 1; i++) for (int j = 0; j < w - 1; j++) { int p = start + i * w + j; t.AddRange(new[] { p, p + w, p + 1, p + 1, p + w, p + w + 1 }); }
            }
            m = new Mesh { name = "box" }; m.SetVertices(v); m.SetNormals(nn); m.SetTriangles(t, 0);
            // turn the triangles that face inwards
            var tri = m.triangles; for (int i = 0; i < tri.Length; i += 3) { Vector3 g = Vector3.Cross(v[tri[i + 1]] - v[tri[i]], v[tri[i + 2]] - v[tri[i]]); if (Vector3.Dot(g, nn[tri[i]]) < 0) (tri[i + 1], tri[i + 2]) = (tri[i + 2], tri[i + 1]); }
            m.triangles = tri; m.RecalculateBounds(); return meshes[key] = m;
        }

        static Mesh Shape(PrimitiveType t)
        {
            if (meshes.TryGetValue(t.ToString(), out var m) && m) return m;
            var o = GameObject.CreatePrimitive(t); m = o.GetComponent<MeshFilter>().sharedMesh; Object.DestroyImmediate(o); return meshes[t.ToString()] = m;
        }

        static GameObject Make(Transform p, Mesh mesh, Material mat, Vector3 at, bool shadow = true)
        {
            var o = new GameObject("part"); o.transform.SetParent(p, false); o.transform.localPosition = at; o.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; if (!shadow) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return o;
        }
        public static Transform Group(Transform p, string name, Vector3 at = default) { var g = new GameObject(name).transform; g.SetParent(p, false); g.localPosition = at; return g; }
        public static GameObject Box(Transform p, Color c, float x, float y, float z, float w, float h, float d, float r = .04f) => Make(p, BoxMesh(new Vector3(w, h, d), r), Mat(solid, "Solid", c), new Vector3(x, y, z));
        public static GameObject Ball(Transform p, Color c, float x, float y, float z, float w, float h, float d) { var o = Make(p, Shape(PrimitiveType.Sphere), Mat(solid, "Solid", c), new Vector3(x, y, z)); o.transform.localScale = new Vector3(w, h, d); return o; }
        // a round slab; axis x makes a wheel
        public static GameObject Disc(Transform p, Color c, float x, float y, float z, float wide, float thick, bool wheel = false) { var o = Make(p, Shape(PrimitiveType.Cylinder), Mat(solid, "Solid", c), new Vector3(x, y, z)); o.transform.localScale = new Vector3(wide, thick / 2, wide); if (wheel) o.transform.localRotation = Quaternion.Euler(0, 0, 90); return o; }
        // paint on the ground: no light, no shadow, may be see-through
        public static GameObject Paint(Transform p, Color c, float x, float y, float z, float w, float d, float r = .08f) { var o = Make(p, BoxMesh(new Vector3(w, .02f, d), Mathf.Min(r, .009f)), Mat(flat, "Paint", c), new Vector3(x, y, z), false); return o; }

        // everything below faces +z and stands on y = 0

        // the duck raincoat: a big head and short legs. Children are small and paler, with a school bag
        public static Transform Duck(Transform p, bool kid)
        {
            var g = Group(p, kid ? "kid" : "you"); var b = Group(g, "body"); Color coat = kid ? Hex("f6dc8c") : You, bill = Hex("e08a2e"), boot = kid ? Hex("8b5a48") : Hex("6b4a3c");
            Box(b, boot, -.09f, .07f, .02f, .12f, .14f, .17f, .05f); Box(b, boot, .09f, .07f, .02f, .12f, .14f, .17f, .05f);
            Ball(b, coat, 0, .3f, 0, .46f, .44f, .4f); Ball(b, coat, -.24f, .3f, .05f, .13f, .24f, .15f); Ball(b, coat, .24f, .3f, .05f, .13f, .24f, .15f);
            Ball(b, coat, 0, .66f, 0, .58f, .54f, .54f); Ball(b, coat, 0, .94f, -.03f, .1f, .14f, .1f);
            Ball(b, Hex("f6cfae"), 0, .62f, .1f, .44f, .36f, .38f); Ball(b, bill, 0, .78f, .27f, .27f, .07f, .22f);
            Ball(b, Dark, -.1f, .62f, .275f, .055f, .075f, .04f); Ball(b, Dark, .1f, .62f, .275f, .055f, .075f, .04f);
            if (kid) { Box(b, Hex("a8553f"), 0, .34f, -.2f, .28f, .28f, .14f, .05f); g.localScale = Vector3.one * .72f; } else g.localScale = Vector3.one * .98f;
            return g;
        }

        public static Transform Thing(Transform p, Kind k, int seed)
        {
            var g = Group(p, k.ToString()); Color white = Hex("f7f4ea");
            switch (k)
            {
                case Kind.Sign: Box(g, Push, 0, .04f, 0, .6f, .08f, .36f); Box(g, Push, 0, .42f, 0, .58f, .7f, .16f, .05f); Box(g, white, 0, .45f, .07f, .44f, .5f, .06f, .02f); Box(g, white, 0, .45f, -.07f, .44f, .5f, .06f, .02f); for (int i = 0; i < 3; i++) foreach (int s in new[] { -1, 1 }) Box(g, Push, 0, .57f - i * .13f, s * .095f, i == 0 ? .3f : .22f, .05f, .02f, .01f); break;
                case Kind.Bin: Disc(g, Push, 0, .27f, 0, .5f, .54f); Disc(g, white, 0, .57f, 0, .56f, .08f); Box(g, white, 0, .64f, 0, .18f, .07f, .08f, .03f); Disc(g, white, 0, .3f, 0, .515f, .09f); break;
                case Kind.Plant: Disc(g, Push, 0, .16f, 0, .46f, .32f); Disc(g, white, 0, .3f, 0, .5f, .06f); for (int i = 0; i < 5; i++) { float a = i * 1.257f; Ball(g, Hex("6f7f52"), Mathf.Cos(a) * .13f, .46f, Mathf.Sin(a) * .13f, .26f, .32f, .26f); } break;
                case Kind.Cone: Box(g, Push, 0, .03f, 0, .46f, .06f, .46f); for (int i = 0; i < 4; i++) Disc(g, i % 2 == 0 ? Push : white, 0, .12f + i * .13f, 0, .34f - i * .075f, .13f); break;
                case Kind.Stroller:
                    foreach (int s in new[] { -1, 1 }) { Disc(g, Dark, s * .2f, .1f, .2f, .2f, .05f, true); Disc(g, Dark, s * .2f, .1f, -.18f, .2f, .05f, true); Box(g, white, s * .2f, .45f, -.3f, .04f, .5f, .04f, .02f).transform.localRotation = Quaternion.Euler(-28, 0, 0); }
                    Box(g, white, 0, .66f, -.41f, .44f, .05f, .05f, .02f); Box(g, Push, 0, .33f, .02f, .46f, .28f, .6f, .1f); Ball(g, Push, 0, .5f, .16f, .46f, .46f, .36f); Ball(g, Hex("f6cfae"), 0, .52f, -.06f, .24f, .24f, .24f); Ball(g, You, 0, .57f, -.03f, .26f, .2f, .25f); break;
                case Kind.Scooter: Scooter(g, seed); g.localRotation = Quaternion.Euler(0, (seed * 37 % 24) - 12, 0); break;
                case Kind.Car: Car(g, seed); break;
            }
            return g;
        }

        static void Scooter(Transform g, int seed)
        {
            g = Group(g, "scooter"); g.localScale = new Vector3(1.35f, 1.15f, 1.15f); Color c = new[] { Hex("8b8781"), Hex("9c8a7a"), Hex("75807c"), Hex("b3a898") }[seed % 4];
            foreach (float z in new[] { .3f, -.28f }) { Disc(g, Dark, 0, .13f, z, .26f, .09f, true); Disc(g, Hex("b5b0a6"), 0, .13f, z, .12f, .1f, true); }
            Box(g, c, 0, .17f, .03f, .2f, .07f, .5f, .03f); Box(g, c, 0, .33f, -.22f, .24f, .28f, .4f, .1f); Box(g, Hex("3d3835"), 0, .5f, -.16f, .17f, .08f, .34f, .04f);
            var f = Box(g, c, 0, .4f, .25f, .24f, .5f, .1f, .05f); f.transform.localRotation = Quaternion.Euler(-14, 0, 0); Box(g, Dark, 0, .66f, .19f, .44f, .05f, .05f, .02f); Ball(g, Hex("efe6cf"), 0, .55f, .27f, .12f, .12f, .08f);
        }

        public static void Car(Transform g, int seed)
        {
            Color c = new[] { Hex("e9e4d8"), Hex("8d8f8e"), Hex("a98f76"), Hex("5c6463"), Hex("cfc6b4") }[seed % 5], glass = Hex("39454a");
            foreach (int s in new[] { -1, 1 }) foreach (float z in new[] { .27f, -.27f }) { Disc(g, Dark, s * .28f, .13f, z, .25f, .1f, true); }
            Box(g, c, 0, .28f, 0, .62f, .26f, .92f, .09f); Box(g, glass, 0, .49f, -.05f, .53f, .26f, .5f, .09f); Box(g, c, 0, .61f, -.05f, .47f, .05f, .4f, .025f);
            foreach (int s in new[] { -1, 1 }) { Ball(g, Hex("fff6da"), s * .2f, .3f, .45f, .13f, .1f, .06f); Ball(g, Hex("7d3b31"), s * .21f, .3f, -.45f, .12f, .08f, .05f); }
        }

        // a shop front with an awning. Low ones stand beside the board, tall ones only behind
        public static void House(Transform p, Vector3 at, float yaw, float h, int seed, float deep = 1)
        {
            var g = Group(p, "house", at); g.localRotation = Quaternion.Euler(0, yaw, 0);
            Color wall = new[] { Hex("c8a98a"), Hex("a3aca4"), Hex("d9cbad"), Hex("b7a69a"), Hex("bf9a83"), Hex("aeb2a8") }[seed % 6], trim = new[] { Hex("cdbfa9"), Hex("c2b8a8"), Hex("d3c3aa"), Hex("bdb5a6") }[seed % 4];
            Box(g, wall, 0, h / 2, 0, .98f, h, deep * .98f, .03f); Box(g, trim, 0, h, 0, 1, .06f, deep, .02f);
            if (h < .7f) { return; }
            Box(g, Hex("4c443e"), 0, .27f, deep / 2 - .02f, .74f, .5f, .06f, .02f); Box(g, new[] { Hex("a65f4b"), Hex("7d8472"), Hex("b48a5b") }[seed % 3], 0, .62f, deep / 2 + .08f, .96f, .06f, .3f, .02f).transform.localRotation = Quaternion.Euler(16, 0, 0);
            for (float y = 1.05f; y < h - .2f; y += .55f) foreach (int s in new[] { -1, 1 }) Box(g, Hex("56605f"), s * .23f, y, deep / 2, .28f, .3f, .04f, .015f);
            if (seed % 4 == 0) Disc(g, Hex("b4b3ac"), .2f, h + .2f, 0, .34f, .36f);
        }

        // a little house with an open door, or the way down to the metro; the door faces +z
        public static Transform Home(Transform p, bool metro)
        {
            var g = Group(p, "goal");
            Box(g, Goal, 0, .5f, 0, .96f, 1, .8f, .05f); Box(g, Hex("2c3f33"), 0, .36f, .39f, .5f, .7f, .06f, .03f); Box(g, Cream, 0, .82f, .42f, .74f, .16f, .05f, .02f);
            if (metro) Box(g, Cream, 0, 1.12f, 0, 1.04f, .14f, .9f, .05f);
            else foreach (int s in new[] { -1, 1 }) Box(g, Hex("2f7a48"), s * .27f, 1.12f, 0, .66f, .08f, .94f, .02f).transform.localRotation = Quaternion.Euler(0, 0, -s * 30);
            return g;
        }
    }
}
