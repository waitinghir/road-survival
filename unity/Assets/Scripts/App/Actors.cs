using System.Collections.Generic;
using UnityEngine;

namespace RoadLife.App
{
    // You in a duck raincoat, or one of the three children (a bunny, a bear, a calico cat): how they walk, push, look at traffic, get a fright and are glad to be home. Same moves as acting() in game/template3d.html
    public class Duckling
    {
        public readonly Transform T; readonly Dictionary<string, Transform> p = new Dictionary<string, Transform>(); readonly bool kid; readonly int no;
        public static float Viewer = 180; // the way to the camera
        public const float Size = 1.12f, Leap = .22f; public float Face, Scare = 9, Glad, Low = 1; readonly MeshFilter lips; readonly Mesh dot; float look, lean, reach, fear;
        public Duckling(Transform world, bool kid, int no) { this.kid = kid; this.no = no; T = Models.Make(world, kid ? "kid" + ((no - 1) % 3 + 1) : "you", true, p); p["happy"].gameObject.SetActive(false); lips = p["mouth"].GetComponent<MeshFilter>(); dot = lips.sharedMesh; T.localScale = Vector3.one * (kid ? 1.08f : Size); }

        // hats turn with the head, the rest hangs on the body
        readonly List<Transform> clothes = new List<Transform>(); Transform cape;
        public void Dress(IEnumerable<Closet.Wear> outfit)
        {
            foreach (var c in clothes) if (c) Object.Destroy(c.gameObject); clothes.Clear(); cape = null;
            foreach (var w in outfit) { var t = Models.Make(p[w.Head ? "head" : "body"], w.Model); if (w.Id == "cape") { t.localPosition = new Vector3(0, .47f, 0); cape = t; } clothes.Add(t); }
        }

        public Transform Wearing(Closet.Wear w) => clothes.Find(c => c && c.name == w.Model);

        public struct Act { public Vector3 At; public float Yaw, LookAt, Step, Won, Hit, Dt; public bool Moved, Pushing, Hold, Risk, Bored, HoldsRope; }
        static float Ease(float dt, float speed) => 1 - Mathf.Exp(-dt * speed);
        static Quaternion Turn(float x, float y, float z) => Quaternion.Euler(x * Mathf.Rad2Deg, y * Mathf.Rad2Deg, z * Mathf.Rad2Deg);

