// OnDeviceVoice를 실제 sherpa-onnx 플러그인·모델 팩으로 돌려 합성 → AudioClip → 인식 왕복과 음성 샘플 장면을 확인
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityUtils.Voice;

namespace UnityUtils.DevTests
{
    [Category("Voice")]
    public class VoicePlayTests
    {
        private const string Sentence = "주민등록증을 보여 주시겠어요?";
        private GameObject _go;
        private string _loadedScene;

        private static void RequirePacks()
        {
            var model = Path.Combine(Application.streamingAssetsPath, OnDeviceVoice.StreamingFolder, "voice-model-ko", "manifest.json");
            if (!File.Exists(model) || !Directory.Exists("Assets/UnityUtilsVoice/Plugins"))
                Assert.Ignore("음성 런타임·모델 팩이 설치돼 있지 않습니다(UnityUtils/Voice/팩 설치).");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_go != null)
                UnityEngine.Object.Destroy(_go);
            // 샘플 장면을 내립니다. 남겨 두면 그 장면의 Main Camera가 뒤 시험(카메라가 없는 상황을 보는 런처 시험)에 남습니다.
            if (_loadedScene != null)
            {
                var empty = SceneManager.CreateScene("Empty" + UnityEngine.Random.Range(0, 1 << 20));
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(_loadedScene);
                _loadedScene = null;
            }
        }

        [UnityTest]
        public IEnumerator SpeaksThenRecognizesItsOwnAudioClip()
        {
            RequirePacks();
            _go = new GameObject("Voice", typeof(AudioSource));
            var voice = _go.AddComponent<OnDeviceVoice>();
            var input = new ClipInput();
            voice.SetAudioInput(input);
            string final = null;
            VoiceError error = null;
            var initialized = false;
            var played = false;
            voice.Initialized += () => initialized = true;
            voice.FinalTranscript += t => final = t;
            voice.Error += e => error = e;
            voice.PlaybackFinished += () => played = true;

            yield return Wait(() => initialized || error != null, 60, "초기화가 끝나지 않았습니다.");
            Assert.That(error, Is.Null, error?.ToString());
            Assert.That(voice.State, Is.EqualTo(VoiceState.Ready));

            voice.Speak(Sentence);
            yield return Wait(() => voice.Output.CurrentClip != null, 30, "합성한 조각이 재생되지 않았습니다.");
            var clip = voice.Output.CurrentClip;
            Assert.That(clip.frequency, Is.EqualTo(44100));
            input.Samples = new float[clip.samples];
            clip.GetData(input.Samples, 0);
            input.Rate = clip.frequency;
            yield return Wait(() => played, 30, "PlaybackFinished가 오지 않았습니다.");

            voice.BeginListening();
            Assert.That(voice.State, Is.EqualTo(VoiceState.Listening));
            yield return Wait(() => final != null || error != null, 30, "최종 결과가 오지 않았습니다.");
            Assert.That(error, Is.Null, error?.ToString());
            Debug.Log("[VoicePlayTests] 인식: " + final);
            StringAssert.Contains("주민등록증", final);
            Assert.That(voice.State, Is.EqualTo(VoiceState.Ready));
        }

        [UnityTest]
        public IEnumerator FocusLossEndsListeningOnlyWhenEnabled()
        {
            RequirePacks();
            _go = new GameObject("Voice", typeof(AudioSource));
            var voice = _go.AddComponent<OnDeviceVoice>();
            // 끝에 무음을 붙이지 않아 끝점 감지로 저절로 끝나지 않게 합니다(최종 결과는 초점 잃음으로만 옴).
            var input = new ClipInput { PadSeconds = 0 };
            voice.SetAudioInput(input);
            var finals = new List<string>();
            string partial = null;
            VoiceError error = null;
            var initialized = false;
            var played = false;
            voice.Initialized += () => initialized = true;
            voice.PartialTranscript += t => partial = t;
            voice.FinalTranscript += t => finals.Add(t);
            voice.Error += e => error = e;
            voice.PlaybackFinished += () => played = true;

            yield return Wait(() => initialized || error != null, 60, "초기화가 끝나지 않았습니다.");
            Assert.That(error, Is.Null, error?.ToString());
            voice.Speak(Sentence);
            yield return Wait(() => voice.Output.CurrentClip != null, 30, "합성한 조각이 재생되지 않았습니다.");
            var clip = voice.Output.CurrentClip;
            input.Samples = new float[clip.samples];
            clip.GetData(input.Samples, 0);
            input.Rate = clip.frequency;
            yield return Wait(() => played, 30, "PlaybackFinished가 오지 않았습니다.");

            voice.BeginListening();
            yield return Wait(() => !string.IsNullOrEmpty(partial) || error != null, 30, "중간 결과가 오지 않았습니다.");
            Assert.That(error, Is.Null, error?.ToString());

            // 기본(꺼짐)이면 초점을 잃어도 계속 듣습니다.
            Assert.That(voice.EndListeningOnFocusLoss, Is.False);
            _go.SendMessage("OnApplicationFocus", false);
            for (var i = 0; i < 10; i++)
                yield return null;
            Assert.That(voice.State, Is.EqualTo(VoiceState.Listening));
            Assert.That(finals, Is.Empty);

            // 켜면 초점을 잃는 순간 듣기를 끝내고 그때까지 인식한 말을 최종 결과로 냅니다.
            _go.SendMessage("OnApplicationFocus", true);
            voice.EndListeningOnFocusLoss = true;
            _go.SendMessage("OnApplicationFocus", false);
            yield return Wait(() => finals.Count > 0 || error != null, 30, "최종 결과가 오지 않았습니다.");
            Assert.That(error, Is.Null, error?.ToString());
            Debug.Log("[VoicePlayTests] 초점 잃음 뒤 인식: " + finals[0]);
            StringAssert.Contains("주민등록증", finals[0]);
            for (var i = 0; i < 10; i++)
                yield return null;
            Assert.That(finals.Count, Is.EqualTo(1), "최종 결과는 한 번입니다.");
            Assert.That(voice.State, Is.EqualTo(VoiceState.Ready));

            // 듣는 중이 아니면 초점을 잃어도 아무 일이 없습니다.
            _go.SendMessage("OnApplicationFocus", false);
            yield return null;
            Assert.That(finals.Count, Is.EqualTo(1));
            Assert.That(error, Is.Null, error?.ToString());
        }

