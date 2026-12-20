# WebView 설치·적용 안내

이 패키지는 웹뷰 라이브러리를 포함하지 않습니다. 플랫폼에 맞는 라이브러리를 프로젝트에 직접 설치하면, 해당 어댑터가 자동으로 컴파일됩니다(asmdef versionDefines). 설치한 뒤에는 보통 `WebViewPanel` 프리팹을 놓고 주소만 넣으면 됩니다(README 5절). 3·4절은 어댑터를 직접 조립할 때의 방법입니다.

| 대상 | 라이브러리 | 어댑터 | 켜지는 조건 |
| --- | --- | --- | --- |
| PC VR·데스크톱(Windows) | UnityWebBrowser(UWB) 2.2 이상 | `UnityUtils.WebView.Uwb.UwbWebView` | `dev.voltstro.unitywebbrowser` 설치 + `com.unity.ugui` |
| Quest(Android) | TLabWebView 1.0 이상 | `UnityUtils.WebView.Tlab.TlabWebView` | `com.tlabaltoh.webview` 설치 |
| Mac·iOS(화면 패널만) | unity-webview(gree) | `UnityUtils.WebView.Gree.GreeWebView` | `net.gree.unity-webview` 설치 + `com.unity.ugui` |

공통으로 `UnityUtils.WebView.PointerActivation`(사용자 클릭 기록)은 `com.unity.ugui`가 있을 때 켜집니다.

## 1. UWB 설치(Windows)

`Packages/manifest.json`에 범위 레지스트리와 패키지를 넣습니다.

```json
{
  "scopedRegistries": [
    {
      "name": "VoltUPR",
      "url": "https://upr.voltstro.dev",
      "scopes": ["dev.voltstro", "org.nuget", "com.cysharp.unitask"]
    }
  ],
  "dependencies": {
    "dev.voltstro.unitywebbrowser": "2.2.8",
    "dev.voltstro.unitywebbrowser.communication.pipes": "2.2.0",
    "dev.voltstro.unitywebbrowser.engine.cef": "2.2.8",
    "dev.voltstro.unitywebbrowser.engine.cef.win.x64": "2.2.8"
  }
}
```

- UWB는 별도 프로세스(CEF 엔진)를 띄우므로 IL2CPP 빌드를 지원하지 않습니다. Windows 빌드는 Mono로 합니다.
- 엔진·통신 설정은 UWB가 Resources에 둔 `Cef Engine Configuration`, `Pipes Communication Layer` 에셋을 클라이언트 관리자에 지정합니다.
- 웹뷰를 여러 개 쓸 수 있습니다. `UwbWebView`의 `separateInstance`(기본 켜짐)가 웹뷰마다 통신 에셋을 복사해 파이프 이름(TCP면 빈 포트)을 따로 주고, 동시에 뜬 두 번째 웹뷰부터는 캐시 폴더와 로그 파일을 `UWBCache-2`, `UWBCache-3`처럼 나눕니다. 번호는 생성 순서로 정해져 같은 장면이면 실행할 때마다 같은 폴더(쿠키·저장소)를 씁니다.
- 같은 앱을 동시에 여러 개 켜도 같은 방식으로 나눕니다. 쓰는 동안 캐시 폴더 옆의 `UWBCache.lock` 파일을 열어 두어 다른 앱에 알리며, 앱이 비정상 종료돼도 잠금은 남지 않습니다. 나중에 켠 앱은 `UWBCache-2`를 쓰므로 쿠키와 로그인이 먼저 켠 앱과 따로입니다. `separateInstance`를 끄면 나누지 않습니다.
- 웹뷰를 없앤 직후 같은 캐시 폴더로 새 웹뷰를 만들면, 이전 엔진 프로세스가 아직 폴더를 쥐고 있어 CEF가 시작하지 못할 수 있습니다. Windows의 CEF는 사용 중 표시 파일을 남기지 않아 어댑터가 미리 알 수 없습니다. 이전 엔진(`UnityWebBrowser.Engine.Cef`)이 끝난 뒤 만듭니다.
- UWB는 `ExecuteJs` 호출을 스레드 풀에서 따로 보내 실행 순서를 보장하지 않습니다. 어댑터는 보낼 스크립트를 모아 두었다가 메인 스레드의 다음 차례에 한 스크립트로 묶어 보내고(`WebScripts.Batch`), 페이지 로드가 끝나면 shim을 그 묶음의 맨 앞에 둡니다. 그래서 같은 프레임에 연달아 보낸 `SendEvent`는 보낸 순서대로 도착합니다. 서로 다른 프레임에 보낸 것은 묶음이 따로라 이론상 순서가 바뀔 수 있습니다(한 프레임 넘게 밀리는 경우). 묶음 안의 스크립트 하나가 문법 오류면 그 묶음 전체가 실행되지 않습니다.
- 화면 패널은 캔버스 배율만큼 페이지를 확대합니다(`WebViewPanel`의 Scale Page With Canvas, CEF 확대 단계 = log(배율)/log(1.2)). CEF가 확대를 호스트별로 기억하므로 로드 시작과 끝에 다시 줍니다. UWB의 `SetZoomLevelPercent`는 식이 달라 쓰지 않습니다. 4K 크기(3840×2160)로 키운 Windows 창에서 페이지 폭과 글자 크기가 같은 것을 확인했습니다(2026-12-20).
- 알려진 문제: 개발 PC 한 대에서 CEF 샌드박스 안의 GPU 프로세스가 DLL을 찾지 못해 종료(코드 0xC0000135)되고 엔진이 꺼졌습니다. 클라이언트의 `noSandbox`(WebViewPanel은 Disable Sandbox)를 켜면 해결됐습니다. 같은 PC에서도 batch 모드 시험은 샌드박스를 켠 채 통과하지만, 직접 연 편집기에서 Play하면 2026-11-17에도 같은 코드로 엔진이 꺼졌습니다. 그래서 batch 시험 결과만으로는 판단할 수 없습니다. 다른 PC에서는 아직 확인하지 않았습니다. 엔진이 꺼지면 `WebViewPanel`은 웹뷰를 끄고 패널에 안내 문구(종료 코드, Disable Sandbox 안내)를 띄웁니다.

