using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Jobsite.Core;
using Jobsite.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Jobsite.PlayTests
{
    // Every other test (and the demo run) places the learner next to a hazard. This one walks: from the gate, over ground a
    // body fits through, on each of the five days. It exists because a pile, two cords and the crane each carried a collider
    // far bigger than what was drawn, and a real player could not reach most of Episode 2 or 4.
    public sealed class WalkabilityTests
    {
        const float Cell = .25f, Radius = .35f, Near = 3f;

        static IEnumerator Shift(int ep)
        {
            EpisodeDirector.Selected = Episodes.Get(ep); ShiftDirector.SampleHazards = false; EpisodeDirector.SkipIntro = true;
            yield return SceneManager.LoadSceneAsync("Assets/_Game/Scenes/Jobsite.unity", LoadSceneMode.Single);
            yield return null; yield return null;
            Object.FindFirstObjectByType<ShiftDirector>().Begin();
            yield return null;
        }

        // Playtest 2026-12-23: the pipe layer dead centre in the brackets, 2 m away, and the photo refused over one buried corner.
        [UnityTest]
        public IEnumerator TrenchPhoto_WorkerFramedFromTheEdge_IsAccepted()
        {
            yield return Shift(2);
            var player = Object.FindFirstObjectByType<SitePlayer>(); var d = Object.FindFirstObjectByType<ShiftDirector>();
            var trench = d.Conditions.First(c => c.Id == "tue-no-protective-system"); var view = player.View.transform; view.SetParent(null, true);
            void Look(Vector3 from, Vector3 at) => view.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            Look(new Vector3(64.2f, 1.75f, 23.7f), new Vector3(66f, -.9f, 26.4f)); Assert.That(d.PhotoValid(trench), Is.True);
            Look(new Vector3(63.9f, 1.75f, 24.6f), new Vector3(66f, -.9f, 26.4f)); Assert.That(d.InBrackets(), Is.EqualTo(trench), "the dot rests on the ground short of the edge");
            Look(new Vector3(63.9f, 1.75f, 24.6f), new Vector3(60f, .5f, 20f)); Assert.That(d.InBrackets(), Is.Null, "facing away");
            Look(new Vector3(64.2f, 1.75f, 23.7f), new Vector3(66f, .5f, 21f)); Assert.That(d.PhotoValid(trench), Is.False, "looking past it is still no photo");
        }

        // A fixed hazard also stands in for "the crew did this one right", so there has to be something there to look at.
        [UnityTest]
        public IEnumerator EveryFixedHazard_ShowsItsControl([Values(1, 2, 3, 4, 5)] int ep)
        {
            yield return Shift(ep);
            var bare = new List<string>();
            foreach (var c in Object.FindFirstObjectByType<ShiftDirector>().Conditions.Where(c => c.IsHazard))
            {
                c.ShowControl();
                var seen = c.transform.Find("Resolved").GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToList();
                if (seen.Count == 0) bare.Add(c.Id);
            }
            Assert.That(bare, Is.Empty, $"EP{ep}: nothing is drawn once these are fixed");
        }

        [UnityTest]
        public IEnumerator DeckLadder_LeansOnTheDeckEdge_ClearOfTheColumn()
        {
            yield return Shift(3);
            var c = Object.FindFirstObjectByType<ShiftDirector>().Conditions.First(x => x.Id == "wed-short-ladder");
            foreach (var (state, top) in new[] { ("Unresolved", 4.3f), ("Resolved", 5.19f) })
            {
                var rails = c.transform.Find(state).GetComponentsInChildren<Renderer>(true).Where(r => r.name == "LadderRail").ToList();
                Assert.That(rails.Count, Is.EqualTo(2), state);
                foreach (var r in rails) Assert.That(r.bounds.max.y, Is.EqualTo(top).Within(.06f), state + " height above grade");
            }
        }

        [UnityTest]
        public IEnumerator EveryGroundLevelCondition_CanBeWalkedTo([Values(1, 2, 3, 4, 5)] int ep)
        {
            yield return Shift(ep);
            var player = Object.FindFirstObjectByType<SitePlayer>(); var d = Object.FindFirstObjectByType<ShiftDirector>();
            player.GetComponent<CharacterController>().enabled = false; Physics.SyncTransforms();
            var start = player.transform.position;
            var seen = new HashSet<(int, int)> { (0, 0) }; var queue = new Queue<(int, int)>(); queue.Enqueue((0, 0));
            Vector3 At((int x, int z) c) => new Vector3(start.x + c.x * Cell, 0f, start.z + c.z * Cell);
            var walls = new Dictionary<Collider, int>();
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    var n = (c.Item1 + dx, c.Item2 + dz); var p = At(n);
                    if (p.x < -20 || p.x > 130 || p.z < -15 || p.z > 95 || seen.Contains(n)) continue;
                    // Knee to head: kerbs, mats and slabs are stepped over by the character controller.
                    var hit = Physics.OverlapCapsule(p + Vector3.up * .75f, p + Vector3.up * 1.5f, Radius, ~0, QueryTriggerInteraction.Ignore);
                    if (hit.Length > 0) { foreach (var h in hit) { walls.TryGetValue(h, out var k); walls[h] = k + 1; } continue; }
                    seen.Add(n); queue.Enqueue(n);
                }
            }
            var ground = d.Conditions.Where(c => c.PhotoBounds.min.y < 3f).ToList();
            Assert.That(ground.Count, Is.GreaterThan(0));
            var lost = ground.Where(c => !seen.Any(s => { var p = At(s); var q = c.PhotoBounds.ClosestPoint(p); return Vector2.Distance(new Vector2(p.x, p.z), new Vector2(q.x, q.z)) < Near; })).Select(c => c.Id).ToList();
            var biggest = string.Join("; ", walls.OrderByDescending(w => w.Key.bounds.size.x * w.Key.bounds.size.z).Take(8).Select(w => $"{w.Key.name} {w.Key.GetType().Name} {w.Key.bounds.size}"));
            Debug.Log($"WALK ep{ep} cells={seen.Count} ground={ground.Count} lost=[{string.Join(",", lost)}] biggest: {biggest}");
            Assert.That(lost, Is.Empty, $"EP{ep}: a player on foot can't get near these. Biggest solids: {biggest}");

            // ... and from somewhere near it, the crosshair lands on it and the whole of it fits the frame.
            var view = player.View.transform; view.SetParent(null, true); var hidden = new List<string>();
            foreach (var c in d.Conditions.Where(c => c.PhotoBounds.min.y < 3f || c.PhotoRange > 0))
            {
                var b = c.PhotoBounds; var reach = Mathf.Max(5f, c.PhotoRange); var blockers = new Dictionary<string, int>(); var ok = false;
                foreach (var s in seen)
                {
                    var eye = At(s) + Vector3.up * 1.65f; if (Vector3.Distance(eye, b.ClosestPoint(eye)) > reach) continue;
                    if (!Physics.Raycast(eye, b.center - eye, out var hit, reach + 3f, ~0, QueryTriggerInteraction.Collide)) continue;
                    if (hit.collider.GetComponentInParent<SiteCondition>() != c || hit.distance > reach) { blockers.TryGetValue(hit.collider.name, out var k); blockers[hit.collider.name] = k + 1; continue; }
                    view.SetPositionAndRotation(eye, Quaternion.LookRotation(b.center - eye)); if (d.PhotoValid(c)) { ok = true; break; }
                }
                if (!ok) hidden.Add(c.Id + " behind " + string.Join("/", blockers.OrderByDescending(x => x.Value).Take(3).Select(x => x.Key)));
            }
            Assert.That(hidden, Is.Empty, $"EP{ep}: no spot on foot from which these can be photographed");
        }

        // A condition is photographed by its box. Whether it shows the hazard or the control, something of its own (or the plant it
        // stands on) has to be in that box: Friday's boom, once folded back, left the learner photographing empty sky.
        [UnityTest]
        public IEnumerator WhatIsPhotographed_IsReallyThere_BeforeAndAfter([Values(1, 2, 3, 4, 5)] int ep)
        {
            yield return Shift(ep);
            var d = Object.FindFirstObjectByType<ShiftDirector>(); var empty = new List<string>();
            foreach (var control in new[] { false, true })
            {
                if (control) { foreach (var c in d.Conditions.Where(c => c.IsHazard)) c.ShowControl(); yield return null; Physics.SyncTransforms(); }
                var solid = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.bounds.size.magnitude < 30f && !(r is ParticleSystemRenderer)).ToList();
                foreach (var c in d.Conditions.Where(c => !control || c.IsHazard))     // look-alikes never change
                {
                    var inBox = solid.Count(r => r.bounds.Intersects(c.PhotoBounds));
                    if (inBox == 0) empty.Add(c.Id + (control ? " after" : " before"));
                }
            }
            Assert.That(empty, Is.Empty, $"EP{ep}: nothing to see in the photo box");
        }

        // Episode 3 is about the deck. It had no way up, and nothing to stop a walk off its edge. The roof of Episode 4 had its
        // guard beside the openings instead of around them. (The deck's one open hole is the hazard itself.)
        [UnityTest]
        public IEnumerator UpHigh_CanBeClimbed_AndHoldsYouOnEveryEdge([Values(3, 4)] int ep)
        {
            yield return Shift(ep);
            var player = Object.FindFirstObjectByType<SitePlayer>(); var d = Object.FindFirstObjectByType<ShiftDirector>();
            var up = Object.FindObjectsByType<AccessPoint>(FindObjectsSortMode.None).Single(a => a.name == (ep == 3 ? "StairTower" : "StairTower_Access"));
            up.Use(player); Physics.SyncTransforms();
            var start = player.transform.position; Assert.That(start.y, Is.GreaterThan(4f));
            player.GetComponent<CharacterController>().enabled = false; Physics.SyncTransforms();
            var seen = new HashSet<(int, int)> { (0, 0) }; var queue = new Queue<(int, int)>(); queue.Enqueue((0, 0));
            Vector3 At((int x, int z) c) => new Vector3(start.x + c.x * Cell, start.y, start.z + c.z * Cell);
            var off = new List<Vector3>();
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    var n = (c.Item1 + dx, c.Item2 + dz); var p = At(n); if (seen.Contains(n)) continue;
                    if (Physics.CheckCapsule(p + Vector3.up * .45f, p + Vector3.up * 1.5f, Radius, ~0, QueryTriggerInteraction.Ignore)) continue;
                    seen.Add(n);
                    if (Physics.Raycast(p + Vector3.up * .3f, Vector3.down, .6f, ~0, QueryTriggerInteraction.Ignore)) queue.Enqueue(n); else off.Add(p);
                }
            }
            var hole = ep == 3 ? d.Conditions.First(c => c.Id == "wed-open-hole").PhotoBounds : new Bounds();
            var over = off.Where(p => ep != 3 || Mathf.Abs(p.x - hole.center.x) > 1f || Mathf.Abs(p.z - hole.center.z) > 1f).ToList();
            Assert.That(over, Is.Empty, "walked off at " + string.Join(" ", over.Take(12)));
            var lost = d.Conditions.Where(c => c.PhotoBounds.min.y > start.y - 1f && !seen.Any(s => Vector3.Distance(At(s), c.PhotoBounds.ClosestPoint(At(s))) < Near)).Select(c => c.Id).ToList();
            Assert.That(lost, Is.Empty);
        }

        [UnityTest]
        public IEnumerator CordsAreSteppedOver_AndTheCraneIsNoBiggerThanItLooks()
        {
            yield return Shift(1);
            foreach (var c in Object.FindFirstObjectByType<ShiftDirector>().Conditions.Where(c => c.Id == "mon-damaged-cord" || c.Id == "mon-cord-ramp"))
                Assert.That(c.GetComponent<Collider>().isTrigger, Is.True, c.Id);
            yield return Shift(4);
            var box = Object.FindFirstObjectByType<CraneRig>().transform.Find("CarrierCollider").GetComponent<BoxCollider>().bounds.size;
            Assert.That(Mathf.Max(box.x, box.z), Is.LessThan(12f), "crane carrier " + box);
        }

        [UnityTest]
        public IEnumerator FullView_FillsMostOfTheScreen()
        {
            yield return Shift(1);
            var d = Object.FindFirstObjectByType<ShiftDirector>(); d.ToggleTablet(); yield return null; yield return null;
            FirstPersonTablet.FullView = true; yield return null; yield return null;
            var screen = Object.FindFirstObjectByType<FieldTablet>().GetComponentsInChildren<UnityEngine.UI.ScrollRect>(true).First().GetComponent<RectTransform>();
            var canvas = (RectTransform)screen.GetComponentInParent<Canvas>(true).rootCanvas.transform;
            var share = screen.rect.height * screen.lossyScale.y / (canvas.rect.height * canvas.lossyScale.y);
            FirstPersonTablet.FullView = false;
            Assert.That(share, Is.GreaterThan(.75f), "share of the view's height");
        }
    }
}
