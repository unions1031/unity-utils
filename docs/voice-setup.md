# 음성 팩 설치 안내(앱 개발자용)

Voice 모듈(`OnDeviceVoice`)은 패키지만으로는 돌지 않습니다. 네이티브 라이브러리와 모델(합쳐 약 290MB)은 크기와 라이선스 때문에 패키지에 넣지 않았고, GitHub Release의 **음성 팩**(zip)으로 따로 받아 프로젝트에 설치합니다. 음성을 쓰지 않는 앱은 설치하지 않아도 됩니다.

팩을 만들고 Release에 올리는 순서는 [voice-release.md](voice-release.md)에 있습니다(저장소 주인용).

## 1. 받을 곳

**https://github.com/unions1031/unity-utils/releases**

`voice-packs-<날짜>` 태그의 Release에서 받습니다. Release 설명에 zip마다 크기와 SHA-256이 있습니다.

지금 올라가 있는 팩은 **`voice-packs-2026.12.02`**입니다(https://github.com/unions1031/unity-utils/releases/tag/voice-packs-2026.12.02). 로그인 없이 받을 수 있습니다. 아래 링크를 눌러 받거나, 3절의 "팩 받기(주소)" 창에 링크와 SHA-256을 그대로 넣습니다.

| 팩 | 받기 | 크기(바이트) | SHA-256 |
| --- | --- | --- | --- |
| 모델(한국어) | [voice-model-ko-2026.12.02.zip](https://github.com/unions1031/unity-utils/releases/download/voice-packs-2026.12.02/voice-model-ko-2026.12.02.zip) | 239,191,061 | `dceeba2b0930fd5c4dd5509cff3abb393f774241dce16c009cbc6bfcf2d46585` |
| 런타임 Windows | [voice-runtime-win-x64-2.0.3.zip](https://github.com/unions1031/unity-utils/releases/download/voice-packs-2026.12.02/voice-runtime-win-x64-2.0.3.zip) | 8,474,688 | `2c1ac606a96b3a8bc68a31ffa288d4188d05db03211fd5b70b153a9617630af0` |
| 런타임 Apple silicon Mac | [voice-runtime-osx-arm64-2.0.3.zip](https://github.com/unions1031/unity-utils/releases/download/voice-packs-2026.12.02/voice-runtime-osx-arm64-2.0.3.zip) | 9,668,817 | `9bab533ba4a83956b1cfddfab4d68829c04be2abdf8db9b458861ac5e2e28b21` |
| 런타임 Quest·Android | [voice-runtime-android-arm64-2.0.3.zip](https://github.com/unions1031/unity-utils/releases/download/voice-packs-2026.12.02/voice-runtime-android-arm64-2.0.3.zip) | 10,175,297 | `d4046afc0613631b2cd75883fc62c2aff0f07a631ab47fc7ee99fa134f8b641f` |

모델 팩에는 합성 모델(OpenRAIL-M)이 들어 있습니다. 받기 전에 7절의 사용 제한을 보세요.

## 2. 필요한 팩

| 팩 | 필요한 곳 |
| --- | --- |
| `voice-model-ko-<버전>.zip` | 모든 플랫폼(약 239MB, 풀면 약 266MB) |
| `voice-runtime-win-x64-<버전>.zip` | Windows 편집기·Windows 빌드 |
| `voice-runtime-osx-arm64-<버전>.zip` | Apple silicon Mac 편집기 |
| `voice-runtime-android-arm64-<버전>.zip` | Quest·Android 빌드 |

모델 팩 하나와, 편집기를 여는 OS와 빌드 대상 플랫폼의 런타임 팩을 받습니다. 예를 들어 Windows 편집기에서 Quest 앱을 만들면 모델, win-x64, android-arm64 세 개입니다.

## 3. 설치

1. 받은 zip이 Release에 올린 것과 같은지 SHA-256을 1절 표(또는 Release 설명)의 값과 맞춰 봅니다. Windows는 `certutil -hashfile <zip> SHA256`, Mac은 `shasum -a 256 <zip>`입니다.
2. Unity 편집기 메뉴 **UnityUtils → Voice → 팩 설치(zip 파일)** 를 누르고 zip을 고릅니다. 팩마다 한 번씩 합니다.
3. 설치는 임시 폴더에 풀어 zip 안 목록(`manifest.json`)대로 모든 파일의 크기와 SHA-256을 확인한 뒤에만 제자리로 옮깁니다. 하나라도 다르면 아무것도 바꾸지 않습니다. 이 확인은 전송·저장 중 손상을 잡고, 받는 곳을 믿을 수 있는지는 1번이 확인합니다.
4. 런타임 팩을 바꿔 설치했다면 편집기를 다시 시작합니다. 이미 올라간 라이브러리는 다시 시작해야 바뀝니다.

브라우저로 받지 않고 **UnityUtils → Voice → 팩 받기(주소)** 창에서 받기와 설치를 한 번에 할 수도 있습니다. 주소 칸에 1절 표의 링크를, **zip SHA-256** 칸에 같은 줄의 값을 넣으면 1번 확인까지 함께 합니다.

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

합성 모델 Supertonic 3는 BigScience **OpenRAIL-M**입니다(MIT 아님). 이 패키지 코드(MIT)와 달리, 이 모델이 든 앱을 배포하면 아래 조건이 앱에 따라옵니다. 원문은 모델 팩의 `licenses/supertonic-3-OpenRAIL-M.txt`이고, 다른 구성 요소의 라이선스는 패키지의 `THIRD_PARTY_NOTICES.md`에 있습니다. 이 절은 원문을 읽고 정리한 안내이며 법률 자문이 아닙니다. 상용 출시 전에는 원문과 법무 확인을 거치세요.

인식 모델(Zipformer 한국어, Apache-2.0), 말끝 감지(Silero VAD, MIT), 런타임(sherpa-onnx Apache-2.0, ONNX Runtime MIT)에는 사용 제한이 없습니다. 읽기(합성)를 쓰지 않아도 모델 팩에는 합성 모델이 들어 있으므로, 모델 팩을 넣어 배포하는 앱은 이 절을 따릅니다.

### 앱이 할 일

1. **AI 음성 표시**: 읽기 소리가 AI로 합성한 음성임을 사용자가 알 수 있게 합니다. 예를 들어 처음 소리를 낼 때나 설정·정보 화면에 "이 앱의 음성은 AI로 합성한 것입니다"를 둡니다(부속서 A의 e).
2. **사용 제한을 약관에 넣기**: 앱의 이용 약관(EULA 등)에 아래 사용 제한을 지켜야 한다는 조항을 넣고, 이 제한이 있다는 것을 사용자에게 알립니다(4항 a, 5항).
3. **라이선스 사본 함께 주기**: 앱의 오픈 소스·라이선스 화면이나 함께 배포하는 문서에 OpenRAIL-M 원문을 넣습니다. 모델 팩의 `licenses/` 폴더는 빌드에 함께 들어갑니다(4항 b).
4. **표시 유지**: 모델의 저작권·귀속 표시를 지우지 않습니다. 모델 파일을 바꿔 배포하면 바꿨다는 표시를 둡니다(4항 c·d). 이 패키지는 모델 파일을 바꾸지 않습니다.

### 쓰면 안 되는 용도(부속서 A 요약)

| | 내용 |
| --- | --- |
| a | 법령 위반 |
| b | 미성년자를 착취하거나 해치는 것 |
| c | 남을 해칠 의도로 거짓으로 확인되는 정보를 만들거나 퍼뜨리는 것 |
| d | 개인을 해치는 데 쓰일 수 있는 개인 식별 정보를 만들거나 퍼뜨리는 것 |
| e | 만든 내용을 내보내면서 기계가 만든 것이라고 분명히 알리지 않는 것 |
| f | 명예 훼손, 비방, 괴롭힘 |
| g | 동의 없이 남을 사칭하는 것(실존 인물의 목소리 흉내 등) |
| h | 개인의 법적 권리에 불리하거나 구속력 있는 의무를 만드는 완전 자동 결정 |
| i | 행동이나 성격 특성을 근거로 차별하거나 해치는 것 |
| j | 나이·신체·정신 특성 같은 취약점을 이용해 행동을 왜곡하고 해를 끼치는 것 |
| k | 법으로 보호되는 특성에 따른 차별 |
| l | 의료 조언, 의료 결과 해석 |
| m | 사법·수사·출입국·난민 절차용 정보 생성(예: 범죄 가능성 예측) |

### 그 밖의 조항

- 합성한 소리에 대해 라이선스를 준 쪽은 권리를 주장하지 않지만, 그 소리와 쓰임에 대한 책임은 앱에 있습니다(6항).
- 라이선스를 준 쪽은 위반 사용을 제한하거나 모델을 갱신할 권리를 두고, 사용자는 최신 버전을 쓰도록 노력해야 한다고 적혀 있습니다(7항). 원 저장소는 개발이 끝난(archived) 상태입니다.
- 모델이 특허를 침해한다고 소송을 걸면 특허 라이선스가 끝납니다(3항).
