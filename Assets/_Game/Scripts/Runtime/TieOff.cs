using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jobsite.Runtime
{
    // Wednesday asks the learner to verify an ironworker's tie-off, but there was a harness and nothing tied to it. This draws
    // what they have to check: a lanyard from the back of the harness to an anchor on the deck.
    public sealed class TieOff : MonoBehaviour
    {
        const int Points = 12;
        private LineRenderer line;
        private Vector3 anchor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() { SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded; }

        private static void OnLoaded(Scene s, LoadSceneMode m)
        {
            var c = s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SiteCondition>(true)).FirstOrDefault(x => x.Id == "wed-tied-off");
            var worker = c != null ? c.GetComponentInChildren<CrewGestures>(true) : null;
            if (worker != null && worker.GetComponent<TieOff>() == null) worker.gameObject.AddComponent<TieOff>();
        }

        private void Awake()
        {
            var steel = SurfaceKit.Make("galvanized", new Color(.6f, .62f, .64f));
            anchor = transform.position - transform.forward * 1.6f + transform.right * .5f;
            Part(PrimitiveType.Cube, "TieOff_Plate", anchor + Vector3.up * .012f, new Vector3(.24f, .024f, .24f), Quaternion.identity, steel);
            Part(PrimitiveType.Cylinder, "TieOff_Ring", anchor + Vector3.up * .06f, new Vector3(.1f, .012f, .1f), Quaternion.Euler(90, 0, 0), steel);
            anchor += Vector3.up * .1f;
            var go = new GameObject("TieOff_Lanyard"); go.transform.SetParent(transform.parent, false);
            line = go.AddComponent<LineRenderer>(); line.useWorldSpace = true; line.positionCount = Points; line.widthMultiplier = .028f; line.numCornerVertices = 2;
            line.sharedMaterial = SurfaceKit.Make("cloth", new Color(.95f, .45f, .05f));
            Draw();
        }

        private void Part(PrimitiveType type, string name, Vector3 at, Vector3 size, Quaternion turn, Material material)
        {
            var g = GameObject.CreatePrimitive(type); g.name = name; Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(transform.parent, false); g.transform.SetPositionAndRotation(at, turn); g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = material;
        }

        private void LateUpdate() => Draw();      // they turn to talk; the lanyard stays on their back

        private void Draw()
        {
            var ring = transform.position + Vector3.up * 1.36f - transform.forward * .17f;
            for (var i = 0; i < Points; i++)
            {
                var t = i / (Points - 1f); var p = Vector3.Lerp(ring, anchor, t);
                p.y -= Mathf.Sin(t * Mathf.PI) * .12f * (1f - t * .5f);
                line.SetPosition(i, p);
            }
        }
    }
}
