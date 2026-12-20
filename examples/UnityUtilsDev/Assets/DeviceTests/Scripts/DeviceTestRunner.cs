// 기기 확인용 실행기: WebViewPanel에 시험 화면을 띄워 Bridge 왕복·이벤트 순서·이동 막기·클릭 활성화·입력·Http를 확인하고 결과를 보여 줌
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityUtils.Http;
using UnityUtils.WebView;

namespace UnityUtils.DeviceTests
{
    /// <summary>
    /// WebViewPanel(주소 https://example.com/)이 페이지를 열면 본문을 시험 화면으로 바꿉니다. 공개 층을 그대로 거쳐 시험합니다.
    /// 출처가 실제 https 주소라 허용 목록 검사가 실제와 같게 동작하고, 기기에 로컬 서버가 필요 없습니다.
    /// 결과는 페이지, 상태 텍스트, 로그("[DeviceTest]")에 함께 남깁니다.
    /// </summary>
    public sealed class DeviceTestRunner : MonoBehaviour
    {
        private const string Url = "https://example.com/";

        [Tooltip("시험할 웹뷰 패널(주소는 https://example.com/)")]
        [SerializeField] private WebViewPanel panel;

        [Tooltip("패널을 여는 런처(비워도 됨). 패널이 열리면 '웹뷰 버튼 → 패널 열림'을 통과로 표시")]
        [SerializeField] private WebViewLauncher launcher;

        [Tooltip("결과를 보여 줄 텍스트(비워도 됨)")]
        [SerializeField] private Text statusText;

        [Tooltip("시작할 때 Http GET·POST도 확인")]
        [SerializeField] private bool runHttpCheck;

        [Tooltip("패널의 이동 막기를 켜고, 시험 화면이 다른 출처(이 앱의 로컬 웹 서버)로 이동했을 때 되돌아오는지 확인")]
        [SerializeField] private bool runNavigationCheck = true;

        // 한 프레임에 연달아 보낼 이벤트 수입니다. 웹뷰가 스크립트를 묶어 보내도 이 순서대로 도착해야 합니다.
        private const int SequenceCount = 20;
        private const float SequenceTimeoutSeconds = 10f;
        private const float NavigationTimeoutSeconds = 20f;
        // 이동 막기 시험에서 갈 다른 출처는 앱 안의 로컬 웹 서버입니다(인터넷 주소의 http는 엔진이 https로 바꿔 같은 출처가 될 수 있음).
        private LocalWebServer _otherOrigin;
        private const string ReturnedLog = "허용하지 않은 출처로 이동해";
        private const string StoppedLog = "허용하지 않은 출처로 계속 이동해";

        private bool _sequenceSent;
        private bool _navigationStarted;
        private bool _navigationReturned;

        // 확인 항목 → 결과(null이면 아직)
        private readonly Dictionary<string, string> _results = new Dictionary<string, string>();
        private readonly Dictionary<string, string> _labels = new Dictionary<string, string>();
        private readonly List<string> _order = new List<string>();

        /// <summary>확인 항목의 결과 문장입니다. 아직이면 null입니다(PlayMode 시험이 읽음).</summary>
        public string Result(string key) => _results.TryGetValue(key, out var r) ? r : null;

        private void Awake()
        {
            if (launcher != null)
            {
                Expect("launcher", "웹뷰 버튼 → 패널 열림");
                launcher.Opened.AddListener(() => Report("launcher", "통과"));
            }
            Expect("page", "페이지 로드·시험 화면");
            Expect("hello", "Bridge hello 왕복");
            Expect("events", "연달아 보낸 이벤트 " + SequenceCount + "개 순서");
            if (runNavigationCheck)
            {
                Expect("nav", "이동 막기(다른 출처 → 되돌아옴)");
                panel.RestrictNavigation = true;
            }
            Expect("click", "패널 클릭 → 사용자 활성화");
            Expect("typed", "텍스트 입력(Quest는 선택)");
            if (runHttpCheck)
            {
                Expect("get", "Http GET");
                Expect("post", "Http POST");
            }

            panel.Bridge.Register("report", call =>
            {
                var payload = call.Payload as JObject;
                var step = (string)payload?["step"];
                Report(step, (string)payload?["detail"]);
                if (step == "hello" && !_sequenceSent)
                    SendSequence();
                return null;
            });
            panel.Bridge.Register("sequence", call =>
            {
                var got = (call.Payload as JObject)?["got"] as JArray;
                var expected = new JArray();
                for (var i = 0; i < SequenceCount; i++)
                    expected.Add(i);
                Report("events", got != null && JToken.DeepEquals(got, expected)
                    ? "통과"
                    : "실패: 받은 순서 " + (got != null ? got.ToString(Formatting.None) : "없음"));
                StartNavigationCheck();
                return null;
            });
            panel.Bridge.Register("clicked", call =>
            {
                Report("click", call.Context.UserActivated ? "통과(활성화 true)" : "실패(활성화 false)");
                return new { activated = call.Context.UserActivated };
            });
            panel.Bridge.Register("typed", call =>
            {
                Report("typed", "통과: " + (string)(call.Payload as JObject)?["text"]);
                return null;
            });
            panel.PageLoaded.AddListener(OnPageLoaded);
        }

