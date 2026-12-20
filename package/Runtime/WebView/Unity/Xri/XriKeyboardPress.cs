// XRI가 있으면 컨트롤러 레이로 누른 대상을 가상 키보드에 알려, 키보드·웹 화면 밖을 누르면 키보드가 닫히게 함
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace UnityUtils.WebView.Xri
{
    internal sealed class XriKeyboardPress : MonoBehaviour
    {
        private WebKeyboard _keyboard;
        private UIInputModule _module;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            WebKeyboard.Created -= Attach;
            WebKeyboard.Created += Attach;
        }

        private static void Attach(WebKeyboard keyboard)
        {
            if (keyboard.GetComponent<XriKeyboardPress>() == null)
                keyboard.gameObject.AddComponent<XriKeyboardPress>()._keyboard = keyboard;
        }

        // 입력 모듈은 장면에 늦게 생기거나 바뀔 수 있어 매 프레임 확인합니다.
        private void Update()
        {
            var module = EventSystem.current != null ? EventSystem.current.currentInputModule as UIInputModule : null;
            if (module == _module)
                return;
            Unhook();
            _module = module;
            if (_module != null)
                _module.pointerDown += OnPointerDown;
        }

        private void OnDestroy() => Unhook();

        private void Unhook()
        {
            if (_module != null)
                _module.pointerDown -= OnPointerDown;
            _module = null;
        }

        private void OnPointerDown(GameObject target, PointerEventData eventData)
        {
            if (_keyboard != null)
                _keyboard.NotifyPointerDown(target);
        }
    }
}
