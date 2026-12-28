using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RoadLife.App
{
    // Small helpers that build the interface in code. Sizes are in points on a phone 390 wide.
    public static class Ui
    {
        public static readonly Color Paper = Models.Hex("f5eede"), Ink = Models.Hex("33302e"), Soft = Models.Hex("655d54"), Line = Models.Hex("e4d9c6"), Main = Models.Hex("edb93a"), Plain = Models.Hex("ece2d0"), Star = Models.Hex("eeb021");
        static readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();
        // our own Traditional Chinese font, Iansui (handwriting, one weight; Unity thickens it for headings): with the phone's fonts, Unity picks the Simplified one, which puts commas in the corner
        static Font font; static Font F => font ? font : font = Resources.Load<Font>("Fonts/Iansui-Regular");

        // white shapes with soft edges; x and y run from -1 to 1
        static Sprite Draw(string key, int n, Func<float, float, bool> inside, Vector4 border = default)
        {
            if (icons.TryGetValue(key, out var s) && s) return s;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int hit = 0;
                    for (int i = 0; i < 16; i++) if (inside(((x + (i % 4 + .5f) / 4) / n - .5f) * 2, ((y + (i / 4 + .5f) / 4) / n - .5f) * 2)) hit++;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(hit * 255 / 16));
                }
            tex.SetPixels32(px); tex.Apply();
            return icons[key] = Sprite.Create(tex, new Rect(0, 0, n, n), Vector2.one / 2, 800, 0, SpriteMeshType.FullRect, border);
        }
        static Sprite Round => Draw("round", 128, (x, y) => x * x + y * y <= 1, Vector4.one * 63);

        static bool InStar(float x, float y)
        {
            float w = 2 * Mathf.PI / 5, a = Mathf.Atan2(x, y), r = Mathf.Sqrt(x * x + y * y), b = Mathf.Abs(Mathf.Repeat(a + w / 2, w) - w / 2);
            Vector2 tip = new Vector2(0, .96f), notch = new Vector2(Mathf.Sin(w / 2), Mathf.Cos(w / 2)) * .5f, p = new Vector2(Mathf.Sin(b), Mathf.Cos(b)) * r, e = notch - tip;
            return e.x * (p.y - tip.y) - e.y * (p.x - tip.x) <= 0;
        }
        static bool InLock(float x, float y)
        {
            float q = x * x + (y - .2f) * (y - .2f);
            return Mathf.Abs(x) < .62f && y < .12f && y > -.8f || y >= .12f && q < .23f && q > .09f;
        }
        // solid at the top, gone at the bottom
        public static Sprite Fade
        {
            get
            {
                if (icons.TryGetValue("fade", out var s) && s) return s;
                var t = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; for (int y = 0; y < 64; y++) t.SetPixel(0, y, new Color(1, 1, 1, Mathf.SmoothStep(0, 1, y / 40f))); t.Apply();
                return icons["fade"] = Sprite.Create(t, new Rect(0, 0, 1, 64), Vector2.one / 2);
            }
        }
        public static Sprite Icon(string name)
        {
            switch (name)
            {
                case "star": return Draw(name, 96, InStar);
                case "gift": return Draw(name, 64, (x, y) => Mathf.Abs(x) < .72f && y < .3f && y > -.8f && Mathf.Abs(x) > .1f && Mathf.Abs(y - .02f) > .07f || Mathf.Abs(new Vector2(Mathf.Abs(x) - .3f, y - .55f).magnitude - .22f) < .09f);
                case "lock": return Draw(name, 64, InLock);
                case "left": return Draw(name, 64, (x, y) => Mathf.Abs(Mathf.Abs(y) - (x + .45f)) < .2f && x < .42f);
                default: return Draw("menu", 64, (x, y) => Mathf.Abs(x) < .62f && (Mathf.Abs(y) < .1f || Mathf.Abs(Mathf.Abs(y) - .46f) < .1f));
            }
        }

        public static RectTransform Rect(Transform p, string name)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(p, false); r.gameObject.layer = 5; return r;
        }
        public static RectTransform Fill(this RectTransform r, float l = 0, float b = 0, float ri = 0, float t = 0)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(-ri, -t); return r;
        }
        // a fixed size at one spot of the parent; (0,0) bottom left, (1,1) top right
        public static RectTransform Pin(this RectTransform r, float ax, float ay, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(ax, ay); r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h); return r;
        }
        // size inside a row or column; -1 = take what is left (width) or what it needs (height)
        public static RectTransform Size(this RectTransform r, float w, float h)
        {
            var e = r.gameObject.AddComponent<LayoutElement>();
            if (w >= 0) { e.preferredWidth = e.minWidth = w; e.flexibleWidth = 0; } else e.flexibleWidth = 1;
            if (h >= 0) e.minHeight = e.preferredHeight = h;
            return r;
        }

        public static Image Panel(Transform p, string name, Color c, float radius = 0, bool touch = true)
        {
            var i = Rect(p, name).gameObject.AddComponent<Image>(); i.color = c; i.raycastTarget = touch;
            if (radius > 0) { i.sprite = Round; i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 8 / radius; }
            return i;
        }
        public static Image Pic(Transform p, string icon, Color c, float size)
        {
            var i = Rect(p, icon).gameObject.AddComponent<Image>(); i.sprite = Icon(icon); i.color = c; i.raycastTarget = false; i.preserveAspect = true;
            i.rectTransform.Size(size, size); i.rectTransform.sizeDelta = Vector2.one * size; return i;
        }
        public static Text Label(Transform p, string s, float size, Color c, bool bold = false, TextAnchor at = TextAnchor.MiddleLeft)
        {
            var t = Rect(p, "text").gameObject.AddComponent<Text>();
            t.font = F; t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; t.text = s; t.fontSize = Mathf.RoundToInt(bold ? size : size + 1); t.color = c; t.alignment = at; t.lineSpacing = 1.16f;
            t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.gameObject.AddComponent<LineBreaks>(); return t;
        }

        public static RectTransform Col(Transform p, string name, float gap, int pad = 0) { var r = Rect(p, name); Flow(r, true, gap, new RectOffset(pad, pad, pad, pad)); return r; }
        public static RectTransform Row(Transform p, string name, float gap, int pad = 0) { var r = Rect(p, name); Flow(r, false, gap, new RectOffset(pad, pad, pad, pad)); return r; }
        public static HorizontalOrVerticalLayoutGroup Flow(Transform r, bool down, float gap, RectOffset pad)
        {
            HorizontalOrVerticalLayoutGroup g; if (down) g = r.gameObject.AddComponent<VerticalLayoutGroup>(); else g = r.gameObject.AddComponent<HorizontalLayoutGroup>();
            g.spacing = gap; g.padding = pad; g.childControlHeight = g.childControlWidth = true; g.childForceExpandHeight = false; g.childForceExpandWidth = down; g.childAlignment = down ? TextAnchor.UpperCenter : TextAnchor.MiddleLeft; return g;
        }

        public static Button Button(Transform p, string name, string label, Action go, bool main = false, float h = 52)
        {
            var i = Panel(p, name, main ? Main : Plain, 9); i.rectTransform.Size(-1, h);
            var b = i.gameObject.AddComponent<Button>(); b.targetGraphic = i; b.navigation = new Navigation { mode = Navigation.Mode.None };
            var c = b.colors; c.pressedColor = new Color(.82f, .82f, .82f); c.disabledColor = new Color(1, 1, 1, .45f); c.fadeDuration = .05f; b.colors = c;
            if (label != null) Label(i.transform, label, 17, Ink, true, TextAnchor.MiddleCenter).rectTransform.Fill(8, 0, 8, 0);
            b.onClick.AddListener(() => { App.I.Sound.Tap(); go(); }); return b;
        }
        // a round button at the bottom, left (0) or right (1), with a thick edge like a wooden counter
        public static Button Coin(Transform p, string name, string label, int side, float d, int size, Action go)
        {
            var c = side == 1 ? Main : Paper; var under = Panel(p, name + "-edge", new Color(c.r * .8f, c.g * .78f, c.b * .72f), d / 2, false); under.rectTransform.Pin(side, 0, side == 1 ? -20 : 20, 12, d, d);
            var b = Button(p, name, null, go); b.image.color = c; b.image.pixelsPerUnitMultiplier = 16 / d; b.image.rectTransform.Pin(side, 0, side == 1 ? -20 : 20, 18, d, d); Label(b.transform, label, size, Ink, true, TextAnchor.MiddleCenter).rectTransform.Fill(); return b;
        }
        // the same in the middle, white: how many hints are left or, while one is showing the way, for how many more steps
        public static Button HintCoin(Transform p, Action go, out Text label)
        {
            const float d = 72; var under = Panel(p, "hint-edge", Color.white, d / 2, false); under.rectTransform.Pin(.5f, 0, -13, 12, d, d);
            var b = Button(p, "hint", null, go); b.image.pixelsPerUnitMultiplier = 16 / d; b.image.rectTransform.Pin(.5f, 0, -13, 18, d, d); label = Label(b.transform, "", 16, Ink, true, TextAnchor.MiddleCenter); label.rectTransform.Fill(); return b;
        }
        public static void HintSays(Button b, Text label, string big, string small, bool on)
        {
            var c = on ? Models.Push : Models.Hex("fdf8ec"); b.image.color = c; b.transform.parent.Find("hint-edge").GetComponent<Image>().color = new Color(c.r * .8f, c.g * .78f, c.b * .72f);
            label.color = on ? Color.white : Ink; label.text = $"{big}\n<size=13>{small}</size>";
        }
        // five steps to the next gift: which are done, which one is on
        public static void Five(Transform p, int from, int at, Func<int, bool> done, bool hard)
        {
            var r = Row(p, "five", 0); r.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            for (int i = 0; i < 5; i++)
            {
                bool on = from + i == at, was = done(from + i), last = i == 4; float d = last ? 40 : 32; if (i > 0) Panel(r, "line", was || on ? Main : Line, 0, false).rectTransform.Size(20, 4);
                var ring = Panel(r, "stop", on ? Ink : was ? Main : Line, d / 2, false); ring.rectTransform.Size(d, d); var face = Panel(ring.transform, "face", on ? Color.white : was ? Main : Plain, d / 2 - 3, false); face.rectTransform.Fill(3, 3, 3, 3);
                if (last) Pic(ring.transform, hard ? "star" : "gift", was || on ? Ink : Soft, 20).rectTransform.Pin(.5f, .5f, 0, 0, 20, 20); else Label(ring.transform, (from + i + 1).ToString(), 14, was || on ? Ink : Soft, true, TextAnchor.MiddleCenter).rectTransform.Fill();
            }
        }
        // something new is waiting here
        public static void Dot(Transform p) { var o = Panel(p, "news", Paper, 9, false); o.rectTransform.Pin(1, 1, 5, 5, 18, 18); Panel(o.transform, "dot", Models.Goal, 6, false).rectTransform.Fill(3, 3, 3, 3); }
        public static readonly Color Coins = Models.Hex("fdf8ec");
        // a gift box that opens: the lid flies off, and the new thing to wear and a hint come up out of it
        public static void Present(Transform p, int now, Texture thing, Action open)
        {
            var area = Rect(p, "present").Size(-1, 196); var a = area.gameObject.AddComponent<Unwrap>(); a.Open = open; a.Now = now; Color box = Models.Goal, dark = new Color(box.r * .8f, box.g * .8f, box.b * .8f), band = Coins;
            var coin = Rect(area, "coin"); coin.Pin(.5f, 0, 0, 0, 84, 90); Panel(coin, "edge", new Color(band.r * .8f, band.g * .78f, band.b * .72f), 42, false).rectTransform.Pin(.5f, 0, 0, 0, 84, 84); var face = Panel(coin, "face", band, 42, false); face.rectTransform.Pin(.5f, 0, 0, 6, 84, 84); a.Says = Label(face.transform, "", 18, Ink, true, TextAnchor.MiddleCenter); a.Says.rectTransform.Fill(); a.Coin = coin;
            var big = Rect(area, "thing"); big.Pin(.5f, 0, 0, 0, 108, 114); Panel(big, "edge", new Color(band.r * .8f, band.g * .78f, band.b * .72f), 54, false).rectTransform.Pin(.5f, 0, 0, 0, 108, 108); var front = Panel(big, "face", band, 54, false); front.rectTransform.Pin(.5f, 0, 0, 6, 108, 108); var pic = Rect(front.transform, "picture").gameObject.AddComponent<RawImage>(); pic.texture = thing; pic.raycastTarget = false; pic.rectTransform.Pin(.5f, .5f, 0, 0, 78, 78); a.Thing = big;
            var body = Panel(area, "body", box, 8, false).rectTransform; body.Pin(.5f, 0, 0, 0, 112, 74); Panel(body, "band", band, 0, false).rectTransform.Pin(.5f, 0, 0, 0, 18, 74); a.Body = body;
            var lid = Rect(area, "lid"); lid.Pin(.5f, 0, 0, 66, 128, 26); lid.pivot = new Vector2(.5f, .5f); lid.anchoredPosition = new Vector2(0, 79); a.Lid = lid; a.Fade = lid.gameObject.AddComponent<CanvasGroup>();
            foreach (float s in new[] { -1f, 1f }) { var bow = Panel(lid, "bow", band, 9, false).rectTransform; bow.Pin(.5f, 1, s * 14, 12, 30, 18); bow.localRotation = Quaternion.Euler(0, 0, s * 24); }
            Panel(lid, "top", dark, 7, false).rectTransform.Fill(); Panel(lid, "band", band, 0, false).rectTransform.Pin(.5f, 0, 0, 0, 18, 26);
        }
        public static Button IconButton(Transform p, string name, string icon, Color back, Action go)
        {
            var b = Button(p, name, null, go); b.image.color = back; Pic(b.transform, icon, Ink, 20).rectTransform.Pin(.5f, .5f, 0, 0, 20, 20); return b;
        }
        public static void Stars(Transform p, int n, float size)
        {
            var r = Row(p, "stars", size * .16f); r.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            for (int i = 0; i < 3; i++) Pic(r, "star", i < n ? Star : Line, size);
        }
        // a few big words with a thick edge, a little askew, that jump out at you
        public static RectTransform Shout(Transform p, string s, Color edge)
        {
            var r = Rect(p, "shout"); r.anchorMin = r.anchorMax = new Vector2(.5f, .8f); r.sizeDelta = new Vector2(380, 90); r.localRotation = Quaternion.Euler(0, 0, 5);
            for (int i = 0; i <= 20; i++) { float a = i * Mathf.PI / 10; var t = Label(r, s, 60, i < 20 ? edge : Color.white, true, TextAnchor.MiddleCenter); t.rectTransform.Fill(); t.rectTransform.anchoredPosition = i < 20 ? new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 6 : Vector2.zero; }
            r.gameObject.AddComponent<Pop>(); return r;
        }
        // a little name plate with a point, that floats over something
        public static Image Tag(Transform p, string name, string s, Color back, Color ink, bool big = false)
        {
            float h = big ? 38 : 31, size = big ? 20 : 16; var i = Panel(p, name, back, 5, false); i.rectTransform.anchorMin = i.rectTransform.anchorMax = Vector2.zero; i.rectTransform.pivot = new Vector2(.5f, 0); i.rectTransform.sizeDelta = new Vector2(Wide(s, size) + 22, h);
            var tail = Rect(i.transform, "tail").gameObject.AddComponent<Image>(); tail.sprite = Draw("tail", 64, (x, y) => Mathf.Abs(x) < (y + 1) / 2); tail.color = back; tail.raycastTarget = false; tail.rectTransform.Pin(.5f, 0, 0, 0, 14, 9); tail.rectTransform.pivot = new Vector2(.5f, 1); tail.rectTransform.anchoredPosition = new Vector2(0, 1);
            Label(i.transform, s, size, ink, true, TextAnchor.MiddleCenter).rectTransform.Fill(); i.gameObject.SetActive(false); return i;
        }
        // a paper bubble with a point, one or two lines, that floats over the duck
        public static Image Bubble(Transform p, string s, Color back, Color ink)
        {
            var lines = s.Split('\n'); float w = 0; foreach (var l in lines) w = Mathf.Max(w, Wide(l, 18)); var i = Tag(p, "bubble", s, back, ink, true); i.rectTransform.sizeDelta = new Vector2(w + 32, lines.Length * 24 + 16);
            i.GetComponentInChildren<Text>(true).fontSize = 18; i.gameObject.SetActive(true); i.gameObject.AddComponent<Pop>(); return i;
        }
        public static void Rename(Image tag, string s) { var t = tag.GetComponentInChildren<Text>(true); if (t.text == s) return; t.text = s; tag.rectTransform.sizeDelta = new Vector2(Wide(s, t.fontSize) + 22, tag.rectTransform.sizeDelta.y); }
        public static void Flip(Image tag, bool up) { var r = (RectTransform)tag.transform.GetChild(0); r.localRotation = Quaternion.Euler(0, 0, up ? 180 : 0); r.anchorMin = r.anchorMax = new Vector2(.5f, up ? 1 : 0); r.anchoredPosition = new Vector2(0, up ? -1 : 1); }
        static float Wide(string s, float size) { float w = 0; foreach (char c in s) w += c < 128 ? .56f : 1; return w * size; }
    }

    // tells where a finger touched it, 0..1 on the screen
    public class TapPad : MonoBehaviour, IPointerClickHandler
    {
        public Action<Vector2> Tapped;
        public void OnPointerClick(PointerEventData e) { var r = (RectTransform)transform; if (RectTransformUtility.ScreenPointToLocalPointInRectangle(r, e.position, e.enterEventCamera, out var p)) Tapped?.Invoke(new Vector2((p.x - r.rect.x) / r.rect.width, (p.y - r.rect.y) / r.rect.height)); }
    }

    // comes in larger than it is and settles
    public class Pop : MonoBehaviour
    {
        public float Wait; public Action Then; float t;
        void OnEnable() => transform.localScale = Vector3.zero;
        void Update() { t += Time.deltaTime; float k = Mathf.Clamp01((t - Wait) / .24f); if (k > 0 && Then != null) { Then(); Then = null; } transform.localScale = Vector3.one * (k <= 0 ? 0 : 1 + 2.6f * Mathf.Pow(k - 1, 3) + 1.6f * Mathf.Pow(k - 1, 2)); }
    }

    public class Unwrap : MonoBehaviour
    {
        public Action Open; public int Now; public Text Says; public RectTransform Coin, Thing, Body, Lid; public CanvasGroup Fade; float t;
        void Start() => Update();
        void Update()
        {
            t += Time.deltaTime; float shake = t < .5f ? Mathf.Sin(t * 45) * 4 * Mathf.Clamp01(t * 4) : 0, o = Mathf.Clamp01((t - .5f) / .55f), up = Mathf.Clamp01((t - .55f) / .5f), e = 1 + 2.6f * Mathf.Pow(up - 1, 3) + 1.6f * Mathf.Pow(up - 1, 2);
            if (t > .5f && Open != null) { Open(); Open = null; }
            Body.localRotation = Quaternion.Euler(0, 0, shake); Lid.localRotation = Quaternion.Euler(0, 0, shake - o * 70); Lid.anchoredPosition = new Vector2(o * 110, 79 + Mathf.Sin(o * 2.4f) * 70); Fade.alpha = 1 - Mathf.Clamp01((o - .55f) / .45f);
            Coin.anchoredPosition = new Vector2(Mathf.LerpUnclamped(0, 62, e), Mathf.LerpUnclamped(0, 88, e)); Thing.anchoredPosition = new Vector2(Mathf.LerpUnclamped(0, -46, e), Mathf.LerpUnclamped(0, 80, e)); Thing.localScale = Vector3.one * Mathf.LerpUnclamped(.6f, 1, e); Thing.gameObject.SetActive(up > 0); Coin.localScale = Vector3.one * Mathf.LerpUnclamped(.6f, 1, e); Coin.gameObject.SetActive(up > 0);
            // one more than before
            float count = Mathf.Clamp01((t - 1.35f) / .3f); Says.text = $"提示\n<size=15>剩 {(count > 0 ? Now : Now - 1)} 個</size>"; Says.transform.localScale = Vector3.one * (1 + Mathf.Sin(count * Mathf.PI) * .25f);
        }
    }

    // Unity breaks Chinese lines anywhere; this takes one character along when a line would begin with a full stop or a closing bracket.
    [RequireComponent(typeof(Text))]
    public class LineBreaks : MonoBehaviour
    {
        const string Never = "。，、！？：；」）"; string made; float width;
        void LateUpdate()
        {
            var t = GetComponent<Text>(); float w = t.rectTransform.rect.width; if (w < 20 || t.text == made && Mathf.Approximately(w, width)) return;
            string s = t.text == made ? t.text.Replace("\u200b\n", "") : t.text; width = w; var g = new TextGenerator(); var set = t.GetGenerationSettings(new Vector2(w, 0));
            for (int round = 0; round < 6; round++)
            {
                g.Populate(s, set); int cut = -1;
                for (int i = 1; i < g.lineCount && cut < 0; i++) { int at = g.lines[i].startCharIdx; if (at > 1 && at < s.Length && Never.IndexOf(s[at]) >= 0) { cut = at - 1; while (cut > 1 && Never.IndexOf(s[cut]) >= 0) cut--; } }
                if (cut < 0) break; s = s.Insert(cut, "\u200b\n");
            }
            made = s; if (t.text != s) t.text = s;
        }
    }

    // A swipe is a step, the moment the thumb has said which way; it doesn't wait for the finger to lift.
    public class SwipePad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IInitializePotentialDragHandler
    {
        public Action<Vector2> Swiped; public Action<Vector2> Tapped; Vector2 from; bool ready;
        public void OnInitializePotentialDrag(PointerEventData e) { e.useDragThreshold = false; }
        public void OnPointerDown(PointerEventData e) { from = e.position; ready = true; }
        public void OnPointerUp(PointerEventData e) { if (ready) Tapped?.Invoke(e.position); ready = false; }
        public void OnDrag(PointerEventData e)
        {
            var d = e.position - from; float far = 24 * GetComponentInParent<Canvas>().scaleFactor;
            if (!ready || Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)) < far) return;
            ready = false; Swiped?.Invoke(d);
        }
    }
}
