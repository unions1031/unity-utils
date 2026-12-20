// 등록된 처리기에 해석된 요청과 웹뷰 컨텍스트를 제공합니다.
using Newtonsoft.Json.Linq;

namespace UnityUtils.Bridge
{
    public sealed class BridgeCall
    {
        internal BridgeCall(string id, string name, JToken payload, BridgeContext context)
        {
            Id = id;
            Name = name;
            Payload = payload;
            Context = context;
        }

        public string Id { get; }
        public string Name { get; }
        public JToken Payload { get; }
        public BridgeContext Context { get; }

        public T PayloadAs<T>() => Payload == null ? default : Payload.ToObject<T>();
    }
}
