using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jobsite.Runtime
{
    // What some of the hazards look like once they are right. The same state stands in for a hazard that this run's crew
    // did correctly, so it has to read as the real control: the roof ladder was a yellow plank, the water station a white
    // block hanging in the air, wet cutting was an empty spot, and the moved spoil was simply gone.
    public static class FixedStates
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() { SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded; }

        private static void OnLoaded(Scene s, LoadSceneMode m)
        {
            foreach (var c in s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SiteCondition>(true)).ToList())
            {
                var before = c.transform.Find("Unresolved"); var after = c.transform.Find("Resolved");
                if (before == null || after == null) continue;
                switch (c.Id)
                {
                    case "mon-trailer-ladder": RoofLadder(s, c.transform, before, after); break;
                    case "mon-empty-water": Water(c.transform, before, after); break;
                    case "tue-dry-cutting": WetSaw(before, after); break;
                    case "tue-spoil-at-edge": Setback(before, after); break;
                    case "wed-short-ladder": DeckLadder(c.transform, before, after); break;
                    case "tue-swing-radius": Ring(after); break;
                }
            }
        }

        // The same ladder in both states, 1 out for every 4 up. Before, it stops at the roof edge with nothing holding it (the
        // scene had it sunk into the trailer wall, so nobody could see how far up it went). After: 3 ft above, tied off.
        private static void RoofLadder(Scene s, Transform at, Transform before, Transform after)
        {
            var plank = after.Find("Ladder_Extended_TiedOff"); if (plank == null) return;
            var trailer = s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Where(t => t.name == "SM_OfficeTrailer")
                .OrderBy(t => t.position.z).Select(t => t.GetComponentInChildren<Collider>(true)).FirstOrDefault(x => x != null);
            if (trailer == null) return;
            plank.gameObject.SetActive(false);
            foreach (Transform t in before) t.gameObject.SetActive(false);
            var roof = trailer.bounds.max.y; var face = trailer.bounds.max.z + .05f;
            var foot = new Vector3(at.position.x, .02f, face + roof / 4f); var edge = new Vector3(foot.x, roof, face);
            LeaningLadder(foot, edge, Vector3.right, before, after);
        }

        // The deck ladder ran through a steel column and ended underneath the deck, so what it is missing could not be seen.
        // It leans on the deck edge in the guardrail opening, clear of the column.
        private static void DeckLadder(Transform at, Transform before, Transform after)
        {
            const float Deck = 4.275f, Edge = 33.8f;
            foreach (var state in new[] { before, after }) foreach (Transform t in state) if (t.name == "ExtensionLadder") t.gameObject.SetActive(false);
            LeaningLadder(new Vector3(Edge - Deck / 4f, .02f, at.position.z), new Vector3(Edge, Deck, at.position.z), Vector3.back, before, after);
        }

        // Before: ends level with the landing. After: 3 ft above it and tied off.
        private static void LeaningLadder(Vector3 foot, Vector3 edge, Vector3 across, Transform before, Transform after)
        {
            var up = (edge - foot).normalized; var lean = Quaternion.LookRotation(Vector3.Cross(across, up), up); var level = Quaternion.LookRotation(Vector3.Cross(across, Vector3.up));
            var rail = SurfaceKit.Make("paint", new Color(.95f, .72f, .08f)); var metal = SurfaceKit.Make("aluminium", new Color(.78f, .8f, .82f)); var strap = SurfaceKit.Make("rubber", new Color(.9f, .35f, .05f));
            foreach (var (state, above) in new[] { (before, .02f), (after, .914f) })
            {
                var length = Vector3.Distance(foot, edge) + above / up.y;
                foreach (var d in new[] { -.21f, .21f })
                {
                    Part(state, "LadderRail", foot + up * (length / 2) + across * d, new Vector3(.035f, length, .08f), lean, rail);
                    Part(state, "LadderFoot", foot + across * d + Vector3.up * .01f, new Vector3(.08f, .05f, .14f), level, strap);
                    if (state == after) Part(state, "TieOff", edge + across * d + Vector3.up * .05f, new Vector3(.06f, .06f, .3f), level, strap);
                }
                for (var h = .3f; h < length - .1f; h += .305f) Part(state, "Rung", foot + up * h, new Vector3(.42f, .032f, .032f), lean, metal);
            }
        }

        // Two of the ring's cones hung in the air over the open trench, and those on the far side sank into the spoil.
        // The near bank carries them instead; the trench closes that side.
        private const float TrenchNear = 65.3f, TrenchBank = .55f;
        private static void Ring(Transform after)
        {
            foreach (var cone in after.Cast<Transform>().Where(t => t.position.x > TrenchNear - TrenchBank).ToList())
            { var p = cone.position; cone.position = new Vector3(TrenchNear - TrenchBank, p.y, p.z); }
        }

        // The table and cooler stay. Empty: the lid is off and lies on the table. Stocked: lid on, cups and the rest schedule out.
        private static void Water(Transform at, Transform before, Transform after)
        {
            var box = before.Find("Cooler_Empty"); if (box == null) return;
            var p = box.position; var foot = p.y - box.lossyScale.y / 2f;
            foreach (var t in before.Cast<Transform>().ToArray()) t.SetParent(at, true);
            box.gameObject.SetActive(false);
            var top = at.Find("Table");
            if (top != null) foreach (var x in new[] { -1f, 1f }) foreach (var z in new[] { -1f, 1f })
                Part(at, "TableLeg", new Vector3(top.position.x + x * (top.lossyScale.x / 2f - .07f), foot / 2f, top.position.z + z * (top.lossyScale.z / 2f - .07f)), new Vector3(.04f, foot, .04f), Quaternion.identity, SurfaceKit.Make("aluminium", new Color(.55f, .57f, .6f)));
            var orange = SurfaceKit.Make("plastic", new Color(.95f, .4f, .05f)); var white = SurfaceKit.Make("plastic", new Color(.93f, .93f, .9f)); var dark = SurfaceKit.Make("plastic", new Color(.05f, .05f, .06f));
            Round(at, "Cooler", new Vector3(p.x, foot + .22f, p.z), .34f, .44f, orange);
            Round(at, "CoolerBand", new Vector3(p.x, foot + .30f, p.z), .345f, .05f, white);
            Part(at, "CoolerTap", new Vector3(p.x - .19f, foot + .07f, p.z), new Vector3(.07f, .05f, .04f), Quaternion.identity, white);
            Round(before, "CoolerInside", new Vector3(p.x, foot + .441f, p.z), .30f, .004f, dark);
            Round(before, "CoolerLid", new Vector3(p.x - .62f, foot + .025f, p.z + .12f), .36f, .05f, white);
            Round(after, "CoolerLid", new Vector3(p.x, foot + .465f, p.z), .36f, .05f, white);
            var old = after.Find("Cups_And_RestSchedule"); if (old != null) old.gameObject.SetActive(false);
            for (var i = 0; i < 3; i++) Round(after, "Cups", new Vector3(p.x - .55f - i * .11f, foot + .09f, p.z + .1f), .08f, .18f - i * .04f, white);
            Part(after, "RestSchedule", new Vector3(p.x - 1f, foot + .15f, p.z), new Vector3(.24f, .32f, .012f), Quaternion.Euler(-12f, 0, 0), white);
            Part(after, "RestScheduleHead", new Vector3(p.x - 1f, foot + .26f, p.z - .018f), new Vector3(.24f, .06f, .012f), Quaternion.Euler(-12f, 0, 0), SurfaceKit.Make("plastic", new Color(.08f, .3f, .55f)));
        }

        // Same worker, same cut, water at the blade instead of the cloud.
        private static void WetSaw(Transform before, Transform after)
        {
            if (after.childCount > 0) return;
            foreach (var t in before.Cast<Transform>().ToArray())
            {
                var copy = Object.Instantiate(t.gameObject, t.position, t.rotation, after); copy.name = t.name;
                if (!copy.TryGetComponent<ParticleSystem>(out var ps)) continue;
                copy.name = "WaterMist";
                var main = ps.main; main.startLifetime = .55f; main.startSpeed = .9f; main.startSize = new ParticleSystem.MinMaxCurve(.03f, .09f);
                main.startColor = new Color(.8f, .9f, .98f, .35f); main.gravityModifier = .8f; main.maxParticles = 60;
                var rate = ps.emission; rate.rateOverTime = 45f; var grow = ps.sizeOverLifetime; grow.enabled = false;
            }
            var foot = new Vector3(54.5f, 0f, 15.75f);
            var blue = SurfaceKit.Make("plastic", new Color(.1f, .35f, .7f)); var black = SurfaceKit.Make("rubber", new Color(.06f, .06f, .07f));
            Round(after, "WaterTank", foot + Vector3.up * .25f, .3f, .46f, blue); Round(after, "WaterTankCap", foot + Vector3.up * .51f, .12f, .08f, black);
            var a = foot + new Vector3(.12f, .42f, 0f); var b = new Vector3(55.55f, .62f, 15.05f); var last = a;
            for (var i = 1; i <= 12; i++)
            {
                var k = i / 12f; var p = Vector3.Lerp(a, b, k) - Vector3.up * (Mathf.Sin(k * Mathf.PI) * .34f);
                Part(after, "WaterHose", (p + last) / 2, new Vector3(.018f, .018f, Vector3.Distance(p, last) + .01f), Quaternion.LookRotation(p - last), black); last = p;
            }
        }

        // The spoil is still there, 2 ft and more back from the edge.
        private static void Setback(Transform before, Transform after)
        {
            if (after.childCount > 0) return;
            foreach (var t in before.Cast<Transform>().ToArray()) Object.Instantiate(t.gameObject, t.position + Vector3.right * 1.3f, t.rotation, after).name = t.name;
        }

        private static void Part(Transform parent, string name, Vector3 at, Vector3 size, Quaternion turn, Material m, PrimitiveType shape = PrimitiveType.Cube)
        {
            var g = GameObject.CreatePrimitive(shape); g.name = name; var hit = g.GetComponent<Collider>(); hit.enabled = false; Object.Destroy(hit);
            g.transform.SetPositionAndRotation(at, turn); g.transform.localScale = size; g.transform.SetParent(parent, true);
            g.GetComponent<Renderer>().sharedMaterial = m; PrimitivePolish.Polish(g.GetComponent<MeshFilter>());
        }

        private static void Round(Transform parent, string name, Vector3 at, float wide, float tall, Material m) =>
            Part(parent, name, at, new Vector3(wide, tall / 2f, wide), Quaternion.identity, m, PrimitiveType.Cylinder);
    }
}
