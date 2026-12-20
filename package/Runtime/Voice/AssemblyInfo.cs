// 시험 어셈블리(네이티브 구조체 배치·듣기 흐름 확인)와 Unity 컴포넌트 어셈블리에 내부 형식을 엽니다.
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("UnityUtils.Tests.Editor")]
[assembly: InternalsVisibleTo("UnityUtils.Pure.Tests")]
[assembly: InternalsVisibleTo("UnityUtils.Voice.Unity")]
