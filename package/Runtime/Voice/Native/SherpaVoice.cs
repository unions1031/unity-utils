// 모델 팩을 확인하고 sherpa-onnx 인식·합성 엔진을 불러옵니다.
using System;
using System.Threading;

namespace UnityUtils.Voice.Native
{
    /// <summary>sherpa-onnx 엔진 불러오기입니다. <see cref="VoiceSession"/>의 엔진 불러오기 함수로 씁니다.</summary>
    public static class SherpaVoice
    {
        /// <summary>네이티브 sherpa-onnx 버전입니다. 라이브러리가 없으면 DllNotFoundException이 납니다.</summary>
        public static string NativeVersion => Utf8Strings.Read(SherpaNative.GetVersion());

        /// <summary>네이티브 sherpa-onnx가 쓰는 ONNX Runtime 버전입니다.</summary>
        public static string OnnxRuntimeVersion => Utf8Strings.Read(SherpaNative.GetOnnxruntimeVersion());

        /// <summary>
        /// 모델 팩을 매니페스트로 확인하고(실패하면 ModelMissing·ModelCorrupt), sherpa-onnx·ONNX Runtime 버전을 확인한 뒤(다르면 RuntimeMissing)
        /// 인식·합성 엔진을 만듭니다.
        /// </summary>
        public static VoiceEngines Load(SherpaVoiceOptions options, CancellationToken cancellationToken = default)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            var manifest = PackManifest.Load(options.ModelRoot);
            PackVerifier.EnsureValid(options.ModelRoot, manifest, options.Check, cancellationToken);

            var version = NativeVersion;
            if (version != SherpaNative.ExpectedVersion)
                throw new VoiceException(VoiceErrorCode.RuntimeMissing,
                    "sherpa-onnx " + SherpaNative.ExpectedVersion + "이 필요한데 " + (version ?? "알 수 없음") + "이 설치돼 있습니다.");
            // Windows에서 다른 onnxruntime(예: System32)이 먼저 올라갔으면 여기서 막습니다.
            var runtime = OnnxRuntimeVersion;
            if (runtime != SherpaNative.ExpectedOnnxRuntimeVersion)
                throw new VoiceException(VoiceErrorCode.RuntimeMissing,
                    "ONNX Runtime " + SherpaNative.ExpectedOnnxRuntimeVersion + "이 필요한데 " + (runtime ?? "알 수 없음") + "이 올라와 있습니다.");

            cancellationToken.ThrowIfCancellationRequested();
            var recognizer = SherpaRecognizer.Create(options);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                return new VoiceEngines(recognizer, SherpaSynthesizer.Create(options));
            }
            catch
            {
                recognizer.Dispose();
                throw;
            }
        }
    }
}