        private const float PageTimeoutSeconds = 30f;

        private IEnumerator Start()
        {
            // 패널의 Start(웹뷰 구성)가 끝난 뒤에 봅니다.
            yield return null;
            if (panel.View == null)
                Report("page", "실패: 이 환경(" + Application.platform + ")에서 쓸 웹뷰가 없음. 패널의 안내 문구를 보세요.");
            if (runHttpCheck)
                RunHttpCheck();
            if (panel.View == null)
                yield break;

            // "대기"로만 남지 않게, 오래 안 열리면 흔한 원인을 적습니다(나중에 열리면 통과로 바뀝니다).
            yield return new WaitForSecondsRealtime(PageTimeoutSeconds);
            if (Result("page") == null)
                Report("page", "실패: " + PageTimeoutSeconds + "초 안에 페이지가 열리지 않음(웹뷰 " + panel.BackendName +
                               "). 편집기라면 빌드 대상이 이 PC의 플랫폼(Windows)인지, 웹뷰 엔진 패키지가 설치됐는지 확인하세요.");
        }

        private void OnPageLoaded(string url)
        {
            // 주소를 알 수 없을 때 null을 주는 웹뷰 어댑터가 있습니다.
            if (string.IsNullOrEmpty(url) || !url.StartsWith("https://example.com", StringComparison.OrdinalIgnoreCase))
                return;
            panel.View.ExecuteScript(TestPageScript);
            Report("page", "통과: " + url);
            if (_navigationReturned && Result("nav") == null)
                Report("nav", "통과(되돌아옴)");
        }

        // 같은 프레임에 이벤트를 연달아 보냅니다. 페이지는 받은 번호를 모아 sequence로 돌려줍니다.
        private void SendSequence()
        {
            _sequenceSent = true;
            for (var i = 0; i < SequenceCount; i++)
                panel.SendEvent("seq", new { n = i, total = SequenceCount });
            StartCoroutine(Timeout("events", SequenceTimeoutSeconds, "실패: " + SequenceTimeoutSeconds + "초 안에 이벤트를 모두 받지 못함"));
        }

        // 시험 화면을 다른 출처로 보내고, 패널이 되돌린 뒤 시험 화면이 다시 열리면 통과입니다.
        // 패널은 되돌릴 때 경고 로그만 남기므로 그 로그로 되돌림을 압니다.
        private IEnumerator CheckNavigation()
        {
            _navigationStarted = true;
            Application.logMessageReceived += OnLog;
            try
            {
                _otherOrigin = new LocalWebServer();
                _otherOrigin.Add("/", "<!doctype html><meta charset='utf-8'><p>다른 출처(이동 막기 시험)</p>", "text/html; charset=utf-8");
                _otherOrigin.Start();
                panel.View.ExecuteScript("location.href=" + JsonConvert.SerializeObject(_otherOrigin.UrlFor("/")) + ";");
                var end = Time.realtimeSinceStartup + NavigationTimeoutSeconds;
                while (Result("nav") == null && Time.realtimeSinceStartup < end)
                    yield return null;
                if (Result("nav") == null)
                    Report("nav", _navigationReturned
                        ? "실패: 되돌렸지만 시험 화면이 다시 열리지 않음"
                        : "실패: " + NavigationTimeoutSeconds + "초 안에 되돌리지 않음(다른 출처로 이동하지 않았을 수 있음)");
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                _otherOrigin?.Dispose();
                _otherOrigin = null;
            }
        }

        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (message.Contains(StoppedLog))
                Report("nav", "실패: 되돌린 뒤에도 다시 벗어나 페이지를 내림");
            else if (message.Contains(ReturnedLog))
                _navigationReturned = true;
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
            _otherOrigin?.Dispose();
        }

