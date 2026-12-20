// 기본 웹 통신 규격(design.md 3.2)의 JSON 봉투를 읽고 만듭니다.
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace UnityUtils.Bridge
{
    /// <summary>
    /// 기본 규격의 JSON 형식입니다. 요청 <c>{"id","name","payload"}</c>, 응답 <c>{"id","ok","result"|"error"}</c>,
    /// 이벤트 <c>{"event","payload"}</c>. 다른 규격이 같은 봉투를 쓰면 가져다 씁니다.
    /// </summary>
    public static class BridgeJson
    {
        /// <summary>요청을 읽습니다. JSON 객체가 아니면 null, 번호가 문자열·숫자가 아니면 번호 null, 이름이 문자열이 아니면 이름 null입니다.</summary>
        public static BridgeRequest Parse(string json)
        {
            if (json == null)
                return null;
            JObject request;
            try
            {
                request = JObject.Parse(json);
            }
            catch (JsonException)
            {
                return null;
            }

            var idToken = request["id"];
            string id = null;
            if (idToken != null && (idToken.Type == JTokenType.String || idToken.Type == JTokenType.Integer || idToken.Type == JTokenType.Float))
                id = idToken.Type == JTokenType.String ? idToken.Value<string>() : idToken.ToString(Formatting.None);
            var nameToken = request["name"];
            var name = nameToken?.Type == JTokenType.String ? nameToken.Value<string>() : null;
            return new BridgeRequest(id, name, request["payload"]);
        }

        public static string Format(BridgeResponse response)
        {
            var json = new JObject
            {
                ["id"] = response.Id == null ? JValue.CreateNull() : new JValue(response.Id),
                ["ok"] = response.Ok,
            };
            if (response.Ok)
                json["result"] = response.Result ?? JValue.CreateNull();
            else
                json["error"] = new JObject { ["code"] = response.ErrorCode, ["message"] = response.ErrorMessage };
            return json.ToString(Formatting.None);
        }

        public static string FormatEvent(string name, JToken payload) => new JObject
        {
            ["event"] = name,
            ["payload"] = payload ?? JValue.CreateNull()
        }.ToString(Formatting.None);

        /// <summary>처리기가 돌려준 값을 JSON 값으로 바꿉니다(null은 JSON null).</summary>
        public static JToken ToToken(object value) =>
            value == null ? JValue.CreateNull() : value as JToken ?? JToken.FromObject(value);
    }
}
