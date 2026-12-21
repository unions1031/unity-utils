# Unity Utils

PC VR, PC 데스크톱, Quest에서 같은 코드로 웹뷰를 띄우고, 웹 페이지와 Unity가 명령·이벤트를 주고받고, HTTP를 부르는 Unity 패키지입니다. 패키지 이름은 `com.unions1031.unity-utils`입니다. 공개 함수 이름은 가칭이며 공개 전에 확정합니다.

| 기능 | 하는 일 | 상태 |
| --- | --- | --- |
| WebViewPanel | 장면에 놓고 주소만 넣으면 데스크톱·PC VR·Quest에서 같은 방식으로 뜨는 웹뷰 패널 | 편집기 확인, 기기 확인 예정 |
| Bridge | 웹 페이지가 부를 명령을 한 줄로 등록, Unity → 웹 이벤트 | 완료 |
| Http | GET·POST·PUT·PATCH·DELETE(JSON, 폼, 바이트), 헤더·시간 제한·취소, async/await, 기본 주소를 쓰는 ApiClient | 완료 |
| LocalWebSite | 앱에 넣은 웹 파일을 `http://127.0.0.1`로 내보내 오프라인 웹 UI로 씀 | 편집기 확인 |
| Voice | 버튼을 누르는 동안 한국어 음성 인식(중간·최종 결과), 문장 읽기(합성 재생). 모두 기기 안에서 처리 | Mac 편집기 확인, Windows는 자동 시험·빌드 확인(실제 발화 확인 예정), Quest 확인 예정 |

## 목차

