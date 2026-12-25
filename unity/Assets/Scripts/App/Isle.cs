using System;
using System.Linq;
using UnityEngine;

namespace RoadLife.App
{
    // The title: an invented island seen from above, with one stop for each of the 20 beginner levels along the road round it (the shader counts on 20). No real place is named anywhere.
    // Then the way down: over the town of this level, through a cloud and into the street. Same numbers as poseIsle() and frame() in game/template3d.html
    public class Isle
    {
        public const int Layer = 4; const float Scale = 36f / 380, High = 2.6f, Wide = 30;
        static readonly (string name, int x, int y)[] Places = { ("車站前", 74, 112), ("廟口", 58, 150), ("舊市場", 90, 206), ("河堤", 104, 262), ("漁港", 150, 318), ("學校後門", 206, 326), ("岬角", 250, 290), ("風車旁", 250, 250), ("溫泉口", 244, 212), ("鐵橋邊", 212, 184), ("海灣邊", 178, 152), ("山腳下", 188, 92), ("步道口", 166, 56), ("燈塔下", 140, 40), ("茶園邊", 100, 64), ("湖邊", 112, 146), ("竹林裡", 116, 184), ("吊橋頭", 126, 226), ("花田邊", 156, 246), ("果園裡", 188, 258) };
        static readonly (int x, int y)[] Road = { (74, 112), (58, 150), (72, 184), (90, 206), (100, 232), (104, 262), (122, 292), (150, 318), (178, 330), (206, 326), (232, 312), (250, 290), (250, 250), (244, 212), (212, 184), (178, 152), (186, 122), (188, 92), (166, 56), (140, 40), (100, 64), (74, 112), (92, 130), (112, 146), (116, 184), (126, 226), (156, 246), (188, 258) };
        static Vector2 Geo(float x, float y) => new Vector2((x - 153) * Scale, (y - 186) * Scale); // y towards you
        readonly Color32[] map; readonly int w, h; readonly Vector4[] pins; readonly Renderer veil; float room = .5f;
        public static int Count => Places.Length;
        public static string Name(int i) => Places[i].name;

        public Isle(Camera cam)
        {
            var tex = Resources.Load<Texture2D>("Art/island"); map = tex.GetPixels32(); w = tex.width; h = tex.height; var mat = Resources.Load<Material>("Art/Isle"); var root = new GameObject("Island").transform; Vector2 a = Geo(0, 0), b = Geo(w, h);
            const int nx = 150, ny = 190; var v = new Vector3[nx * ny]; var t = new int[(nx - 1) * (ny - 1) * 6]; int n = 0;
            for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++) { float fx = x / (nx - 1f), fy = y / (ny - 1f); v[y * nx + x] = new Vector3(Mathf.Lerp(a.x, b.x, fx), Top(fx * (w - 1), fy * (h - 1)), -Mathf.Lerp(a.y, b.y, fy)); if (x == 0 || y == 0) continue; int i = y * nx + x; foreach (int q in new[] { i, i - 1, i - nx, i - 1, i - nx - 1, i - nx }) t[n++] = q; }
            Part(root, "land", v, t, mat); Flat(root, "sea", 200, -.03f, mat); Flat(root, "clouds", 65, 3.4f, Resources.Load<Material>("Art/IsleClouds"));
            pins = Places.Select(p => { var g = Geo(p.x, p.y); return new Vector4(g.x, g.y, 0, 0); }).ToArray(); Shader.SetGlobalVectorArray("_Way", Road.Select(p => (Vector4)Geo(p.x, p.y)).ToArray()); Shader.SetGlobalVector("_IsleBox", new Vector4(a.x, a.y, b.x - a.x, b.y - a.y));
            // the cloud in front of the lens; the picture is never wider than this
            var o = Flat(cam.transform, "veil", 2, 0, Resources.Load<Material>("Art/Veil")); o.gameObject.layer = 1; o.transform.localPosition = Vector3.forward; o.transform.localRotation = Quaternion.Euler(90, 0, 0); veil = o; veil.enabled = false;
        }
        static Renderer Part(Transform p, string name, Vector3[] v, int[] t, Material mat)
        {
            var o = new GameObject(name) { layer = Layer }; o.transform.SetParent(p, false); var m = new Mesh { name = name }; m.vertices = v; m.triangles = t; m.RecalculateBounds(); o.AddComponent<MeshFilter>().sharedMesh = m;
            var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; return r;
        }
        static Renderer Flat(Transform p, string name, float s, float up, Material mat) => Part(p, name, new[] { new Vector3(-s, up, -s), new Vector3(-s, up, s), new Vector3(s, up, s), new Vector3(s, up, -s) }, new[] { 0, 1, 2, 0, 2, 3 }, mat);
        // how high the land is at this spot of the picture; its first row is the north
        float Top(float x, float y) { float r = map[(h - 1 - Mathf.Clamp(Mathf.RoundToInt(y), 0, h - 1)) * w + Mathf.Clamp(Mathf.RoundToInt(x), 0, w - 1)].r / 255f; return r * r * High; }
        Vector3 Spot(int i) => new Vector3(pins[i].x, Top(Places[i].x, Places[i].y), -pins[i].y);

