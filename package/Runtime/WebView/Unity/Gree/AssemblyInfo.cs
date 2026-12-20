// Apple(Mac·iOS) 어댑터가 시작 시 자기 등록만 하므로 IL2CPP 코드 줄이기에서 어셈블리째 지워지지 않게 하는 표시
using UnityEngine.Scripting;

// 장면·다른 코드가 이 어셈블리를 참조하지 않아도 링커가 처리해 RuntimeInitializeOnLoadMethod 등록을 남깁니다.
[assembly: AlwaysLinkAssembly]