## 2. TLabWebView 설치(Quest)

```json
{
  "dependencies": {
    "com.tlabaltoh.webview": "https://github.com/TLabAltoh/TLabWebView.git#upm",
    "com.tlabaltoh.vkeyborad": "https://github.com/TLabAltoh/TLabVKeyborad.git#upm",
    "com.unity.ugui": "2.0.0",
    "com.unity.modules.audio": "1.0.0",
    "com.unity.modules.androidjni": "1.0.0",
    "com.unity.modules.unitywebrequestwww": "1.0.0"
  }
}
```

- 장면에 TLab의 `BrowserManager`가 하나 있어야 합니다(프레임 버퍼 정리, TLab README 요구 사항). `WebViewPanel`을 쓰면 없을 때 자동으로 만듭니다.
- Quest 빌드 설정은 Android, Linear 색 공간, 최소 API 32, 대상 API 34(Meta 권장)입니다. 이 패키지의 시험은 `https://` 주소만 써서 TLab의 cleartext 기호는 넣지 않았습니다.
- TLab 패키지는 아래 Unity 모듈을 의존성으로 선언하지 않아 직접 넣어야 컴파일됩니다: ugui, audio, androidjni, unitywebrequestwww.
- 편집기에서는 페이지가 그려지지 않습니다. Android 기기(Quest)에서 확인합니다.
- Android WebView 모드 기준입니다. GeckoView 모드는 `window.tlab`이 없어 지금 어댑터의 전송 방식이 동작하지 않습니다.

## 2-1. unity-webview 설치(Mac·iOS)

`Packages/manifest.json`의 dependencies에 넣습니다. 버전 태그가 없는 저장소라 커밋 해시로 고정하는 것을 권합니다(아래는 이 패키지가 확인한 2026-10-22 커밋).

```json
"net.gree.unity-webview": "https://github.com/gree/unity-webview.git?path=/dist/package#950cfbac14dbbf72e87548e77ef11ecc8843988e"
```

- 라이선스는 zlib입니다. OS에 든 WKWebView를 쓰므로 엔진을 따로 넣지 않습니다. Mac 앱은 Mono와 IL2CPP, iOS는 IL2CPP로 빌드합니다(둘 다 빌드는 아직 확인하지 않았습니다).
- 웹뷰를 패널의 화면 사각형에 맞춰 Unity 화면 위에 덮는 방식입니다. 화면 캔버스(Screen Space) 패널에서만 쓰고, 월드 공간 패널에는 안내 문구만 뜹니다. 웹뷰는 늘 Unity UI 위에 보이고 마스크가 먹지 않습니다.
- `WebViewPanel`을 쓰면 따로 조립할 것이 없습니다. 어댑터가 숨은 오브젝트에 `WebViewObject`를 만들고, 매 프레임 패널 사각형과 보임 여부(오브젝트 활성, 캔버스 켜짐, 부모 CanvasGroup의 alpha)를 웹뷰에 맞춥니다.
- 웹 → Unity는 페이지의 `Unity.call(문자열)`, Unity → 웹은 `EvaluateJS`입니다.
- `http://` 주소는 OS의 보안 설정(ATS)에 막힐 수 있습니다. Mac 편집기에서 `http://127.0.0.1`의 로컬 사이트는 열리는 것을 확인했습니다. iOS 앱은 Info.plist에 로컬 네트워크 허용이 필요할 수 있습니다(미확인).
- Mac 편집기(Apple silicon)에서만 확인했습니다. Mac 앱 빌드와 iOS 빌드·기기 실행은 확인하지 않았습니다.

설치 전에 알아 둘 것(라이브러리 2026-10-22 커밋의 소스를 읽어 확인).

