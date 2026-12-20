// 키 하나(기본 T)로 런처 패널을 열고 최소화하는 데스크톱용 부품. 마우스가 열린 패널 위에 있으면 웹 입력으로 보고 무시한다
using System;
using UnityEngine;
#if UNITY_UTILS_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace UnityUtils.WebView
{
    /// <summary>
    /// 키(기본 T)를 누르면 <see cref="WebViewLauncher.Toggle"/>을 부릅니다. <see cref="WebViewLauncher.CreateScreen"/>이 붙여 둡니다.
    /// 데스크톱 웹뷰(UWB)는 마우스가 웹 화면 위에 있을 때 키보드를 웹으로 보내므로, 그때는 글자 입력으로 보고 키를 무시합니다.
    /// Input System과 옛 Input Manager를 모두 지원합니다. 키 이름은 두 입력 방식에 공통인 이름(T, Escape, F1 등)을 씁니다.
    /// </summary>
    public sealed class LauncherHotkey : MonoBehaviour
    {
        [Tooltip("비우면 같은 오브젝트에서 찾습니다.")]
        [SerializeField] private WebViewLauncher launcher;
        [Tooltip("키 이름(T, Escape, F1 등). 비우면 쓰지 않습니다.")]
        [SerializeField] private string key = "T";

        private string _parsedName;
        private bool _valid;
#if UNITY_UTILS_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
        private UnityEngine.InputSystem.Key _key;
#else
        private KeyCode _keyCode;
#endif

        public string KeyName
        {
            get => key;
            set => key = value;
        }

        private void Awake()
        {
            if (launcher == null)
                launcher = GetComponent<WebViewLauncher>();
        }

        private void Update()
        {
            if (launcher == null || !Pressed())
                return;
            if (launcher.IsOpen && PointerOverPanel())
                return;
            launcher.Toggle();
        }

        private bool Pressed()
        {
            if (_parsedName != key)
            {
                _parsedName = key;
#if UNITY_UTILS_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
                _valid = !string.IsNullOrEmpty(key) && Enum.TryParse(key, true, out _key) && _key != UnityEngine.InputSystem.Key.None;
#else
                _valid = !string.IsNullOrEmpty(key) && Enum.TryParse(key, true, out _keyCode) && _keyCode != KeyCode.None;
#endif
            }
            if (!_valid)
                return false;
#if UNITY_UTILS_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            return keyboard != null && keyboard[_key].wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(_keyCode);
#else
            return false;
#endif
        }

        private bool PointerOverPanel()
        {
            Vector2 pointer;
#if UNITY_UTILS_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse == null)
                return false;
            pointer = mouse.position.ReadValue();
#elif ENABLE_LEGACY_INPUT_MANAGER
            pointer = Input.mousePosition;
#else
            return false;
#endif
            var root = launcher.PanelRoot;
            var canvas = root.GetComponentInParent<Canvas>();
            var cam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            return RectTransformUtility.RectangleContainsScreenPoint(root, pointer, cam);
        }
    }
}
