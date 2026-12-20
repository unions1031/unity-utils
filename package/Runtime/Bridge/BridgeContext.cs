// 웹뷰 어댑터가 확인한 요청 출처와 사용자 활성화 상태를 전달합니다.
namespace UnityUtils.Bridge
{
    public readonly struct BridgeContext
    {
        public BridgeContext(string origin, bool userActivated)
        {
            Origin = origin;
            UserActivated = userActivated;
        }

        public string Origin { get; }
        public bool UserActivated { get; }
    }
}
