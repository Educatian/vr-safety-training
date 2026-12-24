using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jobsite.Runtime
{
    // Both stair towers were solid grey blocks, and the pump-house one had no way up, so nobody on foot could reach the deck
    // that Episode 3 is about. Each block now shows as a scaffold stair tower (its collider stays, for the climb prompt), and on
    // Wednesday the deck gets its access, a rail along the bare west edge and edges the learner can't walk through.
    public static class StairTowers
    {
        const float Lift = 2.1f, Tube = .06f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() { SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded; }

        private static void OnLoaded(Scene s, LoadSceneMode m)
        {
            var all = s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
            // Friday's uncapped rebar stands where the pump-house tower stood, so it was buried inside a block nobody could look into.
            // The deck work is over by then: the tower has gone.
            var phase = Object.FindFirstObjectByType<SitePhaseController>();
            if (phase != null && phase.Day == WorkDay.Fri)
                foreach (var t in all.Where(t => t.name == "StairTower")) t.gameObject.SetActive(false);
            foreach (var t in all.Where(t => t.gameObject.activeSelf && (t.name == "StairTower" || t.name == "StairTower_Ext") && t.GetComponent<Collider>() != null))
            {
                var b = new Bounds(t.position, t.lossyScale);      // a unit cube scaled to the tower
                Dress(t, b, t.name == "StairTower" ? b.max.y + .075f : 16f);
                if (t.name == "StairTower") OpenDeck(t, b.max.y + .075f, all);
            }
        }

        // ---------- the pump-house deck: x 34-52, z 26-38 ----------
        private static void OpenDeck(Transform tower, float deck, List<Transform> all)
        {
            var frame = tower.parent;
            var east = all.FirstOrDefault(t => t.parent == frame && t.name.StartsWith("SM_Guardrail_service") && t.position.x > 51f);
            if (east != null)
                foreach (var z in new[] { 27f, 31f, 33.6f, 35.6f, 37f })     // open at the stair (28-30) and the ladder (32-32.6)
                {
                    var rail = Object.Instantiate(east.gameObject, frame); rail.name = "SM_Guardrail_west";
                    rail.transform.SetPositionAndRotation(new Vector3(34.1f, east.position.y, z), Quaternion.Euler(0, 270, 0));
                }
            void Edge(Vector3 centre, Vector3 size)
            { var g = new GameObject("DeckEdge"); g.transform.SetParent(frame, false); g.transform.position = centre; g.AddComponent<BoxCollider>().size = size; }
            var y = deck + .55f;
            Edge(new Vector3(43f, y, 37.95f), new Vector3(18f, 1.1f, .1f)); Edge(new Vector3(43f, y, 26.05f), new Vector3(18f, 1.1f, .1f));
            Edge(new Vector3(51.95f, y, 32f), new Vector3(.1f, 1.1f, 12f)); Edge(new Vector3(34.05f, y, 32f), new Vector3(.1f, 1.1f, 12f));

            var phase = Object.FindFirstObjectByType<SitePhaseController>();
            if (phase == null || phase.Day != WorkDay.Wed) return;         // the other days have no work up there
            tower.gameObject.AddComponent<AccessPoint>().Configure("Climb the stair tower to the deck", new Vector3(35f, deck + .05f, 29f), 90f);
            var down = new GameObject("Deck_Access_Down"); down.transform.SetParent(frame, false); down.transform.position = new Vector3(33.9f, deck + 1f, 29f);
            down.AddComponent<BoxCollider>().size = new Vector3(.6f, 2f, 2f);
            down.AddComponent<AccessPoint>().Configure("Climb down the stair tower", new Vector3(29.4f, .05f, 29f), 270f);
        }

        // ---------- scaffold stair: two lanes, a landing at each end, the last landing opens east onto the deck ----------
        private static void Dress(Transform tower, Bounds b, float top)
        {
            var block = tower.GetComponent<Renderer>(); if (block == null || !block.enabled) return;
            block.enabled = false;
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube); var cube = probe.GetComponent<MeshFilter>().sharedMesh; probe.SetActive(false); Object.Destroy(probe);
            var tubes = new List<CombineInstance>(); var decks = new List<CombineInstance>();
            void Box(List<CombineInstance> to, Vector3 c, Vector3 size, Quaternion? r = null) => to.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(c, r ?? Quaternion.identity, size) });
            void Bar(Vector3 a, Vector3 c, float th = Tube * .8f) => Box(tubes, (a + c) / 2, new Vector3(th, th, Vector3.Distance(a, c)), Quaternion.LookRotation(c - a));

            float x0 = b.min.x + .05f, x1 = b.max.x - .05f, z0 = b.min.z + .05f, z1 = b.max.z - .05f, mid = (x0 + x1) / 2;
            const float landing = 1f;
            var lifts = Mathf.Max(1, Mathf.RoundToInt(top / Lift)); var rise = top / lifts;
            foreach (var x in new[] { x0, x1 }) foreach (var z in new[] { z0, z0 + landing, z1 - landing, z1 })
                { Box(tubes, new Vector3(x, (top + 1.1f) / 2, z), new Vector3(Tube, top + 1.1f, Tube)); Box(decks, new Vector3(x, .03f, z), new Vector3(.25f, .06f, .25f)); }

            for (var i = 0; i < lifts; i++)
            {
                float y = i * rise, y2 = y + rise; var up = (lifts - 1 - i) % 2 == 1;     // direction and lane alternate; the last flight runs in the west lane
                float from = up ? z0 + landing : z1 - landing, to = up ? z1 - landing : z0 + landing;
                float lane0 = up ? mid + .08f : x0 + .08f, lane1 = up ? x1 - .08f : mid - .08f, cx = (lane0 + lane1) / 2;
                const int steps = 10;
                for (var k = 1; k <= steps; k++)
                    Box(decks, new Vector3(cx, y + rise * k / (steps + 1f), Mathf.Lerp(from, to, (k - .5f) / steps)), new Vector3(lane1 - lane0, .04f, .27f));
                foreach (var x in new[] { lane0, lane1 })
                {
                    Bar(new Vector3(x, y + .02f, from), new Vector3(x, y2 - .02f, to), .07f);
                    Bar(new Vector3(x, y + 1f, from), new Vector3(x, y2 + .95f, to)); Bar(new Vector3(x, y + .5f, from), new Vector3(x, y2 + .45f, to));
                }
                var end = up ? z1 : z0; var inner = up ? z1 - landing : z0 + landing;
                Box(decks, new Vector3((x0 + x1) / 2, y2 - .03f, (end + inner) / 2), new Vector3(x1 - x0, .06f, landing));
                foreach (var h in new[] { .53f, 1.05f })
                { Bar(new Vector3(x0, y2 + h, end), new Vector3(x1, y2 + h, end)); Bar(new Vector3(x0, y2 + h, end), new Vector3(x0, y2 + h, inner)); Bar(new Vector3(x1, y2 + h, end), new Vector3(x1, y2 + h, inner)); }
                Bar(new Vector3(x0, y2, z0), new Vector3(x0, y2, z1)); Bar(new Vector3(x1, y2, z0), new Vector3(x1, y2, z1));      // ledgers
                foreach (var z in new[] { z0, z1 }) { Bar(new Vector3(x0, y2, z), new Vector3(x1, y2, z)); Bar(new Vector3(x0, up ? y : y2, z), new Vector3(x1, up ? y2 : y, z), .04f); }
            }
            Box(decks, new Vector3((mid + b.max.x + .4f) / 2, top - .03f, (z0 + z1) / 2), new Vector3(b.max.x + .4f - mid, .06f, z1 - z0));   // top platform, out to the deck
            foreach (var h in new[] { .53f, 1.05f }) { Bar(new Vector3(x0, top + h, z0), new Vector3(x0, top + h, z1)); Bar(new Vector3(x0, top + h, z1), new Vector3(x1, top + h, z1)); }

            Skin(tower, "Frame", tubes, SurfaceKit.Make("galvanized", new Color(.62f, .64f, .65f)));
            Skin(tower, "Treads", decks, SurfaceKit.Make("tread", new Color(.52f, .54f, .55f)));
        }

        private static void Skin(Transform tower, string name, List<CombineInstance> parts, Material material)
        {
            var mesh = new Mesh { name = "StairTower_" + name }; mesh.CombineMeshes(parts.ToArray(), true, true); mesh.RecalculateBounds();
            var g = new GameObject("StairTower_" + name, typeof(MeshFilter), typeof(MeshRenderer));
            g.GetComponent<MeshFilter>().sharedMesh = mesh; g.GetComponent<MeshRenderer>().sharedMaterial = material;
            g.transform.SetParent(tower, true);      // built in world space
        }
    }
}