- **출처 확인의 한계**: 라이브러리가 메시지를 보낸 프레임과 그 출처를 알려 주지 않습니다. Bridge는 마지막으로 로드가 끝난 최상위 페이지 주소로만 출처를 확인하므로, 허용된 페이지 안의 다른 출처 iframe이 보낸 요청도 그 페이지의 것으로 처리됩니다. 믿을 수 없는 iframe(광고, 외부 위젯)이 들어 있는 페이지는 Mac·iOS에서 열지 마세요. 페이지 안에서 다른 주소로 넘어가는 경우에도 새 페이지의 로드가 끝나기 전까지는 이전 주소로 봅니다(TLab 어댑터와 같음).
- **Android(Quest) 빌드에 끼어듭니다**: 이 라이브러리는 Android용 빌드 훅을 함께 갖고 있어, 설치만 해도 Android 빌드에 자기 AAR과 FileProvider, 사진·동영상·오디오 읽기 권한을 더합니다. Quest도 빌드하는 프로젝트라면 Apple용 프로젝트를 따로 두거나, 넣은 뒤 APK의 권한 목록을 비교하세요.
- **Mac 편집기에서 Windows를 빌드 대상으로 고르면 라이브러리의 C#이 컴파일되지 않습니다**(편집기 OS와 빌드 대상 분기가 어긋남). Windows도 빌드하는 프로젝트에서는 Windows PC에서 빌드하거나 Apple용 프로젝트를 따로 두세요.
- Mac에서 패널 크기를 자주 바꾸면 라이브러리가 이전 스냅샷 텍스처를 바로 놓지 않아 메모리가 늘 수 있습니다(크기를 애니메이션하지 않는 것을 권함).
- 이런 이유로 이 저장소의 예제 프로젝트(`examples/UnityUtilsDev`)에는 기본으로 넣지 않았습니다. Mac에서 `AppleWebViewPlayTests`를 돌릴 때만 위 한 줄을 넣습니다(시험 어셈블리는 라이브러리가 있을 때만 컴파일됩니다).

## 3. 장면 구성(어댑터를 직접 조립할 때)

### 데스크톱(화면 위 2D 창)
1. Screen Space 캔버스 아래 RawImage 오브젝트에 UWB `WebBrowserUIFull`을 붙이고 엔진·통신·입력 처리기 에셋을 지정합니다(마우스·키보드·IME를 UWB가 처리).
2. 같은 오브젝트에 `UwbWebView`, `PointerActivation`(webView에 UwbWebView 지정)을 붙입니다.

### PC VR(월드 공간 패널)
1. World Space 캔버스(이벤트 카메라 지정, XR UI 입력 모듈) 아래 RawImage 오브젝트에 UWB `WebBrowserUIBasic`과 입력 처리기 에셋을 지정합니다.
2. 같은 오브젝트에 `UwbWebView`, `UwbPointerInput`을 붙입니다. `UwbPointerInput`이 UWB의 마우스 처리를 끄고 레이 포인터 이벤트를 웹 페이지 클릭·이동·스크롤로 바꿔 보내며, 누를 때 사용자 활성화를 기록합니다.

### Quest(월드 공간 패널)
1. TLab의 Browser 프리팹(`Resources/TLab/WebView/Browser.prefab`)을 World Space 캔버스에 넣습니다. 입력은 TLab의 BrowserInputListener가 처리합니다.
2. BrowserContainer가 있는 오브젝트에 `TlabWebView`를 붙이고, 화면(레이캐스트 대상) 오브젝트에 `PointerActivation`을 붙입니다.
3. 장면에 `BrowserManager`가 하나 있어야 합니다.
4. `TlabWebView`가 브라우저 초기화(`Init`)와 매 프레임 메시지 처리(`DispatchMessageQueue`)를 맡습니다.

기기에서 직접 확인하는 방법은 [기기 시험 안내](device-tests.md)를 봅니다.

## 4. Bridge 연결(어댑터를 직접 조립할 때, WebViewPanel은 `panel.Bridge`)

```csharp
var router = new BridgeRouter(new BridgeOptions
{
    AllowedOrigins = { "https://example.com" },
    OnClose = webView.Close,
    OpenExternal = uri => Application.OpenURL(uri.ToString()),
});
router.Register("echo", call => call.Payload);
var bridge = new WebViewBridge(webView, router); // 메인 스레드에서 만듭니다
webView.Open("https://example.com/");
```

웹 페이지 쪽:

```js
function start() {
  unityUtils.call('hello').then(function (r) { console.log(r.version); });
  unityUtils.on('someEvent', function (payload) { /* ... */ });
}
if (window.unityUtils) start(); else window.addEventListener('unityutilsready', start);
```

- `unityUtils`는 어댑터가 페이지 로드가 끝날 때마다 넣습니다. 페이지가 직접 넣을 필요는 없습니다.
- 출처는 메시지를 받은 순간의 페이지 주소로 판단합니다. 허용 목록에는 실제 페이지의 스킴·호스트·포트를 넣습니다.
