// 기본 웹 통신 규격(window.unityUtils, design.md 3.2)을 IBridgeProtocol로 감쌉니다.
using Newtonsoft.Json.Linq;
using UnityUtils.Bridge;

namespace UnityUtils.WebView
{
    /// <summary>
    /// 기본 규격입니다. 페이지 쪽 API(<see cref="WebScripts.Shim"/>)는 웹뷰 어댑터가 설치하므로 <see cref="PageScript"/>는 없습니다.
    /// </summary>
    public sealed class DefaultBridgeProtocol : IBridgeProtocol
    {
        public static readonly DefaultBridgeProtocol Instance = new DefaultBridgeProtocol();

        private DefaultBridgeProtocol()
        {
        }

        public string PageScript => null;

        public BridgeRequest Parse(string message) => BridgeJson.Parse(message);

        public string ResponseScript(BridgeResponse response) => WebScripts.Deliver(BridgeJson.Format(response));

        public string EventScript(string name, JToken payload) => WebScripts.Deliver(BridgeJson.FormatEvent(name, payload));
    }
}
