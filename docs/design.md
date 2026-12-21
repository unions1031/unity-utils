# 설계 문서

PC VR, PC 데스크톱, Quest에서 같은 코드로 웹뷰, 웹↔Unity 명령 통로, HTTP, 기기 안 음성 인식·합성을 쓰게 하는 Unity 패키지입니다. 패키지 이름은 `com.unions1031.unity-utils`입니다(2026-12-13 확정). 네임스페이스 `UnityUtils.*`와 공개 함수 이름은 가칭이며 공개 전에 확정합니다.

## 1. 목표와 범위

| 대상 | 실행 환경 | 웹뷰 표시 | 입력 |
| --- | --- | --- | --- |
| PC VR | Windows + OpenXR 헤드셋(Link 등) | 월드 공간 패널 | 컨트롤러 레이 |
| PC 데스크톱 | Windows, VR 없음 | 화면 위 2D 창 | 마우스·키보드 |
| Quest | Android(Quest 단독 실행) + OpenXR | 월드 공간 패널 | 컨트롤러 레이 |
| Mac·iOS(2026-12-09 추가, 화면 패널만) | macOS 편집기·앱, iOS 앱 | 화면 위 2D 창(웹뷰를 덮음) | 마우스·키보드, 터치 |

| 모듈 | 하는 일 | 상태 |
| --- | --- | --- |
| Http | GET·POST·PUT·PATCH·DELETE(JSON, 폼, 바이트), 헤더·시간 제한·취소, async/await, ApiClient | 완료, Unity EditMode 검증 |
| Bridge | 웹 페이지와 Unity 사이 명령 통로 하나. 공통 명령 + 등록으로 확장 | 순수 C# 완료, Unity EditMode 검증 |
| WebView | 플랫폼별 웹뷰를 같은 인터페이스로 감싼 어댑터 | 공통·UWB 완료(편집기 실동작 확인), TLab 기기 미확인, WKWebView는 Mac 편집기 실동작 확인(Mac 앱·iOS 미확인) |
| Voice | 버튼으로 음성 인식(STT)·합성(TTS), 기기 안에서 처리 | Mac 편집기 실동작 확인, Quest APK 빌드, Windows 미확인 |

앱 개발자는 API를 직접 조립하지 않고 컴포넌트·프리팹(3.5절)을 장면에 놓고 주소만 넣어 씁니다. 샘플(`Samples~`)은 그 컴포넌트 위에 만든 데모 장면 2개(데스크톱, XR 공용)이고, README에 설치부터 첫 화면까지의 순서를 둡니다. 음성 샘플은 Voice와 함께 만듭니다.

이번 범위가 아닌 것: 영어 STT(2차), Mac·iOS의 월드 공간 패널, iOS 음성, Unreal판.

이 패키지에는 특정 서비스의 주소, 인증, 규약을 넣지 않습니다.

## 2. 정해 둔 기준

| 항목 | 기준 |
| --- | --- |
| Unity | 6000.0 LTS(6000.0.85f1에서 개발) |
| XR | OpenXR |
| 렌더 파이프라인 | 샘플은 기본 머티리얼만 써서 Built-in·URP 모두에서 보이게. 런타임 코드는 파이프라인과 무관 |
| JSON | `com.unity.nuget.newtonsoft-json`(Json.NET 13). dotnet 시험은 NuGet Newtonsoft.Json 13 |
| 패키지 구성 | 패키지 하나, `Runtime/<모듈>` 폴더마다 asmdef. 기능 추가도 같은 패키지에 |
| 순수 C#과 Unity 분리 | Unity API를 쓰는 파일은 `Runtime/<모듈>/Unity/`에. 나머지는 netstandard2.1 + C# 9로 dotnet에서 빌드·시험 |
| 테스트 | `package/Tests/Editor`에 NUnit 3. 같은 소스를 dotnet test와 Unity Test Framework에서 실행 |
| 스레드 | Unity API를 부르는 공개 함수는 메인 스레드에서 호출. 라이브러리 안에서 ConfigureAwait(false)를 쓰지 않음 |
| 로그 | 라이브러리는 URL 쿼리, 헤더 값, 토큰을 로그·예외 메시지에 남기지 않음 |

## 3. 모듈 설계

### 3.1 Http (구현됨)

