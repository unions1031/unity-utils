# 음성 팩 만들기와 Release 올리기 절차

Voice 모듈은 모델(약 266MB)과 sherpa-onnx 네이티브 라이브러리(플랫폼마다 약 30MB)를 패키지에 넣지 않습니다. 이 문서는 GitHub Release에 올릴 팩을 만드는 순서입니다. **업로드는 저장소 주인이 직접 합니다.** 이 저장소의 도구는 팩을 만들고 확인하는 데까지만 합니다.

## 1. 팩 종류

| 팩 | 명세 | 안에 든 것 | 설치 위치(에디터 메뉴 기준) |
| --- | --- | --- | --- |
| `voice-model-ko` | `tools/voice-packs/model-ko.json` | Zipformer 한국어 스트리밍(전부 int8), Silero VAD v4, Supertonic 3 int8, 라이선스 | `Assets/StreamingAssets/UnityUtilsVoice/voice-model-ko` |
| `voice-runtime-osx-arm64` | `runtime-osx-arm64.json` | `libsherpa-onnx-c-api.dylib`, `libonnxruntime.dylib` | `Assets/UnityUtilsVoice/Plugins/osx-arm64` |
| `voice-runtime-win-x64` | `runtime-win-x64.json` | `sherpa-onnx-c-api.dll`, `onnxruntime.dll`(/MT 빌드) | `Assets/UnityUtilsVoice/Plugins/win-x64` |
| `voice-runtime-android-arm64` | `runtime-android-arm64.json` | `libsherpa-onnx-c-api.so`, `libonnxruntime.so` | `Assets/UnityUtilsVoice/Plugins/android-arm64` |

모든 팩은 루트에 `manifest.json`(파일, 크기, SHA-256, 라이선스)을 둡니다. 형식은 `package/Runtime/Voice/PackManifest.cs`와 같습니다. 설치 쪽은 임시 폴더에 풀어 전체 SHA-256을 확인한 뒤에만 제자리로 옮깁니다.

## 2. 원본 받기

각 명세의 `sources`에 받을 주소가 있습니다. 한 폴더(아래 `<원본>`)에 다음 모양으로 풉니다.

```
<원본>/
  sherpa-onnx-streaming-zipformer-korean-2024-06-16/     (tar.bz2를 풂)
  sherpa-onnx-supertonic-3-tts-int8-2026-05-11/          (tar.bz2를 풂)
  silero_vad.onnx
  sherpa-onnx-v2.0.3-osx-arm64-shared-lib/lib/...        (tar.bz2를 풂)
  sherpa-onnx-v2.0.3-android/jniLibs/arm64-v8a/...       (android.tar.bz2를 이 폴더에 풂)
  org.k2fsa.sherpa.onnx.runtime.win-x64.2.0.3/runtimes/win-x64/native/...   (nupkg를 zip으로 풂)
  licenses/
    Apache-2.0.txt  silero-vad-LICENSE.txt  supertonic-3-LICENSE.txt  supertonic-sample-code-LICENSE.txt
    sherpa-onnx-LICENSE.txt  onnxruntime-LICENSE.txt  onnxruntime-ThirdPartyNotices.txt
```

- 모델·라이브러리 파일은 명세의 `source_sha256`과 같아야 합니다. 라이선스 원문은 출처가 고정 주소가 아니어서 확인 값을 두지 않았고, 도구가 "확인 값 없음"으로 알려 줍니다. 다르면 도구가 멈춥니다(2026-11-30 사전 확인에서 받은 공식 배포물 기준).
- ONNX Runtime 고지 파일은 GitHub 저장소 주소가 404여서(2026-12-02 확인) NuGet `Microsoft.ML.OnnxRuntime.Managed` 1.28.0 패키지 안의 `LICENSE.txt`, `ThirdPartyNotices.txt`를 씁니다. 1.28.2 패키지는 NuGet에 없습니다.

## 3. 팩 만들기

