using UnityEngine;
using UnityEngine.UI;

namespace Jobsite.Runtime
{
    // Small name + trade label over a crew member's head; faces the camera and fades out past ~14 m.
    public sealed class NameTag : MonoBehaviour
    {
        [SerializeField] private string displayName = "";
        [SerializeField] private string trade = "";
        [SerializeField] private float height = 2.12f;
        private float near = 2.6f;
        private CanvasGroup group;
        private Transform label;

        public string DisplayName => displayName;
        public static bool Hidden;   // cinematics (game opening, episode intros) frame faces without labels
        public void Configure(string name, string role, float headHeight = 2.12f, float fadeNear = 2.6f) { displayName = name; trade = role; height = headHeight; near = fadeNear; }

        private void Start()
        {
            var go = new GameObject("NameTag", typeof(Canvas), typeof(CanvasGroup));
            label = go.transform;
            label.SetParent(transform, false);
            label.localPosition = Vector3.up * height;
            label.localScale = Vector3.one * 0.0036f;
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)label).sizeDelta = new Vector2(420, 90);
            group = go.GetComponent<CanvasGroup>(); group.interactable = group.blocksRaycasts = false;
            var plate = UiKit.Strip(label, "Plate", Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, 0, new RectOffset(20, 20, 8, 10));
            var bg = UiKit.Skin(plate.gameObject.AddComponent<Image>(), UiKit.A(UiKit.Bg, .74f), 12f); bg.raycastTarget = false;
            var words = UiKit.Label(plate, trade == "" ? displayName : displayName + "\n<size=24><color=#FFB81C>" + trade + "</color></size>", 38, UiKit.Ink, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter, true);
            words.supportRichText = true; words.horizontalOverflow = HorizontalWrapMode.Overflow; words.lineSpacing = .9f;
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || label == null) return;
            label.rotation = cam.transform.rotation;   // flat to the screen: aiming at the eye skews wide labels overhead
            var d = Vector3.Distance(cam.transform.position, label.position);
            group.alpha = Hidden ? 0f : Mathf.Clamp01((14f - d) / 4f) * Mathf.Clamp01((d - near) / 1.2f);   // gone past 14 m, and up close where the talk prompt names them
        }
    }
}
