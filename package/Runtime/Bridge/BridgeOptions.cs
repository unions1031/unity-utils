// Bridge의 허용 출처와 공통 명령 설정을 담습니다.
using System;
using System.Collections.Generic;

namespace UnityUtils.Bridge
{
    public sealed class BridgeOptions
    {
        public IList<string> AllowedOrigins { get; set; } = new List<string>();
        public string Version { get; set; } = "0.1.0";
        public int MaxMessageLength { get; set; } = 1_048_576;
        public Action OnClose { get; set; }
        public Action<Uri> OpenExternal { get; set; }
    }
}