```
python3 tools/make-voice-pack.py tools/voice-packs/model-ko.json --source <원본> --out <출력> --zip
python3 tools/make-voice-pack.py tools/voice-packs/runtime-osx-arm64.json --source <원본> --out <출력> --zip
python3 tools/make-voice-pack.py tools/voice-packs/runtime-win-x64.json --source <원본> --out <출력> --zip
python3 tools/make-voice-pack.py tools/voice-packs/runtime-android-arm64.json --source <원본> --out <출력> --zip
```

출력은 `<출력>/<이름>/`(풀린 팩)과 `<출력>/<이름>-<버전>.zip`입니다. 도구가 zip 크기와 SHA-256을 찍습니다. 2026-12-02 이 Mac에서 만든 값은 다음과 같습니다(zip 항목 시각을 고정하므로 같은 원본이면 같은 값이 나와야 합니다).

| zip | 크기(바이트) | SHA-256 |
| --- | --- | --- |
| `voice-model-ko-2026.12.02.zip` | 239,191,061 | `dceeba2b0930fd5c4dd5509cff3abb393f774241dce16c009cbc6bfcf2d46585` |
| `voice-runtime-osx-arm64-2.0.3.zip` | 9,668,817 | `9bab533ba4a83956b1cfddfab4d68829c04be2abdf8db9b458861ac5e2e28b21` |
| `voice-runtime-win-x64-2.0.3.zip` | 8,474,688 | `2c1ac606a96b3a8bc68a31ffa288d4188d05db03211fd5b70b153a9617630af0` |
| `voice-runtime-android-arm64-2.0.3.zip` | 10,175,297 | `d4046afc0613631b2cd75883fc62c2aff0f07a631ab47fc7ee99fa134f8b641f` |

## 4. 올리기 전 확인

1. Mac에서 실제 추론 시험을 돌립니다.
   ```
   UNITY_UTILS_VOICE_MODELS=<출력>/voice-model-ko UNITY_UTILS_VOICE_NATIVE=<출력>/voice-runtime-osx-arm64 dotnet test dotnet/UnityUtils.Pure.Tests
   ```
   건너뜀 0개, 실패 0개여야 합니다.
2. Unity 에디터 메뉴 `UnityUtils/Voice/팩 설치(zip 파일)`로 zip을 골라 설치되는지 봅니다.
3. 라이선스: 모델 팩 `licenses/`에 Supertonic 3 OpenRAIL-M 원문이 있는지, Release 설명에 "모델은 MIT가 아님, 사용 제한 조항, AI 생성 음성 표시"를 적었는지 봅니다(`package/THIRD_PARTY_NOTICES.md`).

## 5. 올리기(저장소 주인이 직접)

1. GitHub에서 태그(예: `voice-packs-2026.12.02`)로 Release를 만들고 네 zip을 올립니다. 모델 zip은 GitHub Release 파일 한도(2GB) 안입니다.
2. Release 설명에 위 표(크기, SHA-256)와 라이선스 고지를 붙입니다.
3. 받는 쪽은 창의 "zip SHA-256" 칸에 Release 설명의 값을 넣어야 받는 곳까지 확인됩니다. zip 안 매니페스트 확인만으로는 손상만 잡습니다.
4. Release는 https://github.com/unions1031/unity-utils/releases 에 올립니다. 받는 쪽 주소는 `https://github.com/unions1031/unity-utils/releases/download/<태그>/<zip 이름>` 꼴이고, 에디터 메뉴 `UnityUtils/Voice/팩 받기(주소)`에 넣으면 받고 확인한 뒤 설치합니다. 패키지 코드에는 기본 주소를 넣지 않았습니다. 2026-12-21에 `voice-packs-2026.12.02`를 올렸습니다(3절 표의 zip과 같은 값, 같은 원본으로 다시 만들어 SHA-256이 모두 같음을 확인).
5. 앱 개발자용 설치 안내는 [voice-setup.md](voice-setup.md)입니다. 새 태그를 올리면 그 문서의 예와 README의 태그 이름이 맞는지 봅니다.
6. Release에는 이 문서 3절 표의 zip(같은 원본에서 만든 값)을 올립니다. 2026-12-13 Windows에서 만든 zip은 크기는 같고 SHA-256이 달랐습니다(zip 항목의 만든 OS 표시 차이로 추정, 확인 안 함). 여러 PC에서 만든 zip을 섞어 올리지 않습니다.
