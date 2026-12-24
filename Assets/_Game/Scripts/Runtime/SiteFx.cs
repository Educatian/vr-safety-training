using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Jobsite.Runtime
{
    // Immersion feedback for the moments that matter (2026-09-30): the camera viewfinder locks on when a condition is
    // photographable, a ground pulse marks the shot, dust kicks up when a control goes in (with a check mark rising),
    // a near miss flashes red and jolts the view, rewards toast at the top. All cheap (a few particles, one overlay
    // canvas, no post effects) and honest: effects follow real game events, never hint at hidden hazards.
    // Reduce motion (GameSettings) turns camera jolts off.
    public sealed class SiteFx : MonoBehaviour
    {
        static SiteFx instance;
        static SiteFx I => instance != null ? instance : instance = new GameObject("SiteFx").AddComponent<SiteFx>();

        Canvas canvas;
        Image flash;
        Text toast; RectTransform toastCard; float toastFrom; bool fullPage; ShiftDirector pageOwner;
        Image rim; Color rimColor; float rimLevel, trauma;
        RectTransform stopBand; CanvasGroup stopFade; Text stopSub; float stopFrom = -9f;
        RectTransform finder;
        readonly List<Image> brackets = new List<Image>();
        float flashUntil, flashDur, toastUntil, shakeUntil, shakeAmp, finderLock;
        Color flashColor;
        bool finderOn;
        Material particleMat;
        Transform shakeView; Vector3 shakeBase; bool shaking;

        public static int Bursts { get; private set; }
        public static string LastToast { get; private set; } = "";

        void Awake()
        {
            var go = new GameObject("SiteFxCanvas", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 300;
            var sc = go.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080) / GameSettings.TextScale; sc.matchWidthOrHeight = 1;
            flash = new GameObject("Flash", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            flash.transform.SetParent(go.transform, false); Stretch(flash.rectTransform); flash.raycastTarget = false; flash.color = Color.clear;
            rim = UiKit.Rect(go.transform, "Rim", Vector2.zero, Vector2.one).gameObject.AddComponent<Image>(); rim.sprite = UiKit.Rim; rim.raycastTarget = false; rim.color = Color.clear;
            toastCard = UiKit.Strip(go.transform, "Toast", new Vector2(.5f, .86f), new Vector2(.5f, .5f), Vector2.zero, 14, new RectOffset(22, 28, 11, 13));
            UiKit.Skin(toastCard.gameObject.AddComponent<Image>(), UiKit.A(UiKit.Surface, .95f), 14f).raycastTarget = false; UiKit.Dress(toastCard, 14f); toastCard.gameObject.AddComponent<CanvasGroup>();
            var star = UiKit.Rect(toastCard, "Star", Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>(); star.sprite = UiKit.Icon("star"); star.color = UiKit.Accent; star.raycastTarget = false;
            var sl = star.gameObject.AddComponent<LayoutElement>(); sl.preferredWidth = sl.preferredHeight = 34;
            toast = UiKit.Label(toastCard, "", 32, UiKit.Ink, Vector2.zero, Vector2.one, TextAnchor.MiddleLeft, true); toast.horizontalOverflow = HorizontalWrapMode.Overflow;
            toastCard.gameObject.SetActive(false);
            // Viewfinder: four corner brackets around the aim point.
            finder = new GameObject("Viewfinder", typeof(RectTransform)).GetComponent<RectTransform>();
            finder.SetParent(go.transform, false); finder.anchorMin = finder.anchorMax = new Vector2(0.5f, 0.5f); finder.sizeDelta = new Vector2(260, 190);
            foreach (var (x, y) in new[] { (-1, 1), (1, 1), (-1, -1), (1, -1) })
            {
                var h = Bar(finder, new Vector2(x * 0.5f + 0.5f, y * 0.5f + 0.5f), new Vector2(-x * 22, -y * 2), new Vector2(44, 4));
                var v = Bar(finder, new Vector2(x * 0.5f + 0.5f, y * 0.5f + 0.5f), new Vector2(-x * 2, -y * 22), new Vector2(4, 44));
                brackets.Add(h); brackets.Add(v);
            }
            finder.gameObject.SetActive(false);
            BuildStop(go.transform);
            var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false) { name = "FxSoftDot" };
            for (var yy = 0; yy < 32; yy++) for (var xx = 0; xx < 32; xx++)
            {
                var d = Vector2.Distance(new Vector2(xx + .5f, yy + .5f), new Vector2(16, 16)) / 16f;
                tex.SetPixel(xx, yy, new Color(1, 1, 1, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d)));
            }
            tex.Apply();
            particleMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex, name = "FxParticles" };
        }

        static Image Bar(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var img = new GameObject("Bracket", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            var r = img.rectTransform; r.anchorMin = r.anchorMax = anchor; r.sizeDelta = size; r.anchoredPosition = pos;
            img.color = new Color(1f, 1f, 1f, 0.85f); img.raycastTarget = false;
            return img;
        }

        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

        // ---- API ----------------------------------------------------------------------------------------------------
        public static void Viewfinder(bool photographable) => I.finderOn = photographable;

        public static void Toast(string text) { var i = I; var d = FindFirstObjectByType<ShiftDirector>(); i.pageOwner = d; i.fullPage = d != null && d.MenuOpen && FirstPersonTablet.FullView; i.toast.text = text; i.toastFrom = Time.unscaledTime; i.toastUntil = Time.unscaledTime + 2.6f; LastToast = text; }

        public static void Flash(Color c, float seconds) { var i = I; i.flashColor = c; i.flashDur = seconds; i.flashUntil = Time.unscaledTime + seconds; }

        // How big a moment is: a tick, a confirmed action, or something that stops the site.
        public enum Tier { Small, Medium, Large }

        // One call per event, so the whole game stays in proportion: a camera jolt that builds and fades (never a constant
        // buzz) and a coloured glow at the edge of the view. Nothing here pauses or slows the simulation.
        public static void Impact(Tier tier, Transform view, Color? glow)
        {
            var i = I;
            var amount = tier == Tier.Small ? .12f : tier == Tier.Medium ? .32f : .8f;
            if (view != null && !GameSettings.ReduceMotion)
            {
                if (!i.shaking) { i.shakeView = view; i.shakeBase = view.localPosition; i.shaking = true; }
                i.trauma = Mathf.Clamp01(i.trauma + amount);
            }
            if (glow.HasValue) { i.rimColor = glow.Value; i.rimLevel = tier == Tier.Large ? .85f : tier == Tier.Medium ? .5f : .25f; }
        }

        public static void Shake(Transform view, float amplitude, float seconds) => Impact(amplitude > .03f ? Tier.Large : Tier.Medium, view, null);

        // The strongest call in the game gets the strongest picture: a band across the view while the whistle blows.
        // Short: Ray's answer card is already up behind it, and a slow fade ran across the words.
        const float StopFor = 1.05f;
        public static void StopWork(string what) { var i = I; i.stopFrom = Time.unscaledTime; i.stopSub.text = "Crew stands down · " + what; LastToast = "STOP WORK · crew stands down"; }

        void BuildStop(Transform parent)
        {
            stopBand = UiKit.Rect(parent, "StopWork", new Vector2(0, .5f), new Vector2(1, .5f)); stopBand.sizeDelta = new Vector2(0, 250); stopBand.anchoredPosition = new Vector2(0, 90);
            stopFade = stopBand.gameObject.AddComponent<CanvasGroup>(); stopFade.blocksRaycasts = false;
            var bg = UiKit.Rect(stopBand, "Band", Vector2.zero, Vector2.one).gameObject.AddComponent<Image>(); bg.color = new Color(.62f, .07f, .05f, .94f); bg.raycastTarget = false;
            foreach (var y in new[] { 0f, 1f })
            {
                var t = UiKit.Rect(stopBand, "Tape", new Vector2(0, y), new Vector2(1, y)); t.sizeDelta = new Vector2(0, 22);
                var back = t.gameObject.AddComponent<Image>(); back.color = UiKit.OnAccent; back.raycastTarget = false;
                var img = UiKit.Rect(t, "Stripes", Vector2.zero, Vector2.one).gameObject.AddComponent<Image>(); img.sprite = UiKit.Tape; img.type = Image.Type.Tiled; img.pixelsPerUnitMultiplier = 2.6f; img.color = UiKit.Accent; img.raycastTarget = false;
            }
            UiKit.Label(stopBand, "STOP WORK", 150, Color.white, new Vector2(0, .3f), Vector2.one, TextAnchor.MiddleCenter, true);
            stopSub = UiKit.Label(stopBand, "", 34, new Color(1f, .9f, .86f), new Vector2(0, .1f), new Vector2(1, .36f), TextAnchor.MiddleCenter);
            stopBand.gameObject.SetActive(false);
        }

        // Dust / sparkle burst: a one-shot particle system that cleans itself up.
        public static void Burst(Vector3 at, Color color, int count = 18, float speed = 1.2f, float size = 0.22f)
        {
            var go = new GameObject("FxBurst");
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.duration = 0.5f; main.loop = false; main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed); main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startColor = color; main.gravityModifier = 0.25f; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = count;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Hemisphere; shape.radius = 0.25f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = I.particleMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            Bursts++;
        }

        // Expanding ring on the ground at a spot (the photo "shutter" at the condition, a request marker).
        public static void Pulse(Vector3 at, Color color, float radius = 1.2f, float seconds = 0.7f) => I.StartCoroutine(I.PulseRoutine(at, color, radius, seconds));

        System.Collections.IEnumerator PulseRoutine(Vector3 at, Color color, float radius, float seconds)
        {
            var go = new GameObject("FxPulse");
            var lr = go.AddComponent<LineRenderer>();
            lr.loop = true; lr.positionCount = 40; lr.useWorldSpace = true; lr.sharedMaterial = particleMat; lr.widthMultiplier = 0.06f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (var t = 0f; t < seconds; t += Time.deltaTime)
            {
                var k = t / seconds; var rr = Mathf.Lerp(0.2f, radius, 1f - (1f - k) * (1f - k));
                for (var i = 0; i < 40; i++) { var a = i * Mathf.PI * 2 / 40; lr.SetPosition(i, at + new Vector3(Mathf.Cos(a) * rr, 0.04f, Mathf.Sin(a) * rr)); }
                var c = color; c.a *= 1f - k; lr.startColor = lr.endColor = c;
                yield return null;
            }
            Destroy(go);
        }

        // A check mark that rises and fades over a spot (control installed / request done).
        public static void Check(Vector3 at) => I.StartCoroutine(I.CheckRoutine(at));

        System.Collections.IEnumerator CheckRoutine(Vector3 at)
        {
            var go = new GameObject("FxCheck");
            var disc = go.AddComponent<SpriteRenderer>(); disc.sprite = UiKit.Dot; disc.color = UiKit.Good;
            var mark = new GameObject("Mark").AddComponent<SpriteRenderer>(); mark.transform.SetParent(go.transform, false); mark.transform.localPosition = new Vector3(0, 0, -.02f); mark.transform.localScale = Vector3.one * .7f;
            mark.sprite = UiKit.Icon("check"); mark.color = UiKit.OnAccent; mark.sortingOrder = 1;
            var cam = Camera.main;
            for (var t = 0f; t < 1.8f; t += Time.deltaTime)
            {
                go.transform.position = at + Vector3.up * (0.35f + UiKit.Out(t) * 0.5f);
                go.transform.localScale = Vector3.one * .8f * Mathf.Max(.01f, UiKit.Back(t / .35f));
                if (cam != null) go.transform.rotation = Quaternion.LookRotation(go.transform.position - cam.transform.position);
                var a = Mathf.Clamp01((1.8f - t) * 2f); disc.color = UiKit.A(UiKit.Good, a); mark.color = UiKit.A(UiKit.OnAccent, a);
                yield return null;
            }
            Destroy(go);
        }

        void LateUpdate()
        {
            // flash
            if (Time.unscaledTime < flashUntil) { var c = flashColor; c.a *= (flashUntil - Time.unscaledTime) / Mathf.Max(0.01f, flashDur); flash.color = c; }
            else if (flash.color.a > 0f) flash.color = Color.clear;
            // toast
            var now = Time.unscaledTime; var ta = Mathf.Clamp01((toastUntil - now) / .3f);
            toastCard.gameObject.SetActive(ta > 0f);
            // Over a full-view page the usual spot is the page's own title, so the toast goes below the page, right of the captions.
            if (fullPage && (pageOwner == null || !pageOwner.MenuOpen)) fullPage = false;
            toastCard.anchorMin = toastCard.anchorMax = fullPage ? new Vector2(.74f, .07f) : new Vector2(.5f, .86f);
            if (ta > 0f)
            {
                var inn = UiKit.Back((now - toastFrom) / .28f); toastCard.GetComponent<CanvasGroup>().alpha = Mathf.Min(ta, Mathf.Clamp01((now - toastFrom) / .15f));
                toastCard.localScale = Vector3.one * (GameSettings.ReduceMotion ? 1f : Mathf.LerpUnclamped(.85f, 1f, inn));
            }
            // stop-work band: opens fast, holds, closes
            var st = now - stopFrom; var showStop = st >= 0f && st < StopFor;
            if (stopBand.gameObject.activeSelf != showStop) stopBand.gameObject.SetActive(showStop);
            if (showStop) { stopFade.alpha = Mathf.Clamp01((StopFor - st) / .2f); stopBand.localScale = new Vector3(1f, GameSettings.ReduceMotion ? 1f : UiKit.Out(st / .16f), 1f); }
            // edge glow
            rimLevel = Mathf.MoveTowards(rimLevel, 0f, Time.unscaledDeltaTime * .9f); rim.color = UiKit.A(rimColor, rimLevel); rim.enabled = rimLevel > .005f;
            // viewfinder: brackets close in when a photographable condition is centred
            finderLock = Mathf.MoveTowards(finderLock, finderOn ? 1f : 0f, Time.unscaledDeltaTime * 6f);
            finder.gameObject.SetActive(finderLock > 0.01f);
            if (finderLock > 0.01f)
            {
                var s = Mathf.Lerp(1.35f, 1f, finderLock);
                finder.localScale = new Vector3(s, s, 1f);
                foreach (var b in brackets) { var c = b.color; c.a = 0.95f * finderLock; b.color = c; }
            }
            finderOn = false;   // must be re-asserted every frame by the HUD
            // camera jolt: trauma squared, smooth sines, real time; always ends exactly at rest
            if (shaking && shakeView != null)
            {
                trauma = Mathf.MoveTowards(trauma, 0f, Time.unscaledDeltaTime * 1.5f);
                if (trauma > 0f && !GameSettings.ReduceMotion)
                {
                    var k = trauma * trauma * .055f; var t = now * 30f;
                    shakeView.localPosition = shakeBase + new Vector3(Mathf.Sin(t * 1.7f) * k, Mathf.Sin(t * 2.3f) * k, 0f);
                }
                else { shakeView.localPosition = shakeBase; shaking = false; trauma = 0f; }
            }
        }
    }
}
