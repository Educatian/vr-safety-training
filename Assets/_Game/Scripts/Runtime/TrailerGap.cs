using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jobsite.Runtime
{
    // The two job trailers stand 0.70 m apart and Monday's roof ladder is between them. The learner is 0.70 m wide, so nobody
    // on foot could ever get to it. The far trailer moves back until the gap is a passage. Does nothing if there is room.
    public static class TrailerGap
    {
        const float Passage = 1.5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() { SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded; }

        private static void OnLoaded(Scene s, LoadSceneMode m)
        {
            var trailers = s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Where(t => t.name == "SM_OfficeTrailer").OrderBy(t => t.position.z).ToList();
            if (trailers.Count != 2) return;
            var near = trailers[0].GetComponentInChildren<Collider>(true); var far = trailers[1].GetComponentInChildren<Collider>(true);
            if (near == null || far == null) return;
            var gap = far.bounds.min.z - near.bounds.max.z;
            if (gap <= 0f || gap >= Passage) return;
            trailers[1].position += Vector3.forward * (Passage - gap);
            Physics.SyncTransforms();
        }
    }
}