- `HttpService(IHttpTransport)`가 URL·헤더 검증, 시간 제한, 취소를 맡고, 전송은 `IHttpTransport`가 맡습니다.
- Unity에서는 `UnityWebRequestTransport`를 쓰고, 정적 진입점 `Http.GetAsync / PostJsonAsync / PostFormAsync / PostAsync / PutJsonAsync / PatchJsonAsync / DeleteAsync`를 둡니다. 메서드는 GET·POST·PUT·PATCH·DELETE입니다.
- 2xx가 아니어도 예외 없이 응답을 돌려줍니다. 예외는 시간 초과, 네트워크, `EnsureSuccess()`일 때만 납니다.
- 리다이렉트는 기본으로 따라가지 않습니다(`MaxRedirects = 0`). 인증 헤더가 다른 호스트로 넘어가는 것을 막기 위해서입니다.
- Unity에서 확인함: `redirectLimit = 0`이면 3xx 코드가 그대로 돌아오고, 1 이상이면 따라갑니다.
- `ApiClient(HttpService, 기본 주소)`: 상대 경로를 기본 주소에 `/` 하나로 이어 붙이고(쿼리 보존, `//`·`\`·`scheme:`로 시작하는 경로 거절), 공통 헤더(`SetDefaultHeader`·`RemoveDefaultHeader`)에 요청별 헤더를 덮어 보내며, 시간 제한(`Timeout`)·취소를 넘깁니다. 메서드별 `SendAsync`(바이트)·`SendJsonAsync`·`SendFormAsync`와 `GetAsync`·`PostJsonAsync`·`PutJsonAsync`·`PatchJsonAsync`·`DeleteAsync`·`PostFormAsync`를 둡니다. 리다이렉트는 따라가지 않습니다.
- 응답은 `IResponseInterpreter.Interpret(HttpResponse) → ApiResult`(`IsSuccess`, `ErrorCode`, `ErrorMessage`, `Data`, `Response`)로 해석합니다. 기본 해석기는 2xx 여부만 정합니다. Http 모듈은 JSON 라이브러리에 의존하지 않으므로 본문 역직렬화는 해석기가 맡습니다.
- 인스펙터 설정은 `ApiClientSettings`(기본 주소, 시간 제한, 공통 헤더 목록 → `Client`)입니다.

### 3.2 Bridge (구현됨, 오류 코드: bad_request·not_found·forbidden·unavailable·internal)

웹 페이지와 Unity 사이의 통로는 하나만 두고, 명령 이름으로 처리기를 찾아 부릅니다.

- **메시지 형식(초안)**
  - 웹 → Unity 요청: `{"id": "1", "name": "hello", "payload": {...}}`
  - Unity → 웹 응답: `{"id": "1", "ok": true, "result": {...}}` 또는 `{"id": "1", "ok": false, "error": {"code": "...", "message": "..."}}`
  - Unity → 웹 이벤트: `{"event": "이름", "payload": {...}}`
- **등록**: `Bridge.Register(name, handler)` → 해제용 핸들(IDisposable)을 돌려줍니다.
  - 예약된 공통 명령 이름과 이미 등록된 이름은 거절합니다.
  - 처리기는 메인 스레드에서 실행합니다.
  - 처리기 예외는 오류 응답으로 바꾸고, 예외 메시지 원문은 웹에 보내지 않습니다.
- **공통 명령**: `close`(웹뷰 닫기), `hello`(연결 확인, 버전 반환), `openExternal`(외부 브라우저 열기. https만, 사용자 클릭으로 시작된 요청만).
- **출처 검사**: 허용한 출처(스킴+호스트+포트) 목록에 있는 페이지의 메시지만 받습니다. 목록이 비어 있으면 아무것도 받지 않습니다.
- **분리**: 메시지 해석·등록·응답 생성은 순수 C#(`Runtime/Bridge`)이고, 웹뷰와 연결하는 부분은 WebView 모듈의 어댑터가 맡습니다.
- 확장 예: 앱이 음성 듣기 시작 같은 명령을 이름으로 등록해서 웹 페이지에서 STT를 부르게 합니다.
- **규격 바꿔 끼우기(구현됨)**: `IBridgeProtocol`(Bridge 모듈)이 페이지 스크립트(`PageScript`), 받은 문자열 읽기(`Parse` → `BridgeRequest`), 응답·이벤트 스크립트(`ResponseScript(BridgeResponse)`, `EventScript`)를 정합니다. 기본은 위 형식을 감싼 `DefaultBridgeProtocol`(WebView 모듈)입니다. `WebViewPanel.Protocol`로 바꿔 끼우면 받은 문자열을 먼저 그 규격으로 읽고, null이면 기본 규격으로 읽습니다(가상 키보드가 기본 규격을 쓰므로 늘 켜 둠). 응답은 요청을 읽은 규격으로, 이벤트는 바꿔 끼운 규격으로 보냅니다. 출처 검사·이름 규칙·오류 코드는 라우터(`BridgeRouter.DispatchAsync`)가, 길이 제한은 읽기 전 문자열 입구(`WebViewBridge`, `BridgeRouter.HandleAsync`)가 규격과 상관없이 맡습니다(넘으면 기본 규격으로 번호 없는 bad_request). 바꿔 끼운 규격은 자기 메시지를 알아볼 표시를 두고 기본 봉투에는 null을 돌려줘야 합니다. 규격의 예외는 `WebViewBridge.ProtocolFailed`로 알리고 패널이 로그로 남깁니다. 페이지 스크립트는 shim의 `window.unityUtils._post(문자열)`로 앱에 보냅니다.

### 3.3 WebView

같은 인터페이스 `IWebView`로 플랫폼별 웹뷰를 감쌉니다. 어댑터는 기존 코드를 옮기지 않고 각 라이브러리의 공개 문서만 보고 새로 작성합니다.

- **IWebView(순수 C#)**: `Open(url)`, `Show()`, `Hide()`, `Close()`, `ExecuteScript(js)`, `CurrentUrl`, `IsVisible`, `Activation`(사용자 입력 기록), 이벤트 `MessageReceived(문자열)`, `PageLoaded(주소)`, `Closed`.
- **WebViewBridge(순수 C#)**: 웹뷰와 `BridgeRouter`를 잇습니다.
  - 메시지를 받은 순간의 `CurrentUrl`을 출처로, 그 순간의 `Activation.IsActive`를 `UserActivated`로 씁니다. 두 라이브러리 모두 메시지에 출처를 주지 않아서입니다.
  - 처리는 생성할 때 잡은 메인 스레드 문맥(SynchronizationContext)에서 합니다. 다른 스레드에서 메시지가 오면 메인 스레드로 넘깁니다.
  - 응답과 이벤트는 `ExecuteScript`로 페이지의 `window.unityUtils._receive(문자열)`를 불러 전달합니다.
- **UserActivation**: 어댑터가 실제 클릭·키 입력 때 `Notify()`를 부르고, 그 뒤 1초 안의 메시지만 사용자 활성화로 봅니다. 웹 페이지가 이 값을 바꿀 수 없습니다.
- **웹 쪽 스크립트(shim)**: 어댑터가 페이지 로드가 끝날 때마다 넣습니다. 페이지는 `window.unityUtils.call(name, payload)`(Promise), `on(event, handler)`를 씁니다. 실제 전송 함수는 어댑터가 정합니다. 설치되면 `unityutilsready` 이벤트를 냅니다.
- **어댑터와 라이브러리 API(공개 문서 기준)**
  - PC VR·데스크톱: UnityWebBrowser(UWB, CEF, MIT). Windows 전용, IL2CPP 불가. 웹→Unity는 JS 메서드(`uwb.ExecuteJsMethod`, `RegisterJsMethod<string>`), Unity→웹은 `ExecuteJs`. 현재 주소는 `OnUrlChanged`로 추적. 이벤트는 메인 스레드에서 옵니다. PC VR은 월드 공간 패널 + 레이 입력, 데스크톱은 화면 위 2D 창.
  - Quest: TLabWebView(Android WebView, MIT). 웹→Unity는 `window.tlab.unitySendMessage(오브젝트, 메서드, 문자열)`, Unity→웹은 `EvaluateJS`, 현재 주소는 `GetUrl()`, 입력은 `TouchEvent`. 편집기에서는 그려지지 않습니다.
  - Mac·iOS: unity-webview(gree, WKWebView, zlib). 웹뷰를 패널의 화면 사각형 위에 덮는 방식이라 화면 패널만 지원합니다(월드 공간 패널은 안내만). 웹→Unity는 `Unity.call(문자열)`, Unity→웹은 `EvaluateJS`, 현재 주소는 최상위 페이지의 로드 완료 알림으로만 확정하고(주소를 열기 시작하면 비움), 메시지를 보낸 프레임의 출처는 알 수 없어 다른 출처 iframe을 가려내지 못합니다(README 11절). 어댑터가 매 프레임 패널 사각형(순수 C# `OverlayLayout`이 여백 계산)과 보임 여부를 맞춥니다. iOS는 터치가 네이티브 뷰로 가서 Unity가 누름을 알 수 없으므로, 페이지가 메시지 앞에 `navigator.userActivation.isActive`를 한 글자로 붙여 보내고 어댑터가 그것으로 `UserActivation`을 기록합니다(페이지가 꾸밀 수 있는 값이라 iOS에서는 아래 "웹 페이지가 이 값을 바꿀 수 없습니다"가 성립하지 않음).
- **배포**: 세 라이브러리는 패키지에 넣지 않습니다. 설치 안내와 어댑터 코드만 둡니다. package.json에는 Git 의존성을 넣을 수 없어서입니다. 어댑터는 해당 라이브러리가 설치됐을 때만 컴파일되게(asmdef versionDefines) 합니다.
- **입력**: VR에서는 컨트롤러 레이가 패널에 닿은 지점을 웹뷰 좌표로 바꿔 클릭·스크롤을 전달합니다.
  - UWB 기본 입력(WebBrowserUIBasic·Full)은 마우스 커서 위치를 읽으므로 데스크톱에서만 씁니다. VR은 `UwbPointerInput`이 UWB 마우스 처리를 끄고 UI 포인터 이벤트(XR UI 입력 모듈)로 보냅니다.
  - TLab은 자체 BrowserInputListener가 포인터 이벤트를 터치로 바꿉니다.
  - 어느 경우든 화면에 `PointerActivation`(또는 UwbPointerInput)이 누를 때 사용자 활성화를 기록합니다.
- 설치와 장면 구성은 `docs/webview-setup.md`를 봅니다.
- 재배포 제한이 있는 유료 웹뷰는 쓰지 않습니다.

### 3.4 Voice

- **STT**: Zipformer 한국어 스트리밍 모델(sherpa-onnx). 버튼을 누르는 동안 듣고, 중간·최종 결과를 이벤트로 줍니다. 한 번 누름에 최종 결과는 하나입니다.
- **TTS**: Supertonic 3(int8, 5스텝). 문장 단위로 나눠 합성하고 차례대로 재생합니다. 원 저장소가 아카이브 상태라 `IVoiceProvider` 뒤에 두어 다른 TTS로 바꿀 수 있게 합니다. 음색은 기본 0번(F1, voice.bin의 0~4가 F1~F5, 5~9가 M1~M5)이고, 합성 난수 seed를 `SherpaVoiceOptions.Seed`(기본 42, 다른 엔진 구현과 같은 값)로 고정해 같은 문장은 늘 같은 소리를 냅니다(2026-12-11). 음수면 매번 무작위입니다.
- **마이크**: 권한 없음(Android RECORD_AUDIO), 장치 없음, 시작 실패(`MicrophoneFailed`, 2026-12-15 추가. 장치는 있는데 녹음을 시작하지 못함)를 구분한 오류를 돌려줍니다. 샘플레이트(2026-12-15, 다른 엔진 구현과 같은 방향): Android(Quest)는 장치 샘플레이트 48 kHz로 받아 순수 C# `FilteredResampler`(Hann 창 sinc, 차단 7.5 kHz, 영점 16, 48 kHz에서 103탭)로 16 kHz를 만들어 인식기·끝점 감지에 넘깁니다. 6.5 kHz까지 평탄하고 9 kHz 이상은 -56 dB 아래로 깎여(시험으로 고정) 높은 소리가 말소리 대역으로 접히지 않습니다. 다른 플랫폼은 예전처럼 16 kHz를 요청하고 받은 그대로 넘깁니다(장치가 16 kHz를 못 받으면 sherpa 변환기). 권한 결과 기다리기(2026-12-15, 다른 엔진 구현과 같은 규칙): Android에서 권한이 없고 막히지 않았으면 `BeginListening`이 권한 창을 띄우고 결과를 기다립니다(`OnDeviceVoice.IsAwaitingPermission`). 음성 엔진 듣기는 권한이 정해진 뒤에야 시작하고 그동안 상태는 Ready입니다. 허용이면 그때 듣고, 거절이나 결과 제한 시간(요청 뒤 2초, 일시 정지·초점 없는 동안은 세지 않고 돌아온 뒤 1초 유예)이면 `MicrophonePermissionDenied`입니다. 기다리는 중 `EndListening`·`Cancel`·꺼짐·권한 창 때문이 아닌 일시 정지는 기다리기를 그만두고(일시 정지는 상태가 Ready 그대로라 구독자가 알 수 있게 `MicrophonePermissionDenied`를 냄), 다시 `BeginListening`·`Speak`는 `Busy`입니다. 규칙은 순수 C# `PermissionWait`와 세션 앞 판단을 모은 내부 `VoiceListenFlow`에 있습니다(dotnet 시험). 듣는 중 녹음이 멈추면(장치 빠짐) `IAudioInput.Read`가 음수를 돌려주고 세션이 듣기를 멈추며 `MicrophoneNotFound`를 냅니다. 메인 스레드가 고리 버퍼 길이(2초)보다 오래 멈췄으면 섞인 소리를 버리고 그때부터 읽습니다. 데스크톱은 OS 설정으로 막힌 마이크를 권한 없음과 구분하지 못합니다(무음이 들어옴). Android에서 거절 직후 시스템이 다시 물을 수 없다고 하면(`shouldShowRequestPermissionRationale` 거짓) 그 실행 동안 권한 요청을 보내지 않습니다(`MicrophonePermission.IsBlocked`, 2026-12-11 다른 엔진 구현과 같은 규칙). 막힌 상태에서 누를 때마다 권한 화면이 잠깐 떴다 닫히며 앱이 일시 정지되는 것을 막으려는 것입니다. 권한 창을 실제로 요청한 시각을 적어 두고, 요청 뒤 2초 안이면 `MicrophonePermission.RequestedRecently`가 참입니다(2026-12-15, 다른 엔진 구현과 같은 기준). 권한 창 때문의 일시정지에서 패널을 접지 않는 판단 등에 상위 계층이 씁니다. 판단 시각은 한 프레임 안에서 처음 읽은 시각 하나라(`FrameClock`), 같은 일시정지 알림을 받은 컴포넌트들이 2초 경계에서도 같은 답을 얻습니다.
- **끝점 감지**: Silero VAD v4(sherpa-onnx 내장 API). 말을 감지한 뒤 `EndSilenceSeconds`(기본 2초) 조용하면 버튼을 누르고 있어도 최종 결과를 냅니다. 인스펙터에서 끄면 인식기 끝점 규칙(말 뒤 무음)을 씁니다. 자동 종료 시간(2026-12-11, 다른 엔진 구현과 같은 값): 말을 시작하지 않은 채 `NoSpeechSeconds`(기본 30초)가 지나면 빈 최종 결과로 끝나고, 말을 시작한 뒤 `MaxSpeechSeconds`(기본 60초)가 지나면 끝납니다. 최대 발화는 듣기 시작이 아니라 말 시작(VAD가 말소리를 처음 잡거나 첫 인식 글자가 나온 위치)부터 잽니다. 규칙은 순수 C# `ListenLimits`에 있고, 인식기 자체 상한(규칙 3)은 둘을 더한 90초입니다.
- **런타임(2026-12-02 결정)**: sherpa-onnx **v2.0.3** 공식 공유 바이너리(espeak-ng 없는 v2.0 이후판)를 그대로 쓰고, C# 쪽은 이 패키지 안의 얇은 순수 C# 9 P/Invoke 래퍼(`Runtime/Voice/Native`)로 부릅니다. 공식 C# 바인딩·NuGet DLL은 쓰지 않습니다(C# 10 문법, 경로 ANSI 마샬링, IL2CPP 콜백 제약). 구조체 문자열은 UTF-8 `IntPtr`, 네이티브 콜백은 쓰지 않습니다. 불러올 때 sherpa-onnx 2.0.3·ONNX Runtime 1.28.2가 아니면 `RuntimeMissing`입니다.
- **배포**: 네이티브 라이브러리와 모델은 패키지에 넣지 않고 GitHub Release의 팩(zip)으로 받습니다(`docs/voice-release.md`). 팩은 런타임 팩(osx-arm64·win-x64·android-arm64)과 모델 팩(`voice-model-ko`, 약 266MB)입니다.
  - 팩 루트의 `manifest.json`에 파일 목록, 크기, SHA-256, 라이선스를 둡니다.
  - 에디터 메뉴 `UnityUtils/Voice/팩 설치(zip 파일)`·`팩 받기(주소)`는 임시 폴더에 풀어 전체 SHA-256을 확인한 뒤에만 설치하고 플러그인 설정을 맞춥니다. 런타임은 `Assets/UnityUtilsVoice/Plugins/<플랫폼>`, 모델은 `Assets/StreamingAssets/UnityUtilsVoice/<팩>`.
  - 불러오기 전 확인: 데스크톱은 초기화마다 크기와 SHA-256 전체. Android는 APK 안 팩을 persistentDataPath로 복사할 때 전체 확인하고 표식을 남기며, 이후 실행은 매니페스트 비교와 크기만 봅니다(Quest에서 수백 MB를 매번 해시하지 않으려고. 사용자 확인 중).
  - 팩 기본 주소는 코드에 넣지 않습니다(공개 전 결정).
- **스레드**: 엔진 호출은 전용 작업 스레드 하나에서 하고, 결과와 이벤트는 컴포넌트 Update(메인 스레드)에서 냅니다.
- **듣기·말하기 겹침**: 말하는 중 `BeginListening`은 재생을 멈추고 듣습니다. 듣거나 말하는 중 `Speak`는 `Busy`입니다(대기열 없음). `PlaybackFinished`는 끝까지 재생했을 때만, `Cancel`과 끼어들기로 멈추면 내지 않습니다(사용자 확인 중).
- **초점 잃음(2026-12-15, 다른 엔진 구현과 같은 동작)**: 선택 값 `EndListeningOnFocusLoss`(기본 꺼짐)를 켜면 듣는 중 `OnApplicationFocus(false)`에서 `EndListening`을 불러 그때까지의 말을 최종 결과로 남깁니다. Quest 시스템 메뉴는 앱을 일시 정지하지 않고 초점만 가져가 마이크가 메뉴에서 한 말까지 받기 때문입니다. 권한 창을 요청한 직후(2초 안)이고 그 요청 뒤 초점을 잃었다 돌아온 적이 없으면 권한 창 때문으로 보고 무시합니다(`PermissionRequestGate.IgnoresFocusLoss`, 요청 뒤 초점을 잃기 전에 온 초점 알림은 세지 않음). 말하기와 패널은 건드리지 않습니다.
- **공개 이름**: 다른 엔진 구현과 낱말을 맞춥니다. `InitializeVoice`, `BeginListening`, `EndListening`, `Speak(text)`, `Cancel`, `IsReady`, 이벤트 `Initialized`·`PartialTranscript`·`FinalTranscript`·`Error`·`PlaybackFinished`. 여기에 `State`와 상태 변화 이벤트 `StateChanged`를 더했습니다(공개 함수가 할 일을 마친 뒤나 프레임 처리 끝에 마지막 상태만 한 번 냄. 웹에 상태를 알리는 상위 계층이 매 프레임 읽지 않아도 됨). 오류는 예외가 아니라 `Error` 이벤트(`VoiceErrorCode`)로 알립니다.
- **기본 구현**: `OnDeviceVoice`(MonoBehaviour). `Start`에서 초기화하고(`InitializeOnStart`, 기본 켬), 초기화 때 Android 마이크 권한 창을 띄웁니다(`RequestPermissionOnInitialize`, 기본 켬. 끄면 듣기를 시작할 때만 띄움, 2026-12-15). 순수 C# `VoiceSession`이 상태 기계이고, 엔진(`ISpeechRecognizerEngine`, `ISpeechSynthesizerEngine`)과 입출력(`IAudioInput`, `IAudioOutput`)을 바꿔 끼웁니다.
- **확인 범위**: Mac 편집기(osx-arm64)에서 실제 STT·VAD·TTS(dotnet·EditMode·PlayMode). Windows는 확인 불가(PC 없음). Quest는 시험 APK 빌드까지, 기기 실행은 사용자 확인.

### 3.5 가져다 쓰는 층(컴포넌트·프리팹)

- **WebViewPanel**(`Runtime/WebView/Unity`): 장면에 놓고 주소만 넣으면 데스크톱·PC VR·Quest에서 같은 방식으로 뜨는 웹뷰 패널입니다.
  - 인스펙터: 주소, 허용 출처(비우면 주소의 출처), 모드(화면 2D / 월드 공간), 처음에 열기.
  - 웹뷰 라이브러리는 실행할 때 고릅니다(Windows → UWB, Android → TLab). 각 어댑터 어셈블리가 시작할 때 생성기를 등록하고, 패널은 꺼진 자식 오브젝트에 라이브러리 컴포넌트를 모두 구성한 뒤 켭니다. 그래서 프리팹에는 라이브러리 컴포넌트가 없고, 라이브러리가 없는 프로젝트에서도 빠진 스크립트가 생기지 않습니다. 생성기가 없으면 패널에 안내 문구를 띄웁니다.
  - 안에서 `BridgeRouter`와 `WebViewBridge`를 만듭니다. 앱은 `panel.Bridge.Register(...)`(Awake부터 가능), `panel.SendEvent(...)`, `Open`·`Show`·`Hide`·`Close`, UnityEvent(페이지 로드, 닫힘)를 씁니다. 페이지가 준비되기 전 이벤트는 버립니다.
- **프리팹**: `WebView Panel (Screen)`, `WebView Panel (World)`. 패널까지만 책임지고 XR 리그·입력 모듈·레이는 앱(또는 샘플)이 둡니다. XRI가 있으면 월드 패널에 TrackedDeviceGraphicRaycaster를 붙입니다.
- **LocalWebServer**: 앱에 넣은 웹 파일(TextAsset)을 `http://127.0.0.1:임의 포트`로 내보내는 작은 서버입니다. file:// 페이지는 Bridge가 받지 않으므로(출처가 http·https만), 오프라인 웹 UI를 넣는 앱과 샘플이 같은 방식을 씁니다.
  - 루프백에만 열고 GET·HEAD만 받습니다. 파일 시스템을 읽지 않고 등록한 경로만 내보내 경로 조작이 통하지 않습니다.
  - Android는 평문 http를 막으므로 127.0.0.1·localhost만 허용하는 네트워크 보안 설정이 필요합니다(샘플에 포함, README에 안내).

### 3.6 런처 동작(2026-11-23 결정)

- 데스크톱: 오른쪽 아래 버튼 또는 **T 키**로 열기·최소화를 오갑니다. 웹뷰에 글자를 입력하는 중에는 키를 무시합니다. 패널 높이는 `min(680, 화면 높이 − 48)`이고 가장 작게는 120입니다. 패널의 × 버튼은 두지 않습니다.
- 데스크톱 버튼 끌어 옮기기(2026-12-15 추가, 다른 엔진 구현과 같은 규칙. 2026-12-21부터 기본은 꺼짐이고 `ScreenLauncherDraggable`을 켠 앱에서만 동작합니다. 라이브러리는 버튼을 옮겨야 하는 콘텐츠인지 알 수 없어 앱이 정합니다): 자리는 버튼이 화면 오른쪽·아래 끝에서 떨어진 간격(`ScreenLauncherGap`, 캔버스 단위)으로 기억하고 기본은 장면에 놓인 자리(28, 28)입니다. 버튼에 붙는 `LauncherDragHandle`이 왼쪽 버튼 끌기를 받아 런처에 넘깁니다. 클릭과 끌기는 UI 입력 모듈의 끌기 기준 거리로 갈리고(기준 안에서 떼면 클릭), 끈 뒤에 떼는 것은 클릭으로 치지 않습니다. 모듈은 뗄 때 뗌·클릭·끌기 끝 순서로 같은 프레임에 보내므로, 부품이 뗌에서 남긴 프레임 표시로 런처가 그 클릭을 무시합니다. 누른 다음 프레임에 기준 넘게 옮기며 뗀 경우는 모듈이 끌기 시작 없이 클릭을 보내는데, 부품이 뗌에서 거리를 다시 보고 뗀 자리로 옮기며 클릭을 막습니다(이 경우 앱이 같은 버튼에 따로 건 클릭 처리는 막지 못함). 끌던 포인터를 뗄 때는 뗀 자리를 마지막으로 반영합니다. 누름 하나의 판정은 순수 C# `LauncherDragGesture`에 있습니다. 가장 최근 누름 하나만 받고 새 누름은 앞 누름을 대신하므로, 모듈이 뗌 없이 포인터를 버린 뒤에도 다음 클릭·끌기가 되고, 버튼이 숨으며 버린 누름의 늦은 뗌은 무시합니다. 지금 누름을 제자리에서 뗀 것만 클릭으로 받아, 버린 누름이나 앞서 누른 포인터의 뗌에 딸려 온 클릭으로는 패널을 열지 않습니다(같은 프레임 표시로 가림). 부품이 받은 적 없는 누름(끌기를 꺼 둔 동안 누름)의 클릭은 그대로 둡니다. 누름·이동·뗌이 한 번의 입력 처리에 합쳐진 경우는 모듈이 누른 자리를 따로 주지 않아 클릭으로 처리됩니다. 끌기를 끄면(`ScreenLauncherDraggable`) 부품도 꺼집니다. 캔버스 배율은 화면 크기 맞춤(폭·높이 섞기, 넓히기, 줄이기)은 캔버스가 그려지는 화면 크기로 직접 계산하고, 그 밖과 배율 컴포넌트가 꺼진 경우는 설정·실제 배율을 씁니다. 누른 자리 기준으로 `누를 때 간격 ∓ 화면 이동 ÷ 캔버스 배율`을 구해 가둔 값을 기억합니다. 놓을 때마다 버튼을 화면 안(0 ~ 화면 − 버튼)으로 가두되 기억한 값은 창 크기로 바꾸지 않아, 창을 줄였다 키우면 둔 자리로 돌아갑니다. 패널은 버튼이 옮겨진 만큼 따라가되 가까운 쪽 여백 28 ~ (화면 − 패널 − 먼 쪽 여백, 가로 28·세로 20) 안에 두고, 화면이 패널과 여백보다 작으면 그 축은 기본 자리입니다. 패널 크기 규칙은 그대로입니다. 최소화·단축키 여닫기 뒤에도 자리를 지키고, 끄는 도중 버튼이 숨으면 끌기를 끝냅니다. 기억은 실행 중에만 합니다. 버튼과 패널이 오른쪽 아래 기준점이 아니면(장면에서 바꿔 쓴 경우) 자리를 건드리지 않고 끌기도 붙이지 않습니다. XR 런처는 바뀌지 않습니다. 계산은 순수 C# `ScreenLauncherLayout`에 있습니다.
- 시야 밖 판정 읽기(2026-12-15 추가): `IsPanelOutOfView`는 불러오기 버튼이 뜨는 조건(열림 + 멈춤 + 패널 가운데가 시선에서 `showAngle` 밖)을 지금 머리 자세로 돌려줍니다. 다른 엔진 구현은 마이크 권한 창에서 허용하고 돌아왔을 때 패널이 시야 밖이면 한 번 다시 둡니다. 이 패키지는 런처(WebView)와 음성 권한(Voice)이 서로 모르는 모듈이라 그 연결은 상위 계층이 하고, 패키지는 판정(`IsPanelOutOfView`)과 재배치(`Recenter`)만 내줍니다.
- 선택 값(2026-12-07 추가): `minimizeOnPause`(앱이 뒤로 가면 최소화), `manageDesktopCursor`(데스크톱 패널이 열린 동안 커서를 보이고 잠금을 풀었다가 최소화·닫을 때 앱이 쓰던 값으로 돌림). 둘 다 기본 꺼짐입니다.
- 컨트롤러 버튼(2026-12-07 추가, 분석 보고서 Q-5): `LauncherControllerButton`이 Input System 바인딩(기본 `<XRController>{RightHand}/{PrimaryButton}`)을 눌렀을 때 `Toggle`합니다. 떼어낼 수 있는 부품이고 공용 프리팹에는 붙이지 않습니다(앱이 같은 버튼을 쓰면 겹치므로 상위 계층 프리팹이 붙임). 자기 InputAction을 따로 만들어 앱의 입력을 가리지 않습니다.
- HMD 닫기 버튼: 패널 위쪽 가운데에 따로 붙는 부품(`PanelCloseButton`)입니다. 패널이 열려 있을 때만 켜지고, 누르면 최소화합니다. 지워도 패널과 런처는 그대로 동작합니다.
- HMD 패널 높이: 열 때와 불러올 때 모두 좌우 방향만 따르고 눈높이(0°)에 엽니다. 시선의 위아래는 따르지 않습니다.
- 불러오기: 열린 패널이 시야에서 크게 벗어나면 시야 가장자리에 버튼이 나타나고, 누르면 패널을 시선 앞으로 옮깁니다. 값은 다른 엔진 구현과 같게 합니다.
- 떠나면 최소화(2026-12-11 추가, 다른 엔진 구현과 같은 규칙): 열린 XR 패널이 머리에서 `panelLeaveDistance`(기본 3m, 0이면 끔)보다 멀어지면(3차원 거리, 같은 값은 안쪽) 저절로 `Minimize`합니다. 걸어서 떠나면 패널이 그 자리에 남고 불러오기 버튼만 보이던 것을 막으려는 것입니다. 열리는·불러오는 중에는 보지 않고, 최소화한 뒤 다시 열면 새 자리 기준으로 잽니다. 데스크톱은 해당 없습니다. 규칙은 순수 C# `PanelLeave`에 있습니다.
- 가상 키보드(XR): 웹 입력칸 포커스를 페이지 스크립트가 Bridge로 알리면 패널 아래 앞쪽에 뜹니다. 한글 두벌식 조합은 Unity에서 하고, 결과는 페이지 스크립트가 입력칸에 써 넣습니다(PC VR·Quest 같은 경로). 웹뷰 라이브러리가 스크립트 실행 순서를 보장하지 않아 편집 명령에 번호를 붙여 순서대로 적용합니다. 입력칸 값은 Unity로 보내지 않습니다. 떼어낼 수 있는 부품입니다. 시스템 키보드를 쓰는 선택 부품 `SystemWebKeyboard`는 같은 페이지 스크립트와 포커스 알림을 쓰고, 키보드가 알려 주는 글자 전체를 이전 값과 견주어(순수 C# `KeyboardEdits`) 편집 명령으로 바꿉니다. Android에서만 동작하며 그때는 가상 키보드를 지웁니다.
- HMD 런처 자리(2026-12-04 결정, 다른 엔진 구현과 같은 규칙): 화각 비율 방식입니다. 설정 각도(오른쪽 24°, 아래 22°)는 기준 화각(Quest 3 가운데 시점, 추정값 left −56.7°, right 56.7°, up 46.2°, down −57.75°)에서의 각도로 보고, 축마다 `tan(현재) = tan(설정) / tan(기준 끝) × tan(현재 끝)`으로 가로·세로를 따로 맞춥니다(오른쪽은 right, 왼쪽은 left, 위는 up, 아래는 down 끝). 런처 방향은 yaw 다음 pitch로 돌린 것이라 화면의 세로 좌표는 tan(pitch)/cos(yaw)여서, yaw가 바뀌면 세로 화면 비율이 조금 달라집니다(기본값과 좁은 화각 시험값에서 아래 끝 대비 27.9% → 26.6%). 두 엔진이 합의한 것은 축별 각도 공식입니다. 현재 화각은 XR 카메라의 눈별 투영 행렬(렌더용 화각)에서 읽어 가운데 시점으로 합칩니다(좌우 끝은 바깥 눈, 위아래는 두 눈 중 좁은 쪽). 못 읽거나, 투시 투영이 아니거나(XR 준비 전의 단위 행렬), 한쪽 눈이라도 비정상이면 설정 각도 그대로입니다. 따라오기 조건도 바뀐 yaw를 씁니다. 늦게 따라오기 방식, 크기·거리, 패널 여는 방향, 불러오기 버튼 자리는 바꾸지 않습니다. 계산은 순수 C# `LauncherFov`에 있습니다.
- 패널 상태는 `Closed`·`Minimized`·`Open` 세 가지이고, 런처는 `Open`·`Minimize`·`Recenter`·`Close`·`Toggle`을 가집니다. `Minimize`는 웹 세션을 유지한 채 숨기고, `Close`는 웹 페이지를 빈 페이지로 바꿔 세션을 끝냅니다(런처는 남고, 다시 열면 주소를 새로 불러옴). 다른 엔진 구현의 같은 동사와 뜻을 맞춘 것입니다.
- 안 읽음 표시(2026-12-09 추가, 다른 엔진 구현과 같은 동작): 상위 계층이 웹의 새 내용 신호에서 `MarkUnread()`를 부르면 프레임 끝 상태로 판정해, 접힘이면 런처, 열렸지만 시야 밖(패널 가운데가 시선에서 불러오기 버튼 `showAngle` 50° 밖)이거나 움직이는 중이면 불러오기 버튼의 그림을 안 읽음 그림으로 바꿉니다. 보고 있는 동안·닫힌 동안 온 것은 버립니다. 열린 패널이 시야 안에 멈추면(데스크톱은 열리면), `Close`, 새 주소 열기(`WebViewPanel.Open`)에서 지웁니다. 한 번 커지는 효과는 없고(사용자 결정), 평소 그림이 없으면 그림을 바꾸지 않습니다. 새 주소는 `WebViewPanel.Open`으로 열어야 지워집니다(`View.Open` 직접 호출은 해당 없음). 불러오기 버튼은 켜져 있는 동안만 런처에 각도를 알리고, 런처가 두 버튼 그림을 같은 프레임에 맞춥니다. 런처가 꺼질 때 남은 도착은 그때 상태로 판정합니다. 규칙은 순수 C# `UnreadBadge`에 있습니다. 메시지 이름은 패키지에 두지 않습니다.

- 다른 엔진 구현의 2026-12 배치(선택 값, 2026-12-07 추가): 공용 프리팹 기본은 위 동작 그대로 두고 상위 계층 프리팹이 고릅니다(분석 보고서 Q-1·Q-2·Q-4 결정).
  - 런처 시야 고정(`LauncherFollow.ViewLocked`): 매 프레임 머리 회전 기준 (화각 비율을 적용한) 런처 각도·거리에 바로 두고, 머리 위쪽을 따라 화면 기준 수평입니다. 패널은 머리의 수평 방향 기준으로 엽니다.
  - 패널 끝 맞춤(`alignPanelToLauncher`): 패널 여는 좌우 각도 = 런처 yaw + atan(보이는 폭/2 ÷ 런처 거리) − atan(패널 폭/2 ÷ 패널 거리). 보이는 폭은 그림 폭 × 보이는 비율(글자 버튼이면 폭 전체)입니다. 15cm·62.5% 그림, 0.8m, 24°면 24 + 3.35 − 12.80 ≈ 14.55°입니다. 런처가 왼쪽(음수 yaw)이면 왼쪽 끝끼리 맞춥니다.
  - 불러오기 런처 쪽 가운데(`RecallPlacement.LauncherSideCenter`): 위아래 0°, 버튼 바깥 끝을 런처의 보이는 바깥 끝에 맞춘 yaw(같은 식, 버튼 폭 13.2cm·0.8m)에 머리 회전 기준으로 바로 두고, 화면 기준 수평, 화살표 없음. 다른 엔진 시험값(런처 15cm·62.5%, 0.8m, yaw 17.293319°)에서 버튼 가운데 yaw 15.930438°가 나오는 것을 시험으로 고정했습니다.
  - 그림 자리: XR 런처(`launcherImage`, 높이는 그림 비율, 보이는 비율 `launcherVisibleRatio`), 데스크톱 런처(`screenLauncherImage`, `screenLauncherSize`), 불러오기 버튼(`image`). 그림이 있으면 글자를 숨기고 둥근 모서리 대신 그림을 씁니다. 그림 자체는 상위 계층 것이라 패키지에 넣지 않습니다.
  - 데스크톱 그림의 투명 여백(2026-12-21 추가, `screenLauncherImageInset`): 그림자·빛 번짐이 버튼 둘레에 든 그림은 그림 사각형이 보이는 버튼보다 큽니다. 여백 값을 넣으면 간격(`ScreenLauncherGap`)과 화면 안 가둠을 보이는 부분으로 계산하고 그림 사각형은 여백만큼 바깥에 둡니다(화면 밖으로 나갈 수 있음). 누르는 영역은 이미지의 `raycastPadding`에 여백을 더해 줄입니다(장면에서 넣어 둔 값은 유지, 둥근 버튼이면 원을 둘러싼 사각형이 눌림). 그림이 버튼 사각형을 꽉 채운다고 보므로 그림과 버튼 크기의 비율이 다르면 맞지 않습니다. 계산은 순수 C# `ScreenLauncherLayout.ClampInset`·`VisibleSize`에 있고(런처가 그대로 부름), 다른 엔진 구현이 원을 화면 끝에서 28에 두는 것과 같은 자리가 됩니다. 글자 버튼과 XR 런처에는 쓰지 않습니다.

### 3.7 상위 계층이 끼우는 자리

이 패키지 위에 특정 서비스용 계층을 얹었을 때 그 계층이 코드를 고치지 않고 끼울 수 있게 아래 자리를 둡니다. 이 패키지 자체는 웹뷰를 켜고, STT·TTS를 따로 쓰고, HTTP를 보내는 데까지만 책임집니다. 서비스 규약(웹 메시지 형식, 헤더 이름, 실행값 키, 진입 판정)은 상위 계층이 채웁니다.

실행값(명령줄, 커스텀 스킴 URL)을 받는 자리는 두지 않습니다(2026-12-04 결정). 실제 서비스의 모바일 실행값이 퍼센트 인코딩 없는 JSON을 쿼리에 그대로 싣기 때문에 일반적인 쿼리 쪼개기로는 값이 깨지고, 그 서비스 전용 규칙이 필요합니다. 공용에 남는 것은 엔진 API 한 줄(`Environment.GetCommandLineArgs`, `Application.absoluteURL`·`Application.deepLinkActivated`)뿐이라 받기부터 해석까지 상위 계층이 맡습니다.

| 자리 | 모양(초안) | 이 패키지의 기본값 |
| --- | --- | --- |
| 웹 통신 규격 | `IBridgeProtocol`(구현됨, 3.2절): 웹에 넣는 스크립트, 받은 문자열 해석, 응답·이벤트 스크립트 만들기. `WebViewPanel.Protocol`로 바꿔 끼움 | `DefaultBridgeProtocol`(3.2절 규격, `window.unityUtils`) |
| 패널 호스트 | `IPanelHost`(구현됨): `Open`·`Minimize`·`Recenter`·`Close`·`Toggle`, `State`·`IsOpen`, `StateChanged`. 열기 전 확인 `OpenCheck`(false면 열지 않고 `OpenRefused`에 이유). 안 읽음 `MarkUnread`·`HasUnread`(3.6절, 2026-12-09 추가로 하위 호환이 깨지는 변경. 직접 구현한 호스트는 두 멤버를 더해야 함). `WebViewLauncher`가 구현 | 3.6절 동작, 확인 없음(늘 엶) |
| 음성 제공자 | `IVoiceProvider`(구현됨): 3.4절 공개 이름 + `State`·`StateChanged` | `OnDeviceVoice`(sherpa-onnx) |
| API 클라이언트 | `ApiClient`(구현됨, 3.1절): 기본 주소와 경로 결합(`/` 중복 제거), 공통 헤더, GET·POST·PUT·PATCH·DELETE, JSON·폼·바이트, 공통 응답 해석 자리(`IResponseInterpreter`), 시간 제한·취소. `ApiClient.Interpreter`로 바꿔 끼움 | `DefaultResponseInterpreter`(2xx 여부만, 본문은 그대로) |
| 설정 | 패널·런처·API 클라이언트의 인스펙터 값까지만. 서비스 설정 에셋은 상위 계층 소유 | - |

### 3.8 샘플 장면

웹뷰, 통신, 음성을 하나씩 확인하는 장면을 둡니다. 각 장면에는 상위 계층을 흉내 낸 시험용 컴포넌트를 하나 두고, 인스펙터에 값을 넣으면 편집기 Play에서 바로 확인되게 합니다.

- 웹뷰: 런처 프리팹 + 세로 패널(608×928)에 맞춘 시험 페이지.
- 통신: 버튼으로 샘플 전용 로컬 에코 서버를 띄우고 GET·POST·PUT·PATCH·DELETE를 보내 결과를 봅니다. 에코 서버는 샘플 코드이고 패키지 런타임과 섞지 않습니다. 보내는 쪽은 패키지의 `ApiClient`를 씁니다.
- 음성: 버튼으로 STT(중간·최종 결과 표시)와 TTS(문장 입력 → 재생).

## 4. 라이선스

| 대상 | 라이선스 | 지킬 것 |
| --- | --- | --- |
| 이 패키지 코드 | MIT | LICENSE 유지 |
| Zipformer 한국어 모델 | Apache-2.0 | 라이선스 사본, KsponSpeech(NIA) 출처 표기 |
| Supertonic 3 모델 | OpenRAIL-M | 사용 제한 조항을 사용자에게 전달, AI 생성 음성 표시. 모델을 MIT로 소개하지 않음 |
| Silero VAD v4 | MIT | 고지 |
| sherpa-onnx v2.0.3 공유 라이브러리 | Apache-2.0 | 런타임 팩에 라이선스 사본 |
| ONNX Runtime 1.28.2 | MIT | 런타임 팩에 라이선스·ThirdPartyNotices 사본 |
| UWB, TLabWebView | MIT | 패키지에 넣지 않고 설치 안내 |
| espeak-ng | GPL-3.0 | 포함된 빌드를 쓰지 않음 |

고지는 `package/THIRD_PARTY_NOTICES.md` 한 곳에 모읍니다. 법률 검토를 거친 내용은 아닙니다.

## 5. 진행 순서

뼈대 → Http → Bridge → WebView → 가져다 쓰는 층(컴포넌트·프리팹, 3.5절) → 샘플·README → Voice(+음성 샘플) → 마무리 문서. 앱 개발자가 받아 쓸 수 있는 층을 Voice보다 먼저 만듭니다(사용자 결정, 2026-11-17). 모듈마다 테스트를 통과시키고 커밋합니다.
