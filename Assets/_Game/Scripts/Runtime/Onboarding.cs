using System;
using System.Collections.Generic;
using System.Linq;
using Jobsite.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Jobsite.Runtime
{
    // The first minute (T: v3 onboarding). Dolores meets the learner at the gate: who you are, what a find looks like (one
    // unscored practice call in three taps), then the controls by using them, one step at a time with the target marked.
    // Returning players get the same card with "Skip the gate". Finishing or skipping is remembered on this browser.
    // Nothing here is logged as evidence; the one guided find in Episode 1 is flagged as cued, as before.
    public sealed class Onboarding : MonoBehaviour
    {
        const string DoneKey = "onboarding_done";
        public static bool Done { get => PlayerPrefs.GetInt(DoneKey, 0) == 1; set { PlayerPrefs.SetInt(DoneKey, value ? 1 : 0); PlayerPrefs.Save(); } }
        public static bool Busy { get; private set; }      // a step card is up: the HUD objective waits its turn
        public static bool Asking { get; private set; }    // the gate or practice card is up: answer it before walking on
        public static bool Wanted(ShiftDirector d) => d != null && !ArcadeMode.Active && !DemoAutoplay.Active;

        private ShiftDirector director;
        private SitePlayer player;
        private RectTransform root, card, marker;
        private Text stepText, stepHead; private Transform keys; private readonly List<Image> pips = new List<Image>();
        private Vector3 start;
        private int shown = -2, drill = -1;
        private bool teaching;
        private GameObject beacon;
        private List<(string head, string text, string[] keys, Func<bool> done)> steps;

        private void Start()
        {
            director = FindFirstObjectByType<ShiftDirector>(); player = FindFirstObjectByType<SitePlayer>();
            if (player != null) start = player.transform.position;
            var c = UiKit.Overlay("Onboarding", 120, true); root = (RectTransform)c.transform;
            var touch = MobileControls.Active;
            steps = new List<(string, string, string[], Func<bool>)>
            {
                ("LOOK", touch ? "Drag the right side of the screen" : "Hold the mouse button and drag to look around", touch ? null : new[] { "DRAG" }, () => player == null || player.HasLooked),
                ("WALK", touch ? "Push the left stick" : "Walk toward the sign-in board", touch ? null : new[] { "W", "A", "S", "D" }, () => player == null || Vector3.Distance(player.transform.position, start) > 1.6f),
                ("SIGN IN", "Aim at the board and use it", new[] { touch ? "ACT" : "E" }, () => director.CheckedIn.Contains(CheckInStation.Kind.SignIn)),
                ("GEAR UP", "Take your hard hat, vest, glasses and gloves", new[] { touch ? "ACT" : "E" }, () => director.CheckInComplete),
                ("BRIEFING", "Work through the tablet, then begin the shift", null, () => director.Started),
                ("FIND IT", "Walk to the marker, fill the frame, take the photo", new[] { touch ? "ACT" : "E" }, () => director.Selected != null || AnyFound()),
                ("REPORT IT", "Tag the energy, rate the risk, submit", null, AnyFound),
                ("FIX IT", "Name the rule, then pick the strongest control", null, () => director.Conditions.Any(x => director.Session.GetEvidence(x.Id).AppliedControl.HasValue)),
            };
            teaching = !Done && GameSettings.Tutorial;
        }

        private bool AnyFound() => director.Session != null && director.Conditions.Any(c => director.Session.GetEvidence(c.Id).Detected);
        private void OnDisable() { Busy = false; if (root != null) root.gameObject.SetActive(false); }
        private void OnEnable() { if (root != null) root.gameObject.SetActive(true); }
        private void OnDestroy() { Asking = false; Busy = false; if (root != null) Destroy(root.gameObject); if (beacon != null) Destroy(beacon); }

        private void Finish()
        {
            Done = true; teaching = false; Clear(); Mark(null); Busy = false; shown = -3;
        }

        private void Clear() { if (card != null) Destroy(card.gameObject); card = null; }

        private void Update()
        {
            if (director == null || director.Session == null || steps == null) return;
            root.gameObject.SetActive(!PauseMenu.Paused);
            Asking = shown == -1 && card != null;
            // The gate card comes first, before any control is asked for.
            if (shown == -2)
            {
                if (director.Current == ShiftDirector.Phase.CheckIn) { GateCard(); shown = -1; Busy = true; }
                else shown = 0;
                return;
            }
            if (shown == -1) { if (director.Current != ShiftDirector.Phase.CheckIn) { Clear(); shown = 0; } return; }
            if (!teaching) { Busy = false; if (shown >= 0) { Clear(); Mark(null); shown = -3; } return; }

            var next = steps.FindIndex(s => !s.done());
            if (next < 0) { SiteFx.Toast("You've got it. The rest is yours to find"); Finish(); return; }
            // The marked find exists only on Monday's site; other days the learner walks straight into their own shift.
            if (next == 5 && director.Episode.Number != 1) { Finish(); return; }
            if (next != shown) { if (shown >= 0 && next > shown) AudioDirector.Play("correct", .5f); shown = next; StepCard(next); }
            var tablet = director.MenuOpen; Busy = !tablet;
            if (card != null) card.gameObject.SetActive((!tablet || next == 4 || next >= 6) && !HandsOn.Active && !(tablet && FirstPersonTablet.FullView && root.rect.width < 1700f));   // a hands-on task explains its own keys
            Place(next, tablet);
            Aim(next);
        }

        // ---------- the gate: role, goal, and a way past for people who have done this ----------
        private void GateCard()
        {
            Clear();
            card = UiKit.Card(root, "GateCard", new Vector2(.5f, 0), new Vector2(.5f, 0), UiKit.A(UiKit.Surface, .97f), 18f);
            card.pivot = new Vector2(.5f, 0); card.anchoredPosition = new Vector2(0, 150); card.sizeDelta = new Vector2(1040, 372);
            var face = Resources.Load<Texture2D>("Cast/dolores");
            if (face != null)
            {
                var frame = UiKit.Box(card, "Portrait", new Vector2(0, 0), new Vector2(0, 1), UiKit.Raised, 14f); frame.pivot = new Vector2(0, .5f); frame.sizeDelta = new Vector2(236, -36); frame.anchoredPosition = new Vector2(18, 0);
                frame.gameObject.AddComponent<Mask>();
                var img = UiKit.Rect(frame, "Face", Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>(); img.texture = face; img.raycastTarget = false;
                var want = 236f / 300f; var have = (float)face.width / face.height; img.uvRect = have > want ? new Rect((1 - want / have) / 2, 0, want / have, 1) : new Rect(0, 1 - have / want, 1, have / want);
            }
            Txt("DOLORES VILLANUEVA  ·  SITE SAFETY", 24, UiKit.Accent, 278, -56, 30, true);
            var hour = "Morning.";
            Txt(teaching ? $"{hour} Today you're my competent person." : $"{hour} Good to have you back.", 42, UiKit.Ink, 278, -110, 52, true);
            Txt(teaching ? "You're the one who can stop a job. Find what could hurt my crew, name the rule it breaks, and get it fixed before anyone pays for it."
                         : "Same deal: find it, name the rule, get it fixed. Sign in and gear up, or go straight to the briefing.", 26, UiKit.Soft, 278, -176, 108, false);
            var on = Btn(teaching ? "Show me how" : "On it", new Vector2(278, 24), 300, true, () => { if (teaching) Drill(0); else { Clear(); shown = 0; Busy = false; } });
            Btn("Skip the gate", new Vector2(592, 24), 300, false, () => { Finish(); director.SkipGate(); });
            GamepadSupport.SelectFirst(on.transform.parent);
            UiKit.Enter(card.gameObject);
        }

        private Text Txt(string s, int size, Color c, float x, float y, float h, bool head)
        {
            var t = UiKit.Label(card, s, size, c, new Vector2(0, 1), new Vector2(1, 1), TextAnchor.UpperLeft, head);
            t.rectTransform.offsetMin = new Vector2(x, y - (h - 30)); t.rectTransform.offsetMax = new Vector2(-28, y + 30); return t;
        }

        private Button Btn(string label, Vector2 at, float w, bool primary, Action go)
        {
            var b = UiKit.Box(card, label, Vector2.zero, Vector2.zero, primary ? UiKit.Accent : UiKit.Raised, 12f); b.pivot = Vector2.zero; b.anchoredPosition = at; b.sizeDelta = new Vector2(w, 66); UiKit.Dress(b, 12f);
            var t = UiKit.Label(b, label, 29, primary ? UiKit.OnAccent : UiKit.Ink, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter, true);
            t.rectTransform.offsetMin = new Vector2(16, 0); t.rectTransform.offsetMax = new Vector2(-16, 0); t.resizeTextForBestFit = true; t.resizeTextMaxSize = 29; t.resizeTextMinSize = 18;
            return UiKit.Press(b.gameObject, () => go(), primary ? UiKit.Accent : UiKit.Raised, primary ? UiKit.AccentHot : UiKit.Hover);
        }

        // ---------- one practice call, not scored: spot it, name it, fix it ----------
        static readonly (string head, string ask, string[] options, int right, string yes, string no)[] Practice =
        {
            ("SPOT IT", "A cord crosses the walkway. Its jacket is split and copper shows. What could hurt someone?", new[] { "Electricity", "Gravity", "Noise" }, 0,
                "Yes. Every hazard is energy that can reach a person.", "Look for the energy: bare copper is live."),
            ("NAME IT", "Which rule does it break?", new[] { "Keep walkways lit", "Don't use worn or frayed cords", "Wear hearing protection" }, 1,
                "Right. The rule is what makes it a finding and not an opinion.", "Match the rule to the thing in front of you: the cord itself."),
            ("FIX IT", "What do you do about it?", new[] { "Tell crews to step over", "Hand out gloves", "Take it out of service" }, 2,
                "That's the job. Remove the hazard and nobody has to be careful.", "That leans on people being careful. Get rid of the hazard."),
        };

        private void Drill(int i)
        {
            drill = i; Clear();
            var p = Practice[i];
            card = UiKit.Card(root, "Practice", new Vector2(.5f, 0), new Vector2(.5f, 0), UiKit.A(UiKit.Surface, .97f), 18f);
            card.pivot = new Vector2(.5f, 0); card.anchoredPosition = new Vector2(0, 150); card.sizeDelta = new Vector2(1040, 330);
            Txt($"PRACTICE, NOT SCORED  ·  {p.head}", 24, UiKit.Accent, 32, -56, 30, true);
            Txt(p.ask, 32, UiKit.Ink, 32, -112, 80, false);
            var say = Txt("", 25, UiKit.Soft, 32, -292, 36, false);
            for (var k = 0; k < 3; k++)
            {
                var n = k; Button b = null; const float w = 316f;
                b = Btn(p.options[k], new Vector2(32 + k * (w + 14), 82), w, false, () =>
                {
                    var ok = n == p.right; AudioDirector.Play(ok ? "correct" : "incorrect", .8f);
                    say.text = ok ? p.yes : p.no; say.color = ok ? UiKit.Good : UiKit.Bad;
                    b.GetComponent<UiPress>().Init(ok ? UiKit.GoodFill : UiKit.BadFill, ok ? UiKit.GoodFill : UiKit.BadFill);
                    if (!ok) { b.interactable = false; return; }
                    foreach (var x in card.GetComponentsInChildren<Button>()) x.interactable = false;
                    StartCoroutine(After(1.7f, () => { if (i + 1 < Practice.Length) Drill(i + 1); else { drill = -1; Clear(); start = player != null ? player.transform.position : start; shown = 0; StepCard(0); } }));
                });
            }
            UiKit.Enter(card.gameObject);
        }

        private System.Collections.IEnumerator After(float s, Action a) { yield return new WaitForSecondsRealtime(s); a(); }

        // ---------- the controls, by using them ----------
        private void StepCard(int i)
        {
            Clear();
            var (head, text, keyNames, _) = steps[i];
            card = UiKit.Card(root, "StepCard", new Vector2(.5f, 0), new Vector2(.5f, 0), UiKit.A(UiKit.Surface, .94f), 16f);
            card.pivot = new Vector2(.5f, 0); card.sizeDelta = new Vector2(Mathf.Min(760, root.rect.width - 40), 116);
            stepHead = UiKit.Label(card, head, 25, UiKit.Accent, Vector2.zero, Vector2.one, TextAnchor.UpperLeft, true); stepHead.rectTransform.offsetMin = new Vector2(28, 0); stepHead.rectTransform.offsetMax = new Vector2(0, -16);
            stepText = UiKit.Label(card, text, 27, UiKit.Ink, Vector2.zero, Vector2.one, TextAnchor.UpperLeft); stepText.rectTransform.offsetMin = new Vector2(28, 0); stepText.rectTransform.offsetMax = new Vector2(keyNames == null ? -28 : -70 - 46 * keyNames.Length, -48);
            if (keyNames != null)
            {
                var strip = UiKit.Strip(card, "Keys", new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-24, 6), 7);
                foreach (var k in keyNames) UiKit.Key(strip, k, 46);
            }
            for (var k = 0; k < steps.Count; k++)
            {
                var pip = UiKit.Box(card, "Pip", new Vector2(k / (float)steps.Count, 0), new Vector2((k + 1f) / steps.Count, 0), k < i ? UiKit.Good : k == i ? UiKit.Accent : UiKit.A(Color.white, .13f), 3f);
                pip.offsetMin = new Vector2(k == 0 ? 24 : 3, 9); pip.offsetMax = new Vector2(k == steps.Count - 1 ? -24 : -3, 14); pip.GetComponent<Image>().raycastTarget = false;
            }
            var skip = UiKit.Label(card, "Skip tutorial", 20, UiKit.Soft, new Vector2(1, 1), new Vector2(1, 1), TextAnchor.MiddleCenter);
            skip.rectTransform.sizeDelta = new Vector2(140, 36); skip.rectTransform.anchoredPosition = new Vector2(-78, 22);
            var bg = UiKit.Box(card, "Skip", Vector2.one, Vector2.one, UiKit.A(UiKit.Surface, .85f), 9f); bg.sizeDelta = new Vector2(140, 36); bg.anchoredPosition = new Vector2(-78, 22); skip.transform.SetParent(bg, true);
            UiKit.Press(bg.gameObject, Finish, UiKit.A(UiKit.Surface, .85f), UiKit.Hover);
            UiKit.Enter(card.gameObject);
        }

        // The card sits low in the world, and moves clear of the tablet when that is what the learner is working on.
        private void Place(int i, bool tablet)
        {
            if (card == null || drill >= 0) return;
            if (!tablet && i >= 5)   // framing a photo or carrying a kit: the ground in front has to stay in view
            {
                // Top left, under the status bar: centred, it sat on the very marker it was talking about.
                var side = root.rect.width > 1300f ? 0f : .5f;
                card.anchorMin = card.anchorMax = card.pivot = new Vector2(side, 1); card.anchoredPosition = new Vector2(side > 0 ? 0 : 28, side > 0 ? -232 : -132); return;
            }
            if (tablet && FirstPersonTablet.FullView)
            {
                // Full view: the page fills the middle. Under it, right of the radio line; at the left it sat on "Submit report".
                card.anchorMin = card.anchorMax = card.pivot = new Vector2(1, 0); card.anchoredPosition = new Vector2(-88, 18); return;
            }
            card.anchorMin = card.anchorMax = tablet ? new Vector2(0, 0) : new Vector2(.5f, 0);
            card.pivot = tablet ? Vector2.zero : new Vector2(.5f, 0); card.anchoredPosition = tablet ? new Vector2(28, 250) : new Vector2(0, 190);
        }

        // Marks gate furniture and, in Episode 1, the single guided find. Never an unfound hazard on its own.
        private void Aim(int i)
        {
            Transform at = null; var lift = .55f;
            if (i == 1 || i == 2) at = Station(CheckInStation.Kind.SignIn);
            else if (i == 3) at = FindObjectsByType<CheckInStation>(FindObjectsSortMode.None).Where(s => !director.CheckedIn.Contains(s.Station)).OrderBy(s => (s.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault()?.transform;
            else if (i == 7) { at = Fixing(out var up); if (at != null && up.HasValue) { Mark(up); return; } }
            else if (i == 5)
            {
                var c = director.Conditions.FirstOrDefault(x => x.Id == "mon-damaged-cord" && x.IsHazard) ?? director.Conditions.FirstOrDefault(x => x.IsHazard);
                if (c != null) { director.MarkCued(c.Id); at = c.transform; Coach(c); Mark(c.PhotoBounds.center + Vector3.up * (c.PhotoBounds.extents.y + .6f)); return; }
            }
            Mark(at != null ? Top(at) + Vector3.up * lift : (Vector3?)null);
        }

        // The last step has stages: name the rule, choose the control, fetch the kit, carry it back. One line and one marker each.
        private Transform Fixing(out Vector3? mark)
        {
            mark = null;
            if (stepText == null || shown != 7) return null;
            if (director.PendingRule != null) { stepText.text = "Name the rule it breaks"; return null; }
            if (director.PendingInstall == null) { stepText.text = "Pick the strongest control that works here"; return null; }
            if (director.KitOptions != null && director.ChosenKit < 0) { stepText.text = director.MenuOpen ? "Choose which one goes in" : "Open the tablet and choose the kit"; return null; }
            Transform at;
            if (!director.Carrying) { stepText.text = "Collect the kit at the supply rack"; at = FindFirstObjectByType<ControlSupply>()?.transform; }
            else { stepText.text = "Carry it back and set it down at the hazard"; at = director.Conditions.FirstOrDefault(c => c.Id == director.PendingInstall)?.transform; }
            if (at != null) { var b = at.GetComponent<Collider>().bounds; mark = b.center + Vector3.up * (b.extents.y + .6f); }
            return at;
        }

        // The photo rule (all of it in frame, close enough to read) shown as it happens. Only ever for the one guided find.
        private void Coach(SiteCondition c)
        {
            if (stepText == null || shown != 5) return;
            var cam = Camera.main; if (cam == null) return;
            var far = Vector3.Distance(cam.transform.position, c.PhotoBounds.center) > 9f;
            var ahead = cam.WorldToViewportPoint(c.PhotoBounds.center); var facing = ahead.z > 0 && ahead.x > .2f && ahead.x < .8f && ahead.y > .15f && ahead.y < .85f;
            var touch = MobileControls.Active;
            stepText.text = far ? "Walk to the marker" : !facing ? "Turn toward the marker" : !Sees(cam, c) ? "Something is in the way. Walk around it"
                : director.PhotoValid(c) ? (touch ? "All in frame. Aim under the marker, tap ACT" : "All in frame. Aim under the marker, press E") : Whole(cam, cam.transform.rotation, c.PhotoBounds) ? "Move closer so it fills more of the frame"
                : Whole(cam, Quaternion.LookRotation(c.PhotoBounds.center - cam.transform.position), c.PhotoBounds) ? "Turn until all of it is in view" : "Step back until all of it fits the view";
        }

        // Would all of it be in frame if the learner stood here and faced this way?
        private static bool Whole(Camera cam, Quaternion facing, Bounds b)
        {
            var back = Quaternion.Inverse(facing); var up = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad); var across = up * cam.aspect;
            for (var i = 0; i < 8; i++)
            {
                var p = back * (b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)) - cam.transform.position);
                if (p.z <= 0 || Mathf.Abs(p.x) > p.z * across || Mathf.Abs(p.y) > p.z * up) return false;
            }
            return true;
        }

        // Nothing solid (a dumpster, a stack of block) between the learner and it.
        private static bool Sees(Camera cam, SiteCondition c) =>
            !Physics.Linecast(cam.transform.position, c.PhotoBounds.center + Vector3.up * c.PhotoBounds.extents.y, out var hit, ~0, QueryTriggerInteraction.Ignore)
            || hit.collider.GetComponentInParent<SiteCondition>() == c || hit.collider.GetComponentInParent<SitePlayer>() != null;

        private static Transform Station(CheckInStation.Kind k) => FindObjectsByType<CheckInStation>(FindObjectsSortMode.None).FirstOrDefault(s => s.Station == k)?.transform;
        private static Vector3 Top(Transform t) { var r = t.GetComponentInChildren<Renderer>(); return r != null ? new Vector3(r.bounds.center.x, r.bounds.max.y, r.bounds.center.z) : t.position; }

        // The target is behind or beside the learner: a chevron at the edge of the view says which way to turn.
        private void Edge(Vector3? at)
        {
            var cam = Camera.main; var show = false; var right = true;
            if (at != null && cam != null && !director.MenuOpen)
            {
                var v = cam.WorldToViewportPoint(at.Value);
                show = v.z < 0 || v.x < .04f || v.x > .96f;
                right = cam.transform.InverseTransformPoint(at.Value).x > 0;
            }
            if (marker == null)
            {
                if (!show) return;
                marker = UiKit.Box(root, "TurnHint", Vector2.zero, Vector2.zero, UiKit.A(UiKit.Surface, .94f), 30f); marker.pivot = new Vector2(.5f, .5f); marker.sizeDelta = new Vector2(84, 84); marker.GetComponent<Image>().raycastTarget = false;
                var icon = UiKit.Rect(marker, "Chevron", Vector2.zero, Vector2.one).gameObject.AddComponent<Image>(); icon.sprite = UiKit.Icon("chevron"); icon.color = UiKit.Accent; icon.raycastTarget = false; icon.rectTransform.offsetMin = Vector2.one * 16; icon.rectTransform.offsetMax = Vector2.one * -16;
            }
            marker.gameObject.SetActive(show);
            if (!show) return;
            var nudge = GameSettings.ReduceMotion ? 0f : Mathf.Sin(Time.unscaledTime * 4f) * 8f;
            marker.anchorMin = marker.anchorMax = new Vector2(right ? 1 : 0, .5f); marker.anchoredPosition = new Vector2(right ? -76 + nudge : 76 - nudge, 0);
            marker.localScale = new Vector3(right ? 1 : -1, 1, 1);
        }

        private void Mark(Vector3? at)
        {
            if (beacon == null)
            {
                if (at == null) return;
                beacon = new GameObject("GuideBeacon");
                var arrow = new GameObject("Arrow").AddComponent<SpriteRenderer>(); arrow.transform.SetParent(beacon.transform, false);
                arrow.sprite = UiKit.Icon("pin"); arrow.color = UiKit.Accent; arrow.transform.localScale = Vector3.one * .95f;
                var halo = new GameObject("Halo").AddComponent<SpriteRenderer>(); halo.transform.SetParent(beacon.transform, false); halo.sprite = UiKit.Shadow; halo.color = new Color(0, 0, 0, .45f); halo.sortingOrder = -1; halo.transform.localScale = Vector3.one * 1.3f;
                // Drawn over whatever stands in between, so the guide is never lost behind a container.
                var over = new Material(Shader.Find("UI/Default")) { renderQueue = 4000 }; over.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
                arrow.sharedMaterial = halo.sharedMaterial = over;
            }
            beacon.SetActive(at != null); Edge(at);
            if (at == null) return;
            var cam = Camera.main; var bob = GameSettings.ReduceMotion ? 0f : Mathf.Sin(Time.time * 3f) * .07f;
            beacon.transform.position = at.Value + Vector3.up * bob;
            if (cam != null) { beacon.transform.rotation = Quaternion.LookRotation(beacon.transform.position - cam.transform.position); beacon.transform.localScale = Vector3.one * Mathf.Clamp(Vector3.Distance(cam.transform.position, at.Value) * .09f, .26f, 1.6f); }
        }
    }
}
