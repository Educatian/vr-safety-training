using UnityEngine;

namespace Jobsite.Runtime
{
    // Fade in (and rise a little, unless motion is reduced). The rise is drawn by scaling from just under full size, so it
    // is safe inside layout groups that own the position.
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class UiEnter : MonoBehaviour
    {
        private const float Seconds = .26f;
        private float start, rise;
        private CanvasGroup group;

        public void Init(float delay, float amount)
        {
            group = GetComponent<CanvasGroup>(); start = Time.unscaledTime + delay; rise = GameSettings.ReduceMotion ? 0f : amount;
            group.alpha = 0f; enabled = true;
        }

        private void Update()
        {
            var t = (Time.unscaledTime - start) / Seconds;
            if (t < 0f) return;
            group.alpha = UiKit.Out(t);
            var s = Mathf.Lerp(1f - rise * .002f, 1f, UiKit.Out(t));
            transform.localScale = new Vector3(s, s, 1f);
            if (t < 1f) return;
            group.alpha = 1f; transform.localScale = Vector3.one; enabled = false;
        }
    }
}
