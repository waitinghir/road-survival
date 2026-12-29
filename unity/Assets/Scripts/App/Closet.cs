using System.Collections.Generic;
using System.Linq;
using RoadLife.Core;
using UnityEngine;

namespace RoadLife.App
{
    // What the duckling can wear. Every fifth level of the road gives one thing; one on the head and one on the body can be worn together.
    // The raincoat itself stays yellow: that colour means "you" (blue can be pushed, red hits you, green is the goal).
    public static class Closet
    {
        public class Wear { public string Id, Name, Model; public bool Head; }
        static Wear On(string id, string name, bool head) => new Wear { Id = id, Name = name, Model = "wear-" + id, Head = head };
        public static readonly Wear[] All = { On("straw", "草帽", true), On("satchel", "書包", false), On("flowers", "花圈", true), On("crown", "皇冠", true), On("scarf", "圍巾", false), On("parasol", "陽傘帽", true), On("helmet", "安全帽", true), On("cape", "星星披風", false) };

        public static int Level(Wear w) => System.Array.IndexOf(All, w) * Library.Five + Library.Five; // the level that gives it, counted from 1
        public static Wear From(LevelData d) => Library.At(d) >= 0 && Library.Gift(d) ? All.ElementAtOrDefault(Library.At(d) / Library.Five) : null;
        public static bool Owned(Wear w) => Save.Data.all || Library.Solved(Library.Road[Level(w) - 1]);
        public static bool Worn(Wear w) => Owned(w) && Save.Data.wear.Contains(w.Id);
        public static IEnumerable<Wear> Outfit => All.Where(Worn);
        public static bool News => All.Any(w => Owned(w) && !Save.Data.seen.Contains(w.Id)); // something you have not looked at yet
        public static void See(Wear w) { if (!Save.Data.seen.Contains(w.Id)) Save.Data.seen.Add(w.Id); }
        public static void Put(Wear w) { foreach (var o in All) if (o.Head == w.Head) Save.Data.wear.Remove(o.Id); Save.Data.wear.Add(w.Id); }
        public static void Take(Wear w) => Save.Data.wear.Remove(w.Id);
    }