        [UnityTest]
        public IEnumerator MissingModelPackReportsModelMissing()
        {
            _go = new GameObject("Voice", typeof(AudioSource));
            var voice = _go.AddComponent<OnDeviceVoice>();
            voice.ModelPack = "no-such-pack";
            VoiceError error = null;
            voice.Error += e => error = e;
            yield return Wait(() => error != null, 30, "오류가 오지 않았습니다.");
            Assert.That(error.Code, Is.EqualTo(VoiceErrorCode.ModelMissing));
            Assert.That(voice.State, Is.EqualTo(VoiceState.Failed));
        }

        [UnityTest]
        public IEnumerator InitializeOnStartCanBeTurnedOffFromCode()
        {
            _go = new GameObject("Voice", typeof(AudioSource));
            var voice = _go.AddComponent<OnDeviceVoice>();
            Assert.That(voice.InitializeOnStart, Is.True);
            Assert.That(voice.RequestPermissionOnInitialize, Is.True, "기본은 초기화 때 권한 창을 띄웁니다(예전 동작).");
            // AddComponent 뒤 Start 전에 끕니다.
            voice.InitializeOnStart = false;
            yield return null;
            yield return null;
            Assert.That(voice.State, Is.EqualTo(VoiceState.Uninitialized), "Start에서 초기화하지 않습니다.");
        }

        [UnityTest]
        public IEnumerator SampleDesktopSceneInitializes()
        {
            RequirePacks();
            var path = AssetDatabase.FindAssets("VoiceDesktop t:Scene", new[] { "Assets/Samples" })
                .Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => p.EndsWith("/VoiceDesktop.unity"));
            if (path == null)
                Assert.Ignore("음성 샘플을 가져오지 않았습니다(메뉴 UnityUtils/패키지 내용/5).");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
            _loadedScene = SceneManager.GetActiveScene().name;
            var voice = UnityEngine.Object.FindFirstObjectByType<OnDeviceVoice>();
            Assert.That(voice, Is.Not.Null);
            yield return Wait(() => voice.State == VoiceState.Ready || voice.State == VoiceState.Failed, 60, "샘플 음성이 준비되지 않았습니다.");
            Assert.That(voice.State, Is.EqualTo(VoiceState.Ready));
            var texts = UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None).Select(t => t.text).ToArray();
            Assert.That(texts, Has.Some.StartsWith("준비됨"));
            Assert.That(texts, Has.Some.Contains("AI가 합성한 음성"));
        }

        private static IEnumerator Wait(Func<bool> done, float seconds, string message)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end)
                    Assert.Fail(message);
                yield return null;
            }
        }

        // 합성한 소리 뒤에 무음(기본 3초)을 붙여 마이크처럼 내줍니다(프레임마다 0.1초).
        private sealed class ClipInput : IAudioInput
        {
            public float[] Samples = new float[0];
            public int Rate = 16000;
            public int PadSeconds = 3;
            private float[] _all;
            private int _offset;
            private bool _started;

            public int SampleRate => Rate;

            public bool TryStart(out VoiceError error)
            {
                error = null;
                _all = Samples.Concat(new float[Rate * PadSeconds]).ToArray();
                _offset = 0;
                _started = true;
                return true;
            }

            public void Stop() => _started = false;

            public int Read(float[] buffer)
            {
                if (!_started || _offset >= _all.Length)
                    return 0;
                var count = Math.Min(Math.Min(buffer.Length, Rate / 10), _all.Length - _offset);
                Array.Copy(_all, _offset, buffer, 0, count);
                _offset += count;
                return count;
            }
        }
    }
}
#endif
