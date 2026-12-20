// 명령 처리 결과(성공 값 또는 오류 코드·문구)를 웹 통신 규격과 상관없이 담습니다.
using Newtonsoft.Json.Linq;

namespace UnityUtils.Bridge
{
    /// <summary>
    /// 명령 하나의 결과입니다. <see cref="IBridgeProtocol.ResponseScript"/>가 이것을 웹에 보낼 스크립트로 바꿉니다.
    /// 오류 코드는 bad_request·not_found·forbidden·unavailable·internal 또는 처리기가 던진 <see cref="BridgeException"/>의 코드입니다.
    /// </summary>
    public sealed class BridgeResponse
    {
        private BridgeResponse(string id, bool ok, JToken result, string errorCode, string errorMessage)
        {
            Id = id;
            Ok = ok;
            Result = result;
            ErrorCode = errorCode;
            ErrorMessage = errorMessage;
        }

        /// <summary>요청 번호입니다. 번호를 읽지 못한 요청의 오류면 null입니다.</summary>
        public string Id { get; }

        public bool Ok { get; }

        /// <summary>성공 값입니다. 처리기가 null을 돌려주면 JSON null입니다.</summary>
        public JToken Result { get; }

        public string ErrorCode { get; }

        /// <summary>웹에 보여도 되는 오류 문구입니다(예외 원문은 넣지 않음).</summary>
        public string ErrorMessage { get; }

        public static BridgeResponse Success(string id, JToken result) =>
            new BridgeResponse(id, true, result ?? JValue.CreateNull(), null, null);

        public static BridgeResponse Failure(string id, string code, string message) =>
            new BridgeResponse(id, false, null, code, message);
    }
}