        static float Smooth(float k) { k = Mathf.Clamp01(k); return k * k * (3 - 2 * k); }
        // a: 0 the whole island, 1 standing in the street
        public static bool Above(float a) => a < .42f;
        public static float Fall(float a) => Above(a) ? 1 : 1 - Smooth((a - .46f) / .54f);
        public static float Grow(float a) => a >= 1 ? 99 : Mathf.Max(0, (a - .43f) * 15);
        public void Cloud(float a) { float v = a <= 0 || a >= .8f ? 0 : Above(a) ? Smooth((a - .27f) / .15f) * 1.3f : 1.3f * (1 - Smooth((a - .42f) / .16f)); veil.enabled = v > 0; Shader.SetGlobalFloat("_Veil", v); }

        // card: how much of the screen the card at the bottom covers
        public void Pose(Camera cam, float a, int at, float card, Func<int, bool> been)
        {
            float z = Smooth(a / .42f); room = Mathf.Lerp(room, Mathf.Max(.3f, 1 - card) - .13f, a > 0 ? .1f : 1);
            float tan = Mathf.Tan(Wide / 2 * Mathf.Deg2Rad), D = Mathf.Max(31 / (2 * tan * room), 25 / (2 * tan * cam.aspect)), yaw = Mathf.Sin(Time.time * .22f) * .16f * (1 - z), q = Smooth(Mathf.Min(1, z * 1.7f)), d = D * Mathf.Pow(7 / D, z), pitch = Mathf.Lerp(.98f, 1.35f, z), c = Mathf.Cos(pitch) * d;
            var p = Spot(at); var look = new Vector3(p.x * q, 0, p.z * q); var eye = look + new Vector3(Mathf.Sin(yaw) * c, Mathf.Sin(pitch) * d + p.y * z, -Mathf.Cos(yaw) * c); cam.fieldOfView = Wide; cam.farClipPlane = 400; cam.ResetProjectionMatrix(); cam.ResetCullingMatrix();
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye) * Quaternion.Euler(Mathf.Atan((1 - .26f - room) * tan) * Mathf.Rad2Deg, 0, 0)); // looks a little too low, so that the island is clear of the card
            for (int i = 0; i < pins.Length; i++) pins[i].z = i == at ? 2 : been(i) ? 1 : 0; Shader.SetGlobalVectorArray("_Pin", pins); Shader.SetGlobalFloat("_Zoom", z); Shader.SetGlobalFloat("_Focus", 0); Shader.SetGlobalFloat("_Hy", 1.2f);
        }
        public Vector2 OnScreen(Camera cam, int i) => cam.WorldToViewportPoint(Spot(i));
    }
}
