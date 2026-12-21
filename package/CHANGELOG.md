# 바뀐 내용

이 패키지의 버전별 변경 사항입니다. 버전은 [유의적 버전](https://semver.org/lang/ko/)을 따르고, git 태그는 `v<버전>`입니다.

## [0.4.0] - 2026-12-21

### 추가

- `WebViewLauncher.ScreenLauncherImageInset`(인스펙터 **Screen Launcher Image Inset**). 데스크톱 런처 그림의 가장자리에서 보이는 버튼까지의 투명 여백(캔버스 단위)입니다. 그림자나 빛 번짐이 버튼 둘레에 든 그림에 넣으면, 버튼 자리(`ScreenLauncherGap`)와 화면 안 가둠을 보이는 부분으로 잡고 여백은 클릭과 끌기를 받지 않습니다(누르는 영역은 여백을 뺀 사각형). 그림과 `ScreenLauncherSize`의 가로세로 비율이 같을 때를 기준으로 합니다. 기본은 0이고, 넣지 않으면 동작은 예전과 같습니다.

## [0.3.1] - 2026-12-21

코드는 0.3.0과 같고 안내만 바뀌었습니다.

### 문서

- 음성 팩을 GitHub Release `voice-packs-2026.12.02`에 올리고, `docs/voice-setup.md` 1절에 zip마다 받기 링크·크기·SHA-256을 적었습니다.
- 합성 모델(Supertonic 3, OpenRAIL-M)을 넣어 배포하는 앱이 할 일(AI 음성 표시, 약관에 사용 제한, 라이선스 사본, 표시 유지)과 금지 용도 13가지를 `docs/voice-setup.md` 7절에 정리했습니다.
- 저장소가 공개되어 비공개 저장소용 설치 안내를 뺐습니다.

## [0.3.0] - 2026-12-21

### 바뀜

- `WebViewLauncher.ScreenLauncherDraggable`의 기본값이 꺼짐으로 바뀌었습니다. 데스크톱 런처 버튼은 기본으로 오른쪽 아래에 고정이고 클릭만 받습니다. 버튼을 옮길 수 있어야 하는 앱(예를 들어 웹용 PC 콘텐츠)은 인스펙터의 **Screen Launcher Draggable**이나 코드로 켭니다. 켰을 때의 동작은 예전과 같습니다. 0.2.x에서 끌기에 기대던 앱 가운데, 장면·프리팹에 이 값이 저장돼 있지 않거나 코드로 런처를 만드는 경우는 값을 켜야 합니다(인스펙터에서 켠 채 저장해 둔 런처는 그대로 켜져 있음).

## [0.2.4] - 2026-12-20

### 고침

- Windows에서 같은 앱을 동시에 여러 개 켜면 나중에 켠 앱의 웹뷰가 뜨지 않던 문제. 나중에 켠 앱은 다른 캐시 폴더를 쓰므로 쿠키와 로그인이 먼저 켠 앱과 따로입니다.

## [0.2.3] - 2026-12-20

### 고침

- Windows에서 앱을 켜자마자 끄거나 웹 엔진이 비정상 종료된 뒤 끄면, 창은 닫혀도 프로세스가 끝나지 않고 남던 문제.

## [0.2.2] - 2026-12-20

### 고침

- Windows에서 새로 빌드하거나 옮긴 앱을 처음 켤 때, 웹 엔진이 4초 안에 뜨지 않으면 그 실행 내내 웹뷰가 뜨지 않던 문제. 기다리는 시간을 60초로 늘렸습니다.

### 알려진 문제

- Windows에서 웹 엔진이 비정상 종료된 뒤 앱을 끄면 프로세스가 끝나지 않고 남을 수 있습니다. 앱을 켜자마자 꺼도 같습니다. 0.2.3에서 고쳤습니다.
- 일부 Windows PC에서는 CEF 샌드박스를 켜면 웹 엔진이 바로 종료됩니다. 패널의 Disable Sandbox를 켜면 뜹니다.
- Windows에서 같은 앱을 동시에 두 개 켜면 두 번째 앱의 웹뷰가 뜨지 않습니다. 0.2.4에서 고쳤습니다.

## [0.2.1] - 2026-12-20

### 고침

- Windows 데스크톱 패널에서 한글을 조합하는 중에 Enter를 누르면 페이지가 Enter를 마지막 글자보다 먼저 받아, Enter로 보내는 입력칸에서 마지막 글자가 빠지던 문제. 방향키, Tab 등으로 조합을 끝낼 때도 글자가 먼저 들어갑니다. 이때 글쇠는 한 프레임 늦게 갑니다.

### 추가

- `TextBeforeKeys`, `KeyFrame`: 한 프레임에 함께 온 글자와 글쇠의 차례를 정하는 규칙(엔진과 무관).

## [0.2.0] - 2026-12-20

Voice의 마이크 권한·초점 처리와 Android 마이크 품질을 고쳤고, 데스크톱 런처 버튼을 끌어 옮길 수 있게 했습니다. 공개 함수 하나의 모양과 마이크 읽기 규칙이 바뀌어 0.1.0을 쓰는 코드가 깨질 수 있습니다.

### 바뀜(맞춰야 할 수 있음)

- `PermissionRequestGate.Denied(bool mayAskAgain)` → `Denied(int request, bool mayAskAgain)`. `request`는 `Requested`가 돌려준 요청 번호이고, 마지막 요청이 아닌 번호(지난 요청의 늦은 알림, 0 이하)는 무시합니다.
- `MicrophoneInput.Read`: Android에서 변환해 읽을 수 없을 만큼 작은 버퍼(48 kHz면 3개 미만, 길이 0 제외)는 `ArgumentException`, `null`은 `ArgumentNullException`을 냅니다. 예전에는 늘 0을 돌려줬습니다.
- `MicrophoneInput`: Android(Quest)는 장치 샘플레이트(48 kHz)로 받아 필터 있는 변환으로 16 kHz를 만들어 냅니다. 그래서 Android에서 `SampleRate`는 16000입니다. 다른 플랫폼은 그대로입니다.
- `OnDeviceVoice.BeginListening`: Android에서 마이크 권한이 없고 막히지 않았으면 바로 `MicrophonePermissionDenied`로 끝내지 않고 권한 창 결과를 기다립니다. 허용이면 그때 듣고, 거절·결과 제한 시간·권한 창이 아닌 일시 정지면 `MicrophonePermissionDenied`입니다. 기다리는 동안 상태는 Ready 그대로이고, 듣기·말하기를 부르면 `Busy`입니다.
- `WebViewLauncher.Minimize()`: XR에서 머리 카메라가 없을 때(장면 전환 등) 불러도 `Minimized` 이벤트가 나갑니다. 예전에는 패널만 접히고 이벤트가 빠졌습니다.
- 마이크 장치는 있는데 녹음을 시작하지 못하면 `Internal` 대신 `MicrophoneFailed` 오류가 옵니다. `Internal`로 이 경우를 받던 코드는 맞춰야 합니다.

### 추가

- `OnDeviceVoice.InitializeOnStart`(속성), `RequestPermissionOnInitialize`(기본 켬, 끄면 듣기를 시작할 때만 권한 창), `EndListeningOnFocusLoss`(기본 꺼짐, 듣는 중 앱이 초점을 잃으면 그때까지 인식한 말을 최종 결과로 남기고 끝냄. 권한 창 때문의 초점 잃음은 무시), `IsAwaitingPermission`.
- `VoiceErrorCode.MicrophoneFailed`: 마이크 시작 실패입니다. 목록 끝에 더해 기존 값의 번호는 그대로입니다.
- `MicrophonePermission.RequestedRecently`: 권한 창을 요청하고 2초가 지나지 않았으면 참입니다. 한 프레임 안에서는 누가 읽어도 같은 답입니다.
- `PermissionRequestGate`: `Requested(double now)`(요청 번호를 돌려줌), `DialogSeconds`, `RequestedRecently(double now)`, `DeniedSinceRequest`, `FocusLost()`, `FocusReturned()`(요청 뒤 초점을 잃었다 돌아온 것만 셈), `IgnoresFocusLoss(double now)`.
- `PermissionWait`, `PermissionWaitResult`: 권한 창 결과를 기다리는 규칙(엔진과 무관).
- `FilteredResampler`: Hann 창 sinc 필터 변환기(조각으로 나눠 넣어도 같은 결과, 조각마다 할당 없음).
- `WebViewLauncher.IsPanelOutOfView`: 열린 XR 패널이 멈춰 있고 시야 밖이면 참입니다(불러오기 버튼이 뜨는 조건과 같음). 시스템 화면에서 돌아왔을 때 `Recenter()`할지 앱이 정하는 데 씁니다.
- 데스크톱 런처 버튼 끌어 옮기기: `WebViewLauncher.ScreenLauncherGap`(화면 오른쪽·아래 끝에서 떨어진 간격), `ScreenLauncherDraggable`(기본 켬), 버튼에 붙는 부품 `LauncherDragHandle`, 계산 `ScreenLauncherLayout`, 클릭·끌기 판정 `LauncherDragGesture`. 기본 자리는 예전과 같고, 버튼을 끌면 패널이 그 자리에서 화면 여백 안에 열립니다(화면이 패널과 여백보다 좁은 축은 기본 자리). 버튼은 화면 안으로 가둡니다(화면이 버튼보다 좁은 축은 화면 끝에 붙여 일부가 잘림). 버튼과 패널이 오른쪽 아래 기준점일 때만 동작합니다.

### 알려진 문제

- Windows 데스크톱 패널에서 한글을 조합하는 중에 Enter를 누르면 페이지가 Enter를 마지막 글자보다 먼저 받습니다. Enter로 보내는 입력칸은 마지막 글자가 빠질 수 있습니다. 스페이스 등으로 조합을 끝낸 뒤 Enter를 누르면 빠지지 않습니다. 0.2.1에서 고쳤습니다.
- Android(Quest)의 마이크 권한·샘플레이트 변경은 자동 시험만 거쳤고 기기에서 확인하지 않았습니다.

## [0.1.0] - 2026-12-13

첫 배포입니다.

### 추가

- **WebView**: 장면에 놓고 쓰는 `WebViewPanel`과 런처 프리팹(화면·월드). Windows는 UnityWebBrowser, Quest는 TLabWebView, Mac·iOS는 unity-webview(화면 패널만)를 씁니다. 웹뷰 라이브러리는 따로 설치합니다.
- **Bridge**: 웹 페이지와 Unity가 명령·응답·이벤트를 주고받는 통로. 허용 출처 확인, 사용자 클릭 직후 판단, 이동 막기.
- **Http**: GET·POST JSON 도우미와 앱 안 로컬 웹 서버.
- **Voice**: 기기 안 한국어 음성 인식(Zipformer 스트리밍)과 합성(Supertonic 3), 누르고 말하기와 끝점 감지. 네이티브 라이브러리와 모델은 GitHub Release의 음성 팩으로 따로 설치합니다.
- 샘플: WebView + Bridge(데스크톱·XR 장면), Voice(데스크톱·XR 장면).
