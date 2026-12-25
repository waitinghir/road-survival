using System.Collections.Generic;
using UnityEngine;

namespace RoadLife.App
{
    // The small life of the street: sparrows that peck about and fly off when you come near, two butterflies, petals on the wind. Nothing here has to do with the rules,
    // so it is all small and pale: yellow, blue, red and green belong to the game.
    public class Critters
    {
        class Bird { public Transform T, L, R; public Vector3 At, From, To; public float Yaw, Wait, Fly = -1, Hop = 1; }
        readonly List<Bird> birds = new List<Bird>(); readonly List<Transform[]> flies = new List<Transform[]>(); readonly List<Transform> petals = new List<Transform>();
        readonly List<Vector3> ground; readonly List<Vector3> homes; readonly System.Random dice = new System.Random(7); readonly Transform cat;
        float R(float a, float b) => a + (float)dice.NextDouble() * (b - a);
        static readonly Color Brown = Models.Hex("a47a58"), Pale = Models.Hex("efe2cc"), Dark = Models.Hex("3a2c25");

        // ground: where a sparrow may sit; bushes: what the butterflies fly around
        public Critters(Transform world, List<Vector3> ground, List<Vector3> bushes, Transform cat)
        {
            this.ground = ground; homes = bushes; this.cat = cat;
            for (int i = 0; i < 5 && ground.Count > 0; i++)
            {
                var b = new Bird { T = Models.Group(world, "sparrow"), At = Spot(), Yaw = R(0, 360), Wait = R(0, 2) }; var k = new Models.Kit();
                k.Ball(Brown, new Vector3(0, .085f, 0), new Vector3(.072f, .066f, .086f)).Ball(Pale, new Vector3(0, .07f, .02f), new Vector3(.062f, .056f, .074f)).Ball(Models.Hex("8a5f42"), new Vector3(0, .158f, .052f), Vector3.one * .056f).Ball(Pale, new Vector3(0, .145f, .068f), new Vector3(.05f, .036f, .044f));
                foreach (int s in new[] { -1, 1 }) k.Ball(Dark, new Vector3(s * .034f, .165f, .093f), Vector3.one * .0115f).Box(Models.Hex("d8a070"), new Vector3(s * .02f, .008f, .01f), new Vector3(.012f, .03f, .03f));
                k.Ball(Dark, new Vector3(0, .148f, .112f), new Vector3(.012f, .01f, .024f)).Box(Models.Hex("7a563c"), new Vector3(0, .1f, -.105f), new Vector3(.04f, .014f, .08f), 0, Quaternion.Euler(18, 0, 0)).Build(b.T, "body", "Moving");
                Transform wing(int s) { var w = Models.Group(b.T, "wing", new Vector3(s * .058f, .11f, .01f)); new Models.Kit().Ball(Models.Hex("86603f"), new Vector3(s * .012f, -.02f, -.015f), new Vector3(.016f, .04f, .068f)).Build(w, "feathers", "Moving", false); return w; }
                b.L = wing(-1); b.R = wing(1); birds.Add(b);
            }
            for (int i = 0; i < 3 && homes.Count > 0; i++)
            {
                var t = Models.Group(world, "butterfly"); var c = new[] { Models.Hex("fff6ea"), Models.Hex("ffd9cb"), Models.Hex("fff0d0") }[i]; var w = new Transform[3]; w[0] = t;
                new Models.Kit().Ball(Dark, Vector3.zero, new Vector3(.008f, .008f, .035f)).Build(t, "body", "Moving", false);
                foreach (int s in new[] { 0, 1 }) { float q = s * 2 - 1; w[s + 1] = Models.Group(t, "wing"); new Models.Kit().Ball(c, new Vector3(q * .045f, 0, .02f), new Vector3(.045f, .004f, .038f), .25f).Ball(c, new Vector3(q * .036f, 0, -.032f), new Vector3(.034f, .004f, .028f), .25f).Build(w[s + 1], "wing", "Moving", false); }
                flies.Add(w);
            }
            for (int i = 0; i < 12; i++) petals.Add(new Models.Kit().Ball(Models.Hex(i % 3 == 0 ? "fff3ea" : "ffcfc8"), Vector3.zero, new Vector3(.034f, .006f, .024f), .2f).Build(world, "petal", "Moving", false));
        }
        Vector3 Spot() => ground[dice.Next(ground.Count)] + new Vector3(R(-.34f, .34f), 0, R(-.34f, .34f));

