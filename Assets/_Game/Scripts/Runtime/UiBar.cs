using UnityEngine;

namespace Jobsite.Runtime
{
    // A progress bar that fills to its value.
    public sealed class UiBar : MonoBehaviour
    {
        private RectTransform fill;
        private float value, shown, start;

        public void Init(RectTransform bar, float v, float delay) { fill = bar; value = Mathf.Clamp01(v); start = Time.unscaledTime + delay; shown = 0f; Apply(); }
        public void Set(float v) { value = Mathf.Clamp01(v); enabled = true; }

        private void Update()
        {
            if (Time.unscaledTime < start) return;
            shown = Mathf.Abs(shown - value) < .002f ? value : Mathf.Lerp(shown, value, 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime));
            Apply();
            if (shown == value) enabled = false;
        }

        private void Apply() { if (fill != null) { fill.anchorMax = new Vector2(shown, 1f); fill.gameObject.SetActive(shown > .01f); } }
    }
}
