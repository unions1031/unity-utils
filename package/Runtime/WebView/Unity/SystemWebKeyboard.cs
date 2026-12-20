// 웹 입력칸에 포커스가 가면 기기의 시스템 키보드(Quest 키보드 오버레이 등)를 띄워 친 글자를 입력칸에 써 넣는 선택 부품
using System;
using System.Collections;
using UnityEngine;
using UnityUtils.Bridge;

namespace UnityUtils.WebView
{
    /// <summary>
    /// <see cref="WebKeyboard"/> 대신 기기의 시스템 키보드를 쓰는 선택 부품입니다. <see cref="WebViewLauncher"/> 아래 아무 오브젝트에 붙입니다.
    /// 시스템 키보드를 쓸 수 있는 기기(Android)에서만 동작하고, 그때는 같은 런처의 WebKeyboard를 끕니다. 그 밖에서는 아무것도 하지 않습니다.
    /// Quest에서는 앱 매니페스트에 <c>oculus.software.overlay_keyboard</c> 기능이 있어야 키보드가 앱 위에 뜹니다(README 참고).
    /// 입력칸에 이미 있던 값은 읽지 않고, 키보드를 연 뒤 친 글자만 커서 자리에 넣습니다.
    /// </summary>
    [AddComponentMenu("UnityUtils/System Web Keyboard")]
    public sealed class SystemWebKeyboard : MonoBehaviour
    {
        [Tooltip("비우면 부모에서 찾습니다.")]
        [SerializeField] private WebViewLauncher launcher;

        private WebViewPanel _panel;
        private IDisposable _registration;
        private TouchScreenKeyboard _keyboard;
        private string _sent = string.Empty;
        private string _kind;
        private int _seq;

        /// <summary>이 기기에서 시스템 키보드를 쓸 수 있으면 true입니다.</summary>
        public static bool IsSupported => Application.platform == RuntimePlatform.Android && TouchScreenKeyboard.isSupported;

        private IEnumerator Start()
        {
            if (launcher == null)
                launcher = GetComponentInParent<WebViewLauncher>(true);
            _panel = launcher != null ? launcher.Panel : null;
            if (_panel == null || !IsSupported)
            {
                enabled = false;
                yield break;
            }

            // 두 키보드가 같은 포커스 알림 명령을 쓰므로, 가상 키보드를 지우고 그 등록이 풀린 다음 프레임에 등록합니다.
            foreach (var keyboard in launcher.GetComponentsInChildren<WebKeyboard>(true))
            {
                // 같은 오브젝트에 붙였으면 이 부품까지 지워지지 않게 컴포넌트만 지웁니다.
                if (keyboard.gameObject == gameObject)
                    Destroy(keyboard);
                else
                    Destroy(keyboard.gameObject);
            }
            yield return null;
            if (_panel == null)
                yield break;
            _registration = _panel.Bridge.Register(KeyboardScripts.FocusCommand, OnFocus);
            _panel.PageLoaded.AddListener(OnPageLoaded);
            if (_panel.IsPageReady)
                OnPageLoaded(null);
        }

        private void OnDestroy()
        {
            _registration?.Dispose();
            if (_panel != null)
                _panel.PageLoaded.RemoveListener(OnPageLoaded);
            Close();
        }

        // 꺼지면 Update가 돌지 않아 키보드가 떠 있는 채 남습니다.
        private void OnDisable() => Close();

        private void OnPageLoaded(string url)
        {
            Close();
            _seq = 0; // 새 페이지의 대기열은 1번부터 받습니다.
            _panel.View?.ExecuteScript(KeyboardScripts.Install);
        }

        private object OnFocus(BridgeCall call)
        {
            WebKeyboard.FocusPayload focus;
            try
            {
                focus = call.PayloadAs<WebKeyboard.FocusPayload>();
            }
            catch (Exception)
            {
                throw new BridgeException("bad_request", "잘못된 요청입니다.");
            }

            var open = focus != null && focus.open && isActiveAndEnabled && launcher.State == PanelState.Open;
            if (!open)
            {
                Close();
                return null;
            }

            // 페이지는 누를 때와 포커스가 갈 때, 커서를 옮기거나 길이 제한에 걸릴 때도 같은 알림을 다시 보냅니다.
            // 같은 종류의 키보드가 이미 떠 있으면 닫았다 다시 열지 않고, 친 글자만 비워 지금 커서 자리부터 다시 받습니다.
            if (_keyboard != null && _keyboard.active && _kind == focus.kind)
            {
                _keyboard.text = string.Empty;
                _sent = string.Empty;
                return null;
            }

            Close();
            _kind = focus.kind;
            _keyboard = TouchScreenKeyboard.Open(string.Empty, TouchScreenKeyboardType.Default, false,
                focus.kind == "multiline", focus.kind == "password");
            return null;
        }

        private void Update()
        {
            if (_keyboard == null)
                return;
            // 패널을 접거나 닫으면 키보드도 내립니다.
            if (launcher.State != PanelState.Open)
            {
                Close();
                return;
            }
            var text = _keyboard.text ?? string.Empty;
            if (KeyboardEdits.Diff(_sent, text, out var deleteBefore, out var insert))
            {
                _sent = text;
                Run(KeyboardScripts.Edit(++_seq, deleteBefore, insert));
            }

            switch (_keyboard.status)
            {
                case TouchScreenKeyboard.Status.Done:
                    // 여러 줄 칸의 줄바꿈은 글자로 이미 들어갔습니다. 한 줄 칸만 Enter(폼 제출)를 보냅니다.
                    if (_kind != "multiline")
                        Run(KeyboardScripts.Enter(++_seq));
                    Run(KeyboardScripts.Blur(++_seq));
                    Forget();
                    break;
                case TouchScreenKeyboard.Status.Canceled:
                case TouchScreenKeyboard.Status.LostFocus:
                    Run(KeyboardScripts.Blur(++_seq));
                    Forget();
                    break;
            }
        }

        private void Run(string script)
        {
            if (_panel != null && _panel.IsPageReady)
                _panel.View?.ExecuteScript(script);
        }

        private void Close()
        {
            if (_keyboard != null)
                _keyboard.active = false;
            Forget();
        }

        private void Forget()
        {
            _keyboard = null;
            _sent = string.Empty;
        }
    }
}
