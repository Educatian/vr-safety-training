using System.Collections;
using System.Linq;
using Jobsite.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Jobsite.Runtime
{
    // Topic episodes (GDD §18): episode select -> title card + narrated flythrough (skippable) -> the day's shift.
    // Picking an episode reloads the one site scene with that day's phase; the week is the story arc.
    [DefaultExecutionOrder(-500)]
    public sealed class EpisodeDirector : MonoBehaviour
    {
        public static Episode Selected;          // null = show the episode menu
        public static bool SkipIntro;            // tests / "replay without intro"
        public static bool ForcePrologue;        // play the game's opening on the next load (menu replay, capture tests)
        // First visit plays the opening; automated runs never do unless they ask for it.
        // The opening is the first mission's cold open: it plays when Episode 1 (Monday) starts, then hands over to the
        // episode's own intro. Automated runs skip it unless a test asks for it.
        static bool PrologueDue(Episode ep) => ForcePrologue || ep != null && ep.Number == 1 && !Application.isBatchMode;
        private bool inPrologue;
        public bool InPrologue => inPrologue;

        public enum State { Menu, Intro, Playing }
        public State Current { get; private set; } = State.Playing;
        public string Caption { get; private set; } = "";
        public string Speaker { get; private set; } = "";

        private Camera cine;
        private Canvas canvas;
        private Font font;
        private Text captionText, speakerText;
        private RectTransform titleCard;
        private SitePlayer player;
        private GameObject tabletCanvas;
        private bool skip;

        static readonly Color Accent = UiKit.Accent;

        public static WorkDay DayOf(Episode e) => (WorkDay)(1 << e.DayIndex);
        public static string Key(Episode e) => "episode_best_xp_" + e.Number;

        private void Awake()
        {
            font = Resources.Load<Font>("Fonts/BarlowCondensed-SemiBold") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            NameTag.Hidden = false;   // a cinematic cut short by a scene load must not leave the labels off
            var phases = FindFirstObjectByType<SitePhaseController>();
            if (Selected != null && phases != null) phases.SetDay(DayOf(Selected));
        }

        private void Start()
        {
            player = FindFirstObjectByType<SitePlayer>();
            var tablet = FindFirstObjectByType<FieldTablet>();
            tabletCanvas = tablet != null ? tablet.GetComponentInParent<Canvas>(true)?.rootCanvas.gameObject : null;
            if (Selected == null)
            {
                // A shared result link (…/?daily) drops the visitor straight into today's Hazard Hunt.
                if (ArcadeMode.TryStartFromUrl()) return;
                if (ForcePrologue) { StartCoroutine(PlayPrologue()); return; }   // WATCH INTRO from the menu
                ShowMenu(); return;
            }
            if (!SkipIntro && PrologueDue(Selected)) { StartCoroutine(PlayPrologue()); return; }
            if (!SkipIntro && Selected.Shots.Count > 0) StartCoroutine(Intro(Selected));
        }

        // ---------- shared cinematic rig ----------
        private void Rig(bool on)
        {
            if (on && cine == null)
            {
                cine = new GameObject("CinematicCamera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
                cine.fieldOfView = 38; cine.nearClipPlane = 0.1f; cine.depth = 10; cine.tag = "MainCamera";
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cine).renderPostProcessing = true;
                var go = new GameObject("CinematicCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvas = go.GetComponent<Canvas>();
                canvas.renderMode = Application.isEditor ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay; canvas.worldCamera = cine; canvas.planeDistance = 0.3f;
                var scaler = go.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080) / GameSettings.TextScale; scaler.matchWidthOrHeight = 1;
            }
            if (cine != null) { cine.gameObject.SetActive(on); canvas.gameObject.SetActive(on); }
            if (player != null) { player.enabled = !on; player.View.enabled = !on; var l = player.View.GetComponent<AudioListener>(); if (l) l.enabled = !on; }
            if (tabletCanvas != null) tabletCanvas.SetActive(!on);
        }

        public Camera CinematicCamera => cine;

        // ---------- episode select / gear locker / crew ----------
        public enum Tab { Episodes, Gear, Crew, Credits }
        public static Tab OpenTab = Tab.Episodes;   // the tab the next menu opens on (credits after the capstone)
        private RectTransform body;
        private Text profile;
        private Career career;

        private void ShowMenu()
        {
            Current = State.Menu;
            Rig(true);
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            career = CareerStore.Load();
            var root = canvas.transform;
            // The site stays visible: dark only where words sit.
            Panel(root, "Shade", Vector2.zero, Vector2.one, new Color(0.03f, 0.045f, 0.055f, 0.34f));
            var side = UiKit.Rect(root, "SideShade", Vector2.zero, new Vector2(.72f, 1)).gameObject.AddComponent<Image>(); side.sprite = UiKit.FadeLeft; side.color = UiKit.A(UiKit.Bg, .88f); side.raycastTarget = false;
            var foot = UiKit.Rect(root, "FootShade", Vector2.zero, new Vector2(1, .75f)).gameObject.AddComponent<Image>(); foot.sprite = UiKit.Sheen; foot.color = UiKit.A(UiKit.Bg, .94f); foot.raycastTarget = false; foot.rectTransform.localScale = new Vector3(1, -1, 1);

            var tape = UiKit.Rect(root, "Tape", new Vector2(.05f, .945f), new Vector2(.05f, .945f)); tape.pivot = new Vector2(0, .5f); tape.sizeDelta = new Vector2(168, 14); tape.anchoredPosition = Vector2.zero;
            var ti = tape.gameObject.AddComponent<Image>(); ti.sprite = UiKit.Tape; ti.type = Image.Type.Tiled; ti.pixelsPerUnitMultiplier = 3.4f; ti.color = Accent; ti.raycastTarget = false;
            var heading = UiKit.Label(root, "COMPETENT PERSON", 104, UiKit.Ink, new Vector2(.049f, .83f), new Vector2(.95f, .945f), TextAnchor.MiddleLeft, true);
            heading.rectTransform.offsetMax = new Vector2(-460, 0); Fit(heading);   // up to the profile card, however narrow the window
            var line1 = UiKit.Label(root, "One week on the Loblolly Creek Lift Station. You decide what's safe.", 27, UiKit.Soft, new Vector2(.05f, .79f), new Vector2(.95f, .835f));
            line1.rectTransform.offsetMax = new Vector2(-460, 0); Fit(line1);

            // Who you are so far, and the two things you may want before playing.
            var who = UiKit.Card(root, "Profile", new Vector2(.95f, .955f), new Vector2(.95f, .955f), UiKit.A(UiKit.Surface, .9f), 14f); who.pivot = Vector2.one; who.sizeDelta = new Vector2(430, Mathf.Min(92f, 108f / GameSettings.TextScale));   // never down onto the two buttons below
            var badge = UiKit.Box(who, "Badge", new Vector2(0, .5f), new Vector2(0, .5f), UiKit.AccentFill, 12f); badge.sizeDelta = new Vector2(60, 60); badge.anchoredPosition = new Vector2(48, 0); UiKit.IconAt(badge, "user", Vector2.one * .5f, Vector2.zero, 36, Accent);
            profile = UiKit.Label(who, "", 23, UiKit.Ink, Vector2.zero, Vector2.one); profile.rectTransform.offsetMin = new Vector2(94, 0); profile.supportRichText = true;
            Small(root, "Settings", "gear", new Vector2(.95f, .845f), 0, () => PauseMenu.Open());
            Small(root, "WatchIntro", "play", new Vector2(.95f, .845f), -222, () => { ForcePrologue = true; SceneManager.LoadScene(SceneManager.GetActiveScene().path); }, "Watch intro");

            ArcadeStrip(root);
            var tabs = new[] { (Tab.Episodes, "EPISODES"), (Tab.Gear, "GEAR LOCKER"), (Tab.Crew, "CREW"), (Tab.Credits, "CREDITS") };
            tabMarks.Clear(); var x = 0f;
            foreach (var (tab, label) in tabs)
            {
                var t = tab; var w = 46 + label.Length * 13.5f;
                var b = UiKit.Rect(root, "Tab" + label, new Vector2(.05f, .625f), new Vector2(.05f, .625f)); b.pivot = new Vector2(0, .5f); b.sizeDelta = new Vector2(w, 50); b.anchoredPosition = new Vector2(x, 0); x += w + 6;
                UiKit.Skin(b.gameObject.AddComponent<Image>(), new Color(1, 1, 1, 0), 9f);
                var text = UiKit.Label(b, label, 27, UiKit.Soft, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter, true);
                var line = UiKit.Box(b, "Line", new Vector2(0, 0), new Vector2(1, 0), Accent, 2f); line.offsetMin = new Vector2(14, 1); line.offsetMax = new Vector2(-14, 6); line.GetComponent<Image>().raycastTarget = false;
                UiKit.Press(b.gameObject, () => ShowTab(t), new Color(1, 1, 1, 0), new Color(1, 1, 1, .09f));
                tabMarks.Add((t, text, line.gameObject));
            }
            // Roster sign-in: pseudonymous codes from the instructor. Blank = practice (nothing reaches a class report).
            Field(root, "CLASS CODE", GameSettings.ClassCode, v => GameSettings.ClassCode = v, new Vector2(.05f, .025f), new Vector2(.165f, .075f));
            Field(root, "STUDENT ID", GameSettings.LearnerId, v => GameSettings.LearnerId = v, new Vector2(.173f, .025f), new Vector2(.288f, .075f));
            UiKit.Label(root, "Completion codes go to your course. Play data (no names) is shared only if you opt in.", 19, UiKit.Muted, new Vector2(.302f, .025f), new Vector2(.7f, .075f));
            ResearchToggle(root);
            body = UiKit.Rect(root, "Body", new Vector2(.05f, .1f), new Vector2(.95f, .588f));
            ShowTab(OpenTab);
            OpenTab = Tab.Episodes;
            StartCoroutine(Orbit());
        }

        private readonly System.Collections.Generic.List<(Tab tab, Text text, GameObject line)> tabMarks = new System.Collections.Generic.List<(Tab, Text, GameObject)>();

        private static void Small(Transform root, string name, string icon, Vector2 anchor, float x, UnityEngine.Events.UnityAction go, string label = null)
        {
            var b = UiKit.Box(root, name, anchor, anchor, UiKit.A(UiKit.Raised, .92f), 11f); b.pivot = Vector2.one; b.sizeDelta = new Vector2(208, 54); b.anchoredPosition = new Vector2(x, 0); UiKit.Dress(b, 11f);
            UiKit.IconAt(b, icon, new Vector2(0, .5f), new Vector2(34, 0), 26, Accent);
            var t = UiKit.Label(b, label ?? name, 25, UiKit.Ink, Vector2.zero, Vector2.one, TextAnchor.MiddleLeft, true); t.rectTransform.offsetMin = new Vector2(62, 0);
            UiKit.Press(b.gameObject, go, UiKit.A(UiKit.Raised, .92f), UiKit.Hover);
        }

        // Hazard Hunt entry (public build): one click into a 3-minute round of today's site, or a practice round.
        private void ArcadeStrip(Transform root)
        {
            var now = System.DateTime.UtcNow;
            var n = DailySite.Number(now);
            var ep = ArcadeMode.TodaysEpisode(now);
            // The story comes first: the next episode the learner has not finished.
            var next = Episodes.All.FirstOrDefault(e => e.Playable && PlayerPrefs.GetInt(Key(e), -1) < 0 && !(e.Number == 5 && !MasteryStore.CapstoneOpen)) ?? Episodes.Get(1);
            var play = Big(root, "PlayStory", new Vector2(.05f, .665f), new Vector2(.385f, .772f), Accent, UiKit.AccentHot, UiKit.OnAccent, "play",
                (career.LifetimeXp > 0 ? "CONTINUE  ·  EPISODE " : "START  ·  EPISODE ") + next.Number, next.Title + "  ·  " + next.Topic, () => { ArcadeMode.Exit(); Play(next); });
            GamepadSupport.SelectFirst(play);
            var first = ArcadeMode.FirstScore(n);
            Big(root, "PlayDaily", new Vector2(.395f, .665f), new Vector2(.71f, .772f), UiKit.A(UiKit.Raised, .95f), UiKit.Hover, UiKit.Ink, "clock", "HAZARD HUNT  ·  " + ShareCard.Time(ArcadeRules.RealSeconds),
                $"Daily Site #{n} · {ep.Title}" + (first >= 0 ? $" · today {first:N0}, streak {ArcadeMode.Streak}" : " · find them before the clock does"), () => ArcadeMode.StartDaily());
            Big(root, "PlayPractice", new Vector2(.72f, .665f), new Vector2(.95f, .772f), UiKit.A(UiKit.Raised, .95f), UiKit.Hover, UiKit.Ink, "star", "PRACTICE ROUND", "Random site, not a record", () => ArcadeMode.StartPractice());
        }

        private static RectTransform Big(Transform root, string name, Vector2 min, Vector2 max, Color fill, Color hover, Color ink, string icon, string head, string sub, UnityEngine.Events.UnityAction go)
        {
            var b = UiKit.Card(root, name, min, max, fill, 15f);
            UiKit.IconAt(b, icon, new Vector2(0, .5f), new Vector2(52, 0), 48, ink == UiKit.OnAccent ? ink : Accent);
            var h = UiKit.Label(b, head, 39, ink, new Vector2(0, .42f), Vector2.one, TextAnchor.LowerLeft, true); h.rectTransform.offsetMin = new Vector2(94, 0);
            var t = UiKit.Label(b, sub, 22, ink == UiKit.OnAccent ? UiKit.OnAccent : UiKit.Soft, Vector2.zero, new Vector2(1, .42f), TextAnchor.UpperLeft); t.rectTransform.offsetMin = new Vector2(94, 0); t.rectTransform.offsetMax = new Vector2(-14, -3); Fit(t);
            h.rectTransform.offsetMax = new Vector2(-14, 0); Fit(h);   // one line each, whatever the window
            UiKit.Press(b.gameObject, go, fill, hover); UiKit.Enter(b.gameObject);
            return b;
        }

        public void ShowTab(Tab tab)
        {
            foreach (Transform c in body) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
            profile.text = $"Level {career.Level} · {Career.Rank(career.Level)}\n<color=#C4CFD1><size=20>{career.Points} Safety Points · {career.LifetimeXp} XP</size></color>";
            foreach (var (t, text, line) in tabMarks) { text.color = t == tab ? UiKit.Ink : UiKit.Muted; line.SetActive(t == tab); }
            if (tab == Tab.Episodes) EpisodeCards();
            else if (tab == Tab.Gear) GearCards();
            else if (tab == Tab.Crew) CrewCards();
            else CreditsPage();
        }

        // Development credits: who made it, the learning design, the assets, and the lab and university logos on a
        // white card (both logos are drawn for a light background).
        private void CreditsPage()
        {
            Text(body, "DEVELOPMENT CREDITS", 30, Accent, new Vector2(0, 0.91f), new Vector2(0.6f, 1f), TextAnchor.MiddleLeft);
            Text(body, $"Competent Person · build {Application.version}", 18, UiKit.Muted, new Vector2(0.6f, 0.91f), new Vector2(1f, 1f), TextAnchor.MiddleRight);
            var n = Credits.Sections.Length;
            for (var i = 0; i < n; i++)
            {
                var sec = Credits.Sections[i];
                float x0 = i * 1f / n, x1 = x0 + 1f / n - 0.012f;
                var card = Panel(body, "Credits" + i, new Vector2(x0, 0.36f), new Vector2(x1, 0.89f), UiKit.A(UiKit.Surface, .96f));
                Text(card, sec.Title, 22, Accent, new Vector2(0.06f, 0.84f), new Vector2(0.94f, 0.97f), TextAnchor.MiddleLeft);
                var lines = Text(card, string.Join("\n", sec.Lines), 19, UiKit.Soft, new Vector2(0.06f, 0.04f), new Vector2(0.94f, 0.84f), TextAnchor.UpperLeft);
                lines.lineSpacing = 1.05f;
            }
            var logos = Panel(body, "Logos", new Vector2(0, 0.03f), new Vector2(1, 0.31f), Color.white);   // pure white: the logo files are flattened on white
            Logo(logos, "Credits/addie_lab", new Vector2(0.04f, 0.1f), new Vector2(0.45f, 0.9f));
            Panel(logos, "Rule", new Vector2(0.495f, 0.2f), new Vector2(0.498f, 0.8f), new Color(0.75f, 0.75f, 0.75f, 1f));
            Logo(logos, "Credits/ua_coe", new Vector2(0.54f, 0.1f), new Vector2(0.96f, 0.9f));
            Text(body, Credits.Footer, 16, UiKit.Muted, new Vector2(0, 0.31f), new Vector2(1, 0.355f), TextAnchor.MiddleLeft);
        }

        // A logo fitted inside a box with its own aspect ratio (never stretched).
        private static void Logo(RectTransform parent, string resource, Vector2 min, Vector2 max)
        {
            var tex = Resources.Load<Texture2D>(resource);
            if (tex == null) return;
            var box = new GameObject("LogoBox", typeof(RectTransform)).GetComponent<RectTransform>();
            box.SetParent(parent, false); Stretch(box, min, max);
            var img = new GameObject("Logo_" + tex.name, typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter)).GetComponent<RawImage>();
            img.transform.SetParent(box, false); Stretch(img.rectTransform, Vector2.zero, Vector2.one);
            img.texture = tex; img.raycastTarget = false;
            var fit = img.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = (float)tex.width / tex.height;
        }

        private void GearCards()
        {
            Text(body, "Real instruments a competent person carries. They give you readings, not protection: you still make the call.", 24, UiKit.Soft, new Vector2(0, 0.92f), new Vector2(1, 1), TextAnchor.MiddleLeft);
            var n = GearCatalog.All.Count;
            for (var i = 0; i < n; i++)
            {
                var g = GearCatalog.All[i];
                float x0 = i * 1f / n, x1 = x0 + 1f / n - 0.012f;
                var card = Panel(body, g.Id.ToString(), new Vector2(x0, 0), new Vector2(x1, 0.9f), UiKit.A(UiKit.Surface, .96f));
                Art(card, "Gear/" + g.Id, new Vector2(0.1f, 0.58f), new Vector2(0.9f, 0.97f), new Rect(0, 0, 1, 1), true);
                Fit(Text(card, g.Name, 26, Color.white, new Vector2(0.06f, 0.47f), new Vector2(0.94f, 0.57f), TextAnchor.MiddleLeft));
                Fit(Text(card, g.Effect, 21, UiKit.Info, new Vector2(0.06f, 0.29f), new Vector2(0.94f, 0.45f), TextAnchor.UpperLeft));
                Fit(Text(card, g.RealWorld, 18, UiKit.Muted, new Vector2(0.06f, 0.14f), new Vector2(0.94f, 0.28f), TextAnchor.UpperLeft));
                var owned = career.Has(g.Id);
                var locked = career.Level < g.MinLevel;
                var can = !owned && !locked && career.Points >= g.Cost;
                var label = owned ? "OWNED" : locked ? $"NEEDS LEVEL {g.MinLevel}" : $"BUY · {g.Cost} SP";
                var button = Panel(card, "Buy", new Vector2(0.06f, 0.03f), new Vector2(0.94f, 0.12f), can ? Accent : UiKit.Raised);
                Text(button, label, 22, can ? new Color(.08f, .08f, .08f) : new Color(.7f, .7f, .7f), Vector2.zero, Vector2.one, TextAnchor.MiddleCenter);
                if (can) UiKit.Press(button.gameObject, () => Buy(g.Id), Accent, UiKit.AccentHot);
            }
        }

        public BuyResult Buy(GearId id)
        {
            var result = career.Buy(id);
            if (result == BuyResult.Bought) CareerStore.Save(career);
            ShowTab(Tab.Gear);
            return result;
        }

        private int crewShown;
        // Eight faces to pick from, one story at a time: every bio is readable at full length.
        private void CrewCards()
        {
            const int cols = 4;
            for (var i = 0; i < Cast.All.Count; i++)
            {
                var c = Cast.All[i]; var n = i; var on = i == crewShown;
                float x0 = i % cols * .60f / cols, x1 = x0 + .60f / cols - .009f, y1 = 1f - i / cols * .505f, y0 = y1 - .49f;
                var card = Panel(body, c.Id, new Vector2(x0, y0), new Vector2(x1, y1), on ? UiKit.Raised : UiKit.A(UiKit.Surface, .96f));
                Art(card, "Cast/" + c.Id, new Vector2(.05f, .25f), new Vector2(.95f, .95f), new Rect(0, .14f, 1, .72f), on);
                Text(card, c.Name, 24, on ? Accent : Color.white, new Vector2(.05f, .03f), new Vector2(.98f, .23f), TextAnchor.MiddleLeft);
                if (on) { var bar = Panel(card, "On", Vector2.zero, new Vector2(1, 0), Accent); bar.sizeDelta = new Vector2(-24, 5); bar.pivot = new Vector2(.5f, 0); bar.anchoredPosition = Vector2.zero; }
                UiKit.Press(card.gameObject, () => { crewShown = n; ShowTab(Tab.Crew); }, on ? UiKit.Raised : UiKit.A(UiKit.Surface, .96f), UiKit.Hover);
            }
            var who = Cast.All[Mathf.Clamp(crewShown, 0, Cast.All.Count - 1)];
            var story = UiKit.Box(body, "Story", new Vector2(.605f, .005f), Vector2.one, UiKit.A(UiKit.Surface, .97f), 12f);
            Text(story, who.Name, 40, Color.white, new Vector2(.05f, .83f), new Vector2(.96f, .96f), TextAnchor.MiddleLeft);
            Text(story, $"{who.Age} · {who.Role}", 24, Accent, new Vector2(.05f, .74f), new Vector2(.96f, .83f), TextAnchor.UpperLeft);
            Text(story, who.Backstory, 23, UiKit.Soft, new Vector2(.05f, .33f), new Vector2(.96f, .72f), TextAnchor.UpperLeft);
            Text(story, "Wants " + who.Want, 23, UiKit.Info, new Vector2(.05f, .2f), new Vector2(.96f, .33f), TextAnchor.UpperLeft);
            Text(story, Cast.Player, 18, UiKit.Muted, new Vector2(.05f, .02f), new Vector2(.96f, .19f), TextAnchor.LowerLeft);
        }

        private void Field(Transform parent, string placeholder, string value, System.Action<string> save, Vector2 min, Vector2 max)
        {
            var box = UiKit.Box(parent, placeholder, min, max, UiKit.A(UiKit.Bg, .92f), 10f); UiKit.Dress(box, 10f, false);
            var text = Text(box, "", 24, Color.white, Vector2.zero, Vector2.one, TextAnchor.MiddleLeft);
            text.rectTransform.offsetMin = new Vector2(14, 0);
            text.supportRichText = false;
            var hint = Text(box, placeholder, 22, new Color(1, 1, 1, .4f), Vector2.zero, Vector2.one, TextAnchor.MiddleLeft);
            hint.rectTransform.offsetMin = new Vector2(14, 0);
            var field = box.gameObject.AddComponent<InputField>();
            field.textComponent = text; field.placeholder = hint; field.characterLimit = 24; field.text = Telemetry.RosterCode(value);
            // Roster codes only: no spaces or names can be typed (the server refuses them too).
            field.onValidateInput += (t, i, c) => char.IsLetterOrDigit(c) && c < 128 || c == '-' || c == '_' ? c : '\0';
            field.onEndEdit.AddListener(v => { save(Telemetry.RosterCode(v)); PlayerPrefs.Save(); });
        }

        private static void Art(RectTransform parent, string resource, Vector2 min, Vector2 max, Rect uv, bool lit)
        {
            var tex = Resources.Load<Texture2D>(resource);
            if (tex == null) return;
            var img = new GameObject("Art", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            img.transform.SetParent(parent, false); Stretch(img.rectTransform, min, max);
            img.texture = tex; img.uvRect = uv; img.color = lit ? Color.white : new Color(.35f, .35f, .35f);
        }

        // A card has a fixed height: at large text sizes the copy shrinks to its box instead of running over the button.
        private static void Fit(Text t) { t.resizeTextForBestFit = true; t.resizeTextMaxSize = t.fontSize; t.resizeTextMinSize = 11; t.verticalOverflow = VerticalWrapMode.Truncate; }

        private void EpisodeCards()
        {
            var n = Episodes.All.Count;
            for (var i = 0; i < n; i++)
            {
                var ep = Episodes.All[i];
                const float gap = .0115f; var w = (1f - gap * (n - 1)) / n; var x0 = i * (w + gap);
                var best = PlayerPrefs.GetInt(Key(ep), -1);
                // Mastery gate (GDD §5.2): the capstone opens once every prior area is at "competent".
                var gated = ep.Number == 5 && !MasteryStore.CapstoneOpen;
                var open = ep.Playable && !gated;
                UnityEngine.Events.UnityAction go = () => { ArcadeMode.Exit(); Play(ep); };
                var card = UiKit.Card(body, "EP" + ep.Number, new Vector2(x0, 0), new Vector2(x0 + w, 1), UiKit.A(UiKit.Surface, .96f), 16f);
                var pic = UiKit.Box(card, "Picture", new Vector2(0, .47f), Vector2.one, Color.white, 16f); pic.offsetMin = new Vector2(5, 0); pic.offsetMax = new Vector2(-5, -5); pic.gameObject.AddComponent<Mask>(); pic.GetComponent<Image>().raycastTarget = false;
                Art(pic, "Episodes/EP" + ep.Number, Vector2.zero, Vector2.one, new Rect(.17f, .06f, .66f, .88f), open);
                var fade = UiKit.Rect(pic, "Fade", Vector2.zero, new Vector2(1, .6f)).gameObject.AddComponent<Image>(); fade.sprite = UiKit.Sheen; fade.color = UiKit.A(UiKit.Surface, .95f); fade.rectTransform.localScale = new Vector3(1, -1, 1); fade.raycastTarget = false;
                var pill = GameSettings.TextScale > 1.1f ? 14 : 20;     // two pills share the card's width at any text size
                var tag = UiKit.Strip(card, "Tag", new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -18), 0); UiKit.Pill(tag, (1080f / GameSettings.TextScale * Screen.width / Screen.height < 1200f ? "EP " : "EPISODE ") + ep.Number, open ? Accent : UiKit.Raised, open ? UiKit.OnAccent : UiKit.Soft, pill, open ? null : "lock");
                if (best >= 0) { var done = UiKit.Strip(card, "Done", Vector2.one, Vector2.one, new Vector2(-18, -18), 0); UiKit.Pill(done, best + " XP", UiKit.GoodFill, UiKit.Good, pill, "check"); }
                Fit(UiKit.Label(card, ep.Title, 42, UiKit.Ink, new Vector2(.07f, .405f), new Vector2(.96f, .51f), TextAnchor.MiddleLeft, true));
                Fit(UiKit.Label(card, ep.Topic, 21, UiKit.Soft, new Vector2(.07f, .29f), new Vector2(.95f, .405f), TextAnchor.UpperLeft));
                Fit(UiKit.Label(card, gated ? "Get competent first in: " + string.Join(", ", MasteryStore.CapstoneMissing().Select(a => $"{MasteryGate.AreaName(a)} ({MasteryGate.Practice(a)})"))
                    : "29 CFR " + string.Join(" · ", ep.Standards), 17, gated ? UiKit.AccentHot : UiKit.Muted, new Vector2(.07f, .15f), new Vector2(.95f, .285f), TextAnchor.UpperLeft));
                var label = !ep.Playable ? "In production" : gated ? "Locked" : best >= 0 ? "Play again" : "Start";
                var button = UiKit.Box(card, "Play", new Vector2(.06f, .035f), new Vector2(.94f, .135f), open ? UiKit.Raised : UiKit.A(UiKit.Raised, .45f), 11f);
                UiKit.Label(button, label, 25, open ? UiKit.Ink : UiKit.Muted, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter, true);
                if (open) { UiKit.Press(button.gameObject, go, UiKit.Raised, UiKit.Hover); UiKit.IconAt(button, "chevron", new Vector2(1, .5f), new Vector2(-26, 0), 22, Accent); }
                UiKit.Enter(card.gameObject, i * .05f);
            }
        }

        // Research participation toggle (IRB): off until the learner opts in; the choice is logged with a version.
        private void ResearchToggle(Transform root)
        {
            var box = UiKit.Box(root, "ResearchToggle", new Vector2(.72f, .025f), new Vector2(.95f, .075f), UiKit.A(UiKit.Raised, .92f), 10f); UiKit.Dress(box, 10f, false);
            var label = UiKit.Label(box, "", 21, UiKit.Soft, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter); label.rectTransform.offsetMin = new Vector2(12, 0); label.rectTransform.offsetMax = new Vector2(-12, 0); Fit(label);
            void Show() => label.text = GameSettings.ResearchConsent == 1 ? "Research data: sharing · tap to stop" : "Research data: off · tap to opt in";
            Show();
            UiKit.Press(box.gameObject, () => { GameSettings.ResearchConsent = GameSettings.ResearchConsent == 1 ? 0 : 1; PlayerPrefs.Save(); Show(); }, UiKit.A(UiKit.Raised, .92f), UiKit.Hover);
        }

        private IEnumerator Orbit()
        {
            for (var t = 0f; Current == State.Menu; t += Time.unscaledDeltaTime)
            {
                var a = 0.35f + t * 0.03f;
                cine.transform.position = new Vector3(45 + Mathf.Cos(a) * 55, 26, 30 + Mathf.Sin(a) * 45);
                cine.transform.LookAt(new Vector3(42, 0, 30));
                yield return null;
            }
        }

        public static void Play(Episode ep)
        {
            Selected = ep;
            SceneManager.LoadScene(SceneManager.GetActiveScene().path);
        }

        public static void BackToMenu()
        {
            Selected = null; SkipIntro = false; ArcadeMode.Exit();
            SceneManager.LoadScene(SceneManager.GetActiveScene().path);
        }

        // ---------- intro: title card -> narrated shots -> hand over to the player ----------
        private IEnumerator Intro(Episode ep)
        {
            Current = State.Intro;
            NameTag.Hidden = true;
            Rig(true);
            Panel(canvas.transform, "LetterboxTop", new Vector2(0, 0.88f), Vector2.one, Color.black);
            Panel(canvas.transform, "LetterboxBottom", Vector2.zero, new Vector2(1, 0.16f), Color.black);   // tall enough for the speaker's name too
            speakerText = Text(canvas.transform, "", 28, Accent, new Vector2(0.15f, 0.115f), new Vector2(0.85f, 0.155f), TextAnchor.MiddleCenter);
            captionText = Text(canvas.transform, "", 34, Color.white, new Vector2(0.12f, 0.012f), new Vector2(0.88f, 0.112f), TextAnchor.MiddleCenter);
            Text(canvas.transform, MobileControls.Active ? "Tap · skip" : "Space or click · skip", 20, new Color(1, 1, 1, .45f), new Vector2(0.7f, 0.89f), new Vector2(0.98f, 0.99f), TextAnchor.MiddleRight);
            StartCoroutine(WatchSkip());

            // Title card over the Higgsfield key art.
            titleCard = Panel(canvas.transform, "TitleCard", Vector2.zero, Vector2.one, Color.black);
            var art = Resources.Load<Texture2D>("Episodes/EP" + ep.Number);
            if (art != null)
            {
                var img = new GameObject("Art", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                img.transform.SetParent(titleCard, false); Stretch(img.rectTransform, new Vector2(0, 0.12f), new Vector2(1, 0.88f));
                img.texture = art; img.uvRect = new Rect(0, 0.06f, 1, 0.88f);
            }
            var scrim = UiKit.Rect(titleCard, "Scrim", Vector2.zero, new Vector2(0.8f, 1)).gameObject.AddComponent<Image>(); scrim.sprite = UiKit.FadeLeft; scrim.color = new Color(0, 0, 0, 0.78f); scrim.raycastTarget = false;
            Text(titleCard, $"EPISODE {ep.Number}", 34, Accent, new Vector2(0.06f, 0.56f), new Vector2(0.6f, 0.64f), TextAnchor.LowerLeft);
            Text(titleCard, ep.Title.ToUpperInvariant(), 110, Color.white, new Vector2(0.06f, 0.4f), new Vector2(0.7f, 0.57f), TextAnchor.MiddleLeft);
            Text(titleCard, ep.Topic, 32, UiKit.Soft, new Vector2(0.06f, 0.33f), new Vector2(0.7f, 0.4f), TextAnchor.UpperLeft);
            titleCard.SetAsFirstSibling(); // letterbox + captions stay on top
            var fade = titleCard.gameObject.AddComponent<CanvasGroup>();
            Say(ep.ColdOpen[0]);
            cine.transform.position = Vec(ep.Shots[0].From); cine.transform.LookAt(Vec(ep.Shots[0].LookAt));
            yield return Wait(ep.ColdOpen[0].Seconds);
            for (var t = 0f; t < 1f && !skip; t += Time.deltaTime) { fade.alpha = 1 - t; yield return null; }
            titleCard.gameObject.SetActive(false);

            // Remaining lines play over the camera shots; the line index advances on its own clock.
            var line = 1; var lineClock = 0f;
            if (ep.ColdOpen.Count > 1) { Say(ep.ColdOpen[line]); Voice(ep, "open", line); }
            foreach (var shot in ep.Shots)
            {
                for (var t = 0f; t < shot.Seconds && !skip; t += Time.deltaTime)
                {
                    // Reduce motion: hold each shot's framing instead of dollying (a cut between shots, no camera travel).
                    var k = GameSettings.ReduceMotion ? 0.5f : Mathf.SmoothStep(0, 1, t / shot.Seconds);
                    cine.transform.position = Vector3.Lerp(Vec(shot.From), Vec(shot.To), k);
                    cine.transform.rotation = Quaternion.LookRotation(Vec(shot.LookAt) - cine.transform.position);
                    lineClock += Time.deltaTime;
                    if (line + 1 < ep.ColdOpen.Count && lineClock >= Seconds(ep, "open", line)) { line++; lineClock = 0; Say(ep.ColdOpen[line]); Voice(ep, "open", line); }
                    yield return null;
                }
            }
            // Let the last line finish if the shots ran short.
            while (!skip && line < ep.ColdOpen.Count && lineClock < Seconds(ep, "open", line)) { lineClock += Time.deltaTime; yield return null; }
            EndIntro();
        }

        private void EndIntro()
        {
            StopAllCoroutines();
            EndVoice();
            NameTag.Hidden = false;
            Rig(false);
            Current = State.Playing;
            var shift = FindFirstObjectByType<ShiftDirector>();
            // First time through, Dolores's gate card and the step cards already say this.
            if (shift != null && (Onboarding.Done || !GameSettings.Tutorial || !Onboarding.Wanted(shift))) shift.Say($"Episode {Selected.Number} · {Selected.Title}. Sign in at the gate and put on your PPE.");
        }

        public void Skip() => skip = true;
        private void Finish() { if (inPrologue) EndPrologue(); else EndIntro(); }

        // ---------- game opening (prologue): place -> crew -> you -> the rule -> the pressure -> the loop -> title ----------
        private IEnumerator PlayPrologue()
        {
            inPrologue = true; ForcePrologue = false;
            Current = State.Intro;
            Rig(true);
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            Panel(canvas.transform, "LetterboxTop", new Vector2(0, 0.88f), Vector2.one, Color.black);
            Panel(canvas.transform, "LetterboxBottom", Vector2.zero, new Vector2(1, 0.12f), Color.black);
            captionText = Text(canvas.transform, "", 34, Color.white, new Vector2(0.12f, 0.015f), new Vector2(0.88f, 0.115f), TextAnchor.MiddleCenter);
            speakerText = null;
            Text(canvas.transform, MobileControls.Active ? "Tap · skip" : "Space or click · skip", 20, new Color(1, 1, 1, .45f), new Vector2(0.7f, 0.89f), new Vector2(0.98f, 0.99f), TextAnchor.MiddleRight);
            var fadeIn = Panel(canvas.transform, "FadeIn", Vector2.zero, Vector2.one, Color.black).gameObject.AddComponent<CanvasGroup>();
            StartCoroutine(WatchSkip());

            var site = new Vector3(42f, 0f, 32f);
            var spawnGo = GameObject.Find("PlayerSpawn");
            var spawn = spawnGo != null ? spawnGo.transform.position : (player != null ? player.transform.position : new Vector3(10f, 0f, 10f));
            var toSite = site - spawn; toSite.y = 0; toSite = toSite.sqrMagnitude > 1f ? toSite.normalized : Vector3.forward;
            var crew = FindObjectsByType<CrewMember>(FindObjectsSortMode.None).Where(c => c.isActiveAndEnabled && !string.IsNullOrEmpty(c.DisplayName)).ToList();
            var ray = crew.FirstOrDefault(c => c.DisplayName.StartsWith("Ray"));
            // Montage: whoever is on site today (named crew first, then workers), three faces, never Ray (his beat comes later).
            var people = FindObjectsByType<CrewGestures>(FindObjectsSortMode.None).Where(g => g.isActiveAndEnabled && g.transform.position.y > -0.5f
                    && (ray == null || g.gameObject != ray.gameObject)).Select(g => g.transform)
                .OrderBy(t => t.GetComponent<CrewMember>() != null ? 0 : 1).ThenBy(t => Vector3.Distance(t.position, site)).Take(3).ToList();
            Transform machine = FindObjectsByType<ExcavatorRig>(FindObjectsSortMode.None).Select(r => r.transform).FirstOrDefault()
                ?? FindObjectsByType<CraneRig>(FindObjectsSortMode.None).Select(r => r.transform).FirstOrDefault();
            NameTag.Hidden = true;   // name tags would fill the close-ups

            for (var i = 0; i < Prologue.Beats.Count && !skip; i++)
            {
                var beat = Prologue.Beats[i];
                var clip = Resources.Load<AudioClip>($"Audio/VO/vo_prologue_{i + 1}");
                var dur = clip != null ? clip.length + 0.6f : beat.Line.Seconds;
                Say(beat.Line); PrologueVoice(clip);
                RectTransform title = null; CanvasGroup titleFade = null;
                if (beat.Shot == Prologue.ShotKind.Title)
                {
                    title = Panel(canvas.transform, "PrologueTitle", Vector2.zero, Vector2.one, new Color(0.02f, 0.03f, 0.04f, 1f));
                    title.SetSiblingIndex(2);   // under the letterbox, captions and skip label
                    Text(title, "COMPETENT PERSON", 120, Accent, new Vector2(0.05f, 0.48f), new Vector2(0.95f, 0.66f), TextAnchor.MiddleCenter);
                    Text(title, "A serious game about seeing hazards before they hurt someone", 34, Color.white, new Vector2(0.05f, 0.4f), new Vector2(0.95f, 0.48f), TextAnchor.MiddleCenter);
                    Text(title, Credits.Studio + "  ·  " + Credits.Home, 22, UiKit.Muted, new Vector2(0.05f, 0.2f), new Vector2(0.95f, 0.26f), TextAnchor.MiddleCenter);
                    titleFade = title.gameObject.AddComponent<CanvasGroup>(); titleFade.alpha = 0f;
                }
                for (var t = 0f; t < dur && !skip; t += Time.deltaTime)
                {
                    var u = Mathf.Clamp01(t / dur);
                    if (i == 0 && fadeIn != null) fadeIn.alpha = 1f - Mathf.Clamp01(t / 1.2f);
                    if (titleFade != null) titleFade.alpha = Mathf.Clamp01(t / 1f);
                    PrologueCamera(beat.Shot, GameSettings.ReduceMotion ? 0.5f : u, site, spawn, toSite, people, ray, machine);
                    yield return null;
                }
                if (fadeIn != null) { Destroy(fadeIn.gameObject); fadeIn = null; }
                if (title != null && !skip) yield return Wait(1.2f);
            }
            EndPrologue();
        }

        // Where the camera is for each kind of shot (u = 0..1 through the line).
        private void PrologueCamera(Prologue.ShotKind kind, float u, Vector3 site, Vector3 spawn, Vector3 toSite, System.Collections.Generic.List<Transform> montage, CrewMember ray, Transform machine)
        {
            var s = Mathf.SmoothStep(0f, 1f, u);
            Vector3 from, to, look;
            switch (kind)
            {
                case Prologue.ShotKind.Crew when montage.Count > 0:
                {
                    var k = Mathf.Min(montage.Count - 1, Mathf.FloorToInt(u * montage.Count));
                    var local = u * montage.Count - k;
                    CloseUp(montage[k], local, 2.6f, 1.9f, k % 2 == 0 ? 0.55f : -0.55f);
                    return;
                }
                case Prologue.ShotKind.Foreman when ray != null:
                    CloseUp(ray.transform, u, 3.2f, 2.2f, -0.6f);
                    return;
                case Prologue.ShotKind.Gate:
                    from = spawn - toSite * 4.5f + Vector3.up * 2.4f; to = spawn - toSite * 1.5f + Vector3.up * 1.8f; look = spawn + toSite * 12f + Vector3.up * 1.2f;
                    break;
                case Prologue.ShotKind.Machine:
                {
                    // The working iron if it is on site today, else the site itself, circling at crane-cab height.
                    var c = machine != null ? machine.position + Vector3.up * 2f : site + Vector3.up * 1f;
                    var r = machine != null ? 14f : 34f; var h = machine != null ? 3.5f : 12f;
                    var a0 = Mathf.Atan2((site - c).z, (site - c).x) + 2.2f;
                    var a = a0 + s * 0.6f;
                    cine.transform.position = c + new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r);
                    cine.transform.rotation = Quaternion.LookRotation(c - cine.transform.position);
                    return;
                }
                case Prologue.ShotKind.Walk:
                    // Your eyes at the gate: a slow scan across the site you are about to walk (no travel through props).
                    from = to = spawn + Vector3.up * 1.65f;
                    look = from + Quaternion.AngleAxis(Mathf.Lerp(-35f, 35f, s), Vector3.up) * toSite * 20f - Vector3.up * 1.2f;
                    break;
                case Prologue.ShotKind.Title:
                    from = site + new Vector3(30f, 30f, -30f); to = site + new Vector3(26f, 28f, -26f); look = site;
                    break;
                default:   // aerial: a slow descent toward the site
                    from = site + new Vector3(63f, 40f, -52f); to = site + new Vector3(36f, 24f, -30f); look = site + Vector3.up * 2f;
                    break;
            }
            cine.transform.position = Vector3.Lerp(from, to, s);
            cine.transform.rotation = Quaternion.LookRotation(look - cine.transform.position);
        }

        // A slow push in on a person's face, from a little off their shoulder.
        private void CloseUp(Transform who, float u, float d0, float d1, float side)
        {
            var head = who.position + Vector3.up * 1.62f;
            var d = Mathf.Lerp(d0, d1, Mathf.SmoothStep(0f, 1f, u));
            cine.transform.position = head + who.forward * d + who.right * side + Vector3.up * 0.05f;
            cine.transform.rotation = Quaternion.LookRotation(head - cine.transform.position);
        }

        private static void PrologueVoice(AudioClip clip)
        {
            if (voice == null) { voice = new GameObject("Voice").AddComponent<AudioSource>(); voice.spatialBlend = 0; }
            voice.Stop();
            if (clip == null) return;
            voice.volume = GameSettings.VoiceVolume; voice.clip = clip; voice.Play();
        }

        private void EndPrologue()
        {
            StopAllCoroutines();
            EndVoice();
            inPrologue = false; skip = false;
            PlayerPrefs.SetInt(Prologue.SeenKey, 1); PlayerPrefs.Save();
            if (canvas != null) foreach (Transform c in canvas.transform) Destroy(c.gameObject);
            NameTag.Hidden = false;
            captionText = null; speakerText = null; Caption = ""; Speaker = "";
            // Before a mission: straight into the episode's title card and cold open. From the menu replay: back to the menu.
            if (Selected == null) ShowMenu();
            else if (Selected.Shots.Count > 0) StartCoroutine(MissionIntro());
            else EndIntro();
        }

        // One frame later, so the press that skipped the opening does not also skip the episode's title card.
        private IEnumerator MissionIntro() { yield return null; yield return Intro(Selected); }

        private IEnumerator WatchSkip()
        {
            while (Current == State.Intro)
            {
                var k = Keyboard.current;
                if (k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame)) { skip = true; Finish(); yield break; }
                // Mouse and touch players had no way to skip (the label was plain text).
                if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame
                    || Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) { skip = true; Finish(); yield break; }
                if (skip) { Finish(); yield break; }
                yield return null;
            }
        }

        private IEnumerator Wait(float seconds) { for (var t = 0f; t < seconds && !skip; t += Time.deltaTime) yield return null; }

        // Voice-over (Higgsfield TTS, Resources/Audio/VO/vo_ep{n}_{open|epi}_{i}); captions stay on screen either way.
        static AudioClip VoClip(Episode ep, string kind, int i) => Resources.Load<AudioClip>($"Audio/VO/vo_ep{ep.Number}_{kind}_{i}");
        static float Seconds(Episode ep, string kind, int i)
        {
            var lines = kind == "open" ? ep.ColdOpen : ep.Epilogue;
            var clip = VoClip(ep, kind, i);
            return Mathf.Max(lines[i].Seconds, clip != null ? clip.length + 0.5f : 0);
        }
        private static AudioSource voice;
        public static bool Speaking => voice != null && voice.isPlaying;
        static void Voice(Episode ep, string kind, int i)
        {
            var clip = VoClip(ep, kind, i);
            if (clip == null) return;
            if (voice == null) { voice = new GameObject("Voice").AddComponent<AudioSource>(); voice.spatialBlend = 0; }
            voice.Stop(); voice.volume = GameSettings.VoiceVolume; voice.clip = clip; voice.Play();
        }

        private void EndVoice() { if (voice != null) voice.Stop(); }

        private void Say(Line line)
        {
            Caption = line.Text; Speaker = line.Speaker;
            if (captionText != null) captionText.text = line.Text;
            if (speakerText != null) speakerText.text = line.Speaker.ToUpperInvariant();
        }

        // Epilogue after the closing debrief: plays as radio lines on the tablet notice.
        public static IEnumerator Epilogue(ShiftDirector shift)
        {
            if (Selected == null) yield break;
            // Story follows play: found-gated lines, and a clean-vs-rough branch for how the shift actually went.
            var clean = ShiftVerdict.Clean(shift.Session, shift.Conditions.Select(c => c.Spec));
            for (var i = 0; i < Selected.Epilogue.Count; i++)
            {
                var line = Selected.Epilogue[i];
                if (line.IfFound != null && (!shift.Conditions.Any(c => c.Id == line.IfFound) || !shift.Session.GetEvidence(line.IfFound).Detected)) continue;
                if (!ShiftVerdict.Plays(line.Gate, clean)) continue;
                shift.Say((line.Speaker.Length > 0 ? line.Speaker + ": " : "") + line.Text);
                Voice(Selected, "epi", i);
                yield return new WaitForSeconds(Seconds(Selected, "epi", i));
            }
        }

        static Vector3 Vec(float[] v) => new Vector3(v[0], v[1], v[2]);

        static void Stretch(RectTransform rt, Vector2 min, Vector2 max) { rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero; }

        static RectTransform Panel(Transform parent, string name, Vector2 min, Vector2 max, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; Stretch(rt, min, max);
            var img = go.GetComponent<Image>(); img.color = color;
            if (color.a > .5f && color != Color.black && max != Vector2.one && name != "Rule") UiKit.Skin(img, color, 14f);   // cards and buttons; full-bleed bars stay square
            return rt;
        }

        private Text Text(Transform parent, string value, int size, Color color, Vector2 min, Vector2 max, TextAnchor anchor)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(Shadow));
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform, min, max);
            var t = go.GetComponent<Text>();
            t.text = value; t.font = size >= 28 || value.Length > 0 && value.Length < 40 && value == value.ToUpperInvariant() ? UiKit.Display : UiKit.Body; t.fontSize = size; t.color = color; t.alignment = anchor; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }
    }
}
