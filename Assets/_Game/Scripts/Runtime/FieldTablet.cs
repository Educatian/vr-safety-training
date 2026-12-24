using System;
using System.Collections;
using System.Linq;
using Jobsite.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Jobsite.Runtime
{
    // Diegetic field tablet (GDD §4): photo -> energy tag -> P x S card -> Fix/Assign/PPE/Stop.
    // Art: Higgsfield rugged frame + icon sheets under Resources/UI; cards stay <= 12 words.
    public sealed class FieldTablet : MonoBehaviour
    {
        [SerializeField] private ShiftDirector director;
        [SerializeField] private RectTransform content;
        [SerializeField] private RectTransform frame;
        [SerializeField] private Text radioText;
        [SerializeField] private Font font;
        [SerializeField] private Image flash;
        private EnergySource energy = EnergySource.Gravity;
        private int probability = 3, severity = 3;
        private SiteCondition scored;
        private string reopened;            // condition id the learner re-opened after logging it compliant
        private bool confirmEarlyEnd;       // "Finish shift" before the whistle asks once
        private string chatDraft = "";      // unsent crew-chat text, kept across page rebuilds
        private CrewMember chatCrew;
        private string speakDraft = "";
        private string coachDraft = "", briefDraft = "", logActions = "";
        // Daily excavation inspection log form (EP2 course): open flag and field choices.
        private bool logOpen; private int logSoil, logSystem; private bool logWater;
        private bool referenceOpen; private string incidentDraft = "";
        private readonly System.Collections.Generic.HashSet<string> logListed = new System.Collections.Generic.HashSet<string>();     // free-text answer to the foreman, kept across page rebuilds
        private string shareStatus = "";    // after "Share result": copied / share sheet / copy by hand
        // Daily board (Leaderboard): fetched once per results page, posted at most once per round.
        private Leaderboard.Board board; private bool boardRequested, boardPosted, boardBusy;
        private string boardStatus = "", handleDraft;

        static readonly Color Ink = UiKit.Soft, Accent = UiKit.Accent, Good = UiKit.Good, Bad = UiKit.Bad;

        public void Configure(ShiftDirector shift, RectTransform screen, Text radio, Font face, RectTransform tabletFrame = null, Image photoFlash = null)
        { director = shift; content = screen; radioText = radio; font = face; frame = tabletFrame; flash = photoFlash; }

        private bool selectPending;
        private void Update()
        {
            if (director != null) RadioLine(director.Notice);
            FitGrid();
            // Controller: highlight the first button of a freshly built page (next frame, once the layout exists).
            if (selectPending) { selectPending = false; if (director != null && director.MenuOpen) GamepadSupport.SelectFirst(content); }
        }

        // Camera-shutter feedback on a valid photo: white flash fading over 0.18 s.
        public void Flash()
        {
            if (flash == null || !isActiveAndEnabled) return;
            StopAllCoroutines();
            StartCoroutine(FlashRoutine());
        }

        private IEnumerator FlashRoutine()
        {
            for (var t = 0f; t < 0.18f; t += Time.unscaledDeltaTime)
            {
                flash.color = new Color(1, 1, 1, 0.85f * (1 - t / 0.18f));
                yield return null;
            }
            flash.color = Color.clear;
        }

        public void Refresh()
        {
            if (content == null || director == null) return;
            (frame != null ? frame : content).gameObject.SetActive(director.MenuOpen);
            foreach (Transform child in content) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            var scroll = content.GetComponentInParent<ScrollRect>();
            if (!director.MenuOpen) { confirmEarlyEnd = false; referenceOpen = false; lastPage = ""; return; }
            // A new page opens at the top and its cards arrive one after another; a choice on the same page changes in place.
            var page = PageKey(); newPage = page != lastPage; lastPage = page; order = 0;
            if (newPage && scroll != null) scroll.verticalNormalizedPosition = 1f;
            var group = content.GetComponent<VerticalLayoutGroup>(); group.spacing = 9; group.padding = new RectOffset(24, 26, 20, 34);
            selectPending = true;
            Header();
            if (director.PendingWeather != null) { WeatherAlert(director.PendingWeather); return; }
            if (director.PendingIncident != null) { IncidentCard(director.PendingIncident); return; }
            if (director.PendingSpeakUp != null && director.Current == ShiftDirector.Phase.Shift) { SpeakUpCard(); return; }
            if (director.PendingCoaching != null && director.Current == ShiftDirector.Phase.Shift) { CoachingCard(); return; }
            if (logOpen && director.InspectionLogAvailable && director.InspectionLogResult == null) { InspectionLogForm(); return; }
            if (referenceOpen && director.Current == ShiftDirector.Phase.Shift && !director.Finished) { FieldReference(); return; }
            if (director.TalkingTo != null) { Chat(director.TalkingTo); return; }
            if (director.Current == ShiftDirector.Phase.Briefing) { Briefing(); return; }
            if (director.Finished) { if (director.ArcadeResult != null) ArcadeClosing(); else Closing(); return; }
            if (director.Selected == null && ArcadeMode.Active)
            {
                var live = director.ScoreArcade();
                Label("HAZARD HUNT", 34, UiKit.Ink);
                Label($"Found {live.Found}/{live.Total} · {live.Score:N0} pts · {ShareCard.Time(director.ArcadeRealLeft)} left", 24, UiKit.Ink);
                Label("Report real hazards (energy + risk), confirm look-alikes as compliant. False alarms cost 50.", 18, Ink);
                foreach (var r in director.OpenRequests) Label($"CREW REQUEST · {r.Step.Text}  ({r.Npc})", 19, UiKit.Info);
                Leads();
                if (!string.IsNullOrEmpty(director.LastKsa)) Label(director.LastKsa, 19, UiKit.Info);
                Button($"Hint from Dolores · {director.Hints.Tokens} left (half points on that find)", director.UseHint);
                Button("Field reference · OSHA triggers for this site", OpenReference);
                Button("Return to site", director.ToggleTablet);
                FinishShiftButton();
                return;
            }
            if (director.Selected == null)
            {
                Label("SITE WALK", 34, UiKit.Ink);
                Label("Center a condition. Move close. Press E.");
                Label(ShiftLine(), 18, Ink);
                MissionCard();
                foreach (var r in director.OpenRequests) Label($"CREW REQUEST · {r.Step.Text}  ({r.Npc})", 19, UiKit.Info);
                Leads();
                if (!string.IsNullOrEmpty(director.LastKsa)) Label(director.LastKsa, 19, UiKit.Info);
                if (director.InspectionLogAvailable)
                {
                    if (director.InspectionLogResult == null) Button("Daily excavation inspection log (1926.651(k), 20 s)", () => { logOpen = true; Refresh(); });
                    else Label("Inspection log signed.", 18, Ink);
                }
                Button($"Hint from Dolores · {director.Hints.Tokens} left (half XP on that find)", director.UseHint);
                Button("Field reference · OSHA triggers for this site", OpenReference);
                Button("Return to site", director.ToggleTablet);
                FinishShiftButton();
                return;
            }
            var target = director.Selected;
            var state = director.Session.GetState(target.Id);
            if (director.PendingRule == target.Id) { RuleCard(target); return; }
            // The real title is the diagnosis: it stays hidden until the learner reports the condition.
            Label(director.Session.Revealed(target.Id) ? target.DisplayName : target.NeutralName, 32, UiKit.Ink);
            // Before the call, instruments come first; once it is reported the controls do, and instruments move below them.
            var calling = state == HazardState.Latent || state == HazardState.Lapsed || !target.IsHazard;
            if (calling) Measure(target);
            var logged = director.Session.LoggedCompliant(target.Id) && reopened != target.Id;
            if (state == HazardState.Latent && logged)
            {
                Label("Logged as compliant", 22, Ink);
                Button("Change my call: report it", () => { reopened = target.Id; Refresh(); });
            }
            else if (!target.IsHazard && director.Session.Revealed(target.Id))
            {
                Label("Reported · compliant", 22, Ink);
                if (!string.IsNullOrEmpty(director.LastKsa)) Label(director.LastKsa, 19, UiKit.Info);
                Standard(target);
            }
            else if (state == HazardState.Latent || state == HazardState.Lapsed)
            {
                if (scored != target) { scored = target; probability = severity = 3; energy = EnergySource.Gravity; }   // the last report's scores are not this one's
                Label("ENERGY SOURCE", 20, Accent);
                EnergyGrid();
                Scale("Probability", "how likely today", probability, v => { probability = v; Refresh(); });
                Scale("Severity", "worst credible outcome", severity, v => { severity = v; Refresh(); });
                Button("Submit report", () => director.Report(energy, probability, severity), null, true);
                if (state == HazardState.Latent && !director.Session.Judged(target.Id))
                    Button("Checked · compliant, nothing to report", director.ConfirmCompliant);
            }
            else
            {
                var installing = director.PendingInstall == target.Id && (state == HazardState.Installing || state == HazardState.Stopped);
                var choosing = !installing && (state == HazardState.Reported || state == HazardState.Stopped);
                if (choosing) Label("CHOOSE THE CONTROL", 22, Accent);
                // A reminder or PPE holds only while people keep to it: amber, not the green of a hazard that is gone.
                var soft = director.HeldForNow(target.Id); var solid = state == HazardState.Controlled && !soft;
                Pills((state == HazardState.Reported ? "Reported" : soft ? "Reported · Held for now" : "Reported · " + state, solid ? UiKit.GoodFill : state == HazardState.Incident ? UiKit.BadFill : UiKit.AccentFill, solid ? Good : state == HazardState.Incident ? Bad : UiKit.AccentHot));
                if (installing && director.KitOptions != null)
                {
                    if (director.ChosenKit < 0)
                    {
                        Label("WHICH CONTROL GOES IN?", 22, Accent);
                        for (var i = 0; i < director.KitOptions.Count; i++) { var k = i; Choice(director.KitOptions[i], () => director.ChooseKit(k)); }
                    }
                    else Label("Kit: " + director.KitOptions[director.ChosenKit] + " · collect it at the supply rack.", 19, Ink);
                }
                if (!string.IsNullOrEmpty(director.LastFeedback)) Label(director.LastFeedback, 20, Ink);
                if (!string.IsNullOrEmpty(director.LastKsa)) Label(director.LastKsa, 19, UiKit.Info);
                Standard(target);
                if (choosing)
                {
                    Button("Eliminate · remove it from service", () => director.Control(ControlLevel.Elimination));
                    Button("Fix · engineered control", () => director.Control(ControlLevel.Engineering), Icon("control_Engineering"));
                    Button("Assign · crew reminder", () => director.Control(ControlLevel.Administrative), Icon("control_Administrative"));
                    Button("PPE · individual protection", () => director.Control(ControlLevel.Ppe), Icon("control_Ppe"));
                    if (state != HazardState.Stopped) Button("Radio · stop work", director.StopWork, Icon("control_StopWork"));
                }
                if (!calling) Measure(target);
            }
            Button("Return to site", director.ToggleTablet);
        }

        private void Measure(SiteCondition target)
        {
            // Instruments: a deliberate measurement (shift time) that returns a raw value, never the verdict.
            foreach (var gear in director.Instruments.ToList())
            {
                var item = GearCatalog.Get(gear);
                if (gear == GearId.FieldNotebook) continue;
                if (director.Measured(target, gear))
                    Label(item.Name + ": " + (target.Reading(gear) ?? "no useful reading here."), 19, UiKit.Info);
                else
                {
                    var g = gear;
                    Button($"Measure by hand · {item.Name} ({ShiftDirector.MeasureSeconds:0} s)", () => director.BeginMeasure(g));
                }
            }
            if (director.HandsOnNotes.TryGetValue(target.Id, out var handNote)) Label(handNote, 19, UiKit.Info);
            if (HandsOnCatalog.InspectFor(target.Id) != InspectItem.None && !director.Inspected(target))
                Button($"Pick it up and inspect it ({ShiftDirector.InspectSeconds:0} s)", director.BeginInspect);
        }

        // Shift clock and schedule cost of stops (GDD §5.2 Schedule meter; §7 clarity).
        private string ShiftLine()
        {
            var s = director.Session;
            if (s == null) return "";
            var line = $"Shift {s.Clock / 60f:0.0} of {ShiftDirector.ShiftLength / 60f:0} min";
            if (s.StoppedSeconds > 0) line += $" · crew idle {s.StoppedSeconds / 60f:0.0} min (stops)";
            line += $" · crew {ShiftDirector.AffectWord(s.Affect.BandOf(CrewAffect.Crew))}, Ray {ShiftDirector.AffectWord(s.Affect.BandOf(CrewAffect.Foreman))}";
            return line;
        }

        // Ending before the whistle asks once: unfound hazards count as missed and no Zero Recordables badge.
        private void FinishShiftButton()
        {
            var early = director.Session != null && director.Session.Clock < ShiftDirector.ShiftLength;
            if (ArcadeMode.Active)
            {
                if (director.ArcadeAllFound) { Button($"Finish round · time bonus +{Mathf.RoundToInt(director.ArcadeRealLeft * ArcadeRules.ClearPerSecond)}", () => director.EndShift(), null, true); return; }
                if (confirmEarlyEnd) { Button("Confirm: end the round now (unfound hazards count as missed)", () => { confirmEarlyEnd = false; director.EndShift(); }, null, true); return; }
                Button("Finish round", () => { confirmEarlyEnd = true; Refresh(); });
                return;
            }
            if (!early || confirmEarlyEnd) { Button(early ? "Confirm: end early (hazards not found count as missed)" : "Finish shift", () => { confirmEarlyEnd = false; director.EndShift(); }, null, early); return; }
            Button("Finish shift", () => { confirmEarlyEnd = true; Refresh(); });
        }

        // Gate briefing: drag the controls into rank order, then the toolbox quiz, then start the shift.
        private void Briefing()
        {
            if (!string.IsNullOrEmpty(director.CarryLine)) Label(director.CarryLine, 19, UiKit.Info);
            if (director.HierarchyScore < 5)
            {
                Label("Rank the controls: most effective on top.", 26, UiKit.Ink);
                Label("Drag each card onto a slot.", 20, Ink);
                HierarchyBoard.Build(content, font, order => director.SubmitHierarchy(order));
                return;
            }
            var quiz = director.Quiz;
            if (quiz != null && (!quiz.Done || director.LastQuiz != null)) { QuizCard(quiz, "TOOLBOX TALK", "Finish the briefing"); return; }
            Label($"Briefing done · {quiz?.CorrectCount ?? 0}/{quiz?.Items.Count ?? 0} correct", 26, UiKit.Ink);
            Label("1   Find what could hurt someone", 23, UiKit.Soft);
            Label("2   Name the rule it breaks", 23, UiKit.Soft);
            Label("3   Fix it, highest control first", 23, UiKit.Soft);
            Button("Begin shift", director.Begin, null, true);
        }

        // End of the shift, one thing at a time: three quick checks (answer, see why, move on), then the whole debrief.
        private void Closing()
        {
            var s = director.Session;
            var quiz = director.Quiz;
            var checking = quiz != null && (!quiz.Done || director.LastQuiz != null) && !director.EpisodeComplete;
            if (checking)
            {
                Label("SHIFT CLOSED", 34, UiKit.Ink);
                QuizCard(quiz, "END-OF-SHIFT CHECK", "See your debrief");
                return;
            }
            var r = Debrief.ShiftGrade(s);
            Hero(r.grade, director.EpisodeComplete ? $"EPISODE {director.Episode.Number} COMPLETE" : "SHIFT DEBRIEF", r.line);
            var incidents = s.NearMisses + s.Recordables;
            Tiles(("warn", $"{s.HazardIdentificationIndex:P0}", "hazards found", s.HazardIdentificationIndex >= .8f ? Good : s.HazardIdentificationIndex >= .5f ? Accent : Bad),
                  ("check", $"{s.ReportPrecision:P0}", "report precision", s.ReportPrecision >= .8f ? Good : Accent),
                  ("stop", incidents.ToString(), incidents == 1 ? "incident" : "incidents", incidents == 0 ? Good : Bad),
                  ("star", $"+{director.Xp}", "XP this shift", UiKit.Info));
            Label($"Crew trust {s.CrewTrust:+0;-0;0} · Schedule slip {s.ScheduleSlipMinutes:0.0} min · Crew: {ShiftDirector.AffectWord(s.Affect.BandOf(CrewAffect.Crew))} · Ray: {ShiftDirector.AffectWord(s.Affect.BandOf(CrewAffect.Foreman))}", 20, Ink);
            if (director.RequestsIssued > 0) Label($"Crew requests answered {director.RequestsDone}/{director.RequestsIssued}", 20, Ink);
            if (director.EndedEarly) Label($"Shift ended early at {s.Clock / 60f:0.0} min: anything not found counts as missed.", 20, Accent);
            if (director.EpisodeComplete) { Button("Episode select", EpisodeDirector.BackToMenu); ClosingRest(); DebriefLists(); BackRow(); return; }
            DebriefLists();
            ClosingRest();
        }

        private void BackRow()
        {
            Button("Episode select", EpisodeDirector.BackToMenu, null, true);
            if (director.Episode.Number == 5) Button("Development credits", () => { EpisodeDirector.OpenTab = EpisodeDirector.Tab.Credits; EpisodeDirector.BackToMenu(); });
        }

        // Hazard Hunt results: score, grade, the spoiler-free grid, share, then the same debrief as a shift.
        private void ArcadeClosing()
        {
            var r = director.ArcadeResult;
            Label(ArcadeMode.Daily ? $"DAILY SITE #{ArcadeMode.DailyNumber} · ROUND OVER" : "PRACTICE · ROUND OVER", 30, UiKit.Ink);
            Label($"{r.Score:N0} PTS · GRADE {r.Grade}", 44, Accent);
            Grid(r.Cells);
            Label($"{r.Found}/{r.Total} hazards · {r.FalseAlarms} false alarm{(r.FalseAlarms == 1 ? "" : "s")} · {r.Incidents} incident{(r.Incidents == 1 ? "" : "s")} · {ShareCard.Time(director.ArcadeRealUsed)}", 22, UiKit.Ink);
            Label("Green: found early · yellow: late or with a hint · red: it became an incident · grey: missed", 16, Ink);
            if (r.ClearBonus > 0) Label($"All found · time bonus +{r.ClearBonus}", 20, Good);
            if (ArcadeMode.Daily)
                Label(ArcadeMode.Replay ? $"Replay · your first score today stands: {ArcadeMode.FirstScore(ArcadeMode.DailyNumber):N0}"
                    : $"First attempt recorded · streak {ArcadeMode.Streak} day{(ArcadeMode.Streak == 1 ? "" : "s")}", 19, Ink);
            Button("Share result", () =>
            {
                var how = ShareResult.Share(director.ArcadeShareText);
                shareStatus = how == 1 ? "Share sheet opened." : how == 2 ? "Copied. Paste it anywhere." : "Couldn't copy here: select the text below.";
                Refresh();
            }, null, true);
            if (shareStatus.Length > 0) Label(shareStatus, 19, Good);
            if (shareStatus.StartsWith("Couldn't")) Label(director.ArcadeShareText.Replace(ShareCard.Emoji(ArcadeRules.Cell.Early), "G").Replace(ShareCard.Emoji(ArcadeRules.Cell.Late), "Y")
                .Replace(ShareCard.Emoji(ArcadeRules.Cell.Incident), "R").Replace(ShareCard.Emoji(ArcadeRules.Cell.Missed), "-"), 17, Ink);
            if (ArcadeMode.Daily) DailyBoard(r);
            Button("Play again · practice round", () => ArcadeMode.StartPractice(), null, false);
            if (!ArcadeMode.Daily) Button("Today's daily site", () => ArcadeMode.StartDaily());
            Button("Course mode · the full 5-day story", EpisodeDirector.BackToMenu);
            DebriefLists();
        }

        // Today's board: post a first-try score under a handle, see the top ten. Public, opt-in, not research data.
        private void DailyBoard(ArcadeRules.Result r)
        {
            Label("TODAY'S BOARD", 24, Accent);
            if (!Leaderboard.Online) { Label("The board is online-only (web build).", 18, Ink); return; }
            var day = ArcadeMode.DailyNumber;
            if (!boardRequested)
            {
                boardRequested = true; boardStatus = "Loading the board…";
                StartCoroutine(Leaderboard.Fetch(day, (b, err) => { board = b; boardStatus = err ?? ""; Refresh(); }));
            }
            if (ArcadeMode.Replay) Label("Replays don't go on the board: your first try today counts.", 18, Ink);
            else if (!boardPosted)
            {
                Label("Post your score: pick a handle (3-12 letters, digits or _). It's public, so not your real name.", 18, Ink);
                handleDraft ??= Leaderboard.Handle;
                var input = InputBox("Handle");
                input.characterLimit = 12;
                input.onValidateInput += (t, i, c) => char.IsLetterOrDigit(c) && c < 128 || c == '_' ? c : '\0';
                input.text = handleDraft; input.caretPosition = handleDraft.Length;
                input.onValueChanged.AddListener(v => handleDraft = v);
                Button(boardBusy ? "Posting…" : "Post to today's board", () =>
                {
                    if (boardBusy) return;
                    if (!Leaderboard.HandleOk(handleDraft)) { boardStatus = "Handle: 3-12 letters, digits or _."; Refresh(); return; }
                    boardBusy = true; Leaderboard.Handle = handleDraft; Refresh();
                    StartCoroutine(Leaderboard.Submit(day, handleDraft, r, director.ArcadeRealUsed, director.Telemetry != null ? director.Telemetry.SessionId : System.Guid.NewGuid().ToString("N"), ArcadeMode.Replay,
                        (rank, players, err) =>
                        {
                            boardBusy = false;
                            if (err == null) { boardPosted = true; boardStatus = $"You're #{rank} of {players} on Daily Site #{day}."; boardRequested = false; }
                            else boardStatus = err;
                            Refresh();
                        }));
                }, null, true);
            }
            if (boardStatus.Length > 0) Label(boardStatus, 19, boardPosted ? Good : Ink);
            if (board?.entries == null || board.entries.Length == 0) { if (board != null) Label("No scores yet today. Be the first.", 18, Ink); return; }
            Label($"{board.players} player{(board.players == 1 ? "" : "s")} today", 17, Ink);
            for (var i = 0; i < Mathf.Min(10, board.entries.Length); i++)
            {
                var e = board.entries[i];
                var me = boardPosted && e.handle == Leaderboard.Handle;
                Label($"{i + 1,2}.  {e.handle}  ·  {e.score:N0}  ·  {e.grade}  ·  {e.found}/{e.total}", 20, me ? Accent : UiKit.Ink);
            }
        }

        private void Leads()
        {
            if (director.Leads.Count == 0) return;
            Label("LEADS FROM THE CREW", 19, Accent);
            foreach (var l in director.Leads) Label("· " + l, 18, UiKit.Info);
        }

        // Coach the worker (behavioural hazard + reminder): ask, explain why, agree the fix.
        private void CoachingCard()
        {
            var id = director.PendingCoaching;
            Label("COACH THE WORKER", 28, Accent);
            Label(CoachingRubric.Worker.TryGetValue(id, out var w) ? w : "Worker: What's up?", 22, UiKit.Ink);
            Label("What do you say? A reminder only holds if it lands.", 18, Ink);
            var samples = CoachingRubric.Samples(id).OrderBy(sx => (sx.GetHashCode() ^ director.Seed) & 0xffff).ToList();
            foreach (var sample in samples) { var t = sample; Choice(t, () => director.SubmitCoaching(t)); }
            Label("…or in your own words:", 18, Ink);
            var input = InputBox("Hey, got a second?…"); Tall(input);
            input.characterLimit = 240; input.text = coachDraft; input.onValueChanged.AddListener(v => coachDraft = v);
            Button("Say it", () => { var t = coachDraft; coachDraft = ""; director.SubmitCoaching(t); }, null, true);
            input.onSubmit.AddListener(v => { coachDraft = ""; director.SubmitCoaching(v); });
            Button("Skip (just assign it)", director.SkipCoaching);
        }

        // Daily excavation inspection (1926.651(k)(1)): soil, water, protective system, hazards, actions.
        private void InspectionLogForm()
        {
            Label("DAILY EXCAVATION INSPECTION", 28, Accent);
            Label("Competent person, before work and after rain (1926.651(k)(1)).", 17, Ink);
            Button("Soil classification   " + InspectionLog.Soils[logSoil], () => { logSoil = (logSoil + 1) % InspectionLog.Soils.Length; Refresh(); });
            Button("Water in or around the trench   " + (logWater ? "Yes" : "No"), () => { logWater = !logWater; Refresh(); });
            Button("Protective system   " + InspectionLog.Systems[logSystem], () => { logSystem = (logSystem + 1) % InspectionLog.Systems.Length; Refresh(); });
            Label("Hazards found (from what you photographed):", 18, Ink);
            var seen = director.Conditions.Where(c => c != null && director.Photographed.Contains(c.Id)).ToList();
            if (seen.Count == 0) Label("Nothing photographed yet: walk the trench first.", 17, Ink);
            foreach (var c in seen)
            {
                var id = c.Id; var on = logListed.Contains(id);
                Button(director.Session.Revealed(id) ? c.DisplayName : c.NeutralName, () => { if (!logListed.Remove(id)) logListed.Add(id); Refresh(); }, null, on);
            }
            var actions = InputBox("Actions taken / required…");
            actions.characterLimit = 300; Tall(actions); actions.text = logActions; actions.onValueChanged.AddListener(v => logActions = v);
            Button("Sign and file the log", () => { logOpen = false; director.SubmitInspectionLog(InspectionLog.Soils[logSoil], logWater, InspectionLog.Systems[logSystem], logListed.ToList(), logActions); }, null, true);
            Button("Back", () => { logOpen = false; Refresh(); });
        }

        // Row of result squares (the font has no emoji): one per real hazard, same order as the share card.
        private void Grid(ArcadeRules.Cell[] cells)
        {
            var row = new GameObject("Grid", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(content, false);
            row.GetComponent<LayoutElement>().minHeight = 52;
            var h = row.GetComponent<HorizontalLayoutGroup>();
            h.spacing = 8; h.childAlignment = TextAnchor.MiddleLeft; h.childControlWidth = h.childControlHeight = false; h.childForceExpandWidth = h.childForceExpandHeight = false;
            foreach (var c in cells)
            {
                var sq = new GameObject("Cell", typeof(RectTransform), typeof(Image));
                sq.transform.SetParent(row.transform, false);
                ((RectTransform)sq.transform).sizeDelta = new Vector2(44, 44);
                UiKit.Skin(sq.GetComponent<Image>(), Color.white, 8f).color = c == ArcadeRules.Cell.Early ? new Color(.33f, .78f, .36f) : c == ArcadeRules.Cell.Late ? new Color(1f, .8f, .12f)
                    : c == ArcadeRules.Cell.Incident ? new Color(.9f, .26f, .2f) : new Color(.16f, .17f, .18f);
            }
        }

        // Hazards grouped by outcome, near misses, and the look-alikes: the learning part of every ending.
        private void DebriefLists()
        {
            var s = director.Session;
            // Hazards grouped by outcome, with the control chosen vs. the best feasible one (GDD §15 item 4).
            foreach (DebriefGroup g in Enum.GetValues(typeof(DebriefGroup)))
            {
                var rows = director.Conditions.Where(c => c.IsHazard && Debrief.Group(c.Spec, s.GetEvidence(c.Id), s.GetState(c.Id)) == g).ToList();
                if (rows.Count == 0) continue;
                var color = g == DebriefGroup.ControlledAtBest ? Good : g == DebriefGroup.Missed ? Bad : Accent;
                Label(Debrief.GroupTitle(g), 20, color);
                foreach (var c in rows)
                {
                    var ev = s.GetEvidence(c.Id);
                    Label($"{c.DisplayName} · yours: {Debrief.Level(ev.AppliedControl)} · best: {Debrief.Level(c.Spec.BestFeasibleControl)}", 18, Ink);
                    if (g == DebriefGroup.Missed && ev.DismissedAsCompliant) Label("   You logged this one as compliant.", 17, Bad);
                    if (g != DebriefGroup.ControlledAtBest && !string.IsNullOrEmpty(c.Cfr)) Label("   " + c.Cfr + " — " + c.Threshold, 17, Accent);
                }
            }
            // What almost happened (no gore), for every near miss this shift.
            if (director.Incidents.Count > 0)
            {
                Label("WHAT ALMOST HAPPENED", 20, Bad);
                foreach (var id in director.Incidents.Distinct()) Label(Debrief.WhatAlmostHappened(id), 17, Ink);
            }
            // Look-alikes: the compliant conditions and the learner's call on each (discrimination feedback).
            var lookAlikes = director.Conditions.Where(c => !c.IsHazard).ToList();
            if (lookAlikes.Count > 0) Label("COMPLIANT CONDITIONS (LOOK-ALIKES)", 20, Accent);
            foreach (var condition in lookAlikes)
            {
                var call = s.LoggedCompliant(condition.Id) ? "confirmed compliant"
                    : s.Revealed(condition.Id) ? "reported as a hazard (false alarm)" : "not checked";
                Label(condition.DisplayName + " · " + call, 18, call.StartsWith("confirmed") ? Good : UiKit.Muted);
            }
        }

        private void ClosingRest()
        {
            if (director.EpisodeComplete)
            {
                if (!string.IsNullOrEmpty(director.TalkFeedback)) Label(director.TalkFeedback, 19, director.TalkFeedback.Contains("not quite") || director.TalkFeedback.Contains("I'd open with") ? UiKit.Info : UiKit.Good);
                MasteryBars();
                KsaProfile();
                // Post-debrief support (area 12): the incident scenes are fictional but can echo real experiences.
                Label("If anything in today's incidents brings up a real experience, talk to your instructor or campus counseling. You can stop or withdraw your research data any time (Esc).", 16, UiKit.Muted);
                foreach (var (ev, q) in director.WeatherCalls)
                    Label($"Weather call ({ev.Id}): " + (q == 2 ? "good" : q == 1 ? "partial" : "unsafe") + $"  +{WeatherPlan.Xp(q)} XP", 19, q == 2 ? Ink : UiKit.Bad);
                foreach (var b in director.BadgesEarned) Label("BADGE · " + BadgeName(b) + $"  +{Career.BadgeBonus} SP", 22, UiKit.Ink);
                Label($"+{director.PointsAwarded} Safety Points · {director.Career.Points} SP to spend in the gear locker", 22, Ink);
                Label($"Level {director.Career.Level} · {Career.Rank(director.Career.Level)}", 22, Ink);
                Label("COMPLETION RECORD", 22, Accent);
                Label($"Student {(string.IsNullOrEmpty(GameSettings.LearnerId) ? "(practice, not signed in)" : GameSettings.LearnerId)} · Class {(string.IsNullOrEmpty(GameSettings.ClassCode) ? "-" : GameSettings.ClassCode)} · {System.DateTime.Now:yyyy-MM-dd}", 20, Ink);
                var noCode = director.CompletionCode == "offline";
                Label(noCode ? "No completion code: the course server did not answer" : "Completion code: " + (director.CompletionCode ?? "sending..."), 26, UiKit.Ink);
                Label((noCode ? "Show this page to your instructor." : "Give this code to your instructor.") + " Training record only: not an OSHA 10/30 card or a competent-person designation.", 17, Ink);
                return;
            }
            ToolboxTalkWriter();
        }

        // Tomorrow's toolbox talk (GDD N7): order up to three of today's findings, then answer the "why".
        private void ToolboxTalkWriter()
        {
            Label("TOMORROW'S TOOLBOX TALK", 24, Accent);
            var found = director.Findings.ToList();
            var picks = director.TalkPicks.ToList();
            if (found.Count > 0)
            {
                Label($"Tap up to {ToolboxTalk.Picks} of today's findings, in the order you'll brief the crew.", 19, Ink);
                foreach (var c in found)
                {
                    var i = picks.IndexOf(c.Id); var id = c.Id;
                    Button((i >= 0 ? $"#{i + 1}   " : "") + c.DisplayName, () => director.ToggleTalkPick(id), null, i >= 0);
                }
                if (picks.Count > 0) Button("Clear the order", director.ClearTalk);
            }
            else Label("You reported nothing today. You'll still brief the principle.", 19, Ink);
            // Say it to the crew in your own words (optional, scored by the briefing rubric).
            if (director.OwnWordsTalk is SpokenResult said) Label("Your briefing: " + said.Feedback, 18, UiKit.Good);
            else
            {
                Label("Say it to the crew in your own words (optional): the hazard, what could happen, the fix, the rule, what to do.", 18, Ink);
                var talk = InputBox("Morning, everyone. Today…");
                talk.characterLimit = 400; Tall(talk);
                talk.text = briefDraft; talk.onValueChanged.AddListener(v => briefDraft = v);
                Button("Brief the crew", () => { var t = briefDraft; briefDraft = ""; director.BriefInOwnWords(t); });
            }
            var why = director.TalkWhy;
            if (why == null || why.Done) return;
            Label(why.Current.Prompt, 22, UiKit.Ink);
            for (var i = 0; i < why.Current.Options.Length; i++) { var k = i; Choice(why.Current.Options[i], () => director.SubmitToolboxTalk(k)); }
        }

        // Per-area CP mastery (the stealth assessment, GDD §5.2) and the Friday gate.
        private void MasteryBars()
        {
            if (director.MasteryToday == null) return;
            Label("CP MASTERY · this shift / your best", 22, Accent);
            foreach (var kv in director.MasteryToday.OrderBy(k => k.Key))
            {
                var best = director.MasteryBest != null && director.MasteryBest.TryGetValue(kv.Key, out var b) ? b : kv.Value;
                var competent = best >= DaySession.CompetentThreshold;
                Meter(MasteryGate.AreaName(kv.Key), $"{kv.Value:P0} · best {best:P0}" + (competent ? " · competent" : ""), kv.Value, competent ? Good : Accent);
            }
            var missing = MasteryStore.CapstoneMissing();
            Label(missing.Count == 0 ? "Friday capstone (EP5): unlocked."
                : "Friday capstone (EP5) needs competent in: " + string.Join(", ", missing.Select(a => $"{MasteryGate.AreaName(a)} ({MasteryGate.Practice(a)})")), 18, missing.Count == 0 ? Good : Accent);
            Label("Finds made with a guide marker or a hint count half. Replay without them to show it's yours.", 16, Ink);
        }

        // Field reference: the OSHA triggers for everything on today's site (hazards and compliant look-alikes alike, so the
        // list never says which is which), one entry per standard. Opening it is logged as process data, not scored.
        private void OpenReference() { referenceOpen = true; director.NoteReferenceLookup(); Refresh(); }

        private void FieldReference()
        {
            Label("FIELD REFERENCE · 29 CFR 1926", 28, Accent);
            Label("The triggers a competent person checks on this site. Look-alikes share these rules: decide by measuring.", 17, Ink);
            var entries = director.Conditions.Where(c => c != null && !string.IsNullOrEmpty(c.Cfr))
                .GroupBy(c => c.Cfr).OrderBy(g => g.Key, System.StringComparer.Ordinal).Select(g => g.First());
            foreach (var c in entries)
            {
                Label(c.Cfr + (string.IsNullOrEmpty(c.Threshold) ? "" : "  ·  " + c.Threshold), 20, UiKit.Ink);
                if (!string.IsNullOrEmpty(c.RequirementPlain)) Label(c.RequirementPlain, 17, Ink);
            }
            Button("Back", () => { referenceOpen = false; Refresh(); }, null, true);
        }

        // Stop-down after a near miss: what almost happened, the standard, then back to work.
        private void IncidentCard(string id)
        {
            var c = director.Conditions.FirstOrDefault(x => x.Id == id);
            var recordable = c != null && c.Spec.IsHighSeverity;
            Label(recordable ? "STOP-DOWN · RECORDABLE INCIDENT" : "STOP-DOWN · NEAR MISS", 30, Bad);
            if (c != null) Label(c.DisplayName, 26, UiKit.Ink);
            Label((recordable ? "What happened: " : "What almost happened: ") + Debrief.WhatAlmostHappened(id), 20, Ink);
            if (c != null && !string.IsNullOrEmpty(c.Cfr)) { Label(c.Cfr + "  ·  " + c.Threshold, 19, Accent); Label(c.RequirementPlain, 19, Ink); }
            var reported = c != null && director.Session.GetEvidence(id).Detected;
            Label(reported ? "You reported it, but no control was in place in time." : "It was on site all along. Nobody reported it in time.", 18, Ink);
            // Own-words review (IncidentReview rubric): what happened, why the site allowed it, the fix. No blame.
            Label("Your 30-second review: what happened, why was it possible, what changes now?", 18, UiKit.Ink);
            var review = InputBox("It was possible because…");
            review.characterLimit = 300; Tall(review);
            review.text = incidentDraft; review.onValueChanged.AddListener(v => incidentDraft = v);
            Button("File the review · secure the area", () => { var t = incidentDraft; incidentDraft = ""; director.ReviewIncident(t); }, null, true);
            Button("Secure the area · back to work (no review)", () => { incidentDraft = ""; director.AcknowledgeIncident(); });
        }

        // Production pressure: Ray pushes back on the stop (GDD N4).
        private void SpeakUpCard()
        {
            var c = director.Conditions.FirstOrDefault(x => x.Id == director.PendingSpeakUp);
            Label("RAY PUSHES BACK", 28, Accent);
            Label(SpeakUp.Pushback(c != null ? c.DisplayName : "job"), 22, UiKit.Ink);
            Label("Your answer:", 19, Ink);
            for (var i = 0; i < director.SpeakUpOptions.Count; i++) { var k = i; Choice(director.SpeakUpOptions[i].Text, () => director.ChooseSpeakUp(k)); }
            // Or in your own words: scored by the same rubric as the set answers (the words stay on this device unless
            // AI chat is allowed, and then only to voice Ray's reply).
            Label("…or say it in your own words:", 19, Ink);
            var input = InputBox("Tell Ray what happens next…"); Tall(input);
            input.characterLimit = 240;
            input.text = speakDraft; input.caretPosition = speakDraft.Length;
            input.onValueChanged.AddListener(v => speakDraft = v);
            Button("Say it", () => { var t = speakDraft; speakDraft = ""; director.SpeakUpFreeText(t); });
            input.onSubmit.AddListener(v => { speakDraft = ""; director.SpeakUpFreeText(v); });
        }

        // Field-practice mission: the CP's real checklist for today; steps tick off as you do the work on site.
        private void MissionCard()
        {
            var run = director.Mission;
            if (run == null) return;
            Label($"MISSION · {run.Mission.Title}  ({run.Completed}/{run.Mission.Steps.Count})", 22, Accent);
            Label(run.Mission.Form + (run.Mission.Issued.Count > 0 ? " · issued: " + string.Join(", ", run.Mission.Issued.Select(g => GearCatalog.Get(g).Name)) : ""), 17, Ink);
            for (var i = 0; i < run.Mission.Steps.Count; i++)
            {
                var s = run.Mission.Steps[i];
                var next = !run.IsDone(i) && s == run.Next;
                Step(s.Text, next ? s.Cfr + "\n" + s.Why : s.Cfr, run.IsDone(i), next);
            }
        }

        // End-of-shift KSA profile with OSHA review list (what to study before the next shift).
        private void KsaProfile()
        {
            var run = director.Mission;
            if (run != null) Label($"Mission: {run.Mission.Title} · {run.Completed}/{run.Mission.Steps.Count} steps" + (run.Complete ? " · signed" : ""), 20, Ink);
            Label("COMPETENT-PERSON PROFILE (KSA)", 22, Accent);
            foreach (Ksa k in Enum.GetValues(typeof(Ksa)))
            {
                if (!(director.Competence.Mean(k) is float m)) continue;
                Meter($"{KsaInfo.Domain(k)} · {KsaInfo.Name(k)}", $"{m:P0}", m, m >= .8f ? Good : m >= .5f ? Accent : Bad);
                if (m < .8f) Label("On the job: " + KsaInfo.OnTheJob(k), 18, Ink);
            }
            var review = director.Competence.ByStandard().Where(t => t.mean < .8f).Take(3).ToList();
            if (review.Count > 0) Label("Review before next shift, 29 CFR: " + string.Join(" · ", review.Select(t => $"{t.cfr} ({t.mean:P0})")), 18, Accent);
        }

        // Crew conversation: transcript + typed question (online LLM, see docs/Deploy.md; offline fallback).
        private void Chat(CrewMember crew)
        {
            Label(crew.DisplayName, 30, UiKit.Ink);
            if (GameSettings.AiConsent < 0)
            {
                // In the fiction (playtest 2026-09-29: vendor names read out of place); the privacy facts stay. The provider
                // is named in docs/Deploy.md and the facilitator's consent sheet.
                Label($"Ask {crew.DisplayName.Split(' ')[0]} anything about the job, in your own words.", 21, UiKit.Ink);
                Label("Free-text replies come from an online AI model, so what you type is sent to it. " +
                      "Don't type names or personal details. The game only records that you asked, never your words.", 18, Ink);
                Button("Ask in my own words", () => { GameSettings.AiConsent = 1; PlayerPrefs.Save(); Refresh(); }, null, true);
                Button("Use set questions instead (offline)", () => { GameSettings.AiConsent = 0; PlayerPrefs.Save(); Refresh(); });
                Button("Close (Tab)", director.EndTalk);
                return;
            }
            var lines = crew.Transcript;
            for (var i = System.Math.Max(0, lines.Count - 6); i < lines.Count; i++)
                Label(lines[i], 19, lines[i].StartsWith("You:") ? Accent : Ink);
            if (crew.Thinking) Label("…", 22, Ink);
            Label("Ask what you can't see: what changed since yesterday, who checked what, what happened this morning.", 17, Ink);
            if (GameSettings.AiConsent == 0 || MobileControls.Active)
            {
                // Set questions (offline / phones): this person's real leads mixed with questions that go nowhere.
                var qs = CrewInterview.For(director.Episode.Number).Where(q => crew.DisplayName.StartsWith(q.Npc) && !director.AskedClue(q.Id)).Select(q => q.Prompt)
                    .Concat(CrewInterview.RedHerrings).OrderBy(q => (q.GetHashCode() ^ director.Seed) & 0xffff).Take(4).ToList();
                foreach (var q in qs) { var question = q; Choice(question, () => director.AskCrew(question)); }
            }
            var input = InputBox("Ask about this condition…");
            // A reply rebuilds the page; keep what the learner was typing (it used to be wiped mid-sentence).
            if (chatCrew != crew) { chatCrew = crew; chatDraft = ""; }
            input.text = chatDraft; input.caretPosition = chatDraft.Length;
            input.onValueChanged.AddListener(v => chatDraft = v);
            Button("Send", () => { chatDraft = ""; director.AskCrew(input.text); });
            input.onSubmit.AddListener(v => { chatDraft = ""; director.AskCrew(v); });
            Button("Close (Tab)", director.EndTalk);
            input.ActivateInputField();
        }

        // Longer answers: wrap over four lines so the learner can read back what they wrote. Enter still submits.
        private static void Tall(InputField field)
        {
            field.lineType = InputField.LineType.MultiLineSubmit;
            field.GetComponent<LayoutElement>().preferredHeight = 134;
            foreach (var t in new[] { field.textComponent, (Text)field.placeholder }) { t.alignment = TextAnchor.UpperLeft; t.rectTransform.offsetMin = new Vector2(16, 12); t.rectTransform.offsetMax = new Vector2(-16, -12); }
        }

        private InputField InputBox(string placeholder)
        {
            var go = new GameObject("Ask", typeof(RectTransform), typeof(Image), typeof(InputField), typeof(LayoutElement));
            go.transform.SetParent(content, false);
            UiKit.Skin(go.GetComponent<Image>(), UiKit.Bg, 10f); UiKit.Dress((RectTransform)go.transform, 10f, false);
            go.GetComponent<LayoutElement>().preferredHeight = 62; Arrive(go);
            var text = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(go.transform, false);
            var tr = (RectTransform)text.transform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(16, 6); tr.offsetMax = new Vector2(-16, -6);
            text.font = UiKit.Body; text.fontSize = 22; text.color = UiKit.Ink; text.supportRichText = false; text.alignment = TextAnchor.MiddleLeft;
            var ph = UnityEngine.Object.Instantiate(text, go.transform); ph.text = placeholder; ph.color = new Color(1, 1, 1, .35f);
            var field = go.GetComponent<InputField>(); field.textComponent = text; field.placeholder = ph; field.lineType = InputField.LineType.SingleLine;
            return field;
        }

        private void WeatherAlert(WeatherEvent ev)
        {
            Label("WEATHER ALERT", 30, UiKit.Bad);
            Label(ev.Prompt, 24, UiKit.Ink);
            if (!string.IsNullOrEmpty(ev.Cfr)) Label(ev.Cfr, 17, Accent);
            // Authored best call first; shown in an order that changes with the shift, the same for every redraw.
            var mix = new System.Random(director.Seed ^ ev.Id.Length * 3571);
            foreach (var i in Enumerable.Range(0, ev.Options.Count).OrderBy(_ => mix.Next()).ToList()) { var k = i; Choice(ev.Options[k].Text, () => director.ChooseWeather(k)); }
        }

        static string BadgeName(Badge b) => b switch
        {
            Badge.StoppedTheLine => "Stopped the Line", Badge.ZeroRecordablesDay => "Zero Recordables", Badge.OnSchedule => "On Schedule", _ => "Hierarchy Hawk",
        };

        // OSHA citation chip + plain-language requirement (GDD §15).
        private void Standard(SiteCondition target)
        {
            if (string.IsNullOrEmpty(target.Cfr)) return;
            Label(target.Cfr + "  ·  " + target.Threshold, 20, Accent);
            Label(target.RequirementPlain, 20, Ink);
        }

        static Sprite Icon(string name) => Resources.Load<Sprite>("UI/" + name);

        // ---------- page building blocks (UiKit look) ----------
        private string lastPage = "";
        private bool newPage;
        private int order;

        // What the learner is looking at: when it changes, the page animates in and starts at the top.
        private string PageKey()
        {
            var d = director;
            if (d.PendingWeather != null) return "weather" + d.PendingWeather.Id;
            if (d.PendingIncident != null) return "incident" + d.PendingIncident;
            if (d.PendingSpeakUp != null) return "speak" + d.PendingSpeakUp;
            if (d.PendingCoaching != null) return "coach" + d.PendingCoaching;
            var quiz = d.Quiz != null ? d.Quiz.Index + (d.LastQuiz != null ? "f" : "q") : "";
            return $"{d.Current}|{d.HierarchyScore == 5}|{quiz}|{logOpen}|{referenceOpen}|{d.TalkingTo?.DisplayName}|{d.EpisodeComplete}|{d.Selected?.Id}|{(d.Selected != null ? d.Session.GetState(d.Selected.Id).ToString() : "")}|{d.PendingRule}";
        }

        private void Arrive(GameObject go)
        {
            if (!newPage || Application.isBatchMode) return;
            UiKit.Enter(go, Mathf.Min(order, 9) * .035f); order++;
        }

        private RectTransform Row(string name, float height, bool layout = false)
        {
            var rt = new GameObject(name, typeof(RectTransform), typeof(LayoutElement)).GetComponent<RectTransform>();
            rt.SetParent(content, false);
            var le = rt.GetComponent<LayoutElement>(); le.minHeight = height; if (!layout) le.preferredHeight = height;
            Arrive(rt.gameObject);
            return rt;
        }

        private float Width { get { var w = content.rect.width - 50f; return w > 120f ? w : 520f; } }

        private void Header()
        {
            var row = Row("Header", 40);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10; h.childAlignment = TextAnchor.MiddleLeft; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
            UiKit.Pill(row, ArcadeMode.Active ? "HAZARD HUNT" : "EP" + director.Episode.Number, Accent, UiKit.OnAccent, 21);
            var t = UiKit.Label(row, director.Episode.Title.ToUpperInvariant() + (ArcadeMode.Active ? ArcadeMode.Daily ? " · DAILY #" + ArcadeMode.DailyNumber : " · PRACTICE" : ""), 25, UiKit.Ink, Vector2.zero, Vector2.one, TextAnchor.MiddleLeft, true);
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            if (!ArcadeMode.Active) UiKit.Pill(row, director.Xp + " XP", UiKit.InfoFill, UiKit.Info, 20, "star");
            var room = new GameObject("ButtonRoom", typeof(RectTransform), typeof(LayoutElement)); room.transform.SetParent(row, false); room.GetComponent<LayoutElement>().preferredWidth = 46;
            var w = director.Weather;
            if (w != null && director.Current != ShiftDirector.Phase.Closed) Label($"{w.Summary} · heat risk {HeatIndex.Risk(w.HeatIndexF)}", 20, UiKit.Muted);
        }

        private void Label(string value, int size = 22, Color? color = null)
        {
            value = value.Replace(" (excavator rule: SME check)", "");   // an author's note to themselves, still in the authored citation
            var c = color ?? Ink;
            // Section headings: short all-caps lines in a status colour get the display face and a marker bar.
            var caps = value.Length < 64 && value == value.ToUpperInvariant() && value.Any(char.IsLetter);
            if (caps && size < 28) { Section(value, c); return; }
            if (size >= 28) { Text(value, size + 6, c, true, 4); return; }
            // Feedback lines read as cards: colour, icon and text together.
            if (c == UiKit.Info || c == Good || c == Bad) { Callout(value, c); return; }
            Text(value, Mathf.Max(20, size), c, false, 2);
        }

        private Text Text(string value, int size, Color c, bool head, int pad)
        {
            var go = new GameObject("Card", typeof(RectTransform), typeof(Text), typeof(LayoutElement));
            go.transform.SetParent(content, false);
            var text = go.GetComponent<Text>(); text.font = head ? UiKit.Display : UiKit.Body; text.fontSize = size; text.lineSpacing = head ? .92f : 1.05f;
            text.color = c; text.text = value; text.alignment = TextAnchor.MiddleLeft; text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Overflow;
            go.GetComponent<LayoutElement>().minHeight = size + pad;
            Arrive(go);
            return text;
        }

        private void Section(string title, Color c)
        {
            var row = Row("Section", 40);
            var bar = UiKit.Box(row, "Marker", new Vector2(0, 0), new Vector2(0, 1), c, 3f); bar.sizeDelta = new Vector2(6, -18); bar.pivot = new Vector2(0, .5f); bar.anchoredPosition = new Vector2(0, -3);
            var t = UiKit.Label(row, title, 25, c == Ink ? UiKit.Ink : c, Vector2.zero, Vector2.one, TextAnchor.MiddleLeft, true); t.rectTransform.offsetMin = new Vector2(18, -3);
        }

        // Icon + text on a tinted panel; grows with its text.
        private void Callout(string value, Color c)
        {
            var fill = c == Good ? UiKit.GoodFill : c == Bad ? UiKit.BadFill : UiKit.InfoFill;
            Stack("Callout", UiKit.A(fill, .92f), c == Good ? "check" : c == Bad ? "warn" : "info", c, value, 21, UiKit.Ink, out _);
        }

        private RectTransform Stack(string name, Color fill, string icon, Color iconColor, string value, int size, Color ink, out Text label)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            go.transform.SetParent(content, false);
            UiKit.Skin(go.GetComponent<Image>(), fill, 11f);
            var h = go.GetComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(16, 16, 12, 13); h.spacing = 14; h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
            if (icon != null) Glyph(go.transform, UiKit.Icon(icon), iconColor, 28);
            label = UiKit.Label(go.transform, value, size, ink, Vector2.zero, Vector2.one);
            var le = label.gameObject.AddComponent<LayoutElement>(); le.flexibleWidth = 1; le.minHeight = size + 6;
            Arrive(go);
            return (RectTransform)go.transform;
        }

        private static Image Glyph(Transform parent, Sprite sprite, Color c, float size)
        {
            var g = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            g.transform.SetParent(parent, false);
            var i = g.GetComponent<Image>(); i.sprite = sprite; i.color = c; i.preserveAspect = true; i.raycastTarget = false;
            var le = g.GetComponent<LayoutElement>(); le.minWidth = le.preferredWidth = size; le.minHeight = le.preferredHeight = size;
            return i;
        }

        static string IconFor(string t) =>
            t.StartsWith("Hint") ? "bulb" : t.StartsWith("Field reference") ? "book" : t.StartsWith("Return") || t == "Back" || t.StartsWith("Close") ? "back"
            : t.StartsWith("Finish") || t.StartsWith("Confirm:") ? "clock" : t.StartsWith("Measure") ? "ruler" : t.StartsWith("Pick it up") ? "wrench" : t.StartsWith("Checked") ? "check"
            : t.StartsWith("Submit") ? "arrow" : t.StartsWith("Begin") || t.StartsWith("Play") ? "play" : t.StartsWith("Daily excavation") || t.StartsWith("Episode") ? "list"
            : t.StartsWith("Eliminate") ? "cross" : t.StartsWith("Change my call") ? "warn" : null;

        // An answer to choose between: never an icon. ("Finish fast before it gets worse" used to be the only one with a clock.)
        private void Choice(string title, UnityEngine.Events.UnityAction action) => Button(title, action, null, false, true);

        private void Button(string title, UnityEngine.Events.UnityAction action, Sprite icon = null, bool primary = false, bool plain = false)
        {
            var mark = plain ? null : IconFor(title);
            var ink = primary ? UiKit.OnAccent : UiKit.Ink;
            var rt = Stack(title, primary ? Accent : UiKit.Raised, icon == null ? mark : null, primary ? UiKit.OnAccent : Accent, title, primary ? 25 : 23, ink, out var label);
            if (primary) { label.font = UiKit.Display; label.fontSize = 28; }
            if (icon != null) Glyph(rt, icon, Color.white, 40).transform.SetAsFirstSibling();
            var le = rt.gameObject.AddComponent<LayoutElement>(); le.minHeight = 62;
            if (!primary) { var next = Glyph(rt, UiKit.Icon("chevron"), UiKit.Muted, 20); next.name = "Chevron"; }
            UiKit.Dress(rt, 11f);
            UiKit.Press(rt.gameObject, action, primary ? Accent : UiKit.Raised, primary ? UiKit.AccentHot : UiKit.Hover);
        }

        private void Pills(params (string text, Color fill, Color ink)[] items)
        {
            var row = Row("Pills", 38);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>(); h.spacing = 9; h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
            foreach (var (text, fill, ink) in items) UiKit.Pill(row, text, fill, ink, 21);
        }

        // Checklist line: tick when done, highlighted when it is the next thing to do.
        private void Step(string title, string sub, bool done, bool next)
        {
            var rt = Stack("Step", next ? UiKit.AccentFill : UiKit.A(UiKit.Raised, done ? .45f : .75f), null, Accent, title, 22, done ? UiKit.Muted : UiKit.Ink, out var label);
            var g = Glyph(rt, done ? UiKit.Icon("check") : UiKit.Circle, done ? Good : next ? Accent : UiKit.Muted, 24); g.transform.SetAsFirstSibling();
            label.supportRichText = true; label.text = title + $"\n<size=20><color=#{ColorUtility.ToHtmlStringRGB(next ? UiKit.Soft : UiKit.Muted)}>{sub}</color></size>";
        }

        // Five steps you tap directly instead of cycling through values.
        private void Scale(string title, string sub, int value, Action<int> set)
        {
            var row = Row(title, 62);
            var name = UiKit.Label(row, title, 25, UiKit.Ink, new Vector2(0, .42f), new Vector2(.42f, 1), TextAnchor.MiddleLeft, true);
            UiKit.Label(row, sub, 18, UiKit.Muted, new Vector2(0, 0), new Vector2(.46f, .44f)).horizontalOverflow = HorizontalWrapMode.Overflow;
            for (var i = 1; i <= 5; i++)
            {
                var v = i; var on = i <= value;
                var c = !on ? UiKit.Raised : value >= 4 ? UiKit.Bad : value == 3 ? Accent : Good;
                var cell = UiKit.Box(row, title + i, new Vector2(.46f + (i - 1) * .108f, .1f), new Vector2(.46f + i * .108f - .01f, .9f), c, 8f);
                UiKit.Label(cell, i.ToString(), 26, on ? UiKit.OnAccent : UiKit.Soft, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter, true);
                UiKit.Press(cell.gameObject, () => set(v), c, on ? Color.Lerp(c, Color.white, .25f) : UiKit.Hover);
            }
        }

        private void Meter(string title, string value, float v, Color c)
        {
            var row = Row("Meter", 52);
            UiKit.Label(row, title, 21, UiKit.Ink, new Vector2(0, .34f), new Vector2(.66f, 1));
            UiKit.Label(row, value, 21, c, new Vector2(.5f, .34f), Vector2.one, TextAnchor.MiddleRight, true);
            UiKit.Bar(row, new Vector2(0, .1f), new Vector2(1, .28f), v, c, newPage ? .3f + order * .03f : 0f);
        }

        // Grade, headline and one honest line about the shift.
        private void Hero(string grade, string title, string line)
        {
            var good = grade == "A" || grade == "B"; var c = good ? Good : grade == "C" ? Accent : Bad;
            var card = Row("Hero", 150); UiKit.Skin(card.gameObject.AddComponent<Image>(), UiKit.Raised, 14f); UiKit.Dress(card, 14f);
            var badge = UiKit.Box(card, "Grade", new Vector2(0, 0), new Vector2(0, 1), good ? UiKit.GoodFill : grade == "C" ? UiKit.AccentFill : UiKit.BadFill, 14f);
            badge.pivot = new Vector2(0, .5f); badge.sizeDelta = new Vector2(132, 0);
            UiKit.Label(badge, grade, 118, c, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter, true);
            var t = UiKit.Label(card, title, 42, UiKit.Ink, new Vector2(0, .5f), Vector2.one, TextAnchor.LowerLeft, true); t.rectTransform.offsetMin = new Vector2(156, 0);
            var l = UiKit.Label(card, line, 22, UiKit.Soft, Vector2.zero, new Vector2(1, .5f), TextAnchor.UpperLeft); l.rectTransform.offsetMin = new Vector2(156, 8); l.rectTransform.offsetMax = new Vector2(-14, -4);
        }

        private void Tiles(params (string icon, string value, string label, Color c)[] tiles)
        {
            var row = Row("Tiles", 112); var n = tiles.Length;
            for (var i = 0; i < n; i++)
            {
                var (icon, value, label, c) = tiles[i];
                var card = UiKit.Box(row, "Tile", new Vector2(i / (float)n, 0), new Vector2((i + 1) / (float)n, 1), UiKit.Raised, 12f);
                card.offsetMin = new Vector2(i == 0 ? 0 : 5, 0); card.offsetMax = new Vector2(i == n - 1 ? 0 : -5, 0); UiKit.Dress(card, 12f, false);
                UiKit.Label(card, value, 42, c, new Vector2(0, .36f), new Vector2(1, .96f), TextAnchor.MiddleCenter, true);
                UiKit.Label(card, label, 19, UiKit.Soft, new Vector2(0, .06f), new Vector2(1, .4f), TextAnchor.MiddleCenter);
            }
        }

        // One question; after the answer, the result and the reason stay until the learner moves on.
        private void QuizCard(QuizSession quiz, string title, string last)
        {
            var fb = director.LastQuiz;
            if (fb != null)
            {
                var ok = fb.Correct;
                Section(title, Accent);
                Text(fb.Item.Prompt, 24, UiKit.Soft, false, 4);
                Hero(ok, fb.Item.Options[fb.Item.Correct]);
                Text(fb.Item.Explanation, 23, UiKit.Ink, false, 4);
                if (!string.IsNullOrEmpty(fb.Item.Cfr)) Pills((fb.Item.Cfr, UiKit.InfoFill, UiKit.Info));
                Button(quiz.Done ? last : "Next question", director.NextQuiz, null, true);
                return;
            }
            Section($"{title} · {quiz.Index + 1}/{quiz.Items.Count}", Accent);
            Text(quiz.Current.Prompt, 29, UiKit.Ink, false, 12);
            for (var i = 0; i < quiz.Current.Options.Length; i++) { var k = i; Option(k, quiz.Current.Options[i], () => director.AnswerQuiz(k)); }
        }

        private void Hero(bool ok, string answer)
        {
            var rt = Stack("Result", ok ? UiKit.GoodFill : UiKit.BadFill, ok ? "check" : "cross", ok ? Good : Bad, "", 24, UiKit.Ink, out var label);
            label.supportRichText = true;
            label.text = $"<b><size=30><color=#{ColorUtility.ToHtmlStringRGB(ok ? Good : Bad)}>{(ok ? "CORRECT" : "NOT QUITE")}</color></size></b>\n{(ok ? "" : "Answer: ")}{answer}";
        }

        private void Option(int k, string text, UnityEngine.Events.UnityAction pick)
        {
            var rt = Stack(text, UiKit.Raised, null, Accent, text, 23, UiKit.Ink, out _);
            var tag = new GameObject("Key", typeof(RectTransform), typeof(Image), typeof(LayoutElement)); tag.transform.SetParent(rt, false); tag.transform.SetAsFirstSibling();
            UiKit.Skin(tag.GetComponent<Image>(), UiKit.AccentFill, 8f).raycastTarget = false;
            var le = tag.GetComponent<LayoutElement>(); le.minWidth = le.preferredWidth = 40; le.minHeight = le.preferredHeight = 40;
            UiKit.Label(tag.transform, ((char)('A' + k)).ToString(), 26, UiKit.AccentHot, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter, true);
            rt.gameObject.AddComponent<LayoutElement>().minHeight = 66;
            UiKit.Dress(rt, 11f);
            UiKit.Press(rt.gameObject, pick, UiKit.Raised, UiKit.Hover);
        }

        // Right after a correct report: which requirement does it break? (knowledge evidence, never blocks the control step)
        private void RuleCard(SiteCondition target)
        {
            Label("HAZARD LOGGED", 34, Good);
            Text(target.DisplayName, 26, UiKit.Ink, false, 6);
            var ev = director.Session.GetEvidence(target.Id);
            Pills(($"ENERGY  {target.Spec.Energy}", UiKit.InfoFill, UiKit.Info), ($"SITE RISK  P{target.Spec.Probability} x S{target.Spec.Severity}", UiKit.AccentFill, UiKit.AccentHot));
            Section("WHY IS IT A HAZARD?", Accent);
            Text("Pick the requirement it breaks.", 22, Ink, false, 4);
            for (var i = 0; i < director.RuleOptions.Count; i++) { var k = i; Option(k, director.RuleOptions[i], () => director.AnswerRule(k)); }
        }

        // Five to a row at whatever width the page has now: it changes under an open page when the view is toggled.
        private GridLayoutGroup energyGrid;
        private void FitGrid()
        {
            if (energyGrid == null) return;
            var size = new Vector2(Mathf.Floor((Width - 4 * 8f) / 5f), 92);
            if (energyGrid.cellSize != size) energyGrid.cellSize = size;
        }

        private void EnergyGrid()
        {
            var row = new GameObject("EnergyGrid", typeof(RectTransform), typeof(GridLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(content, false); Arrive(row);
            var grid = row.GetComponent<GridLayoutGroup>();
            energyGrid = grid; FitGrid(); grid.spacing = new Vector2(8, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 5;
            row.GetComponent<LayoutElement>().preferredHeight = 192;
            foreach (EnergySource e in Enum.GetValues(typeof(EnergySource)))
            {
                var value = e; var on = e == energy;
                var cell = UiKit.Box(row.transform, e.ToString(), Vector2.zero, Vector2.one, on ? Accent : UiKit.Raised, 10f);
                UiKit.Press(cell.gameObject, () => { energy = value; Refresh(); }, on ? Accent : UiKit.Raised, on ? UiKit.AccentHot : UiKit.Hover);
                var icon = UiKit.Rect(cell, "Icon", new Vector2(.2f, .34f), new Vector2(.8f, .94f)).gameObject.AddComponent<Image>();
                icon.sprite = Icon("energy_" + e); icon.preserveAspect = true; icon.raycastTarget = false; if (on) icon.color = new Color(.1f, .1f, .1f);
                UiKit.Label(cell, e.ToString(), 19, on ? UiKit.OnAccent : UiKit.Soft, new Vector2(0, .02f), new Vector2(1, .36f), TextAnchor.MiddleCenter, true);
            }
        }

        // ---------- radio line (bottom left, always on): who is talking, then what they said ----------
        private string radioShown; private RectTransform radioCard; private Text radioWho, radioBody; private Image radioIcon; private float radioAt; private CanvasGroup radioFade; private int radioCount;
        private void RadioLine(string notice)
        {
            if (radioText == null) return;
            if (radioCard == null)
            {
                radioText.enabled = false;      // the authored line is replaced by a card in the same place
                radioCard = UiKit.Card(radioText.transform.parent, "RadioCard", new Vector2(.02f, .03f), new Vector2(.5f, .03f), UiKit.A(UiKit.Surface, .9f), 14f);
                radioCard.pivot = new Vector2(0, 0); radioCard.SetSiblingIndex(radioText.transform.GetSiblingIndex());
                var chip = UiKit.Box(radioCard, "Chip", new Vector2(0, .5f), new Vector2(0, .5f), UiKit.AccentFill, 12f); chip.sizeDelta = new Vector2(56, 56); chip.anchoredPosition = new Vector2(42, 0);
                radioIcon = UiKit.IconAt(chip, "radio", new Vector2(.5f, .5f), Vector2.zero, 34, Accent);
                radioWho = UiKit.Label(radioCard, "", 22, Accent, new Vector2(0, 1), Vector2.one, TextAnchor.UpperLeft, true); radioWho.rectTransform.pivot = new Vector2(0, 1);
                radioBody = UiKit.Label(radioCard, "", 25, UiKit.Ink, Vector2.zero, Vector2.one, TextAnchor.UpperLeft);
            }
            if (director.NoticeCount != radioCount) { radioCount = director.NoticeCount; radioAt = Time.unscaledTime; }
            // Under a full page at a large text size the note runs the width of the view, so it stays below the page.
            var end = director.MenuOpen && FirstPersonTablet.FullView && GameSettings.TextScale > 1.1f ? .94f : .5f;
            if (radioCard.anchorMax.x != end) { radioCard.anchorMax = new Vector2(end, .03f); Measure(); }
            // Read once, then out of the way: longer lines stay longer.
            var alpha = Mathf.Clamp01(7f + (radioShown?.Length ?? 0) * .06f - (Time.unscaledTime - radioAt)); if (radioFade == null) radioFade = radioCard.gameObject.AddComponent<CanvasGroup>(); radioFade.alpha = radioShown == notice ? alpha : 1f; radioFade.blocksRaycasts = false;
            if (radioShown == notice) { var fresh = Mathf.Clamp01(1f - (Time.unscaledTime - radioAt) * 1.6f); radioIcon.transform.localScale = Vector3.one * (1f + .18f * fresh * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 14f))); return; }
            radioShown = notice; radioText.text = notice; radioAt = Time.unscaledTime;
            var who = ""; var said = notice ?? "";
            var cut = said.IndexOf(": ", StringComparison.Ordinal);
            if (cut > 1 && cut < 18 && char.IsUpper(said[0]) && said.IndexOf('.') is var dot && (dot < 0 || dot > cut)) { who = said.Substring(0, cut); said = said.Substring(cut + 2); if (said.Length > 0) said = char.ToUpperInvariant(said[0]) + said.Substring(1); }
            radioWho.text = who.Length > 0 ? who.ToUpperInvariant() : "FIELD NOTE"; radioBody.text = said;
            radioIcon.sprite = UiKit.Icon(who.Length > 0 ? "radio" : "info");
            radioWho.rectTransform.offsetMin = new Vector2(84, -42); radioWho.rectTransform.offsetMax = new Vector2(-16, -12);
            radioBody.rectTransform.offsetMin = new Vector2(84, 10); radioBody.rectTransform.offsetMax = new Vector2(-18, -40);
            Measure();
            radioCard.gameObject.SetActive(said.Length > 0);
        }

        private void Measure()
        {
            var width = Mathf.Max(200f, ((RectTransform)radioCard.parent).rect.width * (radioCard.anchorMax.x - .02f) - 102f);
            var set = radioBody.GetGenerationSettings(new Vector2(width, 0)); var tall = radioBody.cachedTextGeneratorForLayout.GetPreferredHeight(radioBody.text, set) / radioBody.pixelsPerUnit;
            radioCard.sizeDelta = new Vector2(0, Mathf.Max(78f, tall + 56f));
        }
    }
}
