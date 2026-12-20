// 웹 통신 규격이 받은 문자열에서 읽어 낸 요청(번호, 명령 이름, 값)입니다.
using Newtonsoft.Json.Linq;

namespace UnityUtils.Bridge
{
    /// <summary>
    /// <see cref="IBridgeProtocol.Parse"/>가 돌려주는 요청입니다. 번호가 없으면(null) 번호 없는 오류 응답,
    /// 이름이 규칙(영문·숫자·<c>._-</c>, 64자 이하)에 맞지 않으면 그 번호로 오류 응답을 보냅니다.
    /// </summary>
    public sealed class BridgeRequest
    {
        public BridgeRequest(string id, string name, JToken payload)
        {
            Id = id;
            Name = name;
            Payload = payload;
        }

        public string Id { get; }
        public string Name { get; }
        public JToken Payload { get; }
    }
}
