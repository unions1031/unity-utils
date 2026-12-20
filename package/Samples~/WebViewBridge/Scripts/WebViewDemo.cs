// 샘플: 웹 페이지가 큐브 색·글자를 바꾸고, Unity는 큐브 클릭 수를 이벤트로 보내고, Http로 받은 JSON을 웹에 돌려줌
using System.Diagnostics;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityUtils.Http;
using UnityUtils.WebView;

namespace UnityUtilsSamples.WebViewBridge
{
    public sealed class WebViewDemo : MonoBehaviour
    {
        [SerializeField] private WebViewPanel panel;
        [SerializeField] private LocalWebSite site;
        [SerializeField] private Renderer cube;
        [SerializeField] private TextMesh label;

        private int _clicks;

        private void Awake()
        {
            // 웹 페이지가 부르는 명령: unityUtils.call('이름', 값) → 여기서 돌려준 값이 Promise 결과가 됩니다.
            panel.Bridge.Register("demo.ready", call => new
            {
                platform = Application.platform.ToString(),
                backend = panel.BackendName,
            });

            panel.Bridge.Register("cube.setColor", call =>
            {
                if (ColorUtility.TryParseHtmlString((string)call.Payload?["hex"], out var color))
                    cube.material.color = color;
                return null;
            });

            panel.Bridge.Register("cube.setText", call =>
            {
                var text = (string)call.Payload?["text"] ?? "";
                label.text = text.Length > 40 ? text.Substring(0, 40) : text; // 웹에서 온 값은 길이를 다시 자릅니다.
                return null;
            });

            panel.Bridge.Register("info.fetch", async call =>
            {
                var url = site.UrlFor("/data.json");
                var watch = Stopwatch.StartNew();
                var response = await Http.GetAsync(url);
                return new
                {
                    status = response.StatusCode,
                    ms = watch.ElapsedMilliseconds,
                    url,
                    data = JToken.Parse(response.Text),
                };
            });
        }

        /// <summary>큐브를 누르면(ClickableCube 이벤트) 누른 횟수를 웹 페이지에 보냅니다.</summary>
        public void OnCubeClicked()
        {
            _clicks++;
            // 웹 페이지는 unityUtils.on('cube.clicked', handler)로 받습니다.
            panel.SendEvent("cube.clicked", new { count = _clicks });
        }
    }
}
