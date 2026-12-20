// 샘플: 누르는 동안과 뗄 때를 알리는 버튼(누르고 말하기용)
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace UnityUtilsSamples.Voice
{
    public sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public UnityEvent pressed = new UnityEvent();
        public UnityEvent released = new UnityEvent();
        private bool _down;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_down)
                return;
            _down = true;
            pressed.Invoke();
        }

        public void OnPointerUp(PointerEventData eventData) => Release();

        private void OnDisable() => Release();

        private void Release()
        {
            if (!_down)
                return;
            _down = false;
            released.Invoke();
        }
    }
}
