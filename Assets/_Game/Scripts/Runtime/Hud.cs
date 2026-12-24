using System;
using System.Collections.Generic;
using System.Linq;
using Jobsite.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Jobsite.Runtime
{
    // Crosshair and action prompt, the current objective, site status (fixed / open / incidents) and the shift clock.
    // Lives on the tablet canvas (so it is in every camera capture) and scales with the text-size setting.
    public sealed class Hud : MonoBehaviour
    {
        private ShiftDirector director;
        private SitePlayer player;
        private Image dot;
        private Minimap map;
        private Text prompt;

        private RectTransform now, status, clock, aim, hints;
        private Text nowText, nowSub, clockText, fixedText, openText, incidentText, incidentLabel, aimKey;
        private UiBar nowBar, clockBar;
        private CanvasGroup nowFade;
        private string shownNow = "";
        private int shownFixed = -1, shownOpen = -1, shownIncidents = -1;
        private bool usedTablet, usedMap;

        private void Start()
        {
            director = FindFirstObjectByType<ShiftDirector>();
            player = FindFirstObjectByType<SitePlayer>();
            // Players draw the HUD after post-processing so heat blur / grading never smear text. (Editor captures keep
            // camera-space so screenshots include the UI.)
            var canvas = GetComponent<Canvas>();
            if (!Application.isEditor && canvas != null) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = GetComponent<CanvasScaler>();
            if (scaler != null) { scaler.referenceResolution /= GameSettings.TextScale; scaler.matchWidthOrHeight = 1f; }

            var root = UiKit.Rect(transform, "Hud", Vector2.zero, Vector2.one); root.SetAsFirstSibling();   // under the tablet, map and flash
            dot = UiKit.Rect(root, "Crosshair", Vector2.one * .5f, Vector2.one * .5f).gameObject.AddComponent<Image>();
            dot.sprite = UiKit.Dot; dot.raycastTarget = false; dot.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .6f);

            // What E does right now: a key and a verb under the crosshair.
            aim = UiKit.Strip(root, "Aim", new Vector2(.5f, .5f), new Vector2(.5f, 1), new Vector2(0, -112), 14, new RectOffset(12, 20, 8, 9));
            UiKit.Skin(aim.gameObject.AddComponent<Image>(), UiKit.A(UiKit.Surface, .88f), 12f).raycastTarget = false;
            aimKey = UiKit.Key(aim, MobileControls.Active ? "ACT" : "E", 40).GetComponentInChildren<Text>();
            prompt = UiKit.Label(aim, "", 28, UiKit.Ink, Vector2.zero, Vector2.one, TextAnchor.MiddleLeft, true); prompt.horizontalOverflow = HorizontalWrapMode.Overflow; prompt.gameObject.name = "Prompt";

            // Top left: the one thing to do next.
            now = UiKit.Card(root, "Now", new Vector2(0, 1), new Vector2(0, 1), UiKit.A(UiKit.Surface, .88f), 14f);
            now.pivot = new Vector2(0, 1); now.anchoredPosition = new Vector2(28, -26); now.sizeDelta = new Vector2(GameSettings.TextScale > 1.1f ? 420 : 500, 132); now.GetComponent<Image>().raycastTarget = false;
            nowFade = now.gameObject.AddComponent<CanvasGroup>();
            var edge = UiKit.Box(now, "Marker", new Vector2(0, 0), new Vector2(0, 1), UiKit.Accent, 3f); edge.pivot = new Vector2(0, .5f); edge.sizeDelta = new Vector2(6, -28); edge.anchoredPosition = new Vector2(12, 0);
            nowSub = UiKit.Label(now, "NOW", 21, UiKit.Accent, new Vector2(0, 1), Vector2.one, TextAnchor.UpperLeft, true); nowSub.rectTransform.offsetMin = new Vector2(32, -40); nowSub.rectTransform.offsetMax = new Vector2(-16, -13);
            nowText = UiKit.Label(now, "", 27, UiKit.Ink, Vector2.zero, Vector2.one, TextAnchor.UpperLeft); nowText.rectTransform.offsetMin = new Vector2(32, 22); nowText.rectTransform.offsetMax = new Vector2(-16, -42);
            nowBar = UiKit.Bar(now, Vector2.zero, new Vector2(1, 0), 0, UiKit.Accent); var nb = (RectTransform)nowBar.transform; nb.offsetMin = new Vector2(32, 12); nb.offsetMax = new Vector2(-18, 18);

            // Top centre: what the learner has fixed, what is still open, and what went wrong.
            status = UiKit.Strip(root, "Status", new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -26), 26, new RectOffset(24, 24, 10, 11));
            UiKit.Skin(status.gameObject.AddComponent<Image>(), UiKit.A(UiKit.Surface, .88f), 14f).raycastTarget = false; UiKit.Dress(status, 14f);
            fixedText = Count("check", UiKit.Good, "fixed"); openText = Count("warn", UiKit.Accent, "open"); incidentText = Count("stop", UiKit.Bad, "incidents"); incidentLabel = incidentText.transform.parent.GetChild(2).GetComponent<Text>();

            // Under the map: how much of the shift is left.
            clock = UiKit.Rect(root, "Clock", Vector2.one, Vector2.one); clock.pivot = Vector2.one; clock.sizeDelta = new Vector2(300, 46); clock.anchoredPosition = new Vector2(-24, -350);
            UiKit.Skin(clock.gameObject.AddComponent<Image>(), UiKit.A(UiKit.Surface, .88f), 12f).raycastTarget = false;
            UiKit.IconAt(clock, "clock", new Vector2(0, .5f), new Vector2(26, 2), 24, UiKit.Accent);
            clockText = UiKit.Label(clock, "", 23, UiKit.Ink, Vector2.zero, Vector2.one, TextAnchor.MiddleLeft, true); clockText.rectTransform.offsetMin = new Vector2(48, 4);
            clockBar = UiKit.Bar(clock, Vector2.zero, new Vector2(1, 0), 0, UiKit.Accent); var cb = (RectTransform)clockBar.transform; cb.offsetMin = new Vector2(12, 4); cb.offsetMax = new Vector2(-12, 8);

            // Bottom right: keys, only until they have been used once.
            hints = UiKit.Strip(root, "Hints", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-68, 24), 12, new RectOffset(14, 18, 9, 10));
            UiKit.Skin(hints.gameObject.AddComponent<Image>(), UiKit.A(UiKit.Surface, .88f), 12f).raycastTarget = false;
            Hint("TAB", "Tablet"); Hint("M", "Map");

            arcadeBar = UiKit.Label(root, "", 38, UiKit.Ink, new Vector2(0.25f, 0.88f), new Vector2(0.75f, 0.985f), TextAnchor.UpperCenter, true); arcadeBar.gameObject.name = "ArcadeBar";
            arcadeBar.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .8f);
            if (Onboarding.Wanted(director)) gameObject.AddComponent<Onboarding>();
        }

        private Text Count(string icon, Color c, string label)
        {
            var cell = UiKit.Strip(status, label, Vector2.zero, Vector2.zero, Vector2.zero, 9);
            Destroy(cell.GetComponent<ContentSizeFitter>());
            var i = UiKit.Rect(cell, "Icon", Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>(); i.sprite = UiKit.Icon(icon); i.color = c; i.raycastTarget = false;
            var le = i.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = le.preferredHeight = 28;
            var n = UiKit.Label(cell, "0", 32, UiKit.Ink, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter, true); n.horizontalOverflow = HorizontalWrapMode.Overflow;
            UiKit.Label(cell, label, 21, UiKit.Soft, Vector2.zero, Vector2.one).horizontalOverflow = HorizontalWrapMode.Overflow;
            return n;
        }

        private void Hint(string key, string label)
        {
            UiKit.Key(hints, key, 34); UiKit.Label(hints, label, 23, UiKit.Ink, Vector2.zero, Vector2.one, TextAnchor.MiddleLeft, true).horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        // One objective at a time, from what the learner is actually in the middle of.
        private (string head, string text, float progress) Objective()
        {
            var d = director;
            if (d.Current == ShiftDirector.Phase.CheckIn)
            {
                var total = Enum.GetValues(typeof(CheckInStation.Kind)).Length;
                return ("GATE", d.CheckedIn.Contains(CheckInStation.Kind.SignIn) ? "Take your hard hat, vest, glasses and gloves" : "Sign in at the board", d.CheckedIn.Count / (float)total);
            }
            if (d.Carrying && HandsOn.Active) return ("INSTALL", "Put the control in place", -1);
            if (d.Carrying) return ("INSTALL", "Carry the kit to the hazard and set it down", -1);
            if (d.PendingInstall != null) return ("INSTALL", d.KitOptions != null && d.ChosenKit < 0 ? "Choose which control goes in on the tablet" : "Collect the kit at the supply rack", -1);
            if (d.Mission != null && d.Mission.Next != null) return ($"CHECKLIST  {d.Mission.Completed}/{d.Mission.Mission.Steps.Count}", d.Mission.Next.Text, d.Mission.Completed / (float)d.Mission.Mission.Steps.Count);
            return ("CHECKLIST DONE", "Fix what is open, then finish the shift on the tablet", 1f);
        }

        private void Panels(bool inWorld)
        {
            var course = !ArcadeMode.Active && director.Session != null;
            var shift = course && inWorld && director.Current == ShiftDirector.Phase.Shift;
            now.gameObject.SetActive(course && inWorld && !Onboarding.Busy);
            status.gameObject.SetActive(shift); clock.gameObject.SetActive(shift);
            if (now.gameObject.activeSelf)
            {
                var (head, text, progress) = Objective();
                if (head + text != shownNow) { shownNow = head + text; nowSub.text = head; nowText.text = text; nowFade.alpha = 0f; }
                nowFade.alpha = Mathf.MoveTowards(nowFade.alpha, 1f, Time.unscaledDeltaTime * 4f);
                nowBar.gameObject.SetActive(progress >= 0f); if (progress >= 0f) nowBar.Set(progress);
            }
            usedTablet |= director.MenuOpen && director.Current == ShiftDirector.Phase.Shift && Input(k => k.tabKey); usedMap |= Input(k => k.mKey);
            hints.gameObject.SetActive(shift && !HandsOn.Active && !MobileControls.Active && !GamepadSupport.Active && !(usedTablet && usedMap));
            if (!shift) return;
            // Centred, unless the objective card reaches that far (large text, 4:3 windows): then just right of it.
            status.anchoredPosition = new Vector2(Mathf.Max(0f, 28f + now.sizeDelta.x + 12f + status.rect.width / 2 - ((RectTransform)status.parent).rect.width / 2), -26f);
            Tick(fixedText, director.FixedCount, ref shownFixed, UiKit.Good); Tick(openText, director.OpenCount, ref shownOpen, UiKit.Accent);
            incidentLabel.text = director.Session.NearMisses + director.Session.Recordables == 1 ? "incident" : "incidents";
            Tick(incidentText, director.Session.NearMisses + director.Session.Recordables, ref shownIncidents, UiKit.Bad);
            var t = director.Session.Clock; var len = ShiftDirector.ShiftLength;
            clockText.text = $"{(int)t / 60}:{(int)t % 60:00}  of  {(int)len / 60}:00"; clockBar.Set(t / len);
        }

        private static bool Input(Func<UnityEngine.InputSystem.Keyboard, UnityEngine.InputSystem.Controls.KeyControl> key) => UnityEngine.InputSystem.Keyboard.current != null && key(UnityEngine.InputSystem.Keyboard.current).wasPressedThisFrame;

        // Number changes pop once and take their colour.
        private void Tick(Text t, int value, ref int shown, Color c)
        {
            if (value != shown) { if (shown >= 0) t.transform.localScale = Vector3.one * (GameSettings.ReduceMotion ? 1f : 1.7f); shown = value; t.text = value.ToString(); }
            t.color = value > 0 ? c : UiKit.Soft;
            t.transform.localScale = Vector3.MoveTowards(t.transform.localScale, Vector3.one, Time.unscaledDeltaTime * 3f);
        }

        // Sweat (GDD §20): drops bead at the top/sides and run down as heat strain builds over the shift.
        private HeatStrain heat;
        private Sprite dropSprite;
        private readonly System.Collections.Generic.List<(RectTransform rt, Image img, float speed, float life)> drops = new System.Collections.Generic.List<(RectTransform, Image, float, float)>();
        private float dropClock;

        private void Sweat()
        {
            if (heat == null) heat = FindFirstObjectByType<HeatStrain>();
            var s = heat != null && director.Current == ShiftDirector.Phase.Shift && !director.MenuOpen ? Mathf.InverseLerp(0.15f, 1f, heat.Strain) : 0f;
            if (dropSprite == null) dropSprite = MakeDrop();
            dropClock += Time.deltaTime * s * 2.2f;                  // up to ~2 new drops a second at full strain
            while (dropClock > 1f && drops.Count < 26)
            {
                dropClock -= 1f;
                var img = new GameObject("Sweat", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                img.transform.SetParent(transform, false); img.transform.SetAsFirstSibling(); img.sprite = dropSprite; img.raycastTarget = false;
                var rt = img.rectTransform;
                var edge = UnityEngine.Random.value;                              // mostly along the top and the sides, like brow sweat
                var x = edge < 0.6f ? UnityEngine.Random.Range(0.08f, 0.92f) : (edge < 0.8f ? UnityEngine.Random.Range(0.01f, 0.1f) : UnityEngine.Random.Range(0.9f, 0.99f));
                rt.anchorMin = rt.anchorMax = new Vector2(x, UnityEngine.Random.Range(0.86f, 1f));
                var size = UnityEngine.Random.Range(18f, 46f); rt.sizeDelta = new Vector2(size, size * 1.35f);
                drops.Add((rt, img, UnityEngine.Random.Range(0.02f, 0.07f), UnityEngine.Random.Range(3f, 6f)));
            }
            for (var i = drops.Count - 1; i >= 0; i--)
            {
                var (rt, img, speed, life) = drops[i];
                life -= Time.deltaTime;
                var a = rt.anchorMin; a.y -= speed * Time.deltaTime * (0.6f + Mathf.PerlinNoise(a.x * 9f, Time.time) * 0.8f);
                a.x += (Mathf.PerlinNoise(Time.time * 0.5f, a.y * 7f) - 0.5f) * 0.002f;
                rt.anchorMin = rt.anchorMax = a;
                img.color = new Color(1, 1, 1, Mathf.Clamp01(life / 1.5f) * 0.75f * Mathf.Max(0.35f, s));
                if (life <= 0 || a.y < -0.05f || s <= 0.01f && life < 1.5f) { Destroy(rt.gameObject); drops.RemoveAt(i); }
                else drops[i] = (rt, img, speed, life);
            }
        }

        // A clear bead: bright rim + highlight, faint body (reads as water on the lens/brow at any size).
        static Sprite MakeDrop()
        {
            const int w = 48, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    var u = (x - w / 2f) / (w / 2f); var v = (y - h * 0.42f) / (h * 0.42f);
                    var r = Mathf.Sqrt(u * u + (v < 0 ? v * v : v * v * 0.55f));   // round bottom, tapered top (closed inside the texture)
                    var body = Mathf.Clamp01(1f - r);
                    var rim = Mathf.Clamp01(1f - Mathf.Abs(r - 0.85f) * 9f);
                    var hl = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(u, v), new Vector2(-0.35f, 0.25f)) * 4f);
                    var a = r > 1 ? 0 : Mathf.Clamp01(body * 0.18f + rim * 0.55f + hl * 0.9f);
                    tex.SetPixel(x, y, new Color(0.9f + hl * 0.1f, 0.95f, 1f, a));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        }

        private void Update()
        {
            if (director == null) return;
            Sweat();
            var text = director.AimPrompt(out var actionable);
            if (map == null) map = FindFirstObjectByType<Minimap>();
            SiteFx.Viewfinder(actionable && text.Contains("Photograph") && !HandsOn.Active && !(map != null && map.Full));   // camera brackets lock on
            var inWorld = !director.MenuOpen && !director.Finished && !PauseMenu.Paused;
            aim.gameObject.SetActive(inWorld && text.Length > 0 && !HandsOn.Active);   // a hands-on task has its own keys
            prompt.text = text.StartsWith("E  ") ? text.Substring(3) : text;
            aimKey.transform.parent.gameObject.SetActive(text.StartsWith("E  ")); if (GamepadSupport.Active) aimKey.text = "A";
            dot.enabled = inWorld;
            dot.color = actionable ? UiKit.Accent : new Color(1, 1, 1, .85f);
            dot.rectTransform.sizeDelta = Vector2.one * Mathf.MoveTowards(dot.rectTransform.sizeDelta.x, actionable ? 15 : 8, Time.unscaledDeltaTime * 90f);
            ArcadeBar(); Panels(inWorld);
        }

        // Hazard Hunt: time left · live score · found count, top centre (red in the last 30 s).
        private Text arcadeBar;
        private float nextBar;
        public string ArcadeBarText => arcadeBar != null && arcadeBar.enabled ? arcadeBar.text : "";
        private void ArcadeBar()
        {
            var on = ArcadeMode.Active && director.Current == ShiftDirector.Phase.Shift && director.Session != null && !PauseMenu.Paused;
            arcadeBar.enabled = on;
            if (!on || Time.unscaledTime < nextBar) return;
            nextBar = Time.unscaledTime + 0.2f;
            var live = director.ScoreArcade();
            var left = director.ArcadeRealLeft;
            arcadeBar.text = $"{ShareCard.Time(left)}     {live.Score:N0} PTS     FOUND {live.Found}/{live.Total}" + (director.ArcadeAllFound ? "\nALL FOUND · " + (MobileControls.Active ? "TABLET" : "Tab") + ": finish for a time bonus" : "");
            arcadeBar.color = left <= 30f ? UiKit.Bad : UiKit.Ink;
        }
    }
}
