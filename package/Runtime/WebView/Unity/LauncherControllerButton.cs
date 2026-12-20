// 컨트롤러 버튼(기본 오른손 주 버튼)으로 런처 패널을 열고 최소화하는 XR용 부품. 앱의 같은 버튼 입력은 가리지 않는다
using UnityEngine;
#if UNITY_UTILS_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace UnityUtils.WebView
{
    /// <summary>
    /// 컨트롤러 버튼을 누르면 <see cref="WebViewLauncher.Toggle"/>을 부릅니다. 기본은 오른손 주 버튼(Quest 컨트롤러의 A)입니다.
    /// 공용 프리팹에는 붙어 있지 않습니다. 쓰려면 늘 켜져 있는 런처 루트 오브젝트에 붙입니다(열고 닫을 때 꺼지는 자식에 붙이면 입력을 놓침).
    /// 자체 입력 동작을 따로 만들어 듣기만 하므로 앱이 같은 버튼에 건 입력은 그대로 동작합니다. Input System이 있어야 동작합니다.
    /// </summary>
    public sealed class LauncherControllerButton : MonoBehaviour
    {
        /// <summary>기본 바인딩: 오른손 컨트롤러의 주 버튼(용도 이름으로 찾음).</summary>
        public const string DefaultBinding = "<XRController>{RightHand}/{PrimaryButton}";

        [Tooltip("비우면 같은 오브젝트나 부모에서 찾습니다.")]
        [SerializeField] private WebViewLauncher launcher;
        [Tooltip("Input System 바인딩 경로. 비우면 쓰지 않습니다.")]
        [SerializeField] private string binding = DefaultBinding;

#if UNITY_UTILS_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
        private InputAction _action;
        private bool _pressed;
#endif

        /// <summary>바인딩 경로입니다. 켜져 있을 때 바꾸면 바로 다시 겁니다.</summary>
        public string Binding
        {
            get => binding;
            set
            {
                binding = value;
                if (isActiveAndEnabled)
                {
                    Unbind();
                    Bind();
                }
            }
        }

        private void Awake()
        {
            if (launcher == null)
                launcher = GetComponentInParent<WebViewLauncher>();
#if !(UNITY_UTILS_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM)
            Debug.LogWarning("[UnityUtils] LauncherControllerButton은 Input System이 켜진 프로젝트에서만 동작합니다.", this);
#endif
        }

        private void OnEnable() => Bind();

#if UNITY_UTILS_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
        // 입력 콜백 안에서 토글하면 구독자가 이 부품을 끌 때 처리 중인 입력 동작을 해제하게 되므로, 누름만 기록했다가 여기서 토글합니다.
        private void Update()
        {
            if (!_pressed)
                return;
            _pressed = false;
            if (launcher != null)
                launcher.Toggle();
        }
#endif

        private void OnDisable() => Unbind();

        private void Bind()
        {
#if UNITY_UTILS_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            if (string.IsNullOrEmpty(binding))
                return;
            _action = new InputAction("UnityUtils Launcher Toggle", InputActionType.Button, binding);
            _action.performed += OnPressed;
            _action.Enable();
#endif
        }

        private void Unbind()
        {
#if UNITY_UTILS_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            if (_action == null)
                return;
            _action.performed -= OnPressed;
            _action.Disable();
            _action.Dispose();
            _action = null;
            _pressed = false;
#endif
        }

#if UNITY_UTILS_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
        private void OnPressed(InputAction.CallbackContext context) => _pressed = true;
#endif
    }
}
