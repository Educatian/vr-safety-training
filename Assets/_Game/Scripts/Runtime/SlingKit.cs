using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jobsite.Runtime
{
    // One synthetic web sling for both places it is seen. In the hand it was a ring of loose yellow blocks; on the ground it was a
    // flat purple bar with a white square for the cut. Now it is one woven loop, and a damaged one is cut part way through with
    // the red core showing.
    public static class SlingKit
    {
        public static readonly Color Web = new Color(.42f, .2f, .56f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() { SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded; }

        private static void OnLoaded(Scene s, LoadSceneMode m)
        {
            foreach (var t in s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Where(t => t.name == "RoundSling" || t.name == "RoundSling_Tagged" || t.name == "Cut_Fray").ToList())
            {
                t.GetComponent<Renderer>().enabled = false;
                if (t.name == "Cut_Fray") continue;
                var go = new GameObject("WebSling").transform; go.SetParent(t.parent, false);
                go.SetPositionAndRotation(new Vector3(t.position.x, .062f, t.position.z), Quaternion.Euler(0, 14, 0));      // on the haul road surface
                Build(go, .62f, .2f, .085f, .014f, true, t.name == "RoundSling" ? 215f : -1f);
            }
        }

        // An oval loop of webbing. flat: lying on the ground; otherwise the webbing stands on edge, as when held up and turned.
        public static void Build(Transform parent, float ax, float az, float width, float thick, bool flat, float cutDegrees)
        {
            var web = SurfaceKit.Make("cloth", Web); var cut = cutDegrees * Mathf.Deg2Rad; var damaged = cutDegrees >= 0f;
            const float reach = .13f;                                   // half the cut's length along the loop, radians
            var v = new List<Vector3>(); var tri = new List<int>(); const int n = 120;
            for (var side = 0; side < 4; side++)
                for (var i = 0; i <= n; i++)
                {
                    var a = i * Mathf.PI * 2f / n; Frame(a, ax, az, flat, out var p, out var w, out var h);
                    var bite = damaged ? Mathf.Clamp01(1f - Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, cutDegrees)) * Mathf.Deg2Rad / reach) : 0f;
                    if (bite > 0f) bite = Mathf.Clamp01(bite * 1.5f + (i % 2) * .16f);
                    float lo = -width / 2, hi = width / 2 - bite * width * .62f, t = thick / 2;
                    var (w0, h0, w1, h1) = side switch { 0 => (lo, t, hi, t), 1 => (hi, t, hi, -t), 2 => (hi, -t, lo, -t), _ => (lo, -t, lo, t) };
                    v.Add(p + w * w0 + h * h0); v.Add(p + w * w1 + h * h1);
                    if (i == n) continue;
                    var k = v.Count - 2; tri.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2, k, k + 2, k + 1, k + 1, k + 2, k + 3 });   // both faces: the loop is seen from inside too
                }
            // Two copies of the vertices, so each face keeps its own normals.
            var half = v.Count; var faces = new List<int>();
            for (var i = 0; i < tri.Count; i += 12) { faces.AddRange(tri.GetRange(i, 6)); faces.AddRange(tri.GetRange(i + 6, 6).Select(x => x + half)); }
            var mesh = new Mesh { name = "WebSling" }; mesh.SetVertices(v.Concat(v).ToList()); mesh.SetTriangles(faces, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var body = new GameObject("Webbing", typeof(MeshFilter), typeof(MeshRenderer)); body.transform.SetParent(parent, false);
            body.GetComponent<MeshFilter>().sharedMesh = mesh; body.GetComponent<MeshRenderer>().sharedMaterial = web;

            void Bit(string name, Vector3 at, Vector3 along, Vector3 up, Vector3 size, Color c)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name; Object.Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(parent, false); g.transform.localPosition = at; g.transform.localRotation = Quaternion.LookRotation(along, up); g.transform.localScale = size;
                g.GetComponent<Renderer>().sharedMaterial = SurfaceKit.Make("cloth", c);
            }
            // Sewn splice with the maker's tag, on the far end from the cut.
            Frame(0f, ax, az, flat, out var tp, out var tw, out var th); var ta = Vector3.Cross(tw, th);
            Bit("Splice", tp, ta, th, new Vector3(width * 1.02f, thick * 1.9f, width * 1.5f), Web * .8f);
            Bit("Tag", tp + th * thick * 1.1f, ta, th, new Vector3(width * .7f, thick * .4f, width), new Color(.2f, .42f, .78f));
            if (!damaged) return;
            Frame(cut, ax, az, flat, out var cp, out var cw, out var ch); var ca = Vector3.Cross(cw, ch).normalized;
            for (var i = 0; i < 5; i++)        // red warning core, bridging the cut
                Bit("RedCore", cp + cw * width * (.02f + i * .085f) + ch * thick * .1f, ca, ch, new Vector3(width * .06f, thick * .8f, width * (1.15f - i * .12f)), new Color(.78f, .08f, .06f));
            var rng = new System.Random(7);
            for (var i = 0; i < 14; i++)       // broken yarn standing off both edges of the cut
            {
                var s = i % 2 == 0 ? 1f : -1f; var dir = (ca * -s * (.5f + (float)rng.NextDouble()) + cw * ((float)rng.NextDouble() - .1f) + ch * ((float)rng.NextDouble() - .35f)).normalized;
                Bit("Fray", cp + ca * s * width * .5f + cw * width * (-.05f + (float)rng.NextDouble() * .5f) + dir * width * .14f, dir, ch, new Vector3(width * .022f, width * .022f, width * .34f), new Color(.72f, .56f, .8f));
            }
        }

        // Point on the loop, the direction the webbing's width runs, and the direction its face looks.
        private static void Frame(float a, float ax, float az, bool flat, out Vector3 p, out Vector3 width, out Vector3 face)
        {
            p = new Vector3(Mathf.Cos(a) * ax, 0f, Mathf.Sin(a) * az);
            var outward = new Vector3(Mathf.Cos(a) / ax, 0f, Mathf.Sin(a) / az).normalized;
            width = flat ? outward : Vector3.up; face = flat ? Vector3.up : outward;
        }
    }
}
