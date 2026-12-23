using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Jobsite.Runtime
{
    // Hover, press and focus response for every button: colour and a small scale change, in real time so it also works
    // while the game is paused. Always settles back to rest.
    public sealed class UiPress : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        private Graphic target;
        private Color normal, hover;
        private bool over, down, focus;
        private float mix, scale = 1f;

        public void Init(Color n, Color h)
        {
            normal = n; hover = h; target = GetComponent<Graphic>();
            if (target != null) target.color = n;
        }

        public void OnPointerEnter(PointerEventData e) { over = true; if (e != null) AudioDirector.Play("ui_hover", 0.35f); }
        public void OnPointerExit(PointerEventData e) { over = false; down = false; }
        public void OnPointerDown(PointerEventData e) => down = true;
        public void OnPointerUp(PointerEventData e) => down = false;
        public void OnSelect(BaseEventData e) => focus = GamepadSupport.Active;
        public void OnDeselect(BaseEventData e) => focus = false;
        private void OnDisable() { over = down = focus = false; mix = 0f; scale = 1f; transform.localScale = Vector3.one; if (target != null) target.color = normal; }

        private void Update()
        {
            var want = over || focus ? 1f : 0f; var size = down ? .97f : want > 0f && !GameSettings.ReduceMotion ? 1.012f : 1f;
            if (Mathf.Approximately(mix, want) && Mathf.Approximately(scale, size)) return;
            mix = Mathf.MoveTowards(mix, want, Time.unscaledDeltaTime * 9f);
            scale = Mathf.MoveTowards(scale, size, Time.unscaledDeltaTime * .4f);
            if (target != null) target.color = Color.Lerp(normal, hover, mix);
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
