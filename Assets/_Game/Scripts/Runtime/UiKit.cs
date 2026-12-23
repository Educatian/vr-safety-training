using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Jobsite.Runtime
{
    // One visual language for every screen (menu, tablet, HUD, pause, debrief): graphite panels, safety amber, one
    // condensed display face and one text face, 9-slice shapes and stroke icons drawn at start-up (no texture download,
    // no missing glyphs in the browser, which has no fallback fonts).
    public static class UiKit
    {
        // ---- palette (text pairs checked for at least 4.5:1 on Surface) ----
        public static readonly Color Bg = Hex(0x0B0F12), Surface = Hex(0x141B20), Raised = Hex(0x202A31), Hover = Hex(0x2C3942), Line = Hex(0x3A4852);
        public static readonly Color Ink = Hex(0xF3F6F4), Soft = Hex(0xC4CFD1), Muted = Hex(0x93A1A6);
        public static readonly Color Accent = Hex(0xFFB81C), AccentHot = Hex(0xFFD05C), OnAccent = Hex(0x17130A);
        public static readonly Color Info = Hex(0x7CD4F5), Good = Hex(0x6FDC8C), Bad = Hex(0xFF7A66);
        public static readonly Color GoodFill = Hex(0x17442A), BadFill = Hex(0x54211B), InfoFill = Hex(0x173D4D), AccentFill = Hex(0x4A3608);

        static Color Hex(int v) => new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, 1f);
        public static Color A(Color c, float a) { c.a = a; return c; }

        static Font display, body;
        public static Font Display => display != null ? display : display = Load("BarlowCondensed-Bold");
        public static Font Body => body != null ? body : body = Load("Barlow-Medium");
        static Font Load(string n) => Resources.Load<Font>("Fonts/" + n) ?? Resources.Load<Font>("Fonts/BarlowCondensed-SemiBold") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // ---- shapes ----
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        const int Px = 64, R = 20;                 // 64 px tile, 20 px corner; pixelsPerUnitMultiplier sets the drawn radius

        public static Sprite Round => Get("round", () => Shape((x, y) => Mathf.Clamp01(0.5f - Rounded(x, y, 1f, R)), R + 2));
        public static Sprite Ring => Get("ring", () => Shape((x, y) => { var d = Rounded(x, y, 1f, R); return Mathf.Clamp01(0.5f - d) * Mathf.Clamp01(d + 3.5f); }, R + 2));
        public static Sprite Shadow => Get("shadow", () => Shape((x, y) => { var k = Mathf.Clamp01(-Rounded(x, y, 0f, 26f) / 22f); return k * k * (3f - 2f * k); }, 28));
        public static Sprite Dot => Get("dot", () => Shape((x, y) => Mathf.Clamp01(Px / 2f - 1f - Vector2.Distance(new Vector2(x, y), Vector2.one * Px / 2f)), 0));
        public static Sprite Circle => Get("circle", () => Shape((x, y) => { var d = Vector2.Distance(new Vector2(x, y), Vector2.one * Px / 2f); return Mathf.Clamp01(Px / 2f - 1f - d) * Mathf.Clamp01(d - Px / 2f + 7f); }, 0));
        // Soft light from the top of a panel, and the dark falloff used behind text on top of the 3D view.
        public static Sprite Sheen => Get("sheen", () => Shape((x, y) => Mathf.Pow(y / Px, 2.2f), 0));
        public static Sprite FadeLeft => Get("fadeleft", () => Shape((x, y) => Mathf.SmoothStep(1f, 0f, x / Px), 0));
        // Clear centre, solid rim: edge glow for impacts, stretched over the whole view.
        public static Sprite Rim => Get("rim", () => Shape((x, y) => { var d = Vector2.Distance(new Vector2(x, y), Vector2.one * Px / 2f) / (Px * .72f); return Mathf.Pow(Mathf.InverseLerp(.45f, 1f, d), 1.8f); }, 0));
        // Diagonal hazard tape: tiled along an edge as the one decorative motif.
        public static Sprite Tape => Get("tape", () =>
        {
            var s = Shape((x, y) => Mathf.Clamp01(Mathf.Abs(Mathf.Repeat(x + y, Px) - Px / 2f) - Px / 4f + 0.5f), 0);
            s.texture.wrapMode = TextureWrapMode.Repeat; return s;
        });

        static Sprite Get(string key, System.Func<Sprite> make) => sprites.TryGetValue(key, out var s) && s != null ? s : sprites[key] = make();

        // Signed distance to a rounded rectangle inset by `pad` inside the tile (negative inside).
        static float Rounded(float x, float y, float pad, float r)
        {
            var h = Px / 2f - pad - r;
            float qx = Mathf.Abs(x - Px / 2f) - h, qy = Mathf.Abs(y - Px / 2f) - h;
            return new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
        }

        static Sprite Shape(System.Func<float, float, float> alpha, int border)
        {
            var t = new Texture2D(Px, Px, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.DontSave };
            var px = new Color32[Px * Px];
            for (var y = 0; y < Px; y++) for (var x = 0; x < Px; x++)
                px[y * Px + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(alpha(x + .5f, y + .5f))));
            t.SetPixels32(px); t.Apply(true, false);
            return Sprite.Create(t, new Rect(0, 0, Px, Px), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, Vector4.one * border);
        }

        // ---- icons: strokes on a 24 x 24 grid (y down), rasterised once ----
        static readonly Dictionary<string, string> Strokes = new Dictionary<string, string>
        {
            ["check"] = "4,13 9,18 20,6", ["cross"] = "6,6 18,18|18,6 6,18", ["arrow"] = "4,12 20,12|13,5 20,12 13,19", ["back"] = "20,12 4,12|11,5 4,12 11,19",
            ["chevron"] = "9,5 16,12 9,19", ["warn"] = "12,3 22,20 2,20 12,3|12,10 12,14|12,17 12,17.2", ["info"] = "O12,12,9|12,11 12,17|12,7 12,7.2",
            ["lock"] = "5,11 19,11 19,21 5,21 5,11|8,11 8,7 10,4 14,4 16,7 16,11", ["clock"] = "O12,12,9|12,7 12,12 16,14", ["camera"] = "2,7 7,7 9,4 15,4 17,7 22,7 22,20 2,20 2,7|O12,13,4",
            ["pin"] = "12,22 5,13 5,8 8,4 12,3 16,4 19,8 19,13 12,22|O12,9.5,2", ["shield"] = "12,2 20,5 20,12 17,18 12,22 7,18 4,12 4,5 12,2|8,12 11,15 16,9",
            ["stop"] = "8,2 16,2 22,8 22,16 16,22 8,22 2,16 2,8 8,2|8,12 16,12", ["sound"] = "3,9 7,9 12,4 12,20 7,15 3,15 3,9|16,9 17,12 16,15|19,6 21,12 19,18",
            ["mute"] = "3,9 7,9 12,4 12,20 7,15 3,15 3,9|16,9 22,15|22,9 16,15", ["user"] = "O12,8,4|4,21 5,17 8,15 16,15 19,17 20,21", ["list"] = "4,6 5,6|9,6 20,6|4,12 5,12|9,12 20,12|4,18 5,18|9,18 20,18",
            ["star"] = "12,3 14.8,9 21,9.7 16.4,14 17.6,20.5 12,17.3 6.4,20.5 7.6,14 3,9.7 9.2,9 12,3", ["play"] = "7,4 20,12 7,20 7,4", ["pause"] = "8,5 8,19|16,5 16,19", ["gear"] = "O12,12,3.5|O12,12,7|12,2 12,5|12,19 12,22|2,12 5,12|19,12 22,12|5,5 7,7|17,17 19,19|19,5 17,7|7,17 5,19",
            ["radio"] = "7,9 17,9 17,22 7,22 7,9|9,9 9,2|10,13 14,13|10,16 14,16", ["bulb"] = "9,18 9,15 6,11 6,8 9,4 15,4 18,8 18,11 15,15 15,18 9,18|10,21 14,21", ["book"] = "12,6 9,4 3,4 3,19 9,19 12,21 15,19 21,19 21,4 15,4 12,6|12,6 12,21",
            ["ruler"] = "2,16 16,2 22,8 8,22 2,16|6,12 8,14|10,8 13,11|14,4 16,6", ["heat"] = "12,2 17,9 18,14 15,20 12,21 9,20 6,14 8,10 11,12 12,2", ["mouse"] = "8,2 16,2 19,6 19,18 16,22 8,22 5,18 5,6 8,2|12,6 12,10",
            ["wrench"] = "14,10 5,19 3,21|14,10 14,5 18,2 18,6 22,6 19,10 14,10",
        };

        public static Sprite Icon(string name) => Get("icon_" + name, () =>
        {
            var segs = new List<(Vector2 a, Vector2 b)>(); var rings = new List<(Vector2 c, float r)>();
            if (!Strokes.TryGetValue(name, out var def)) def = Strokes["info"];
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var part in def.Split('|'))
            {
                if (part[0] == 'O') { var v = part.Substring(1).Split(','); rings.Add((new Vector2(float.Parse(v[0], inv), 24 - float.Parse(v[1], inv)), float.Parse(v[2], inv))); continue; }
                Vector2? last = null;
                foreach (var pt in part.Split(' '))
                {
                    var v = pt.Split(','); var p = new Vector2(float.Parse(v[0], inv), 24 - float.Parse(v[1], inv));
                    if (last.HasValue) segs.Add((last.Value, p));
                    last = p;
                }
            }
            const float k = 24f / Px, half = 1.05f;
            return Shape((x, y) =>
            {
                var p = new Vector2(x * k, y * k); var d = 99f;
                foreach (var (a, b) in segs) { var ab = b - a; var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude)); d = Mathf.Min(d, Vector2.Distance(p, a + ab * t)); }
                foreach (var (c, r) in rings) d = Mathf.Min(d, Mathf.Abs(Vector2.Distance(p, c) - r));
                return Mathf.Clamp01((half - d) / k + 0.5f);
            }, 0);
        });

        // ---- building blocks ----
        public static RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false); rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        // Turn any Image into a rounded panel: radius in canvas units.
        public static Image Skin(Image img, Color color, float radius = 10f, bool ring = false)
        {
            img.sprite = ring ? Ring : Round; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = R / Mathf.Max(1f, radius); img.color = color;
            return img;
        }

        public static RectTransform Box(Transform parent, string name, Vector2 min, Vector2 max, Color color, float radius = 10f)
        {
            var rt = Rect(parent, name, min, max);
            Skin(rt.gameObject.AddComponent<Image>(), color, radius);
            return rt;
        }

        // A raised card: soft shadow, body, hairline edge and a faint light from above.
        public static RectTransform Card(Transform parent, string name, Vector2 min, Vector2 max, Color color, float radius = 14f)
        {
            var rt = Box(parent, name, min, max, color, radius);
            Dress(rt, radius);
            return rt;
        }

        public static void Dress(RectTransform rt, float radius, bool shadow = true)
        {
            var edge = Rect(rt, "Edge", Vector2.zero, Vector2.one);
            var e = Skin(edge.gameObject.AddComponent<Image>(), A(Color.white, .09f), radius, true); e.raycastTarget = false; Free(edge);
            edge.SetAsFirstSibling();
            if (!shadow) return;
            var s = rt.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, .45f); s.effectDistance = new Vector2(0, -5);
        }

        // Children that decorate a layout group must not take part in it.
        public static void Free(RectTransform rt) { var le = rt.gameObject.GetComponent<LayoutElement>() ?? rt.gameObject.AddComponent<LayoutElement>(); le.ignoreLayout = true; }

        public static Image IconAt(Transform parent, string icon, Vector2 anchor, Vector2 pos, float size, Color color)
        {
            var rt = Rect(parent, "Icon_" + icon, anchor, anchor); rt.sizeDelta = Vector2.one * size; rt.anchoredPosition = pos;
            var i = rt.gameObject.AddComponent<Image>(); i.sprite = Icon(icon); i.color = color; i.raycastTarget = false; i.preserveAspect = true;
            return i;
        }

        public static Text Label(Transform parent, string value, int size, Color color, Vector2 min, Vector2 max, TextAnchor anchor = TextAnchor.MiddleLeft, bool head = false)
        {
            var rt = Rect(parent, "Text", min, max);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = head ? Display : Body; t.fontSize = size; t.color = color; t.text = value; t.alignment = anchor; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.lineSpacing = head ? .95f : 1.06f;
            return t;
        }

        // Clickable surface with hover, press and focus response.
        public static Button Press(GameObject go, UnityEngine.Events.UnityAction action, Color normal, Color hover, string sound = "click")
        {
            var b = go.GetComponent<Button>() ?? go.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            var fx = go.GetComponent<UiPress>() ?? go.AddComponent<UiPress>(); fx.Init(normal, hover);
            b.onClick.AddListener(() => { if (!string.IsNullOrEmpty(sound)) AudioDirector.Play(sound); action?.Invoke(); });
            return b;
        }

        public static RectTransform Pill(Transform parent, string text, Color fill, Color ink, int size = 20, string icon = null)
        {
            var rt = Rect(parent, "Pill", Vector2.zero, Vector2.zero);
            Skin(rt.gameObject.AddComponent<Image>(), fill, 9f).raycastTarget = false;
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(11, 12, 4, 5); h.spacing = 7; h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
            if (icon != null)
            {
                var i = Rect(rt, "Icon", Vector2.zero, Vector2.zero); var img = i.gameObject.AddComponent<Image>(); img.sprite = Icon(icon); img.color = ink; img.raycastTarget = false; img.preserveAspect = true;
                var le = i.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = le.preferredHeight = size;
            }
            var t = Label(rt, text, size, ink, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter, true); t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return rt;
        }

        // A keyboard key, for control hints.
        public static RectTransform Key(Transform parent, string key, float size = 38f)
        {
            var wide = key.Length > 2;
            var rt = Box(parent, "Key", Vector2.zero, Vector2.zero, Ink, 8f); rt.sizeDelta = new Vector2(wide ? size * .52f * key.Length : size, size);
            var le = rt.gameObject.AddComponent<LayoutElement>(); le.minWidth = le.preferredWidth = rt.sizeDelta.x; le.minHeight = le.preferredHeight = size;
            rt.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -3); rt.GetComponent<Image>().raycastTarget = false;
            Label(rt, key, Mathf.RoundToInt(size * .66f), Bg, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter, true);
            return rt;
        }

        // A row that sizes itself to its content.
        public static RectTransform Strip(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, float spacing, RectOffset pad = null)
        {
            var rt = Rect(parent, name, anchor, anchor); rt.pivot = pivot; rt.anchoredPosition = pos;
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>(); h.spacing = spacing; h.padding = pad ?? new RectOffset(); h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
            var f = rt.gameObject.AddComponent<ContentSizeFitter>(); f.horizontalFit = f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rt;
        }

        public static UiBar Bar(Transform parent, Vector2 min, Vector2 max, float value, Color color, float delay = 0f)
        {
            var track = Box(parent, "Bar", min, max, A(Color.white, .11f), 5f); track.GetComponent<Image>().raycastTarget = false;
            var fill = Box(track, "Fill", Vector2.zero, new Vector2(0, 1), color, 5f); fill.GetComponent<Image>().raycastTarget = false;
            var bar = track.gameObject.AddComponent<UiBar>(); bar.Init(fill, value, delay);
            return bar;
        }

        public static void Enter(GameObject go, float delay = 0f, float rise = 18f)
        {
            var e = go.GetComponent<UiEnter>() ?? go.AddComponent<UiEnter>(); e.Init(delay, rise);
        }

        public static Canvas Overlay(string name, int order, bool raycasts)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
            if (raycasts) go.AddComponent<GraphicRaycaster>();
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
            var s = go.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080) / GameSettings.TextScale; s.matchWidthOrHeight = 1f;
            return c;
        }

        // Ease-out with a small overshoot, for things that pop into place.
        public static float Back(float t) { t = Mathf.Clamp01(t) - 1f; return 1f + 2.2f * t * t * t + 1.2f * t * t; }
        public static float Out(float t) { t = 1f - Mathf.Clamp01(t); return 1f - t * t * t; }
    }
}