    // A small stage far away from the street with its own camera: the duckling in front of the mirror, and a picture of every thing
    public class Mirror : MonoBehaviour
    {
        public const int Layer = 6; static readonly Vector3 Spot = new Vector3(0, 0, 900); static Mirror it; static readonly Dictionary<string, RenderTexture> pictures = new Dictionary<string, RenderTexture>();
        Camera cam; Duckling you; RenderTexture glass; public static RenderTexture Glass => it.glass; float glad = 9, turn;
        static Mirror Get()
        {
            if (it) return it; it = new GameObject("Mirror").AddComponent<Mirror>(); it.transform.position = Spot; var c = it.cam = new GameObject("lens").AddComponent<Camera>(); c.transform.SetParent(it.transform, false);
            c.enabled = false; c.cullingMask = 1 << Layer; c.clearFlags = CameraClearFlags.SolidColor; c.allowHDR = false; c.nearClipPlane = .1f; c.farClipPlane = 30; c.fieldOfView = 20; return it;
        }
        public static Transform Stage(string name) => Models.Group(Get().transform, name); // for something else to be played here; the mirror is closed then
        public static void Take(RenderTexture to, Vector3 from, Vector3 at, float lens) { var m = Get(); float was = m.cam.fieldOfView; m.cam.fieldOfView = lens; m.cam.farClipPlane = 60; m.Take(to, Color.black, from, at); m.cam.fieldOfView = was; m.cam.farClipPlane = 30; }
        public static void Mine(Transform t) { foreach (var x in t.GetComponentsInChildren<Transform>(true)) x.gameObject.layer = Layer; }
        // the street lies on a ball that follows the player: while this picture is taken the ball is under the stage, and hardly round
        void Take(RenderTexture to, Color back, Vector3 from, Vector3 at)
        {
            var ball = Shader.GetGlobalVector("_Ball"); float focus = Shader.GetGlobalFloat("_Focus"), fog = Shader.GetGlobalFloat("_Fog"), grow = Shader.GetGlobalFloat("_Grow"); Shader.SetGlobalVector("_Ball", new Vector4(Spot.x, Spot.z, 5000, 0)); Shader.SetGlobalFloat("_Focus", 0); Shader.SetGlobalFloat("_Fog", 0); Shader.SetGlobalFloat("_Grow", 99);
            var sun = FindFirstObjectByType<Light>(); var was = sun ? sun.transform.rotation : default; if (sun) sun.transform.rotation = Quaternion.LookRotation(-new Vector3(.5f, .8f, -.75f));
            // the street may be drawn with fewer dots than the screen has, and its shadow map covers the whole street: neither is good enough this close
            var urp = UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset; float scale = urp.renderScale, reach = urp.shadowDistance; urp.renderScale = 1; urp.shadowDistance = Mathf.Max((from - at).magnitude, 1) + 3;
            cam.backgroundColor = back; cam.targetTexture = to; cam.transform.position = Spot + from; cam.transform.LookAt(Spot + at); cam.Render(); cam.targetTexture = null; urp.renderScale = scale; urp.shadowDistance = reach;
            if (sun) sun.transform.rotation = was; Shader.SetGlobalVector("_Ball", ball); Shader.SetGlobalFloat("_Focus", focus); Shader.SetGlobalFloat("_Fog", fog); Shader.SetGlobalFloat("_Grow", grow);
        }
        static RenderTexture New(int s) => new RenderTexture(s, s, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        // one thing by itself, as large as it fits
        public static Texture Picture(Closet.Wear w, Color back)
        {
            string key = w.Id + ColorUtility.ToHtmlStringRGB(back); if (pictures.TryGetValue(key, out var p) && p && p.IsCreated()) return p; var m = Get(); if (p) p.Release(); p = pictures[key] = New(384);
            if (m.you != null) m.you.T.gameObject.SetActive(false); var g = Models.Make(m.transform, w.Model); g.localRotation = Quaternion.Euler(0, w.Id == "satchel" || w.Id == "cape" ? 25 : 200, 0); Mine(g);
            var box = g.GetComponentInChildren<Renderer>().bounds; var c = box.center - Spot; float r = box.extents.magnitude; m.Take(p, back, c + new Vector3(0, w.Head ? 1 : .45f, -1).normalized * (r / Mathf.Sin(10 * Mathf.Deg2Rad) * .74f), c); DestroyImmediate(g.gameObject); if (m.you != null) m.you.T.gameObject.SetActive(true); return p;
        }
        // the duckling itself; call Close when the page goes
        public static Texture Open(Color back)
        {
            var m = Get(); if (m.you == null) { m.you = new Duckling(m.transform, false, 0); } if (!m.glass) m.glass = New(1536); m.you.T.gameObject.SetActive(true); m.you.Snap(180); m.turn = m.show = 0; m.glad = 9; m.back = back; m.enabled = true; Dress(false); m.LateUpdate(); return m.glass;
        }
        public static void Close() { if (it) { it.enabled = false; if (it.you != null) it.you.T.gameObject.SetActive(false); } }
        // body: the new thing is on its back, so it turns round to show it
        public static void Dress(bool happy, bool behind = false) { it.you.Dress(Closet.Outfit); Mine(it.you.T); if (happy) { it.glad = 0; it.show = behind ? 1.7f : 0; } }
        Color back; float show;
        void LateUpdate()
        {
            if (you == null || !you.T.gameObject.activeSelf) return; float dt = Mathf.Min(Time.deltaTime, .05f), viewer = Duckling.Viewer; glad += dt; show -= dt; turn = Mathf.LerpAngle(turn, show > 0 ? 150 : Mathf.Sin(Time.time * .7f) * 24, 1 - Mathf.Exp(-dt * 7)); Duckling.Viewer = 180;
            you.Pose(new Duckling.Act { At = Vector3.zero, Yaw = 180 + turn, Step = 1, Won = glad < 1.6f ? glad + .01f : 0, Hit = -1, Dt = dt }); Duckling.Viewer = viewer; Take(glass, back, new Vector3(0, 3.75f, -4.95f), new Vector3(0, .86f, 0));
        }
    }
}
