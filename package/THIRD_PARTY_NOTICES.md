# 제3자 고지

이 패키지의 코드는 MIT 라이선스입니다(`LICENSE.md`). 패키지 폴더에는 제3자 코드·바이너리·모델·글꼴이 들어 있지 않습니다(2026-12-07 추적 파일 확인). 아래 것들은 따로 설치하거나 의존 패키지로 받으며, 각각의 라이선스를 따릅니다. 법률 검토를 거친 내용은 아닙니다.

라이선스는 2026-12-07에 각 원본(저장소의 LICENSE 파일, 모델 저장소의 라이선스 표시와 LICENSE, NuGet 패키지 안의 LICENSE, Unity 패키지의 LICENSE.md)에서 다시 확인했습니다.

## 음성(Voice) 팩

음성 런타임 팩과 모델 팩은 `manifest.json`의 `licenses`와 `licenses/` 폴더에 원문을 함께 넣습니다(`tools/voice-packs/*.json`).

| 대상 | 라이선스 | 출처 | 지킬 것 |
| --- | --- | --- | --- |
| sherpa-onnx v2.0.3 공유 라이브러리(`sherpa-onnx-c-api`) | Apache-2.0 | https://github.com/k2-fsa/sherpa-onnx | 라이선스 사본. v2.0 이후판이라 espeak-ng·piper-phonemize(GPL)가 들어 있지 않음(2026-11-30 바이너리 검사). 정적으로 들어간 다른 오픈소스 목록은 upstream 저장소 기준 |
| ONNX Runtime 1.28.2(sherpa-onnx 배포물에 포함) | MIT | https://onnxruntime.ai | 라이선스와 ThirdPartyNotices 사본 |
| Zipformer 한국어 스트리밍 STT(`sherpa-onnx-streaming-zipformer-korean-2024-06-16`) | Apache-2.0 | https://huggingface.co/k2-fsa/sherpa-onnx-streaming-zipformer-korean-2024-06-16 | 라이선스 사본, KsponSpeech(NIA AI Hub) 학습 데이터 출처 표기 |
| Silero VAD v4(`silero_vad.onnx`) | MIT | https://github.com/snakers4/silero-vad | 라이선스 사본 |
| Supertonic 3 모델 가중치(`sherpa-onnx-supertonic-3-tts-int8-2026-05-11`) | BigScience OpenRAIL-M | https://huggingface.co/Supertone/supertonic-3 | **MIT가 아님.** 라이선스 부속서 A의 사용 제한을 최종 사용자에게 전하고, 합성 음성이 AI로 만든 것임을 알림. 원 저장소는 개발·지원이 끝난(archived) 상태 |
| Supertonic 예제 코드 | MIT | https://github.com/supertone-oss-archive/supertonic | 모델 팩에 사본(이 패키지는 예제 코드를 쓰지 않음) |

## 웹뷰

| 대상 | 라이선스 | 출처 |
| --- | --- | --- |
| UnityWebBrowser(UWB) | MIT | https://github.com/Voltstro-Studios/UnityWebBrowser |
| TLabWebView | MIT | https://github.com/TLabAltoh/TLabWebView |
| unity-webview | zlib | https://github.com/gree/unity-webview |

세 라이브러리는 패키지에 넣지 않고 설치 안내만 둡니다(`docs/webview-setup.md`).

## 의존 패키지(Unity가 받음)

| 대상 | 라이선스 | 쓰는 곳 |
| --- | --- | --- |
| Newtonsoft Json for Unity(`com.unity.nuget.newtonsoft-json`, 필수 의존) | Unity Companion License. 안에 든 Json.NET은 MIT(https://github.com/JamesNK/Newtonsoft.Json), 패키지의 `Third Party Notices.md` | Bridge 메시지, Http JSON |
| uGUI(`com.unity.ugui`) | Unity Companion License | 웹뷰 패널·런처·키보드 화면 |
| Input System(`com.unity.inputsystem`, 선택) | Unity Companion License | 데스크톱 T 키, 컨트롤러 버튼 부품 |
| XR Interaction Toolkit(`com.unity.xr.interaction.toolkit`, 선택), 샘플이 쓰는 Starter Assets | Unity Companion License | VR 레이 입력. Starter Assets는 패키지·저장소에 넣지 않고 사용자가 가져옴 |
| OpenXR(`com.unity.xr.openxr`, 샘플·앱 설정) | Unity Companion License | 패키지 코드는 직접 쓰지 않음 |

Unity Companion License는 Unity 엔진과 함께 쓰는 조건의 라이선스입니다. 각 패키지의 `LICENSE.md`를 봅니다.

