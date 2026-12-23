using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jobsite.Runtime
{
    // Thursday's two outrigger conditions were posts standing on their own beside the crane, and the bare-clay one had its float
    // and rut under the road surface: there was nothing to tell a learner what they were looking at. Both posts now carry an
    // extended arm from the carrier (the same arm on the hazard and its look-alike), and the float sits on the ground.
    public static class OutriggerArms
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() { SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded; }

        private static void OnLoaded(Scene s, LoadSceneMode m)
        {
            var crane = Object.FindFirstObjectByType<CraneRig>();
            if (crane == null) return;
            foreach (var c in s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SiteCondition>(true)).Where(c => c.Id.StartsWith("thu-outrigger-")))
            {
                var post = c.transform.position; var side = Mathf.Sign(post.x - crane.transform.position.x);
                var paint = SurfaceKit.Make("machine", new Color(.93f, .7f, .1f)); var steel = SurfaceKit.Make("steel", new Color(.5f, .52f, .54f));
                var from = new Vector3(crane.transform.position.x + side * 3.6f, .98f, post.z - .7f); var to = new Vector3(post.x, .98f, post.z);
                var way = to - from;
                Box(c.transform, "OutriggerArm_Outer", from + way * .36f, new Vector3(.32f, .3f, way.magnitude * .72f), Quaternion.LookRotation(way), paint);
                Box(c.transform, "OutriggerArm_Inner", from + way * .72f, new Vector3(.24f, .22f, way.magnitude * .6f), Quaternion.LookRotation(way), steel);
                Box(c.transform, "OutriggerArm_Head", to, new Vector3(.34f, .36f, .34f), Quaternion.LookRotation(way), paint);
                var before = c.transform.Find("Unresolved");
                if (c.IsHazard && before != null) before.position += Vector3.up * .05f;
            }
        }

        private static void Box(Transform parent, string name, Vector3 at, Vector3 size, Quaternion turn, Material material)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name; Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); g.transform.SetPositionAndRotation(at, turn); g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