        private IEnumerator Timeout(string key, float seconds, string detail)
        {
            yield return new WaitForSecondsRealtime(seconds);
            if (Result(key) == null)
            {
                Report(key, detail);
                // 이벤트 확인이 시간 초과로 끝나도 이동 막기 확인은 이어서 합니다(안 그러면 그 항목이 계속 대기로 남음).
                if (key == "events")
                    StartNavigationCheck();
            }
        }

        private void StartNavigationCheck()
        {
            if (runNavigationCheck && !_navigationStarted)
                StartCoroutine(CheckNavigation());
        }

        private async void RunHttpCheck()
        {
            try
            {
                var get = await Http.Http.GetAsync(Url);
                Report("get", get.IsSuccess && get.Text.Contains("Example Domain") ? "통과(" + get.StatusCode + ")" : "실패(" + get.StatusCode + ")");
            }
            catch (Exception e)
            {
                Report("get", "실패: " + e.GetType().Name);
            }
            try
            {
                // example.com은 POST를 받지 않아도 응답 코드를 돌려줍니다. 응답이 오면 전송 경로는 통과로 봅니다.
                var post = await Http.Http.PostJsonAsync(Url, "{\"hello\":1}");
                Report("post", "통과(응답 " + post.StatusCode + ")");
            }
            catch (Exception e)
            {
                Report("post", "실패: " + e.GetType().Name);
            }
        }

        private void Expect(string key, string label)
        {
            _order.Add(key);
            _results[key] = null;
            _labels[key] = label;
        }

        private void Report(string key, string detail)
        {
            if (key == null || !_results.ContainsKey(key))
                return;
            _results[key] = detail;
            Debug.Log("[DeviceTest] " + _labels[key] + ": " + detail);
            panel.SendEvent("status", new { label = _labels[key], detail });
            Refresh();
        }

        private void Refresh()
        {
            var text = new StringBuilder("UnityUtils 기기 시험\n");
            foreach (var key in _order)
                text.Append(_labels[key]).Append(": ").Append(_results[key] ?? "대기").Append('\n');
            if (statusText != null)
                statusText.text = text.ToString();
        }

        // 본문을 시험 화면으로 바꾸고 hello를 자동으로 한 번 부릅니다. 버튼은 손(레이·마우스)으로 누릅니다.
        private static readonly string TestPageScript =
            "(function(){var html=" + JsonConvert.SerializeObject(@"
<style>
body{margin:0;padding:24px;font-family:sans-serif;font-size:28px;background:#f4f4f4}
button{display:block;width:100%;height:160px;margin:12px 0;font-size:40px}
input{width:100%;font-size:36px;padding:12px;box-sizing:border-box}
#log{font-size:24px;white-space:pre-wrap;margin-top:16px}
</style>
<h2>UnityUtils 기기 시험</h2>
<button id='click'>여기를 눌러 주세요(클릭 시험)</button>
<input id='text' placeholder='여기에 글자를 입력하고 Enter'>
<div id='log'></div>") + @";
document.body.innerHTML=html;
var log=function(s){document.getElementById('log').textContent+=s+'\n';};
unityUtils.on('status',function(p){log(p.label+': '+p.detail);});
var seq=[];
unityUtils.on('seq',function(p){seq.push(p.n);if(seq.length===p.total){unityUtils.call('sequence',{got:seq});}});
document.getElementById('click').addEventListener('click',function(){
  unityUtils.call('clicked',{}).then(function(r){log('클릭 응답: activated='+r.activated);});
});
document.getElementById('text').addEventListener('keydown',function(e){
  if(e.key==='Enter'){unityUtils.call('typed',{text:e.target.value});}
});
unityUtils.call('hello').then(function(r){
  unityUtils.call('report',{step:'hello',detail:'통과(version '+r.version+')'});
},function(e){log('hello 실패: '+e.message);});
})();";
    }
}
