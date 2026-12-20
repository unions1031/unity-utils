// 런처의 커서 관리 초기화(RuntimeInitializeOnLoadMethod)가 IL2CPP 코드 줄이기에서 지워지지 않게 이 어셈블리를 늘 처리하게 하는 표시
using UnityEngine.Scripting;

// 장면이 이 어셈블리를 참조하지 않는 빌드에서도 링커가 처리해 RuntimeInitializeOnLoadMethod를 남깁니다.
[assembly: AlwaysLinkAssembly]