        public void Move(float dt, Vector3 you, IEnumerable<Vector3> cars)
        {
            float now = Time.time; if (cat) cat.localScale = new Vector3(1, 1 + Mathf.Sin(now * 1.9f) * .035f, 1);
            foreach (var b in birds)
            {
                if (b.Fly >= 0)
                {
                    b.Fly += dt / 1.5f; float k = Mathf.Clamp01(b.Fly), up = Mathf.Sin(k * Mathf.PI) * 1.7f; var p = Vector3.Lerp(b.From, b.To, Mathf.SmoothStep(0, 1, k)) + Vector3.up * up; b.T.localPosition = p; b.T.localRotation = Quaternion.Euler(-24 * Mathf.Cos(k * Mathf.PI), b.Yaw, 0);
                    float flap = Mathf.Sin(now * 48) * 60; b.L.localRotation = Quaternion.Euler(0, 0, -70 + flap); b.R.localRotation = Quaternion.Euler(0, 0, 70 - flap);
                    if (k < 1) continue; b.Fly = -1; b.At = b.To; b.Wait = R(.4f, 1.5f); b.L.localRotation = b.R.localRotation = Quaternion.identity;
                }
                bool scared = (b.At - you).sqrMagnitude < 1.1f; foreach (var c in cars) scared |= (b.At - c).sqrMagnitude < .7f;
                if (scared)
                {
                    b.From = b.At; b.To = Spot(); for (int i = 0; i < 12 && (b.To - you).sqrMagnitude < 5; i++) b.To = Spot(); var d = b.To - b.From; b.Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; b.Fly = 0; continue;
                }
                b.Wait -= dt; if (b.Wait < 0) { b.Wait = R(.5f, 2.6f); b.Hop = 0; b.Yaw += R(-70, 70); b.From = b.At; var to = b.At + Quaternion.Euler(0, b.Yaw, 0) * Vector3.forward * .14f; if (ground.Exists(g => Mathf.Abs(g.x - to.x) < .42f && Mathf.Abs(g.z - to.z) < .42f)) b.At = to; }
                b.Hop = Mathf.Min(1, b.Hop + dt * 5); float peck = b.Hop >= 1 && b.Wait > .3f && b.Wait < .9f ? Mathf.Abs(Mathf.Sin(b.Wait * 16)) * 42 : 0;
                b.T.localPosition = Vector3.Lerp(b.From == default ? b.At : b.From, b.At, b.Hop) + Vector3.up * Mathf.Sin(b.Hop * Mathf.PI) * .09f; b.T.localRotation = Quaternion.Euler(peck, b.Yaw, 0);
            }
            for (int i = 0; i < flies.Count; i++)
            {
                var w = flies[i]; float a = now * .55f + i * 2.4f; var home = homes[i * 5 % homes.Count]; var p = home + new Vector3(Mathf.Sin(a * 1.3f) * .8f + Mathf.Sin(a * 3.1f) * .2f, .75f + Mathf.Sin(a * 2.7f) * .2f + Mathf.Sin(now * 9 + i) * .025f, Mathf.Cos(a) * .7f); var d = p - w[0].localPosition;
                if (d.sqrMagnitude > 1e-6f) w[0].localRotation = Quaternion.Slerp(w[0].localRotation, Quaternion.LookRotation(new Vector3(d.x, d.y * .4f, d.z)), dt * 5); w[0].localPosition = p; float flap = 20 + Mathf.Abs(Mathf.Sin(now * 11 + i)) * 62; w[1].localRotation = Quaternion.Euler(0, 0, -flap); w[2].localRotation = Quaternion.Euler(0, 0, flap);
            }
            // petals go round in a box that comes along with you
            for (int i = 0; i < petals.Count; i++)
            {
                float s = i * 1.7f, x = Mathf.Repeat(now * (.35f + i % 4 * .06f) + s * 2.3f - you.x, 9) - 4.5f + you.x, y = 3 - Mathf.Repeat(now * (.28f + i % 3 * .05f) + s, 3), z = Mathf.Repeat(s * 3.9f - you.z, 11) - 4 + you.z;
                petals[i].localPosition = new Vector3(x + Mathf.Sin(now * 1.3f + s) * .25f, y + .1f, z + Mathf.Cos(now + s) * .2f); petals[i].localRotation = Quaternion.Euler(now * 70 + s * 50, now * 40, Mathf.Sin(now * 2 + s) * 50); petals[i].localScale = Vector3.one * Mathf.Min(1, y * 3, (3 - y) * 3, (4.5f - Mathf.Abs(x - you.x)) * 2);
            }
        }
    }
}
