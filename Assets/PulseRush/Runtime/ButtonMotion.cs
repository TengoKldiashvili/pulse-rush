using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PulseRush
{
    public sealed class ButtonMotion : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        Button button;
        float target = 1, from = 1, progress = 1;
        void Awake() => button = GetComponent<Button>();
        public void OnPointerDown(PointerEventData data) { if (button.interactable) Animate(.98f); }
        public void OnPointerUp(PointerEventData data) => Animate(1);
        public void OnPointerExit(PointerEventData data) => Animate(1);
        void Animate(float value) { from = transform.localScale.x; target = value; progress = 0; }
        void OnDisable() { target = from = progress = 1; transform.localScale = Vector3.one; }
        void Update()
        {
            progress = Mathf.Min(1, progress + Time.unscaledDeltaTime / .10f);
            transform.localScale = Vector3.one * (NeonStyle.Reduced ? 1 : Mathf.Lerp(from, target, NeonStyle.EaseOut(progress)));
        }
    }
}
