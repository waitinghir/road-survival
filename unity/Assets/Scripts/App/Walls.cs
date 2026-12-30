using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RoadLife.App
{
    // Everything that stands still round a place in the street (houses, awnings, the station, parked scooters), as triangles; and how deep a head, a body or a hat reaches into it.
    // Each of those counts as the egg that fits in its box.
    public class Walls
    {
        public struct Egg { public Matrix4x4 M; public float Size; public string Name; } // M: from the egg (a ball of 1) to whoever has it
        readonly List<Vector3> v = new List<Vector3>(); readonly List<string> of = new List<string>(); readonly Dictionary<Mesh, (Vector3[], int[])> read = new Dictionary<Mesh, (Vector3[], int[])>(); readonly List<MeshFilter> doors = new List<MeshFilter>(); readonly Bounds area; int fixed_;
        public Walls(Transform world, Bounds area)
        {
            this.area = area; var street = Models.Mat("Street");
            foreach (var r in world.GetComponentsInChildren<MeshRenderer>()) { if (r.sharedMaterial != street || !r.bounds.Intersects(area)) continue; var f = r.GetComponent<MeshFilter>(); string n = r.transform.parent.name; if (n.StartsWith("door") || n == "slide") doors.Add(f); else Add(f); }
            fixed_ = v.Count; read.Clear();
        }
        void Add(MeshFilter f)
        {
            if (!read.TryGetValue(f.sharedMesh, out var g)) g = read[f.sharedMesh] = (f.sharedMesh.vertices, f.sharedMesh.triangles); var m = f.transform.localToWorldMatrix; string name = f.transform.parent.name; var q = g.Item1.Select(m.MultiplyPoint3x4).ToArray(); var t = g.Item2; Vector3 a0 = area.min, a1 = area.max;
            for (int i = 0; i < t.Length; i += 3) { Vector3 a = q[t[i]], b = q[t[i + 1]], c = q[t[i + 2]]; if (Apart(a, b, c, a0, a1)) continue; v.Add(a); v.Add(b); v.Add(c); of.Add(name); }
        }
        // doors move: look again where they are now
        public void Doors() { v.RemoveRange(fixed_, v.Count - fixed_); of.RemoveRange(fixed_ / 3, of.Count - fixed_ / 3); foreach (var f in doors) Add(f); }

        // head, body and clothes, as they are now, seen from the root of the figure
        public static List<Egg> Eggs(Transform who)
        {
            var o = new List<Egg>(); foreach (var f in who.GetComponentsInChildren<MeshFilter>())
            {
                bool wear = f.transform.parent.name.StartsWith("wear-"); if (!wear && f.name != "head" && f.name != "body" || !f.sharedMesh) continue; var b = f.sharedMesh.bounds; var e = b.extents; float small = Mathf.Min(e.x, Mathf.Min(e.y, e.z)); if (small < .01f) continue;
                o.Add(new Egg { M = who.worldToLocalMatrix * f.transform.localToWorldMatrix * Matrix4x4.TRS(b.center, Quaternion.identity, e), Size = Mathf.Min(e.x, e.z), Name = wear ? f.transform.parent.name : f.name });
            }
            return o;
        }
        public float Into(Egg egg, Matrix4x4 who, out string what)
        {
            what = null; var g = who * egg.M; var m = g.inverse; var mid = (Vector3)g.GetColumn(3); var r = new Vector3(new Vector3(g.m00, g.m01, g.m02).magnitude, new Vector3(g.m10, g.m11, g.m12).magnitude, new Vector3(g.m20, g.m21, g.m22).magnitude); Vector3 lo = mid - r, hi = mid + r; float near = 1;
            for (int i = 0; i < v.Count; i += 3) { if (Apart(v[i], v[i + 1], v[i + 2], lo, hi)) continue; float far = Near(m.MultiplyPoint3x4(v[i]), m.MultiplyPoint3x4(v[i + 1]), m.MultiplyPoint3x4(v[i + 2])).magnitude; if (far < near) { near = far; what = of[i / 3]; } }
            return (1 - near) * egg.Size;
        }
        static bool Apart(Vector3 a, Vector3 b, Vector3 c, Vector3 lo, Vector3 hi) => a.x < lo.x && b.x < lo.x && c.x < lo.x || a.x > hi.x && b.x > hi.x && c.x > hi.x || a.z < lo.z && b.z < lo.z && c.z < lo.z || a.z > hi.z && b.z > hi.z && c.z > hi.z || a.y < lo.y && b.y < lo.y && c.y < lo.y || a.y > hi.y && b.y > hi.y && c.y > hi.y;
        // the point of a triangle nearest to the middle (0, 0, 0)
        static Vector3 Near(Vector3 a, Vector3 b, Vector3 c)
        {
            var n = Vector3.Cross(b - a, c - a); if (n.sqrMagnitude > 1e-12f) { var p = n * (Vector3.Dot(a, n) / n.sqrMagnitude); if (Vector3.Dot(Vector3.Cross(b - a, p - a), n) >= 0 && Vector3.Dot(Vector3.Cross(c - b, p - b), n) >= 0 && Vector3.Dot(Vector3.Cross(a - c, p - c), n) >= 0) return p; }
            Vector3 x = Edge(a, b), y = Edge(b, c), z = Edge(c, a); if (y.sqrMagnitude < x.sqrMagnitude) x = y; return z.sqrMagnitude < x.sqrMagnitude ? z : x;
        }
        static Vector3 Edge(Vector3 p, Vector3 q) { var s = q - p; return p + s * Mathf.Clamp01(-Vector3.Dot(p, s) / Mathf.Max(s.sqrMagnitude, 1e-12f)); }
    }
}
