// UWB 기본 입력 처리기를 감싸, 한글 조합을 끝낸 Enter가 마지막 글자보다 먼저 페이지에 가지 않게 하는 입력 처리기
using UnityEngine;
using VoltstroStudios.UnityWebBrowser.Input;
using VoltstroStudios.UnityWebBrowser.Shared;

namespace UnityUtils.WebView.Uwb
{
    /// <summary>
    /// UWB는 프레임마다 누른 글쇠, 뗀 글쇠, 글자를 이 차례로 읽어 한 묶음으로 보내고, 엔진은 글쇠를 먼저 처리합니다.
    /// 누른 글쇠를 읽을 때 셋을 함께 읽어 <see cref="TextBeforeKeys{TKey}"/>로 차례를 정하고, 나머지 둘은 정한 것을 돌려줍니다.
    /// </summary>
    internal sealed class UwbInputHandler : WebBrowserInputHandler
    {
        private readonly TextBeforeKeys<WindowsKey> _order = new TextBeforeKeys<WindowsKey>(EndsText);
        private WebBrowserInputHandler _inner;
        private KeyFrame<WindowsKey> _frame = new KeyFrame<WindowsKey>(null, null, null);

        public static UwbInputHandler Wrap(WebBrowserInputHandler inner)
        {
            var handler = CreateInstance<UwbInputHandler>();
            handler.hideFlags = HideFlags.HideAndDontSave;
            handler._inner = inner;
            return handler;
        }

        private static bool EndsText(WindowsKey key)
        {
            switch (key)
            {
                case WindowsKey.Return:
                case WindowsKey.Tab:
                case WindowsKey.Escape:
                case WindowsKey.Back:
                case WindowsKey.Delete:
                case WindowsKey.Left:
                case WindowsKey.Right:
                case WindowsKey.Up:
                case WindowsKey.Down:
                case WindowsKey.Home:
                case WindowsKey.End:
                case WindowsKey.PageUp:
                case WindowsKey.PageDown:
                    return true;
                default:
                    return false;
            }
        }

        public override WindowsKey[] GetDownKeys()
        {
            _frame = _order.Next(_inner.GetDownKeys(), _inner.GetUpKeys(), _inner.GetFrameInputBuffer());
            return _frame.Down;
        }

        public override WindowsKey[] GetUpKeys() => _frame.Up;

        public override string GetFrameInputBuffer() => _frame.Text;

        public override float GetScroll() => _inner.GetScroll();

        public override Vector2 GetCursorPos() => _inner.GetCursorPos();

        public override void OnStart()
        {
            _order.Clear();
            _inner.OnStart();
        }

        public override void OnStop()
        {
            _order.Clear();
            _inner.OnStop();
        }

        public override void EnableIme(Vector2 location) => _inner.EnableIme(location);

        public override void DisableIme() => _inner.DisableIme();
    }
}
