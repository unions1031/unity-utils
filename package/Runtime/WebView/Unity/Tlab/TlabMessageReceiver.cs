// TLab의 unitySendMessage를 받아 TlabWebView로 넘기는 숨은 수신 오브젝트
using UnityEngine;

namespace UnityUtils.WebView.Tlab
{
    /// <summary>TLab의 unitySendMessage를 받는 숨은 오브젝트입니다. TlabWebView가 만들고 지웁니다.</summary>
    [AddComponentMenu("")]
    public sealed class TlabMessageReceiver : MonoBehaviour
    {
        internal TlabWebView Owner;

        private void Update()
        {
            if (Owner != null)
                Owner.Tick();
        }

        // TLab 네이티브 쪽이 SendMessage로 부릅니다.
        public void OnUnityUtilsMessage(string message)
        {
            if (Owner != null)
                Owner.Receive(message);
        }
    }
}
