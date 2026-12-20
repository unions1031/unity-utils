# 음성 팩 설치 안내(앱 개발자용)

Voice 모듈(`OnDeviceVoice`)은 패키지만으로는 돌지 않습니다. 네이티브 라이브러리와 모델(합쳐 약 290MB)은 크기와 라이선스 때문에 패키지에 넣지 않았고, GitHub Release의 **음성 팩**(zip)으로 따로 받아 프로젝트에 설치합니다. 음성을 쓰지 않는 앱은 설치하지 않아도 됩니다.

팩을 만들고 Release에 올리는 순서는 [voice-release.md](voice-release.md)에 있습니다(저장소 주인용).

## 1. 받을 곳

**https://github.com/unions1031/unity-utils/releases**

`voice-packs-<날짜>` 태그의 Release에서 받습니다. Release 설명에 zip마다 크기와 SHA-256이 있습니다.

- 저장소가 비공개인 동안은 GitHub에 로그인해 저장소 권한이 있어야 받을 수 있습니다. 브라우저로 받아 2절의 "zip 파일"로 설치하세요. 편집기의 "주소" 받기는 로그인 없이 받으므로 공개 전에는 실패합니다.

## 2. 필요한 팩

| 팩 | 필요한 곳 |
| --- | --- |
| `voice-model-ko-<버전>.zip` | 모든 플랫폼(약 239MB, 풀면 약 266MB) |
| `voice-runtime-win-x64-<버전>.zip` | Windows 편집기·Windows 빌드 |
| `voice-runtime-osx-arm64-<버전>.zip` | Apple silicon Mac 편집기 |
| `voice-runtime-android-arm64-<버전>.zip` | Quest·Android 빌드 |

모델 팩 하나와, 편집기를 여는 OS와 빌드 대상 플랫폼의 런타임 팩을 받습니다. 예를 들어 Windows 편집기에서 Quest 앱을 만들면 모델, win-x64, android-arm64 세 개입니다.

## 3. 설치

1. 받은 zip이 Release에 올린 것과 같은지 SHA-256을 Release 설명의 값과 맞춰 봅니다. Windows는 `certutil -hashfile <zip> SHA256`, Mac은 `shasum -a 256 <zip>`입니다.
2. Unity 편집기 메뉴 **UnityUtils → Voice → 팩 설치(zip 파일)** 를 누르고 zip을 고릅니다. 팩마다 한 번씩 합니다.
3. 설치는 임시 폴더에 풀어 zip 안 목록(`manifest.json`)대로 모든 파일의 크기와 SHA-256을 확인한 뒤에만 제자리로 옮깁니다. 하나라도 다르면 아무것도 바꾸지 않습니다. 이 확인은 전송·저장 중 손상을 잡고, 받는 곳을 믿을 수 있는지는 1번이 확인합니다.
4. 런타임 팩을 바꿔 설치했다면 편집기를 다시 시작합니다. 이미 올라간 라이브러리는 다시 시작해야 바뀝니다.

저장소가 공개된 뒤에는 **UnityUtils → Voice → 팩 받기(주소)** 창에서 받기와 설치를 한 번에 할 수 있습니다. 주소 칸에 `https://github.com/unions1031/unity-utils/releases/download/<태그>/<zip 이름>`을, **zip SHA-256** 칸에 Release 설명의 값을 넣으면 1번 확인까지 함께 합니다.

설치되는 곳은 다음과 같습니다.

| 팩 | 위치 |
| --- | --- |
| 런타임 | `Assets/UnityUtilsVoice/Plugins/<플랫폼>` |
| 모델 | `Assets/StreamingAssets/UnityUtilsVoice/voice-model-ko` |

## 4. 앱 저장소에서는 git에서 뺍니다

설치한 팩은 앱 저장소에 커밋하지 않습니다. 저장소가 무거워지고, 모델의 인식 인코더 파일(약 127MB)이 GitHub의 파일 한도(100MB)를 넘어 일반 git으로는 올라가지도 않습니다. 앱 저장소의 `.gitignore`에 다음을 넣습니다.

```
/Assets/UnityUtilsVoice/
/Assets/UnityUtilsVoice.meta
/Assets/StreamingAssets/UnityUtilsVoice/
/Assets/StreamingAssets/UnityUtilsVoice.meta
```

- 앱 저장소를 새로 클론한 사람과 빌드 PC(CI 포함)는 각자 2~3절대로 설치합니다. 앱 README에 "음성 팩 설치: unity-utils의 docs/voice-setup.md"처럼 적어 두세요.
- 팩 버전을 올릴 때는 앱 README에 어떤 태그를 쓰는지 같이 적어 모두 같은 팩을 쓰게 합니다.

## 5. 설치 확인

1. 패키지 샘플 **Voice**를 Package Manager에서 가져와 `VoiceDesktop` 장면을 Play합니다.
2. 화면에 "준비됨. 버튼을 누르는 동안 말하세요."가 뜨면 설치가 된 것입니다. **누르고 말하기**를 누른 채 말해 보고, **읽기**로 합성 소리를 들어 봅니다.
3. 오류가 뜨면 아래 표를 봅니다.

| 오류 | 확인할 것 |
| --- | --- |
| `RuntimeMissing` | 편집기 OS(또는 빌드 대상)의 런타임 팩을 설치했는지. 프로젝트에 다른 버전의 sherpa-onnx·onnxruntime이 있는지 |
| `ModelMissing` | 모델 팩을 설치했는지 |
| `ModelCorrupt` | 모델 팩을 다시 설치. 팩 폴더 안 파일을 고치면 SHA-256이 달라져 불러오지 않습니다 |

## 6. 빌드

- 모델은 StreamingAssets에 있어 빌드에 그대로 들어갑니다(앱 크기가 약 266MB 늘어남).
- **Windows**: 런타임은 빌드의 `<앱>_Data/Plugins/x86_64`에 들어갑니다. Windows 11의 System32에 다른 버전 onnxruntime.dll이 있어도 앱에 들어간 것을 먼저 올리므로 부딪히지 않습니다(2026-12-13 확인).
- **Quest·Android**: 첫 실행 때 APK 안 모델을 앱 저장소로 복사하고 확인하므로 첫 초기화가 오래 걸리고, 저장 공간이 모델 크기만큼 더 듭니다.

## 7. 라이선스

합성 모델 Supertonic 3는 BigScience **OpenRAIL-M**입니다(MIT 아님). 앱은 모델 라이선스의 사용 제한 조항을 사용자에게 전하고, 읽기 소리가 AI로 합성한 음성임을 알려야 합니다. 모델 팩의 `licenses/`와 패키지의 `THIRD_PARTY_NOTICES.md`를 보세요.
