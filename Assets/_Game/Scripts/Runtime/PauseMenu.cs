using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Jobsite.Runtime
{
    // Esc: pause + settings + episode select. Time stops (the shift clock too).
    public sealed class PauseMenu : MonoBehaviour
    {
        public static bool Paused { get; private set; }
        private static PauseMenu instance;
        private RectTransform panel;

        public static void Open() { if (instance != null) instance.Show(true); }
        public static void Close() { if (instance != null) instance.Show(false); }

        private Transform host;
        private static int openedFrame = -1;
        private static int closedFrame = -1;
        public static int OpenedFrame => openedFrame;
        // True on the frame the menu opened or closed: other Esc handlers skip it (script order would otherwise reopen it).
        public static bool EscHandledThisFrame => Time.frameCount == openedFrame || Time.frameCount == closedFrame;

        // The panel lives on its own overlay canvas, so it also works on the episode menu (which hides the tablet
        // canvas this component sits on) and while driving; PauseKeys there handles Esc to open/close.
        private void Awake()
        {
            instance = this; Paused = false; Time.timeScale = 1;
            var go = new GameObject("PauseCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(PauseKeys));
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 500;
            var sc = go.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1;
            host = go.transform;
        }
        private void OnDestroy() { if (instance == this) { Paused = false; Time.timeScale = 1; } }

        private void Show(bool on)
        {
            Paused = on; Time.timeScale = on ? 0 : 1;
            if (on) openedFrame = Time.frameCount; else closedFrame = Time.frameCount;
            if (panel != null) Destroy(panel.gameObject);
            if (!on) return;
            panel = UiKit.Rect(host != null ? host : transform, "Pause", Vector2.zero, Vector2.one);
            var dim = panel.gameObject.AddComponent<Image>(); dim.color = UiKit.A(UiKit.Bg, .72f);       // also catches clicks behind the panel
            var box = UiKit.Card(panel, "Panel", new Vector2(.5f, .5f), new Vector2(.5f, .5f), UiKit.A(UiKit.Surface, .985f), 20f); box.sizeDelta = new Vector2(1360, 960);
            var inMenu = FindFirstObjectByType<EpisodeDirector>()?.Current == EpisodeDirector.State.Menu;
            var title = UiKit.Label(box, inMenu ? "SETTINGS" : "PAUSED", 58, UiKit.Ink, new Vector2(0, 1), Vector2.one, TextAnchor.UpperLeft, true); title.rectTransform.offsetMin = new Vector2(44, -100); title.rectTransform.offsetMax = new Vector2(-40, -26);
            left = Column(box, 44); right = Column(box, 696);
            list = left;
            Row(inMenu ? "Back to menu" : "Resume", Close, 28, null, true);
            Heading("SOUND");
            Slider("Everything", GameSettings.MasterVolume, v => GameSettings.MasterVolume = v);
            Slider("Music", GameSettings.MusicVolume, v => GameSettings.MusicVolume = v);
            Slider("Effects and site", GameSettings.SfxVolume, v => GameSettings.SfxVolume = v);
            Slider("Voices", GameSettings.VoiceVolume, v => GameSettings.VoiceVolume = v);
            Cycle("Mute", () => GameSettings.Muted ? "On" : "Off", () => GameSettings.Muted = !GameSettings.Muted);
            Cycle("Crew voices", () => GameSettings.CrewVoices ? "On" : "Captions only", () => { GameSettings.CrewVoices = !GameSettings.CrewVoices; if (!GameSettings.CrewVoices) CrewVoice.Stop(); });
            Cycle("Sound captions", () => GameSettings.SoundCaptions ? "On" : "Off", () => GameSettings.SoundCaptions = !GameSettings.SoundCaptions);
            Heading("PICTURE AND CONTROLS");
            Cycle("Graphics", () => new[] { "Low", "Medium", "High" }[GameSettings.Quality], () => GameSettings.Quality = (GameSettings.Quality + 1) % 3);
            Cycle("Text size", () => $"{Mathf.RoundToInt(GameSettings.TextScale * 100)}% (next load)", () => GameSettings.TextScale = GameSettings.TextScale >= 1.5f ? 1f : GameSettings.TextScale + 0.25f);
            list = right;
            Cycle("Look speed", () => GameSettings.MouseSensitivity < .1f ? "Slow" : GameSettings.MouseSensitivity < .17f ? "Medium" : "Fast",
                () => GameSettings.MouseSensitivity = GameSettings.MouseSensitivity < .1f ? .13f : GameSettings.MouseSensitivity < .17f ? .22f : .07f);
            Cycle("Invert look", () => GameSettings.InvertY ? "On" : "Off", () => GameSettings.InvertY = !GameSettings.InvertY);
            Cycle("Reduce motion", () => GameSettings.ReduceMotion ? "On" : "Off", () => GameSettings.ReduceMotion = !GameSettings.ReduceMotion);
            Heading("HELP");
            Cycle("Tutorial", () => Onboarding.Done ? "Finished · tap to replay" : GameSettings.Tutorial ? "On" : "Off", () => { if (Onboarding.Done) { Onboarding.Done = false; GameSettings.Tutorial = true; } else GameSettings.Tutorial = !GameSettings.Tutorial; });
            Cycle("Visual cues", () => new[] { "Auto (by level)", "Off", "Light", "Full" }[GameSettings.Guidance + 1], () => GameSettings.Guidance = GameSettings.Guidance >= 2 ? -1 : GameSettings.Guidance + 1);
            Heading("DATA AND CLASS");
            Cycle("AI crew chat", () => GameSettings.AiConsent == 1 ? "Allowed" : "Offline answers", () => GameSettings.AiConsent = GameSettings.AiConsent == 1 ? 0 : 1);
            Cycle("Research data", () => GameSettings.ResearchConsent == 1 ? "Sharing (opted in)" : "Not shared", () => GameSettings.ResearchConsent = GameSettings.ResearchConsent == 1 ? 0 : 1);
            Cycle("Facilitator: episodes", () => GameSettings.UnlockAll ? "All open" : "Mastery gate", () => GameSettings.UnlockAll = !GameSettings.UnlockAll);
            WithdrawRow();
            ResetRow();
            if (!inMenu) Row("Leave for the episode menu", () => { Show(false); EpisodeDirector.BackToMenu(); });
            var keys = UiKit.Label(box, "Drag to look · WASD walk · Shift hurry · E use · Tab tablet · F full view · M map · Esc pause\nController: sticks move and look · A use · Y tablet · B back · LB map · Start pause", 20, UiKit.Muted, Vector2.zero, new Vector2(1, 0), TextAnchor.LowerLeft);
            keys.rectTransform.offsetMin = new Vector2(44, 24); keys.rectTransform.offsetMax = new Vector2(-40, 84);
            UiKit.Enter(box.gameObject, 0f, 24f);
            GamepadSupport.SelectFirst(panel);
        }

        private RectTransform list, left, right;
        private static RectTransform Column(Transform box, float x)
        {
            var c = UiKit.Rect(box, "Column", new Vector2(0, 0), new Vector2(0, 1)); c.offsetMin = new Vector2(x, 96); c.offsetMax = new Vector2(x + 620, -112);
            var v = c.gameObject.AddComponent<VerticalLayoutGroup>(); v.spacing = 7; v.childControlHeight = v.childControlWidth = true; v.childForceExpandHeight = false; v.childForceExpandWidth = true;
            return c;
        }

        private void Heading(string s)
        {
            var t = UiKit.Label(list, s, 23, UiKit.Accent, Vector2.zero, Vector2.one, TextAnchor.LowerLeft, true); t.gameObject.AddComponent<LayoutElement>().preferredHeight = 42;
        }

        private void Cycle(string name, Func<string> value, Action next)
        {
            Text text = null;
            text = Row(name, () => { next(); PlayerPrefs.Save(); text.text = value(); });
            text = UiKit.Label(text.transform.parent, value(), 24, UiKit.AccentHot, Vector2.zero, Vector2.one, TextAnchor.MiddleRight, true); text.rectTransform.offsetMax = new Vector2(-18, 0);
        }

        // Volume you can set directly: drag, click or use the arrow keys / D-pad.
        private void Slider(string name, float value, Action<float> set)
        {
            var row = UiKit.Box(list, "Slider_" + name, Vector2.zero, Vector2.one, UiKit.Raised, 10f); row.gameObject.AddComponent<LayoutElement>().preferredHeight = 52;
            var label = UiKit.Label(row, name, 23, UiKit.Ink, Vector2.zero, Vector2.one); label.rectTransform.offsetMin = new Vector2(18, 0);
            var pct = UiKit.Label(row, "", 24, UiKit.AccentHot, Vector2.zero, Vector2.one, TextAnchor.MiddleRight, true); pct.rectTransform.offsetMax = new Vector2(-18, 0);
            var area = UiKit.Rect(row, "Track", new Vector2(.38f, 0), new Vector2(.86f, 1)); area.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0);
            var rail = UiKit.Box(area, "Rail", new Vector2(0, .5f), new Vector2(1, .5f), UiKit.A(Color.white, .16f), 4f); rail.sizeDelta = new Vector2(0, 8); rail.GetComponent<Image>().raycastTarget = false;
            var fill = UiKit.Box(rail, "Fill", Vector2.zero, Vector2.one, UiKit.Accent, 4f); fill.GetComponent<Image>().raycastTarget = false;
            var knob = UiKit.Rect(area, "Knob", new Vector2(0, .5f), new Vector2(0, .5f)); knob.sizeDelta = new Vector2(26, 26);
            var ki = knob.gameObject.AddComponent<Image>(); ki.sprite = UiKit.Dot; ki.color = UiKit.Ink;
            var s = area.gameObject.AddComponent<UnityEngine.UI.Slider>(); s.targetGraphic = ki; s.fillRect = fill; s.handleRect = knob; s.minValue = 0; s.maxValue = 1; s.value = value;
            knob.sizeDelta = new Vector2(26, 26 - 52);
            pct.text = Mathf.RoundToInt(value * 100) + "%";
            var last = value;
            s.onValueChanged.AddListener(v => { set(v); pct.text = Mathf.RoundToInt(v * 100) + "%"; if (Mathf.Abs(v - last) >= .1f) { last = v; AudioDirector.Play("ui_hover"); PlayerPrefs.Save(); } });
        }

        // Participant withdrawal (asks twice): deletes the research events this browser sent, on the server.
        private void WithdrawRow()
        {
            var n = Telemetry.RememberedSessions;
            if (n == 0) return;
            Text text = null; var armed = false;
            text = Row($"Withdraw my research data ({n} session{(n == 1 ? "" : "s")})", () =>
            {
                if (!armed) { armed = true; text.text = "Tap again to delete it from the research server"; return; }
                armed = false; text.text = "Withdrawing…";
                StartCoroutine(Telemetry.Withdraw(msg => { if (text != null) text.text = msg; }));
            }, 22);
        }

        // Facilitator: fresh participant on the same browser (career, mastery, banked hints, best scores). Asks twice.
        private void ResetRow()
        {
            Text text = null; var armed = false;
            text = Row("Reset progress (new participant)", () =>
            {
                if (!armed) { armed = true; text.text = "Tap again to erase career, mastery and scores"; return; }
                CareerStore.Reset(); MasteryStore.Reset();
                PlayerPrefs.DeleteKey("banked_hints");
                foreach (var ep in Jobsite.Core.Episodes.All) PlayerPrefs.DeleteKey(EpisodeDirector.Key(ep));
                PlayerPrefs.Save(); armed = false; text.text = "Progress erased";
            }, 22);
        }

        private Text Row(string label, Action onClick, int size = 23, Color? color = null, bool primary = false)
        {
            var c = primary ? UiKit.Accent : UiKit.Raised;
            var row = UiKit.Box(list, "Row", Vector2.zero, Vector2.one, c, 10f);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = primary ? 62 : 52;
            UiKit.Press(row.gameObject, () => onClick(), c, primary ? UiKit.AccentHot : UiKit.Hover);
            var t = UiKit.Label(row, label, size, color ?? (primary ? UiKit.OnAccent : UiKit.Ink), Vector2.zero, Vector2.one, TextAnchor.MiddleLeft, primary);
            t.rectTransform.offsetMin = new Vector2(18, 0);
            return t;
        }
    }

    // Esc on the pause canvas: closes the menu (any state), opens it on the episode menu (SitePlayer is off there).
    public sealed class PauseKeys : MonoBehaviour
    {
        private void Update()
        {
            var k = Keyboard.current;
            var pad = Gamepad.current;
            var padStart = pad != null && pad.startButton.wasPressedThisFrame;
            var padBack = pad != null && pad.buttonEast.wasPressedThisFrame && PauseMenu.Paused;
            if (!(padStart || padBack) && (k == null || !k.escapeKey.wasPressedThisFrame || SitePlayer.Typing)) return;
            if (PauseMenu.Paused) { if (Time.frameCount != PauseMenu.OpenedFrame) PauseMenu.Close(); return; }
            var ed = FindFirstObjectByType<EpisodeDirector>();
            if (ed != null && ed.Current == EpisodeDirector.State.Menu) PauseMenu.Open();
        }
    }
}
