// 샘플: 마우스나 XR 레이로 누를 수 있는 큐브(천천히 돌고, 누르면 살짝 커졌다 돌아옴)
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace UnityUtilsSamples.WebViewBridge
{
    [RequireComponent(typeof(Collider))]
    public sealed class ClickableCube : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private float degreesPerSecond = 25f;
        [SerializeField] private UnityEvent clicked = new UnityEvent();

        private Vector3 _baseScale;
        private float _pulse;

        private void Awake() => _baseScale = transform.localScale;

        // 카메라의 PhysicsRaycaster(데스크톱)나 TrackedDevicePhysicsRaycaster(XR)가 클릭을 넘겨 줍니다.
        public void OnPointerClick(PointerEventData eventData)
        {
            _pulse = 1f;
            clicked.Invoke();
        }

        private void Update()
        {
            transform.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.World);
            _pulse = Mathf.MoveTowards(_pulse, 0f, Time.deltaTime * 4f);
            transform.localScale = _baseScale * (1f + 0.15f * _pulse);
        }
    }
}
