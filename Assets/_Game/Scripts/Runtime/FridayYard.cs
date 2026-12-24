using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Jobsite.Runtime
{
    // Friday's pour, three things that contradicted the task:
    //  - the "backing" mixer stood nose-first at the pump hopper;
    //  - the overhead-line warning sign was a blank yellow board;
    //  - once the pump boom is folded back (the safe version, or after the fix) the photo target stayed up by the power line, so
    //    the learner photographed and measured empty sky. The target now follows the boom.
    public static class FridayYard
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() { SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded; }

        private static void OnLoaded(Scene s, LoadSceneMode m)
        {
            var all = s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
            foreach (var t in all.Where(t => t.name == "Sign_DangerOverheadLines")) Letter(t);
            foreach (var t in all.Where(t => t.name.StartsWith("SM_MixerTruck") && t.parent != null && t.parent.name == "Conditions_Fri").ToList())
            {
                var rs = t.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) continue;
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                t.RotateAround(b.center, Vector3.up, 180f);
            }
        }

        // Both faces, so it reads from the pump and from the line side.
        private static void Letter(Transform board)
        {
            foreach (var side in new[] { -1f, 1f })
            {
                var go = new GameObject("SignFace", typeof(Canvas)); go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                var rt = (RectTransform)go.transform; rt.SetParent(board.parent, false); rt.sizeDelta = new Vector2(900, 600); rt.localScale = Vector3.one * .001f;
                rt.SetPositionAndRotation(board.position + new Vector3(0, 0, side * (board.lossyScale.z / 2 + .004f)), Quaternion.Euler(0, side < 0 ? 0 : 180, 0));
                var black = new Color(.08f, .08f, .08f);
                var band = UiKit.Rect(rt, "Band", new Vector2(.04f, .66f), new Vector2(.96f, .95f)).gameObject.AddComponent<UnityEngine.UI.Image>(); band.color = black; band.raycastTarget = false;
                UiKit.Label(rt, "WARNING", 150, new Color(.97f, .8f, .1f), new Vector2(.04f, .66f), new Vector2(.96f, .95f), TextAnchor.MiddleCenter, true);
                UiKit.Label(rt, "OVERHEAD POWER LINES", 92, black, new Vector2(.03f, .36f), new Vector2(.97f, .64f), TextAnchor.MiddleCenter, true);
                UiKit.Label(rt, "KEEP EQUIPMENT 10 FT AWAY", 74, black, new Vector2(.03f, .08f), new Vector2(.97f, .35f), TextAnchor.MiddleCenter, true);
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
