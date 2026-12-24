using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jobsite.Runtime
{
    // Monday's two extension cords. The scene draws each as a dead-straight 6 m bar lying lower than the haul road's surface,
    // so half of it was buried and the damage was a small brown block. Here both (the damaged one and its look-alike, same
    // jacket, same path, same wear) are cables lying on the ground; the damaged one has a split jacket with bare conductors.
    public static class CordDress
    {
        const float Radius = .016f, Lie = .056f, Half = 3f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() { SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded; }
        private static void OnLoaded(Scene s, LoadSceneMode m)
        {
            foreach (var root in s.GetRootGameObjects())
                foreach (var c in root.GetComponentsInChildren<SiteCondition>(true))
                    if (c.Id == "mon-no-gfci" || c.Id == "mon-gfci-ok") Outlet(c.transform);
                    else if (c.Id == "mon-damaged-cord" || c.Id == "mon-cord-ramp") Dress(c.transform, c.Id == "mon-cord-ramp");
        }

        // The outlet post, its box and the drill stay where they are when a GFCI goes in: the scene hid all three, and a
        // yellow box hung in the air. The adapter plugs in under the box.
        static void Outlet(Transform at)
        {
            var old = at.Find("Unresolved"); if (old == null) return;
            foreach (var t in old.Cast<Transform>().ToArray()) t.SetParent(at, true);
            var gfci = at.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "InlineGFCI");
            if (gfci != null) gfci.position = at.position + new Vector3(0, .54f, .09f);
        }

        static void Dress(Transform at, bool ramp)
        {
            // You step over a cord. Its photo volume is 0.6 m high and 6 m long, and it used to stop the learner like a wall.
            foreach (var c in at.GetComponents<Collider>()) c.isTrigger = true;
            var orange = SurfaceKit.Make("rubber", new Color(.92f, .36f, .05f)); var yellow = SurfaceKit.Make("rubber", new Color(.92f, .72f, .08f));
            foreach (var r in at.GetComponentsInChildren<MeshRenderer>(true).ToArray())
            {
                var cut = r.name == "CutJacket_ExposedConductors";
                if (r.name != "Cord" && r.name != "NewCord" && !cut) continue;
                r.enabled = false;
                if (cut) { Split(r.transform.parent, at.position); continue; }
                foreach (var e in new[] { -1, 1 }) Tube(r.transform.parent, at.position, Path(e * Half, e * (Half + .11f), 3, ramp), .026f, SurfaceKit.Make("rubber", new Color(.08f, .08f, .09f)));   // plug and socket ends
                var hurt = r.name == "Cord" && !ramp;
                var skin = r.name == "Cord" ? orange : yellow;
                if (!hurt) { Tube(r.transform.parent, at.position, Path(-Half, Half, 72, ramp), Radius, skin); continue; }
                Tube(r.transform.parent, at.position, Path(-Half, .33f, 44, false), Radius, skin);
                Tube(r.transform.parent, at.position, Path(.49f, Half, 34, false), Radius, skin);
            }
        }

        // Three conductors bridging the split: their own jackets burst too, bright copper in the middle.
        static void Split(Transform parent, Vector3 at)
        {
            var copper = SurfaceKit.Make("steel", new Color(.86f, .45f, .20f), .8f, .6f);
            var skins = new[] { new Color(.07f, .07f, .08f), new Color(.78f, .78f, .75f), new Color(.08f, .42f, .16f) };
            for (var i = 0; i < 3; i++)
            {
                var side = (i - 1) * .02f; var pts = new List<Vector3>();
                for (var k = 0; k <= 10; k++) { var t = k / 10f; var p = Point(Mathf.Lerp(.30f, .52f, t), false); var bow = Mathf.Sin(t * Mathf.PI); pts.Add(p + new Vector3(0, bow * .012f, side * bow + (i - 1) * .005f)); }
                var skin = SurfaceKit.Make("rubber", skins[i]);
                Tube(parent, at, pts.GetRange(0, 5), .0062f, skin); Tube(parent, at, pts.GetRange(6, 5), .0062f, skin); Tube(parent, at, pts.GetRange(3, 5), .0042f, copper);
            }
        }

        static List<Vector3> Path(float from, float to, int steps, bool ramp) => Enumerable.Range(0, steps + 1).Select(i => Point(Mathf.Lerp(from, to, i / (float)steps), ramp)).ToList();

        static Vector3 Point(float x, bool ramp)
        {
            var y = ramp ? Mathf.Lerp(.022f, Lie, Mathf.SmoothStep(0, 1, (Mathf.Abs(x) - .42f) / .35f)) : Lie;   // runs through the ramp's channel
            return new Vector3(x, y, (.13f * Mathf.Sin(x * 1.7f) + .05f * Mathf.Sin(x * 4.1f)) * Mathf.Clamp01(Mathf.Abs(x) * 1.6f));
        }

        static void Tube(Transform parent, Vector3 origin, List<Vector3> path, float radius, Material m)
        {
            const int sides = 8;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            for (var i = 0; i < path.Count; i++)
            {
                var along = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                var right = Vector3.Cross(Vector3.up, along).normalized; var up = Vector3.Cross(along, right);
                for (var s = 0; s < sides; s++)
                {
                    var a = s * Mathf.PI * 2f / sides; var d = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                    v.Add(path[i] + d * radius); n.Add(d);
                    if (i == 0) continue;
                    int b = (i - 1) * sides, c = i * sides, e = (s + 1) % sides;
                    t.AddRange(new[] { b + s, b + e, c + s, b + e, c + e, c + s });
                }
            }
            foreach (var end in new[] { 0, path.Count - 1 })
            {
                var c = v.Count; v.Add(path[end]); n.Add((path[end] - path[end == 0 ? 1 : end - 1]).normalized);
                for (var s = 0; s < sides; s++) { int p = end * sides + s, q = end * sides + (s + 1) % sides; t.AddRange(end == 0 ? new[] { c, q, p } : new[] { c, p, q }); }
            }
            var mesh = new Mesh { name = "CordTube" }; mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
            var go = new GameObject("CordTube", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.position = origin; go.transform.SetParent(parent, true);
            go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = m;
        }
    }
}