        public void Snap(float yaw) { Face = yaw; look = lean = reach = fear = Glad = 0; Scare = 9; }
        public void Pose(Act a)
        {
            float now = Time.time, step = Mathf.Floor((now + no * 1.1f) * 12) / 12, dt = a.Dt, k = a.Step; float at0 = 0; bool won = a.Won > 0, going = a.Moved && k < 1; // still poses change twelve times a second, like stop motion
            Scare += dt; bool jump = Scare >= 0 && Scare < .42f && !won && a.Hit < 0, risk = a.Risk || jump;
            Glad = risk || a.Hit >= 0 ? 0 : Mathf.Max(0, Glad - dt); bool glad = Glad > 0 && !won && !(going && a.Pushing), wave = glad && Glad > .75f && !a.HoldsRope && !going && reach < .3f; if (wave) at0 = Mathf.Abs(Mathf.Sin(Glad * 8)) * .1f;
            Face = Mathf.LerpAngle(Face, a.Yaw, Ease(dt, a.Bored ? 4 : 18)); look = Mathf.Lerp(look, Mathf.Clamp(a.LookAt, -63, 63), Ease(dt, 7));
            float wantLean = going && a.Pushing ? .5f : risk ? -.16f : a.Hold && !won ? .1f : 0, wantReach = going && a.Pushing ? 1 : a.Hold && !won && !risk ? .8f : 0;
            lean = Mathf.Lerp(lean, wantLean, Ease(dt, wantLean > lean ? 26 : 9)); reach = Mathf.Lerp(reach, wantReach, Ease(dt, wantReach > reach ? 30 : 10)); fear = Mathf.Lerp(fear, risk ? 1 : 0, Ease(dt, risk ? 26 : 8));

            Vector3 at = a.At + Vector3.up * at0; if (going) at.y += kid ? Mathf.Abs(Mathf.Sin(k * Mathf.PI * 2 + no)) * .07f : Mathf.Sin(k * Mathf.PI) * .2f; if (won) at.y += Mathf.Abs(Mathf.Sin(a.Won * 7 + no * 1.3f)) * Leap * Low * Mathf.Clamp01(a.Won * 3) * Mathf.Max(.25f, 1 - a.Won / 2.6f); if (jump) at.y += Mathf.Sin(Scare / .42f * Mathf.PI) * .2f;
            if (a.Risk) at.x += (Mathf.FloorToInt(now / .042f) & 1) == 0 ? .012f : -.012f;
            T.localPosition = at; T.localRotation = Quaternion.Euler(kid ? 8 : 14, 0, 0) * Quaternion.Euler(0, Face, 0); // leans back a little, so the face shows from above
            float roll = going ? Mathf.Sin(k * Mathf.PI * (a.Pushing ? 4 : 2)) * (a.Pushing ? .05f : .1f) : Mathf.Sin(now * 2 + no) * (a.Bored ? .07f : .035f), squash = 1 + Mathf.Sin(now * 3.4f + no) * .028f + (going ? Mathf.Sin(k * Mathf.PI) * .08f : 0) - (going && k > .7f ? Mathf.Sin((k - .7f) / .3f * Mathf.PI) * .2f : 0) + (wave ? Mathf.Sin(Glad * 16) * .06f : 0);
            p["body"].localRotation = Turn(lean, 0, -roll); p["body"].localScale = new Vector3(1 / Mathf.Sqrt(squash), squash, 1 / Mathf.Sqrt(squash));
            float toYou = Mathf.SmoothStep(0, 1, (Mathf.Cos((Face + look - Viewer) * Mathf.Deg2Rad) + .5f) / 1.3f); p["head"].localRotation = Quaternion.Euler(0, look, 0) * Turn(-.38f * toYou - lean * .55f, 0, 0);

            if (cape) cape.localRotation = Turn(.05f + .03f * Mathf.Sin(now * 2.3f) + (going ? Mathf.Sin(k * Mathf.PI) * .42f : 0) + (won ? .12f + Mathf.Sin(now * 9) * .1f : 0), 0, Mathf.Sin(now * 1.7f) * .02f);
            float stride = going ? Mathf.Sin(k * Mathf.PI * (a.Pushing || kid ? 4 : 2)) * .8f : 0; p["leg0"].localRotation = Turn(stride - lean, 0, 0); p["leg1"].localRotation = Turn(-stride - lean, 0, 0);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1 : -1, up = fear * (1 - reach * .6f), x = i == 0 ? -stride : stride, z = s * .35f; if (kid) x = i == 1 && a.HoldsRope ? -1.15f : x * .7f;
                if (won) { x = 0; z = s * (2.1f + Mathf.Sin(now * 14 + no) * .35f); }
                else { x = Mathf.Lerp(x, -1.45f, reach) * (1 - up); z = Mathf.Lerp(Mathf.Lerp(z, -s * .1f, reach), s * (1.75f + Mathf.Sin(now * 26 + no) * .45f), up); if (wave && i == 0) z = s * (2.4f + Mathf.Sin(now * 15) * .4f); if (a.Bored && i == 1 && reach < .1f) x += Mathf.Sin(step * 2.6f) * .32f; }
                p["arm" + i].localRotation = Turn(x, 0, -z);
            }
            won |= glad; p["happy"].gameObject.SetActive(won); p["eyes"].gameObject.SetActive(!won); p["mouth"].gameObject.SetActive(!won); bool calm = fear <= .3f && !(going && a.Pushing); var want = calm ? Models.Smile(dot) : dot; if (lips.sharedMesh != want) lips.sharedMesh = want;
            bool blink = (step + no) % 3.4f < .12f; p["eyes"].localScale = new Vector3(1 + fear * .1f, going && a.Pushing ? .3f : fear > .3f ? 1 + fear * .3f : blink ? .15f : 1, 1); p["mouth"].localScale = fear > .3f ? new Vector3(1.15f, 1.7f, 1) : going && a.Pushing ? new Vector3(1.7f, .4f, 1) : Vector3.one;
        }
    }

    // the green front door, and grandma who comes out of it
    public class Homecoming
    {
        readonly Transform home, gran; readonly Transform[] doors = new Transform[2]; readonly Dictionary<string, Transform> p = new Dictionary<string, Transform>();
        Vector3 spot, baby; float viewer = 180; bool right, stairs, lift;
        public bool HasGran => gran; public Transform Gran => gran; public Vector3 GranTop => gran.position + Vector3.up * 1.25f;
        public Homecoming(Transform home, bool metro, bool pram)
        {
            this.home = home; stairs = metro && !pram; lift = metro && pram;
            if (!stairs) for (int i = 0; i < 2; i++) { float s = i == 0 ? -1 : 1; doors[i] = Models.Make(home, lift ? "slide" : "door" + i, false); doors[i].localPosition = lift ? Shut(i, 0) : new Vector3(-s * .268f, 0, -.42f); }
            if (!metro) gran = Models.Make(home, "gran", true, p); Hide(); // she waits at home, not at a station
        }
        // the two glass leaves of a lift slide apart
        static Vector3 Shut(int i, float open) => new Vector3((i == 0 ? 1 : -1) * (.155f + open * .27f), 0, -.1f - i * .012f);
        public Vector3 Door => home.TransformPoint(new Vector3(0, Board.Pavement, .22f));
        // spot: where grandma waits; baby: whom she bends down to; viewer: the way to the camera
        public void Meet(Vector3 spot, Vector3 baby, float viewer) { this.spot = spot; this.baby = baby; this.viewer = viewer; right = Vector3.Dot(Quaternion.Euler(0, viewer, 0) * Vector3.right, spot - baby) > 0; }
        public void Hide() { if (gran) gran.gameObject.SetActive(false); if (!stairs) for (int i = 0; i < 2; i++) if (lift) doors[i].localPosition = Shut(i, 0); else doors[i].localRotation = Quaternion.identity; }
        public void Pose(float w)
        {
            float ease(float at, float secs) => Mathf.SmoothStep(0, 1, (w - at) / secs); float o = ease(.1f, .4f), a = Mathf.Clamp01((w - .35f) / .3f), b = ease(.6f, .5f), bend = ease(2.1f, .4f); bool walk = w > .35f && w < 1.1f, wave = w > 1.05f;
            if (!stairs) for (int i = 0; i < 2; i++) if (lift) doors[i].localPosition = Shut(i, o); else doors[i].localRotation = Quaternion.Euler(0, (i == 0 ? 1 : -1) * o * 110, 0);
            if (!gran) return; gran.gameObject.SetActive(w > .35f); float hop = walk ? Mathf.Abs(Mathf.Sin(w * 15)) * .06f : wave ? Mathf.Abs(Mathf.Sin(w * 7)) * .035f * (1 - bend) : 0; var to = baby - spot;
            gran.position = Vector3.Lerp(home.TransformPoint(new Vector3(0, Board.Pavement, Mathf.Lerp(-.8f, -.2f, a))), spot, b) + Vector3.up * hop;
            float yaw = Mathf.LerpAngle(home.eulerAngles.y, viewer, b); yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, bend * .45f); gran.rotation = Quaternion.Euler(12 * b, 0, 0) * Quaternion.Euler(0, yaw, 0);
            p["body"].localRotation = Quaternion.Euler(bend * 15, 0, walk ? Mathf.Sin(w * 15) * 4.5f : 0);
            for (int i = 0; i < 2; i++) { float s = i == 0 ? 1 : -1, z = Mathf.Lerp(.3f, (i == 0) == right ? 2.45f + Mathf.Sin(w * 13) * .35f : 1.1f + Mathf.Sin(w * 6) * .1f, wave ? ease(1.05f, .2f) * (1 - bend * .6f) : 0); p["arm" + i].localRotation = Quaternion.Euler(-28 * bend, 0, s * z * Mathf.Rad2Deg); }
        }
    }
}
