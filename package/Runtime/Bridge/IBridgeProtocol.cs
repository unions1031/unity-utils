// 상위 계층이 바꿔 끼우는 웹 통신 규격(페이지 스크립트, 받은 문자열 해석, 응답·이벤트 스크립트) 계약입니다.
using Newtonsoft.Json.Linq;

namespace UnityUtils.Bridge
{
    /// <summary>
    /// 웹 페이지와 주고받는 메시지 형식입니다(design.md 3.7). 기본은 3.2절 규격(<c>window.unityUtils</c>)입니다.
    /// 명령 등록·출처 검사·오류 처리는 <see cref="BridgeRouter"/>가 그대로 맡고, 규격은 문자열 형식만 정합니다.
    /// <para>기본 규격은 패키지 내부(가상 키보드 등)도 쓰므로 늘 켜져 있고, 바꿔 끼운 규격은 그 위에 더해집니다.
    /// 받은 문자열은 먼저 이 규격의 <see cref="Parse"/>에 주고, null이면 기본 규격으로 읽습니다.
    /// 그래서 이 규격은 자기 메시지를 알아볼 표시(앞붙임 글자나 고유 필드)를 두고, 기본 봉투(<c>{"id","name","payload"}</c>)에는 null을 돌려줘야 합니다.
    /// 길이 제한(<c>BridgeOptions.MaxMessageLength</c>)을 넘는 문자열은 읽지 않고 기본 규격으로 번호 없는 bad_request를 보냅니다.</para>
    /// <para>이 규격의 예외는 메시지 처리를 멈추지 않고 <c>WebViewBridge.ProtocolFailed</c>로 알립니다(Parse 예외는 이 규격의 bad_request).</para>
    /// </summary>
    public interface IBridgeProtocol
    {
        /// <summary>
        /// 페이지를 불러올 때마다 실행할 스크립트입니다(없으면 null). 웹뷰 어댑터가 기본 규격을 설치한 뒤 실행하지만
        /// 실행 순서가 보장되지 않는 웹뷰가 있으므로, <c>window.unityUtils</c>가 없으면 <c>unityutilsready</c> 이벤트를 기다려 시작합니다.
        /// 앱으로 보낼 때는 <c>window.unityUtils._post(문자열)</c>을 씁니다.
        /// </summary>
        string PageScript { get; }

        /// <summary>
        /// 페이지가 보낸 문자열을 요청으로 읽습니다. 이 규격의 메시지가 아니면(기본 봉투 포함) null을 돌려줍니다(기본 규격으로 넘어감).
        /// 이 규격의 메시지인데 형식이 틀렸으면 번호나 이름을 비운 요청을 돌려주면 오류 응답이 갑니다.
        /// </summary>
        BridgeRequest Parse(string message);

        /// <summary>응답을 페이지에서 실행할 스크립트로 만듭니다. 문자열은 스크립트 안에서 안전하게 이스케이프합니다. 응답을 보내지 않으려면 null이나 빈 글자를 돌려줍니다(실행하지 않음).</summary>
        string ResponseScript(BridgeResponse response);

        /// <summary>이벤트(이름은 검사가 끝난 값)를 페이지에서 실행할 스크립트로 만듭니다. null이나 빈 글자를 돌려주면 보내지 않습니다.</summary>
        string EventScript(string name, JToken payload);
    }
}