1. [요구 사항](#1-요구-사항)
2. [설치](#2-설치)
3. [웹뷰 라이브러리 설치](#3-웹뷰-라이브러리-설치)
4. [샘플 가져오기](#4-샘플-가져오기)
5. [첫 화면 띄우기](#5-첫-화면-띄우기)
6. [Bridge 명령 등록](#6-bridge-명령-등록)
7. [웹 페이지 쪽](#7-웹-페이지-쪽)
8. [Http](#8-http)
9. [앱에 웹 파일 넣기(LocalWebSite)](#9-앱에-웹-파일-넣기localwebsite)
10. [음성(Voice)](#10-음성voice)
11. [플랫폼별 주의](#11-플랫폼별-주의)
12. [문제 해결](#12-문제-해결)
13. [개발·시험](#13-개발시험)

## 1. 요구 사항

- Unity 6000.0 이상
- uGUI(`com.unity.ugui`). 웹뷰 패널이 씁니다.
- 웹뷰 라이브러리(3절). 패키지에 들어 있지 않고 플랫폼마다 직접 설치합니다.
  - Windows(PC VR·데스크톱): UnityWebBrowser 2.2 이상
  - Android(Quest): TLabWebView 1.0 이상
  - Mac·iOS(화면 패널만): unity-webview(gree)
- VR에서 컨트롤러 레이로 누르려면 XR Interaction Toolkit 3 이상과 OpenXR

## 2. 설치

패키지 이름은 `com.unions1031.unity-utils`입니다. Package Manager → `+` → **Add package from git URL**에 다음 주소를 넣습니다.

```
https://github.com/unions1031/unity-utils.git?path=/package#v0.4.0
```

- `?path=/package`는 저장소에서 패키지 폴더만 받으라는 뜻입니다. 개발 프로젝트·문서·도구는 받지 않습니다.
- `#v0.4.0`은 버전 태그입니다. 새 버전으로 올릴 때는 태그만 바꿉니다. 버전별 변경은 [package/CHANGELOG.md](package/CHANGELOG.md)에 있습니다.
- 의존성(UnityWebRequest 모듈, Newtonsoft Json)은 자동으로 들어옵니다.
- 저장소는 공개라 GitHub 계정 없이 받습니다. Unity는 PC에 설치된 git으로 받으므로 git이 있어야 합니다.

`Packages/manifest.json`에 직접 적어도 됩니다.

```json
"com.unions1031.unity-utils": "https://github.com/unions1031/unity-utils.git?path=/package#v0.4.0"
```

설치 뒤에 필요한 것은 쓰는 기능에 따라 다릅니다.

1. 웹뷰를 쓰면 플랫폼별 웹뷰 라이브러리(3절)
2. 음성을 쓰면 음성 팩([docs/voice-setup.md](docs/voice-setup.md))
3. 샘플은 Package Manager의 이 패키지 → Samples에서 가져옵니다.

패키지를 고치면서 쓰려면 저장소를 받아 Add package from disk로 `package/package.json`을 고르거나 `"com.unions1031.unity-utils": "file:<저장소 경로>/package"`로 적습니다.

## 3. 웹뷰 라이브러리 설치

라이브러리를 설치하면 해당 어댑터가 자동으로 컴파일되고, `WebViewPanel`이 실행할 때 환경에 맞는 것을 고릅니다(Windows → UWB, Android → TLab, Mac·iOS → WKWebView). 라이브러리가 없어도 프로젝트는 컴파일되고, 패널에 설치 안내 문구가 뜹니다.

- Windows: `Packages/manifest.json`에 VoltUPR 범위 레지스트리와 UWB 패키지 4개를 넣습니다.
- Quest: TLabWebView(Git)와 Unity 모듈 4개(ugui, audio, androidjni, unitywebrequestwww)를 넣습니다.
- Mac·iOS: unity-webview(Git, zlib 라이선스)를 넣습니다. 화면 캔버스 패널(데스크톱 프리팹)에서만 씁니다. 이 라이브러리는 설치만 해도 Android 빌드에 권한과 파일을 더하고, Mac 편집기에서 Windows를 빌드 대상으로 고르면 컴파일되지 않으므로, Quest·Windows도 빌드하는 프로젝트에는 넣기 전에 설치 문서의 주의점을 보세요.

정확한 manifest 내용과 주의점은 [docs/webview-setup.md](docs/webview-setup.md)에 있습니다.

## 4. 샘플 가져오기

Package Manager → Unity Utils → Samples → **WebView + Bridge** → Import.

| 장면 | 대상 | 필요한 것 |
| --- | --- | --- |
| `WebViewDesktop` | Windows 데스크톱(마우스·키보드) | UWB, Physics 모듈 |
| `WebViewXR` | PC VR과 Quest 공용(컨트롤러 레이) | 위 + XRI Starter Assets, OpenXR(Quest는 Meta Quest 기능) |

`WebViewXR`은 XRI의 Starter Assets 샘플 리그(`XR Origin (XR Rig)`)를 씁니다. Package Manager → XR Interaction Toolkit → Samples → Starter Assets를 먼저 가져오세요.

두 장면 모두 [런처 프리팹](#런처-버튼으로-여닫기)으로 패널을 엽니다. 데스크톱은 화면 오른쪽 아래 "웹뷰" 버튼이나 T 키, XR은 시선 오른쪽 아래 "웹뷰" 버튼을 누르세요. 페이지는 패널을 열기 전에도 불러와 둡니다.

데모 화면에서 할 수 있는 것은 아래와 같습니다.

- 웹에서 색을 고르면 Unity의 큐브 색이 바뀝니다(웹 → Unity 명령).
- Unity에서 큐브를 누르면 웹의 숫자가 올라갑니다(Unity → 웹 이벤트).
- 웹에 글을 입력해 보내면 큐브 위 3D 글자가 바뀝니다.
- "Unity로 JSON 받기"를 누르면 Unity가 Http로 JSON을 받아 웹에 돌려주고, 웹이 목록으로 보여 줍니다.

데모 코드는 샘플의 `Scripts/WebViewDemo.cs` 한 파일(60줄 남짓)입니다. 웹 페이지는 `Web/index.html`입니다.

샘플 장면의 웹뷰 패널은 **Disable Sandbox**를 켜 두었습니다. 일부 PC에서 편집기 Play 중 CEF GPU 프로세스가 죽는 문제(종료 코드 0xC0000135) 때문입니다. 패키지 프리팹과 컴포넌트의 기본값은 샌드박스 켜짐입니다. 믿을 수 없는 외부 주소를 여는 용도라면 샌드박스를 켜고 쓰세요.

## 5. 첫 화면 띄우기

1. 패키지의 `Prefabs/WebView Panel (Screen)`을 장면에 끌어다 놓습니다. VR이면 `WebView Panel (World)`(1.6m × 0.9m)를 놓습니다.
2. 자식 `WebViewPanel`의 **Url**에 주소를 넣습니다(예: `https://example.com/`).
3. 장면에 EventSystem이 없으면 만듭니다(GameObject → UI → Event System). VR은 XRI의 XR UI Input Module을 씁니다.
4. Play를 누릅니다.

캔버스가 월드 공간이면 패널이 VR 레이 입력을 쓰고, 화면 캔버스면 마우스·키보드를 씁니다. XRI가 있으면 월드 캔버스에 레이용 레이캐스터를 자동으로 붙입니다.

`WebViewPanel`의 그 밖의 설정입니다.

| 설정 | 기본 | 설명 |
| --- | --- | --- |
| Restrict Navigation | 꺼짐 | 켜면 허용 출처(Allowed Origins, 사이트, Url의 출처) 밖으로 이동한 페이지를 이전 페이지로 되돌립니다. 되돌린 뒤 5초 안에 또 벗어나면(허용한 페이지가 스스로 다른 출처로 넘기는 경우) 빈 페이지로 내립니다. 로드가 끝난 주소를 보고 되돌리므로 그 페이지가 잠깐 보일 수 있고, 페이지 안 iframe의 이동은 다루지 않습니다. 로그인처럼 다른 출처를 거쳐야 하는 페이지는 그 출처도 Allowed Origins에 넣으세요 |
| Scale Page With Canvas | 켜짐 | Windows(UWB) 화면 패널에서 캔버스 배율만큼 페이지를 확대합니다. 배율이 2인 화면(4K 등)에서도 페이지가 패널 크기(캔버스 단위, 프리팹은 390)를 폭으로 봅니다. 끄면 페이지가 화면 픽셀 수를 폭으로 봐서 글자가 작아집니다. Windows 4K 화면에서는 아직 확인하지 않았습니다 |

### 런처 버튼으로 여닫기

패널을 처음부터 띄우지 않고 "웹뷰" 버튼으로 열려면 `Prefabs/WebView Launcher (World)`(VR) 또는 `WebView Launcher (Screen)`(데스크톱)을 놓습니다. 주소는 자식 `WebViewPanel`의 **Url**에 넣습니다.

| | VR | 데스크톱 |
| --- | --- | --- |
| 런처 | 14×5cm, 0.8m 앞 오른쪽 24°·아래 22°(기준 기기 Quest 3에서의 각도, 기기 화각 비율로 맞춤). 고개를 크게 돌릴 때만 수평으로 늦게 따라옴 | 오른쪽 아래(여백 28) 180×64 버튼. 켜면 끌어 옮길 수 있음(기본 고정) |
| 패널 | 50×75cm(웹 608×928, 테두리 16, 모서리 24). 런처 기준 방향의 오른쪽 앞 1.1m, 눈높이에 런처 자리에서 커지며 열리고, 열린 뒤에는 그 자리에 머묾 | 버튼 자리 390×680(모서리 24). 높이는 min(680, 화면 높이 − 48), 가장 작게는 120. 화면 여백 안에 두고, 화면이 패널과 여백보다 좁은 축은 기본 자리(여백 28) |
| 닫기(최소화) | 패널 위쪽 가운데 × 버튼(`PanelCloseButton`, 열려 있을 때만 보임), 웹 페이지의 `close` | **T 키**(`LauncherHotkey`, 열기와 오감), 웹 페이지의 `close` |
| 불러오기 | 패널이 시선에서 50° 넘게 벗어나면 시야 가장자리(0.8m, 좌우 30°·위아래 20°)에 버튼(`PanelRecallButton`)이 뜨고, 누르면 패널이 시선 앞으로 옴 | 없음 |
| 떠나면 최소화 | 열린 패널이 머리에서 3m(**Panel Leave Distance**, 0이면 끔) 넘게 멀어지면(걸어서 떠나면) 저절로 최소화해 런처로 돌아감 | 없음 |
| 가상 키보드 | 웹 입력칸에 포커스가 가면 패널 아래 앞쪽에 뜸(`WebKeyboard`, 폭 50cm, 한/영 두벌식·숫자·기호). 웹의 다른 곳을 누르거나, 키보드·웹 화면 밖을 누르거나, ▼ 키를 누르면 사라짐 | 없음(실제 키보드) |

데스크톱 런처 버튼은 기본으로 오른쪽 아래에 고정이고 클릭만 받습니다. **Screen Launcher Draggable**을 켜면 마우스 왼쪽 버튼으로 끌어 옮길 수 있습니다(기본 꺼짐. 코드에서는 `ScreenLauncherDraggable = true`). 버튼이 콘텐츠 화면을 가릴 수 있어 옮길 수 있어야 하는 앱, 예를 들어 웹용 PC 콘텐츠만 켭니다. 아래는 켰을 때의 동작입니다. 끌기 기준 거리(EventSystem의 Drag Threshold) 안에서 떼면 클릭이고, 넘게 끈 뒤에 떼면 패널이 열리지 않습니다. 누른 다음 바로 기준 거리 넘게 옮겨 떼도 끌기로 봅니다(이때 패널 열기는 막지만, 앱이 같은 버튼의 On Click에 따로 건 처리는 한 번 실행될 수 있음). 다만 화면이 잠깐 멈춰 누름·이동·뗌이 한 번의 입력 처리에 합쳐지면 UI 입력 모듈이 뗀 자리를 누른 자리로 알리므로 클릭으로 처리됩니다. 터치처럼 포인터가 겹치면 나중에 누른 쪽 하나만 받고, 앞서 누른 쪽을 떼어도 옮기거나 열지 않습니다. 누른 채 버튼이 숨었다 다시 보이면(T 키로 여닫음) 그 누름을 뗀 것으로는 열지 않습니다. 버튼은 화면 안에 남고(화면이 버튼보다 좁으면 화면 끝에 붙임), 패널은 옮긴 자리에서 화면 여백 안에 열립니다(화면이 패널과 여백보다 좁은 축은 기본 자리라 잘릴 수 있음). 최소화하거나 T 키로 여닫아도 옮긴 자리를 지키며, 자리는 실행 중에만 기억합니다. 코드에서는 `ScreenLauncherGap`(화면 오른쪽·아래 끝에서 떨어진 간격, 캔버스 단위)으로 읽고 넣습니다(다음 실행에도 지키려면 앱이 이 값을 저장했다가 넣음). 꺼져 있으면 끌기 알림을 받지 않고(부모가 받던 끌기를 가로채지 않음), `ScreenLauncherGap`을 넣어 자리를 정하는 것은 그대로 됩니다. 꺼져 있어도 버튼이 화면 안에 남게 놓는 것은 같아서, 화면이 버튼과 여백보다 좁을 때는 기본 자리에서 화면 끝 쪽으로 당겨집니다. 버튼과 패널의 기준점을 오른쪽 아래가 아닌 곳으로 바꾼 장면에서는 끌기가 동작하지 않습니다.

데스크톱 콘텐츠가 커서를 잠그면(1인칭 등) **Manage Desktop Cursor**를 켜서 패널이 열린 동안 커서를 보이게 합니다(최소화·닫을 때 원래대로). **Minimize On Pause**를 켜면 앱이 뒤로 갈 때 패널을 최소화합니다.

닫으면 런처로 최소화합니다. 웹뷰는 끄지 않아 다시 열면 같은 페이지가 그대로 보이고, 페이지는 패널이 숨어 있을 때도 시작할 때 열립니다. T 키는 마우스가 열린 패널 위에 있으면 웹에 글자를 치는 것으로 보고 무시합니다.

VR에서 컨트롤러 버튼으로 열고 최소화하려면 늘 켜져 있는 런처 루트 오브젝트에 `LauncherControllerButton`을 붙입니다. 기본은 오른손 주 버튼(Quest 컨트롤러의 A)이고 **Binding**(Input System 경로)으로 바꿉니다. 자기 입력 동작을 따로 만들어 듣기만 하므로 앱이 같은 버튼에 건 입력도 그대로 동작합니다. 프리팹에는 붙어 있지 않습니다.

`PanelCloseButton`·`PanelRecallButton`·`WebKeyboard`·`LauncherHotkey`·`LauncherControllerButton`은 따로 붙는 부품이라 오브젝트나 컴포넌트를 지워도 런처와 패널은 그대로 동작합니다. `LauncherDragHandle`은 런처가 켜질 때 데스크톱 버튼 오브젝트에 붙이는 컴포넌트입니다(**Screen Launcher Draggable**이 꺼져 있으면 이 컴포넌트도 꺼져 있음).

불러오기 버튼이 뜨는 조건(열린 패널이 멈춰 있고 시야 밖)은 코드에서 `IsPanelOutOfView`로 읽습니다. 권한 창 같은 시스템 화면에서 돌아왔을 때 이 값이 참이면 `Recenter()`를 불러 패널을 시선 앞으로 다시 둘 수 있습니다. 패키지가 스스로 하지는 않습니다(음성 권한과 패널을 잇는 것은 앱 몫).

VR 배치를 다른 방식으로 바꾸는 선택 값이 있습니다(기본은 위 표 그대로).

- **Launcher Follow**를 View Locked로 하면 런처가 늘 머리 기준 같은 자리(시야 고정)에 있습니다.
- **Align Panel To Launcher**를 켜면 패널이 런처의 보이는 바깥 끝에 패널 바깥 끝을 맞춘 각도로 열립니다.
- `PanelRecallButton`의 **Placement**를 Launcher Side Center로 하면 불러오기 버튼이 시야 가운데 높이, 런처 쪽에 머리에 고정되어 뜹니다.
- 런처·불러오기 버튼에 그림을 넣을 수 있습니다(**Launcher Image**·**Screen Launcher Image**·불러오기 **Image**). 둥근 그림처럼 일부만 보이는 그림이면 **Launcher Visible Ratio**(보이는 폭 비율)를 맞추면 끝 맞춤 계산에 쓰입니다. 데스크톱에서 그림을 쓸 때의 버튼 크기는 **Screen Launcher Size**입니다(글자 버튼은 장면의 버튼 크기 그대로). 그림자나 빛 번짐처럼 버튼 둘레에 투명 여백이 든 데스크톱 그림이면 **Screen Launcher Image Inset**(그림 가장자리에서 보이는 버튼까지, 캔버스 단위)을 넣습니다. 그러면 버튼 자리와 화면 안 가둠을 보이는 부분으로 잡고(여백은 화면 밖으로 나갈 수 있음), 여백은 클릭과 끌기를 받지 않습니다(누르는 영역은 여백을 뺀 사각형). 예를 들어 156×156 그림 안에 지름 84인 원이 있으면 36입니다. 그림과 **Screen Launcher Size**의 가로세로 비율이 같을 때를 기준으로 합니다.

가상 키보드는 입력칸 값을 Unity로 받지 않고 포커스 여부와 종류만 받습니다. 비밀번호 칸은 영문으로 바꿉니다. 숫자 칸(`type=number`), `contenteditable`, 다른 출처의 iframe 안 입력칸은 아직 대상이 아닙니다. 바깥 누름은 XRI 입력 모듈로 알아냅니다.

Quest에서 기기의 시스템 키보드를 쓰고 싶으면 런처 아래 아무 오브젝트에 `SystemWebKeyboard`(Add Component → UnityUtils → System Web Keyboard)를 붙입니다. 시스템 키보드를 쓸 수 있는 기기(Android)에서는 가상 키보드를 지우고 대신 시스템 키보드를 띄우며, 그 밖(편집기, PC VR)에서는 아무것도 하지 않아 가상 키보드가 그대로 뜹니다. Quest에서 키보드가 앱 위에 뜨려면 Android 매니페스트에 `<uses-feature android:name="oculus.software.overlay_keyboard" android:required="false" />`가 있어야 합니다(기기 제조사의 XR SDK를 쓰면 설정에서 켤 수 있습니다). 입력칸에 이미 있던 값은 읽지 않고, 키보드를 연 뒤 친 글자만 커서 자리에 넣습니다. Quest 기기에서는 아직 확인하지 않았습니다.

코드에서는 `WebViewLauncher`의 `Open()`·`Minimize()`·`Toggle()`·`Recenter()`(불러오기)·`Close()`(웹 세션을 끝냄. 패널은 숨고 런처는 남으며, 다시 열면 주소를 새로 불러옴)와 `State`(`Closed`·`Minimized`·`Open`)·`StateChanged`·`IsOpen`·`Opened`·`Minimized`를 씁니다. 같은 동작을 인터페이스 `IPanelHost`로도 씁니다. 열기 전에 확인이 필요하면(예: 필요한 값이 아직 없을 때) `OpenCheck`에 함수를 넣으면, false일 때 열지 않고 `OpenRefused`(인스펙터 이벤트 Open Refused)에 이유를 냅니다. **Start Open**의 첫 열기는 Awake에서 하므로, 그것도 확인하려면 꺼진 인스턴스에 먼저 넣습니다. 배치 값(거리·각도·폭)은 인스펙터에서 바꿀 수 있습니다.

웹에서 새 내용(예: 답변)이 왔을 때 `MarkUnread()`를 부르면 안 읽음 표시를 합니다(`IPanelHost`에도 있음). 어떤 웹 메시지에서 부를지는 앱이 정합니다. 판정은 그 프레임 끝(LateUpdate) 상태로 하므로 `HasUnread`는 그때부터 바뀝니다(`Close()`와 새 주소 열기는 바로 지움). 패널이 접혀 있으면 런처, 열렸지만 시야 밖이거나 움직이는 중이면 불러오기 버튼의 그림이 안 읽음 그림(**Launcher Badge Image**·**Screen Launcher Badge Image**·불러오기 **Badge Image**)으로 바뀌고, 보고 있는 동안 온 것은 무시합니다. 열린 패널이 시야 안(불러오기 버튼의 **Show Angle** 안)에 멈추거나(데스크톱은 열면), `Close()`하거나, 패널이 새 주소를 열면 지웁니다. 새 주소는 `WebViewPanel.Open`으로 엽니다(`View.Open`을 직접 부르면 지우지 않음). 불러오는 중에는 지우지 않고, 도중에 접으면 런처로 옮깁니다. 평소 그림이 없는 글자 버튼에는 안 읽음 그림을 쓰지 않습니다(`HasUnread`는 그대로 셈). 런처 높이와 끝 맞춤(**Launcher Visible Ratio**)은 평소 그림으로 계산하므로 안 읽음 그림은 평소 그림과 같은 크기·투명 여백으로 만듭니다. 편집기 Play 중 런처 컴포넌트 메뉴 **안 읽음 흉내(개발용)**로 확인할 수 있습니다(페이지가 준비되기 전에는 거절, 플레이어 빌드에는 없음).

**하위 호환이 깨지는 변경(2026-12-09)**: `IPanelHost`에 `HasUnread`·`MarkUnread()`를 더했습니다. 이 인터페이스를 직접 구현한 코드(자체 호스트, 시험용 가짜)는 두 멤버를 더해야 컴파일됩니다.

VR 런처 각도는 화각 비율 방식입니다. 설정한 각도를 기준 화각(기본값은 Quest 3 추정값)에서의 각도로 보고, 실행 중 XR 카메라의 눈별 투영 행렬에서 읽은 화각에 맞춰 가로·세로마다 화각 끝 대비 같은 탄젠트 비율 자리로 옮깁니다. 화각이 좁은 기기에서는 런처가 안쪽으로 옵니다. 화각을 못 읽으면(편집기, 데스크톱, XR 준비 전, 비정상 값) 설정 각도 그대로입니다. 인스펙터의 **화각 비율** 머리글 아래 **Use Fov Ratio**로 끄고, **Reference Fov**(기준 화각)를 바꿀 수 있습니다.

시작할 때와 화각이 바뀔 때(마지막 로그보다 한쪽 눈의 끝이 0.5° 넘게 바뀌거나, 화각 비율 켜기·끄기나 기준 화각을 바꿀 때) `[UnityUtils] 런처 화각` 로그에 기기 모델, 눈별 화각, 기준 화각, 계산된 yaw·pitch가 남으므로 기기에서 실측해 기준 화각을 고칠 수 있습니다. 로그의 화각은 렌더용 투영 행렬의 화각이라 렌더 설정에 따라 달라집니다(예: Quest의 대칭 투영 옵션을 켜면 더 넓게 나올 수 있음). 기준 화각은 같은 렌더 설정의 기기끼리 비교해 정합니다. 기기 모델은 `SystemInfo.deviceModel`이라 PC VR에서는 헤드셋이 아니라 PC 모델이 찍힙니다.

## 6. Bridge 명령 등록

웹 페이지가 부를 명령을 `panel.Bridge.Register`로 등록합니다. Awake에서부터 쓸 수 있습니다. 돌려준 값이 웹 쪽 Promise의 결과가 됩니다.

```csharp
using UnityEngine;
using UnityUtils.WebView;

public class MyPage : MonoBehaviour
{
    [SerializeField] WebViewPanel panel;

    void Awake()
    {
        panel.Bridge.Register("getUser", call => new { name = "kim", level = 3 });
        panel.Bridge.Register("setScore", call =>
        {
            var score = (int)call.Payload["value"];
            Debug.Log("점수 " + score);
            return null;
        });
    }

    // Unity → 웹 이벤트. 페이지가 준비되기 전에 보내면 버리고 false를 돌려줍니다.
    public void Notify() => panel.SendEvent("score", new { value = 3 });
}
```

- 기본 명령 `hello`(연결 확인), `close`(패널 닫기), `openExternal`(https 주소를 외부 브라우저로, 사용자 클릭 직후에만)이 이미 있습니다.
- 처리기가 예외를 던지면 웹에는 오류 코드만 가고 예외 메시지는 가지 않습니다.
- 비동기 처리기도 됩니다: `panel.Bridge.Register("load", async call => await LoadAsync())`.
- 웹 페이지가 다른 메시지 형식을 쓰면 `IBridgeProtocol`을 구현해 Start 전에 `panel.Protocol`에 넣습니다. 페이지마다 넣을 스크립트, 받은 문자열 읽기, 응답·이벤트 스크립트만 정하면 명령 등록·출처 검사·오류 처리는 그대로 씁니다. 기본 형식(`window.unityUtils`)은 가상 키보드도 쓰므로 함께 켜져 있습니다.
- 주소 열기는 인스펙터의 Url 또는 코드의 `panel.Open(url)`입니다.

## 7. 웹 페이지 쪽

패널이 페이지 로드가 끝날 때마다 `window.unityUtils`를 넣습니다. 페이지는 따로 스크립트를 넣지 않아도 됩니다.

```js
function start() {
  unityUtils.call('getUser').then(function (user) { console.log(user.name); });
  unityUtils.call('setScore', { value: 10 });
  unityUtils.on('score', function (p) { console.log('Unity가 보낸 점수', p.value); });
}
if (window.unityUtils) start(); else window.addEventListener('unityutilsready', start);
```

- 허용한 출처의 페이지만 명령을 부를 수 있습니다. 패널의 **Allowed Origins**를 비우면 Url의 출처(예: `https://example.com`)만 받습니다. 다른 출처의 페이지를 열 거면 목록에 넣으세요.
- 실패하면 Promise가 거절되고 `error.code`가 `bad_request`, `not_found`, `forbidden`, `unavailable`, `internal` 중 하나입니다.

## 8. Http

```csharp
using UnityUtils.Http;

var response = await Http.GetAsync("https://example.com/data.json");
if (response.IsSuccess)
    Debug.Log(response.Text);

await Http.PostJsonAsync("https://example.com/api", "{\"hello\":1}", timeout: TimeSpan.FromSeconds(10));
```

헤더, 시간 제한, 취소 토큰을 넘길 수 있습니다. 연결 실패·시간 초과는 `HttpRequestFailedException`(종류는 `Kind`)으로 옵니다.
`PutJsonAsync`, `PatchJsonAsync`, `DeleteAsync`도 같은 모양입니다. 리다이렉트는 따라가지 않습니다.

같은 서버를 여러 번 부를 때는 `ApiClient`로 기본 주소와 공통 헤더를 한 번만 정합니다. 장면에 `ApiClientSettings`를 놓고 인스펙터에 기본 주소·시간 제한·헤더를 넣은 뒤 `settings.Client`로 써도 됩니다.

```csharp
var api = new ApiClient(Http.Default, "https://example.com/api/");
api.SetDefaultHeader("Accept", "application/json");

ApiResult result = await api.GetAsync("/items?page=1");   // https://example.com/api/items?page=1
await api.PutJsonAsync("items/1", "{\"name\":\"새 이름\"}");
await api.SendFormAsync(HttpMethod.Patch, "items/1", new[] { new KeyValuePair<string, string>("name", "x") });
await api.DeleteAsync("items/1");
```

- 경로는 기본 주소 뒤에 `/` 하나로 이어 붙입니다. `https://...`, `//...`, `\...`처럼 다른 호스트로 갈 수 있는 경로는 거절합니다(공통 헤더가 새지 않게).
- 헤더는 요청별 값이 공통값보다 우선합니다. 단, Content-Type은 본문 형식이 정합니다. JSON·폼 함수는 헤더에 Content-Type을 넣어도 각각 `application/json; charset=utf-8`, `application/x-www-form-urlencoded`로 보냅니다. 다른 형식(예: `application/json-patch+json`)은 `api.SendAsync(HttpMethod.Patch, "items/1", Encoding.UTF8.GetBytes(json), "application/json-patch+json")`처럼 `contentType`으로 지정합니다.
- 결과의 `IsSuccess`는 기본으로 HTTP 2xx 여부입니다. 서버가 공통 응답 형식(예: 본문 안의 코드)을 쓰면 `IResponseInterpreter`를 만들어 `api.Interpreter`에 넣고, 성공 여부·`ErrorCode`·`ErrorMessage`·`Data`를 직접 정합니다. 원래 응답은 `result.Response`에 있습니다.

## 9. 앱에 웹 파일 넣기(LocalWebSite)

오프라인 웹 UI를 앱에 넣을 때 씁니다. `file://` 페이지는 출처가 없어 Bridge가 받지 않으므로, 루프백 주소로 내보냅니다.

1. 빈 오브젝트에 `LocalWebSite`를 붙이고 Files에 경로(`/index.html`)와 TextAsset을 넣습니다. Unity가 TextAsset으로 가져오는 확장자(.html, .json, .txt, .bytes 등)만 쓸 수 있으므로 스크립트·스타일은 HTML 안에 둡니다.
2. `WebViewPanel`의 **Site**에 그 오브젝트를 넣고 **Url**에 경로(`/index.html`)를 적습니다. 사이트 출처는 자동으로 허용됩니다.
3. Android(Quest)는 평문 http를 막습니다. 샘플의 `Editor/LocalWebAndroidSetup.cs`가 빌드할 때 `127.0.0.1`·`localhost`만 평문을 허용하는 네트워크 보안 설정을 넣습니다. 샘플을 쓰지 않으면 이 파일을 프로젝트 Editor 폴더로 복사하세요. 앱에 이미 네트워크 보안 설정이 있으면 그 파일에 같은 내용을 넣으라는 경고만 남깁니다.

서버는 127.0.0.1에만 열고, 등록한 경로만 GET·HEAD로 내보내고, Host가 루프백이 아니면 거절합니다.

## 10. 음성(Voice)

기기 안에서 한국어 음성 인식(Zipformer 스트리밍)과 합성(Supertonic 3)을 합니다. 런타임은 sherpa-onnx v2.0.3 공식 라이브러리이고, 네이티브 라이브러리와 모델은 패키지에 들어 있지 않아 팩으로 설치합니다.

### 팩 설치

| 팩 | 필요한 곳 |
| --- | --- |
| `voice-runtime-osx-arm64` | Apple silicon Mac 편집기 |
| `voice-runtime-win-x64` | Windows 편집기·빌드 |
| `voice-runtime-android-arm64` | Quest·Android 빌드 |
| `voice-model-ko` | 모든 플랫폼(약 266MB, 빌드에 StreamingAssets로 들어감) |

팩은 GitHub Release [`voice-packs-2026.12.02`](https://github.com/unions1031/unity-utils/releases/tag/voice-packs-2026.12.02)에서 받습니다. zip마다의 받기 링크와 SHA-256, 설치, 앱 저장소의 `.gitignore`, 설치 확인은 [docs/voice-setup.md](docs/voice-setup.md)에 있습니다.

메뉴 **UnityUtils → Voice → 팩 설치(zip 파일)** 로 받은 zip을 고르거나, **팩 받기(주소)** 에 Release 주소를 넣습니다. 설치는 zip을 풀어 `manifest.json`의 크기·SHA-256을 모두 확인한 뒤에만 하고, 런타임은 `Assets/UnityUtilsVoice/Plugins/<플랫폼>`, 모델은 `Assets/StreamingAssets/UnityUtilsVoice/voice-model-ko`에 둡니다. 팩을 만들고 올리는 순서는 [docs/voice-release.md](docs/voice-release.md)에 있습니다.

### 장면에 놓기

1. 빈 오브젝트에 **Add Component → UnityUtils → On-device Voice**(`OnDeviceVoice`)를 붙입니다. AudioSource가 없으면 만듭니다.
2. 버튼을 누를 때 `BeginListening()`, 뗄 때 `EndListening()`을 부르고, `Speak(문장)`으로 읽게 합니다. 인스펙터의 UnityEvent(초기화, 중간 결과, 최종 결과, 오류, 재생 끝)나 C# 이벤트로 결과를 받습니다.

```csharp
using UnityUtils.Voice;

IVoiceProvider voice = GetComponent<OnDeviceVoice>();
voice.FinalTranscript += text => Debug.Log("들은 말: " + text);
voice.Error += error => Debug.LogWarning(error.Code + " " + error.Message);
voice.Speak("안녕하세요.");
```

- 초기화는 `Start`에서 저절로 합니다(인스펙터 `initializeOnStart`나 코드 `OnDeviceVoice.InitializeOnStart`로 끄면 `InitializeVoice()`를 직접 부름). 실패해도 예외 없이 `Error` 이벤트(`ModelMissing`, `ModelCorrupt`, `RuntimeMissing` 등)가 옵니다.
- 말이 끝나고 2초(인스펙터 값) 조용하면 버튼을 누르고 있어도 최종 결과가 옵니다. 끝점 감지(VAD)는 인스펙터에서 끌 수 있습니다.
- 말을 시작하지 않은 채 30초가 지나면 빈 최종 결과로 끝나고, 말을 시작한 뒤 60초가 지나면 끝납니다(인스펙터 값 `noSpeechSeconds`·`maxSpeechSeconds`, 코드에서는 `OnDeviceVoice.NoSpeechSeconds`·`MaxSpeechSeconds`). 0 이하·NaN 값은 기본값으로 되돌리고 경고를 남깁니다.
- 바뀐 점(2026-12-11): `SherpaVoiceOptions.MaxUtteranceSeconds`(듣기 시작부터의 최대 길이, 20초)를 없앴습니다. 대신 `NoSpeechSeconds`(말 없이 기다리는 상한)와 `MaxSpeechSeconds`(말 시작부터의 상한)를 씁니다.
- 말하는 중 듣기를 시작하면 재생을 멈춥니다. 듣거나 말하는 중 `Speak`는 `Busy` 오류입니다. `Cancel()`은 결과 없이 멈춥니다.
- 인스펙터 값 `endListeningOnFocusLoss`(코드에서는 `OnDeviceVoice.EndListeningOnFocusLoss`, 기본 꺼짐)를 켜면 듣는 중 앱이 초점을 잃을 때(Quest 시스템 메뉴 등) `EndListening()`처럼 듣기를 끝내, 그때까지 인식한 말이 최종 결과로 옵니다. 마이크 권한 창을 요청한 직후의 초점 잃음은 무시하고, 권한 창에서 돌아온 뒤의 초점 잃음은 끝냅니다. 데스크톱에서 켜면 다른 창으로 갈 때마다 듣기가 끝나므로 XR에서만 켜세요.
- 듣는 중 마이크가 빠지면 듣기를 멈추고 `MicrophoneNotFound` 오류가 옵니다(최종 결과는 오지 않음). 장치는 있는데 녹음을 시작하지 못하면 `MicrophoneFailed` 오류가 옵니다. 음색 번호가 모델 범위를 벗어나거나 언어 코드 모양이 틀리면 초기화가 `Internal` 오류로 실패합니다.
- 상위 계층은 `IVoiceProvider`만 보고 쓰면 다른 음성 구현으로 바꿀 수 있습니다.

샘플 **Voice**(Package Manager → Samples)에 누르고 말하기와 문장 읽기 화면이 있습니다(`VoiceDesktop` 장면은 편집기·데스크톱, `VoiceXR`은 PC VR·Quest).

### 라이선스 주의

합성 모델 Supertonic 3는 BigScience **OpenRAIL-M**입니다(MIT 아님). 모델 팩을 넣어 배포하는 앱은 읽기 소리가 AI로 합성한 음성임을 알리고, 이용 약관에 모델의 사용 제한(사칭, 기계가 만든 것임을 숨기기, 의료 조언 등 13가지 금지)을 넣고, 라이선스 원문을 함께 줘야 합니다. 할 일과 금지 용도 목록은 [docs/voice-setup.md](docs/voice-setup.md) 7절, 고지 원문은 `package/THIRD_PARTY_NOTICES.md`와 모델 팩의 `licenses/`에 있습니다.

## 11. 플랫폼별 주의

- **Windows(UWB)**: 별도 엔진 프로세스를 띄우므로 IL2CPP를 지원하지 않습니다. Windows 빌드는 Mono로 합니다.
- **Quest(TLab)**: Android, IL2CPP, ARM64, 최소 API 32·대상 API 34, Linear 색 공간. 편집기에서는 TLab이 그려지지 않으므로 같은 장면을 편집기에서 Play하면 UWB로 뜹니다.
- **Mac·iOS(WKWebView)**: 웹뷰를 패널의 화면 사각형에 맞춰 Unity 화면 위에 덮습니다(Mac은 화면 밖 웹뷰를 찍어 그리고, iOS는 네이티브 뷰를 얹음). 그래서 웹뷰가 늘 Unity UI 위에 보이고, 둥근 모서리 같은 마스크가 먹지 않으며, 월드 공간 패널에서는 쓸 수 없습니다(안내 문구가 뜸). 패널을 숨기거나 런처로 접으면 웹뷰도 숨고, 숨은 동안에도 웹 메시지는 받습니다. 패널 크기나 화면 크기가 바뀌면 웹뷰 크기도 따라 바뀝니다(위의 "페이지 해상도는 그대로"는 UWB·TLab 이야기). Mac은 찍어서 그리는 방식이라 화면 갱신이 느릴 수 있습니다. **출처 확인의 한계**: 이 라이브러리는 메시지를 보낸 프레임을 알려 주지 않아, 마지막으로 로드가 끝난 최상위 페이지 주소로만 출처를 확인합니다. 믿을 수 없는 다른 출처 iframe(광고, 외부 위젯)이 들어 있는 페이지는 Mac·iOS에서 열지 마세요. 그 iframe이 보낸 요청도 허용된 페이지의 것으로 처리됩니다. Mac 편집기에서만 확인했고, Mac 앱 빌드와 iOS는 아직 확인하지 않았습니다. iOS에서는 터치가 웹뷰로 바로 가서 Unity가 누름을 알 수 없으므로, 페이지가 메시지마다 사용자 동작 직후인지(`navigator.userActivation`, iOS 16.4 이상)를 같이 알려 줍니다. 페이지 안 스크립트가 이 값을 꾸밀 수 있으므로, iOS에서 `openExternal` 같은 "사용자 클릭 직후에만" 조건은 믿을 수 있는 페이지에서만 의미가 있습니다. 그보다 낮은 iOS에서는 그 명령이 거절됩니다. `http://` 주소는 OS의 보안 설정(ATS)에 막힐 수 있습니다.
- **XR 장면**: XRI 리그는 중력으로 움직이므로 바닥 충돌체가 있어야 합니다.
- 패널 해상도는 시작할 때의 패널 크기로 정합니다. 실행 중 크기를 바꿔도 페이지 해상도는 그대로입니다.
- **음성 Quest·Android**: 첫 실행 때 APK 안 모델 팩(약 266MB)을 앱 저장소로 복사하고 확인하므로 처음 초기화가 오래 걸리고 저장 공간이 그만큼 더 듭니다. 마이크는 장치 샘플레이트(48 kHz)로 받아 필터 있는 변환(`FilteredResampler`, 7.5 kHz 저역 통과)으로 16 kHz를 만들어 인식기에 넘깁니다(로그 `마이크 샘플레이트 48000 Hz`). 마이크 권한(RECORD_AUDIO)은 기본으로 초기화 때 묻습니다. `OnDeviceVoice.RequestPermissionOnInitialize`(인스펙터 `requestPermissionOnInitialize`)를 끄면 초기화 때는 묻지 않고 권한이 없을 때 듣기를 시작하는 순간에만 묻습니다(음성을 미리 올리되 권한 창은 마이크를 처음 누를 때 보이려는 앱). 권한이 없을 때 듣기를 시작하면 권한 창을 띄우고 결과를 기다렸다가, 허용이면 다시 누르지 않아도 바로 듣고 거절·결과 제한 시간이면 `MicrophonePermissionDenied`로 끝납니다. 기다리는 동안은 `OnDeviceVoice.IsAwaitingPermission`이 참이고 상태는 `Ready` 그대로라 듣는 중으로 알리지 않습니다. 기다리는 중 `EndListening()`·`Cancel()`·컴포넌트 끄기는 기다리기를 그만두고(최종 결과 없음) 그 뒤 허용돼도 듣지 않습니다. 권한 창 때문이 아닌 앱 일시 정지로 그만둘 때는 듣기 요청이 끝났음을 알리도록 `MicrophonePermissionDenied`를 냅니다. 결과 알림이 끝내 오지 않으면 요청 뒤 2초에 정리하되, 앱이 일시 정지되거나 초점을 잃은 동안은 세지 않고 돌아온 뒤 1초를 더 기다립니다. 거절 뒤 Android가 다시 묻지 않는 상태가 되면 그 실행 동안은 묻지 않고 권한 없음 오류만 내므로, 앱이 설정에서 허용하라고 안내해야 합니다(`MicrophonePermission.IsBlocked`. 지금 권한이 있으면 늘 거짓이라, 설정에서 허용하고 돌아오면 권한이 확인되는 순간 풀립니다). 권한 창이 뜨면 앱이 일시 정지되거나 초점을 잃으므로, 그 일시정지에서 패널을 접는 앱은 `MicrophonePermission.RequestedRecently`(권한 창을 실제로 요청하고 2초 안이면 참)로 권한 창 때문인지 가릴 수 있습니다. 한 프레임 안에서는 그 프레임에 처음 읽은 시각 하나로 판단하므로, 같은 `OnApplicationPause`를 받는 `OnDeviceVoice`(권한 결과를 계속 기다릴지 정함)와 늘 같은 답입니다. 기기 실행은 아직 확인하지 않았습니다.
- **음성 Windows**: 같은 이름의 다른 onnxruntime.dll(Windows 11 System32 등)과 부딪히지 않게 함께 둔 onnxruntime.dll을 먼저 올리고 버전을 확인합니다. 2026-12-13 System32에 onnxruntime 1.17이 있는 Windows PC에서 편집기와 빌드 실행 파일 모두 초기화까지 확인했습니다. 실제로 말해 인식되는지는 아직 확인하지 않았습니다.
- **음성 macOS**: 편집기(Apple silicon)에서 개발·시험용으로만 확인했습니다. 마이크를 OS 설정에서 막으면 무음이 들어옵니다.

## 12. 문제 해결

| 증상 | 확인할 것 |
| --- | --- |
| 패널에 "웹뷰 라이브러리가 없습니다" | 3절 라이브러리 설치. Windows는 UWB, Android는 TLab, Mac·iOS는 unity-webview |
| Mac·iOS에서 패널에 "WKWebView 웹뷰는 월드 공간 패널에서 쓸 수 없습니다" | 덮는 방식 웹뷰라 화면 캔버스 패널(데스크톱 프리팹)만 지원 |
| 페이지가 뜨는데 명령이 안 옴 | Allowed Origins에 페이지 출처가 있는지. Unity 콘솔의 `[UnityUtils]` 경고 |
| Unity → 웹 이벤트가 안 감 | 페이지 로드 전에 보냈는지(`SendEvent`가 false). 웹이 준비 명령을 부른 뒤 보내기 |
| Windows에서 페이지가 안 그려짐, 패널에 "웹 엔진(UWB)이 종료됐습니다" | 패널의 **Disable Sandbox**를 켜 보기(일부 PC의 CEF GPU 프로세스 문제, 종료 코드 0xC0000135). 그래도 꺼지면 `Library/UnityWebBrowser.Engine.Cef.log` |
| Quest에서 로컬 사이트가 빈 화면 | 9절 3번 네트워크 보안 설정 |
| VR 레이로 안 눌림 | 캔버스에 TrackedDeviceGraphicRaycaster, EventSystem에 XR UI Input Module |
| 음성 `RuntimeMissing` | 현재 플랫폼의 음성 런타임 팩 설치(10절). 다른 버전의 sherpa-onnx·onnxruntime이 프로젝트에 있는지 |
| 음성 `ModelMissing`·`ModelCorrupt` | 모델 팩을 다시 설치(10절). 팩 폴더 안 파일을 고치면 SHA-256이 달라져 불러오지 않습니다 |

## 13. 개발·시험

- `package/` Unity 패키지(UPM), `package/Samples~` 샘플
- `dotnet/` Unity 없이 순수 C# 코드를 빌드·시험하는 프로젝트
- `examples/UnityUtilsDev` 개발용 Unity 프로젝트(PlayMode 시험, 기기 시험 장면, 프리팹·샘플 장면 생성 메뉴)
- `tools/` 공개 전 점검 스크립트, 음성 팩 만들기(`make-voice-pack.py`, `voice-packs/`)

```
dotnet test dotnet/UnityUtils.Pure.Tests
```

음성 실제 추론 시험은 풀린 모델 팩과 런타임 팩 폴더를 환경 변수로 주면 돕니다(없으면 건너뜀).

```
UNITY_UTILS_VOICE_MODELS=<voice-model-ko 폴더> UNITY_UTILS_VOICE_NATIVE=<voice-runtime-osx-arm64 폴더> dotnet test dotnet/UnityUtils.Pure.Tests
```

기기 시험 방법은 [docs/device-tests.md](docs/device-tests.md), 설계는 [docs/design.md](docs/design.md)를 봅니다.
