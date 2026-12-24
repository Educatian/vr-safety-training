using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jobsite.Runtime
{
    // Friday's pour, two things that contradicted the task:
    //  - the "backing" mixer stood nose-first at the pump hopper;
    //  - once the pump boom is folded back (the safe version, or after the fix) the photo target stayed up by the power line, so
    //    the learner photographed and measured empty sky. The target now follows the boom.
    public static class FridayYard
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() { SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded; }

        private static void OnLoaded(Scene s, LoadSceneMode m)
        {
            foreach (var t in s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Where(t => t.name.StartsWith("SM_MixerTruck") && t.parent != null && t.parent.name == "Conditions_Fri").ToList())
            {
                var rs = t.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) continue;
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                t.RotateAround(b.center, Vector3.up, 180f);
            }
        }

        // The folded boom, over the truck and away from the line.
        public static readonly Bounds Folded = new Bounds(new Vector3(40f, 5.1f, 61.5f), new Vector3(2f, 2.6f, 7f));

        public static void Follow(SiteCondition c)
        {
            if (c.Id != "fri-boom-near-line" || !c.TryGetComponent<BoxCollider>(out var box)) return;
            box.center = c.transform.InverseTransformPoint(Folded.center); box.size = Folded.size;
        }
    }
}
