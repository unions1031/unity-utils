// 처리기가 의도한 사용자용 오류 코드와 메시지를 전달합니다.
using System;

namespace UnityUtils.Bridge
{
    public class BridgeException : Exception
    {
        public BridgeException(string code, string message) : base(message)
        {
            Code = code;
        }

        public string Code { get; }
    }
}
