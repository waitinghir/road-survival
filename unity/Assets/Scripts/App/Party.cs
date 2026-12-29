using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace RoadLife.App
{
    // Opening a gift, over the whole screen: the box drops in and the duckling can't wait; you tap, it bursts open, the new thing flies up, turns in the light and lands on the duckling.
    // Sits on the picture it draws, and takes its stage down when that goes away.
    public class Party : MonoBehaviour
    {
        const float Charge = .8f, Show = 2f, Land = .38f, Side = 1.05f, Tall = .82f, Big = .84f; // seconds, and the size of the box
        public Action Opened, Worn, Ready; // the box bursts; the thing is on; time for the buttons
        public float Card; // how much of the screen the card at the bottom takes
        float t, tapped = -1, light, card, rays; bool opened, worn, ready; int ticks;
        public bool Tapped => tapped >= 0; public bool Showing => ready;
        float Since => tapped < 0 ? -1 : t - tapped - Charge; // since it burst open
        Transform stage, box, lid, thing; readonly Transform[] walls = new Transform[4]; Duckling you; Closet.Wear wear; List<Closet.Wear> after; RenderTexture picture; Mesh paper; Vector3 lidAt, lidTurn;

        public static Party Open(RawImage on, int w, int h, List<Closet.Wear> before, List<Closet.Wear> after, Closet.Wear wear)
        {
            var p = on.gameObject.AddComponent<Party>(); p.wear = wear; p.after = after; float s = Mathf.Min(1, Mathf.Sqrt(2.6e6f / (w * (float)h)));
            p.picture = new RenderTexture(Mathf.RoundToInt(w * s), Mathf.RoundToInt(h * s), 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 }; on.texture = p.picture; p.Build(before); p.LateUpdate(); return p;
        }
        public void Tap()
        {
            if (tapped < 0 && t > .55f) { tapped = t; App.I.Sound.Drum(); Buzz.Feel(1); }
            else if (Since > .7f && Since < Show) t += Show - Since; // seen it, go on
        }
        void OnDestroy() { if (stage) Destroy(stage.gameObject); if (paper) Destroy(paper); if (picture) { picture.Release(); Destroy(picture); } }

        // ---- the stage ----
        static readonly Color Wrap = Models.Hex("f6b51e"), Inside = Models.Hex("ffcf78"), Ribbon = Models.Hex("f0785a"), Dots = Models.Hex("fff3d6");
        void Build(List<Closet.Wear> before)
        {
            stage = Mirror.Stage("party"); var back = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(back.GetComponent<Collider>()); back.transform.SetParent(stage, false); back.transform.localPosition = new Vector3(0, 0, 9); back.transform.localScale = new Vector3(60, 60, 1); back.GetComponent<Renderer>().sharedMaterial = Rays;
            new Models.Kit().Lathe(Models.Hex("f3dcae"), new Vector3(0, -.3f, 0), 1.75f, .3f, .07f).Lathe(Ribbon, new Vector3(0, -.62f, 0), 1.95f, .34f, .07f).Build(stage, "podium", "Moving");
            box = Models.Group(stage, "box");
            for (int i = 0; i < 4; i++)
            {
                var w = walls[i] = Models.Group(Models.Group(box, "side"), "wall"); w.parent.localRotation = Quaternion.Euler(0, i * 90, 0); w.localPosition = new Vector3(0, .03f, -Side / 2); // hinged at the floor
                var k = new Models.Kit().Block(Wrap, new Vector3(0, Tall / 2, .035f), new Vector3(Side, Tall, .08f), .035f).Block(Inside, new Vector3(0, Tall / 2, .076f), new Vector3(Side - .16f, Tall - .1f, .02f), .008f).Block(Ribbon, new Vector3(0, Tall / 2, -.008f), new Vector3(.2f, Tall + .01f, .03f), .012f);
                foreach (var (x, y) in new[] { (-.36f, .62f), (-.23f, .36f), (-.38f, .15f), (.36f, .62f), (.23f, .36f), (.38f, .15f) }) k.Ball(Dots, new Vector3(x, y, -.004f), new Vector3(.055f, .055f, .014f)); k.Build(w, "sheet", "Moving");
            }
            lid = Models.Group(box, "lid"); const float L = Side + .13f; new Models.Kit().Block(Wrap, new Vector3(0, .1f, 0), new Vector3(L, .22f, L), .05f).Block(Ribbon, new Vector3(0, .1f, 0), new Vector3(.2f, .245f, L + .02f), .02f).Block(Ribbon, new Vector3(0, .1f, 0), new Vector3(L + .02f, .245f, .2f), .02f).Ball(Ribbon, new Vector3(0, .3f, 0), new Vector3(.1f, .09f, .1f)).Build(lid, "top", "Moving");
            foreach (float s in new[] { -1f, 1f }) { var loop = new Models.Kit().Ring(Ribbon, .16f, .11f, .034f).Build(lid, "bow", "Moving"); loop.localPosition = new Vector3(s * .2f, .35f, 0); loop.localRotation = Quaternion.Euler(0, 0, s * 24); loop.localScale = new Vector3(1, 1, 2.6f); }
            thing = Models.Group(stage, "thing"); var g = Models.Make(thing, wear.Model); var b = Bounds(g); float size = Big / b.extents.magnitude; g.localScale *= size; g.localPosition = -(b.center - thing.position) * size; thing.gameObject.SetActive(false);
            you = new Duckling(stage, false, 0); you.Dress(before); you.Snap(180); paper = new Mesh { name = "paper" }; paper.MarkDynamic(); var bits = Models.Group(stage, "bits"); bits.gameObject.AddComponent<MeshFilter>().sharedMesh = paper; var r = bits.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = Models.Mat("Moving"); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Mirror.Mine(stage);
        }
        static Material rayMat; static Material Rays => rayMat ? rayMat : rayMat = new Material(Resources.Load<Shader>("Art/Burst"));
        static Bounds Bounds(Transform g) { var all = g.GetComponentsInChildren<Renderer>(); var b = all[0].bounds; foreach (var r in all) b.Encapsulate(r.bounds); return b; }

        // ---- how it goes ----
        static float Out(float k) { k = Mathf.Clamp01(k) - 1; return 1 + 2.6f * k * k * k + 1.6f * k * k; } // past the end and back
        static float Ease(float k) => Mathf.SmoothStep(0, 1, k);
        void LateUpdate()
        {
            if (!stage) return; float dt = Mathf.Min(Time.deltaTime, .05f); t += dt; float b = Since, wait = tapped < 0 ? 0 : Mathf.Clamp01((t - tapped) / Charge);
            if (b >= 0 && !opened) { opened = true; box.localScale = Vector3.one; you.Dress(after); Mirror.Mine(you.T); Hide(true); thing.gameObject.SetActive(true); lidAt = lid.localPosition; Throw(110, new Vector3(0, .7f, 0), 1); Buzz.Feel(2); Opened?.Invoke(); }
            if (b >= Show + Land && !worn) { worn = true; Hide(false); thing.gameObject.SetActive(false); Throw(70, you.T.localPosition + Vector3.up * 1.3f, .8f); Buzz.Feel(3); Worn?.Invoke(); }
            if (b >= Show + Land + 1 && !ready) { ready = true; Ready?.Invoke(); }
            if (!opened) Closed(wait); else { Walls(b); Lid(b); if (!worn) Thing(b); } Duck(dt, b, wait); Bits(dt);

            float want = b < 0 ? wait * wait * .8f : b < Show ? .75f : .5f; light = b >= 0 && b < .25f ? 1 : Mathf.Lerp(light, want, 1 - Mathf.Exp(-dt * 6)); rays += dt * (.25f + wait * wait * (b < 0 ? 2.5f : .5f)); card = Mathf.Lerp(card, Card, 1 - Mathf.Exp(-dt * 6));
            // wide for the box, up for the thing, close for the duckling with its new clothes, above the card
            float up = b < 0 ? 0 : Ease(b / .5f), near = b < 0 ? 0 : Ease((b - Show) / .6f), high = Mathf.Lerp(Mathf.Lerp(4.6f - wait * .35f, 5.2f, up), 4.75f, near), at = Mathf.Lerp(Mathf.Lerp(.95f, 1.45f, up), 1.14f, near) - card * .5f * high + card * .2f; const float lens = 24;
            float far = high / 2 / Mathf.Tan(lens / 2 * Mathf.Deg2Rad); var aim = new Vector3(0, at, 0); if (b >= 0 && b < .4f) aim += new Vector3(Mathf.Sin(b * 90), Mathf.Cos(b * 77), 0) * .05f * (1 - b / .4f); // the bang shakes the camera
            Shader.SetGlobalVector("_Burst", new Vector4(rays, light, Mathf.Clamp(.5f + ((b < 0 ? .6f : Mathf.Lerp(2.1f, 1, near)) - at) / high, .2f, .8f), 0)); Mirror.Take(picture, aim + Quaternion.Euler(17, 0, 0) * Vector3.back * far, aim, lens);
        }
        // falls, bounces, hops now and then because something wants to get out, and shakes harder and harder once you have tapped it
        void Closed(float wait)
        {
            float y, squash = 1, tilt = 0; if (t < .42f) { float k = t / .42f; y = 4.2f * (1 - k * k); squash = 1.12f; } else { float a = t - .42f; y = a < .34f ? Mathf.Sin(a / .34f * Mathf.PI) * .34f : 0; squash = 1 - Mathf.Exp(-a * 7) * Mathf.Cos(a * 19) * .24f; if (ticks == 0) { ticks = 1; Buzz.Feel(1); App.I.Sound.Thud(); } }
            float lift = 0; if (tapped < 0 && t > 1.2f) { float a = (t - 1.2f) % 1.5f; if (a < .3f) { y = Mathf.Sin(a / .3f * Mathf.PI) * .16f; tilt = Mathf.Sin(a / .3f * Mathf.PI * 2) * 5; lift = Mathf.Sin(a / .3f * Mathf.PI) * .07f; } else if (a < .55f) squash = 1 - Mathf.Sin((a - .3f) / .25f * Mathf.PI) * .07f; }
            if (tapped >= 0) { float a = t - tapped; tilt = Mathf.Sin(a * 52) * (2 + wait * 8); squash = 1 - wait * .2f + Mathf.Sin(a * 70) * .03f * wait; lift = wait * .1f + Mathf.Abs(Mathf.Sin(a * 37)) * .06f * wait; }
            box.localPosition = Vector3.up * y; box.localRotation = Quaternion.Euler(0, 24, tilt); box.localScale = new Vector3(1 / Mathf.Sqrt(squash), squash, 1 / Mathf.Sqrt(squash)); lid.localPosition = new Vector3(0, Tall - .02f + lift, 0); lid.localRotation = Quaternion.Euler(0, 0, -tilt * .7f);
        }
        void Walls(float b)
        {
            box.localPosition = Vector3.zero; box.localRotation = Quaternion.Euler(0, 24, 0); float k = Mathf.Clamp01(b / .34f), open = b < .34f ? k * k * 90 : 90 - Mathf.Abs(Mathf.Sin((b - .34f) * 13)) * Mathf.Exp(-(b - .34f) * 7) * 26; foreach (var w in walls) w.localRotation = Quaternion.Euler(-open, 0, 0);
        }
        void Lid(float b) { if (b > 1.6f) { lid.gameObject.SetActive(false); return; } lid.localPosition = lidAt + new Vector3(b * 2.8f, b * 7.2f - b * b * 3.2f, -b * 1.4f); lid.localRotation = Quaternion.Euler(b * 300, b * 140, -b * 420); }
        void Thing(float b)
        {
            float k = Out(b / .6f), drop = Mathf.Clamp01((b - Show) / Land), spin = b * 150 + (1 - Ease(b / .9f)) * -540; var over = new Vector3(0, Mathf.LerpUnclamped(.5f, 2.55f, k) + Mathf.Sin(b * 3) * .04f, -.1f); var turn = Quaternion.Euler(wear.Head ? -22 : -8, 0, 0) * Quaternion.Euler(0, (wear.Id == "satchel" || wear.Id == "cape" ? 25 : 200) + spin, 0);
            float size = Mathf.LerpUnclamped(.15f, 1, k) * (1 + .05f * Mathf.Sin(b * 6)); var on = you.Wearing(wear); if (drop > 0 && on)
            {
                var to = Bounds(on); float d = drop * drop; over = Vector3.Lerp(over, to.center - stage.position, d) + Vector3.up * Mathf.Sin(drop * Mathf.PI) * .25f; size = Mathf.Lerp(size, to.extents.magnitude / Big, d); turn = Quaternion.Slerp(turn, you.T.rotation, d);
            }
            thing.localPosition = over; thing.localRotation = turn; thing.localScale = Vector3.one * size;
        }
        void Hide(bool on) { var o = you.Wearing(wear); if (o) foreach (var r in o.GetComponentsInChildren<Renderer>()) r.enabled = !on; }
        // behind the box, on its toes; one jump into the open box; then very pleased
        void Duck(float dt, float b, float wait)
        {
            var behind = new Vector3(0, .3f, 1.02f); var at = behind; float yaw = 180, glad = 0; bool hold = false;
            if (b < 0) { at.y += Mathf.Abs(Mathf.Sin(t * 5)) * (.1f + wait * .1f); if (wait > 0) at.y = .3f + Mathf.Abs(Mathf.Sin(t * 14)) * .12f; hold = wait <= 0; if (wait > 0) glad = .01f + t - tapped; }
            else
            {
                float k = Mathf.Clamp01((b - .12f) / .5f), a = b - Show - Land; at = Vector3.Lerp(behind, new Vector3(0, .1f, 0), Ease(k)) + Vector3.up * Mathf.Sin(k * Mathf.PI) * .75f; if (k >= 1) glad = b - .61f;
                if (a >= 0) { bool back = wear.Id == "satchel" || wear.Id == "cape"; glad = .01f + a % 5.2f; at.y += a < .5f ? Mathf.Sin(a / .5f * Mathf.PI) * .35f : 0; float show = back ? Ease((a - .5f) / .3f) * (1 - Ease((a - 1.9f) / .4f)) * 160 : 0; yaw += Ease(a / .5f) * 360 + show + (a > .5f ? Mathf.Sin((a - .5f) * 1.1f) * 20 : 0); }
            }
            float viewer = Duckling.Viewer; Duckling.Viewer = 180; you.Pose(new Duckling.Act { At = at, Yaw = yaw, Step = 1, Won = glad, Hit = -1, Hold = hold, Dt = dt }); Duckling.Viewer = viewer;
        }

        // ---- paper and stars ----
        struct Bit { public Vector3 At, V, Axis; public float Turn, Spin, Size; public Color32 C; public bool Star, Rain; }
        readonly List<Bit> bits = new List<Bit>(); readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(), u = new List<Vector3>(); readonly List<Color32> c = new List<Color32>(); readonly List<int> tri = new List<int>();
        static readonly Color32[] Inks = new[] { "f6b51e", "fff3d6", "f0785a", "4f93d8", "ffb3a6", "7cc48f" }.Select(h => (Color32)Models.Hex(h)).ToArray();
        void Throw(int many, Vector3 from, float force)
        {
            for (int i = 0; i < many; i++)
            {
                bool star = i % 5 == 0; float a = UnityEngine.Random.value * Mathf.PI * 2, wide = UnityEngine.Random.Range(.4f, 2.6f);
                bits.Add(new Bit { At = from + UnityEngine.Random.insideUnitSphere * .25f, V = new Vector3(Mathf.Cos(a) * wide, UnityEngine.Random.Range(3f, 8.5f), Mathf.Sin(a) * wide) * force, Axis = UnityEngine.Random.onUnitSphere, Spin = UnityEngine.Random.Range(200, 620), Size = star ? UnityEngine.Random.Range(.09f, .15f) : UnityEngine.Random.Range(.055f, .1f), C = star ? Inks[i % 10 == 0 ? 0 : 1] : Inks[UnityEngine.Random.Range(0, Inks.Length)], Star = star, Rain = i % 3 == 0 });
            }
        }
        void Bits(float dt)
        {
            v.Clear(); n.Clear(); u.Clear(); c.Clear(); tri.Clear();
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i]; b.V = new Vector3(b.V.x, b.V.y - 7 * dt, b.V.z) * Mathf.Exp(-dt * 1.5f); if (b.V.y < -.9f) b.V.y = -.9f; b.At += b.V * dt + Vector3.right * (Mathf.Sin(t * 2.4f + i) * .25f * dt); b.Turn += b.Spin * dt * (b.V.y < 0 ? .5f : 1);
                if (b.At.y < -2.5f) { if (!b.Rain) { bits.RemoveAt(i); continue; } b.At = new Vector3(UnityEngine.Random.Range(-1.5f, 1.5f), 4 + UnityEngine.Random.value, UnityEngine.Random.Range(.5f, 1.9f)); b.V = Vector3.zero; }
                if (b.At.z < .5f && b.V.y < 0) { b.At.x += (b.At.x < 0 ? -1 : 1) * Mathf.Max(0, 1 - Mathf.Abs(b.At.x)) * 3.2f * dt; b.At.z += dt * .5f; } // never in front of its face
                bits[i] = b; var q = Quaternion.AngleAxis(b.Turn, b.Axis); Vector3 x = q * Vector3.right * b.Size, y = q * Vector3.up * b.Size, z = q * Vector3.back; int o = v.Count, m = b.Star ? 11 : 4;
                if (b.Star) { v.Add(b.At); for (int k = 0; k < 10; k++) { float a = k * Mathf.PI / 5, r = k % 2 == 0 ? 1 : .5f; v.Add(b.At + (x * Mathf.Sin(a) + y * Mathf.Cos(a)) * r); tri.Add(o); tri.Add(o + 1 + k); tri.Add(o + 1 + (k + 1) % 10); } }
                else { v.Add(b.At - x - y * .6f); v.Add(b.At - x + y * .6f); v.Add(b.At + x + y * .6f); v.Add(b.At + x - y * .6f); tri.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 }); }
                for (int k = 0; k < m; k++) { n.Add(z); u.Add(new Vector3(0, 0, b.Star ? .35f : .12f)); c.Add(b.C); }
            }
            paper.Clear(); paper.SetVertices(v); paper.SetNormals(n); paper.SetUVs(0, u); paper.SetColors(c); paper.SetTriangles(tri, 0);
        }
    }

    // something you feel in your hand; only on an iPhone
    public static class Buzz
    {
#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void RoadBuzz(int kind);
        public static void Feel(int kind) => RoadBuzz(kind);
#else
        public static void Feel(int kind) { }
#endif
    }

    // a card that comes up from the bottom edge
    public class Rise : MonoBehaviour
    {
        float t; RectTransform r; void Awake() { r = (RectTransform)transform; Update(); }
        void Update() { t += Time.deltaTime; float k = Mathf.Clamp01(t / .32f) - 1; r.anchoredPosition = new Vector2(0, -26 - 460 * -(k * k * k)); if (k >= 0) { r.anchoredPosition = new Vector2(0, -26); enabled = false; } }
    }
}
