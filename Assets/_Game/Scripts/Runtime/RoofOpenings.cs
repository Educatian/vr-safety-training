using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jobsite.Runtime
{
    // Places where the ground didn't match what the learner saw:
    //  - Building B's roof: the guard meant for the shaft (x 98-100.4) and the stair opening (x 104-107) stood 3 m to the west,
    //    so there was an invisible wall on open slab, the stair opening swallowed people, and the west edge was open.
    //  - A secured hole cover on the pump deck had no collider: standing on a correct control dropped the learner a storey.
    public static class RoofOpenings
    {
        const float Roof = 16f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() { SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded; }

        private static void OnLoaded(Scene s, LoadSceneMode m)
        {
            var all = s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
            foreach (var t in all.Where(t => t.name == "PlywoodCover_HOLE" && t.GetComponent<Collider>() == null)) t.gameObject.AddComponent<BoxCollider>();

            foreach (var t in all.Where(t => t.name.StartsWith("Skylight_") && t.GetComponent<MeshRenderer>() != null)) Glaze(t);

            var guard = all.Where(t => t.name == "PlayerBlocker").Select(t => t.GetComponent<BoxCollider>())
                .FirstOrDefault(b => b != null && Mathf.Abs(b.size.x - 9.4f) < .05f && Mathf.Abs(b.size.z - 5.2f) < .05f);
            if (guard == null) return;
            guard.enabled = false;
            var root = guard.transform.parent;
            Guard(root, 97.7f, 100.7f, 25.7f, 31.3f);
            Guard(root, 103.7f, 107.3f, 25.7f, 31.3f);
            Block(root, new Vector3(92.1f, Roof + 1f, 29f), new Vector3(.2f, 2f, 18f));
        }

        // Both skylights were blank white boxes. Each is now a metal curb with a smoky acrylic light in two panes; the one that has
        // a screen keeps its screen, the open one stays open.
        private static void Glaze(Transform box)
        {
            var c = box.position; var s = box.lossyScale; var top = c.y + s.y / 2;
            box.GetComponent<MeshRenderer>().sharedMaterial = SurfaceKit.Make("aluminium", new Color(.6f, .62f, .64f));
            void Part(string name, Vector3 at, Vector3 size, Material m)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name; Object.Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(box.parent, true); g.transform.position = at; g.transform.localScale = size; g.GetComponent<Renderer>().sharedMaterial = m;
            }
            var acrylic = SurfaceKit.Make("plastic", new Color(.16f, .25f, .3f), 0f, .9f); var frame = SurfaceKit.Make("aluminium", new Color(.75f, .77f, .78f));
            var pane = (s.z - .24f) / 2;
            foreach (var d in new[] { -1f, 1f }) Part("SkylightPane", new Vector3(c.x, top + .012f, c.z + d * (pane / 2 + .04f)), new Vector3(s.x - .16f, .03f, pane), acrylic);
            foreach (var d in new[] { -1f, 0f, 1f }) Part("SkylightFrame", new Vector3(c.x, top + .018f, c.z + d * (s.z / 2 - .04f)), new Vector3(s.x, .05f, .08f), frame);
            foreach (var d in new[] { -1f, 1f }) Part("SkylightFrame", new Vector3(c.x + d * (s.x / 2 - .04f), top + .018f, c.z), new Vector3(.08f, .05f, s.z), frame);
        }

        private static void Block(Transform root, Vector3 centre, Vector3 size)
        { var g = new GameObject("RoofEdge"); g.transform.SetParent(root, false); g.transform.position = centre; g.AddComponent<BoxCollider>().size = size; }

        private static void Guard(Transform root, float x0, float x1, float z0, float z1)
        {
            Block(root, new Vector3((x0 + x1) / 2, Roof + .55f, (z0 + z1) / 2), new Vector3(x1 - x0, 1.1f, z1 - z0));
            var tubes = SurfaceKit.Make("galvanized", new Color(.95f, .76f, .12f));
            void Bar(Vector3 a, Vector3 b)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = "OpeningRail"; Object.Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(root, true); g.transform.SetPositionAndRotation((a + b) / 2, Quaternion.LookRotation(b - a));
                g.transform.localScale = new Vector3(.045f, .045f, Vector3.Distance(a, b)); g.GetComponent<Renderer>().sharedMaterial = tubes;
            }
            var c = new[] { new Vector3(x0, Roof, z0), new Vector3(x1, Roof, z0), new Vector3(x1, Roof, z1), new Vector3(x0, Roof, z1) };
            for (var i = 0; i < 4; i++)
            {
                Vector3 a = c[i], b = c[(i + 1) % 4];
                foreach (var h in new[] { .06f, .53f, 1.07f }) Bar(a + Vector3.up * h, b + Vector3.up * h);     // toe board, midrail, top rail at 42 in
                var posts = Mathf.CeilToInt(Vector3.Distance(a, b) / 2f);
                for (var k = 0; k < posts; k++) { var p = Vector3.Lerp(a, b, k / (float)posts); Bar(p, p + Vector3.up * 1.09f); }
            }
        }
    }
}
