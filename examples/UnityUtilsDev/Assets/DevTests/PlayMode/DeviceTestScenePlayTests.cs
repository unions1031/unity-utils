// 기기 시험 장면이 편집기에서 example.com을 열고 Bridge hello 왕복까지 하는지, XR 장면의 리그가 바닥에 서 있는지 확인
using System.Collections;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityUtils.DeviceTests;

namespace UnityUtils.DevTests
{
    [Category("Network")]
    public class DeviceTestScenePlayTests
    {
        private string _loaded;

        [UnityTest]
        public IEnumerator DesktopSceneLoadsPageAndHello() => RunScene("DesktopWebView");

        [UnityTest]
        public IEnumerator PcVrSceneLoadsPageAndHelloWithoutHeadset()
        {
            // 헤드셋이 없으면 XrStarter가 오류 로그를 남깁니다. 웹뷰 경로만 확인합니다.
            LogAssert.ignoreFailingMessages = true;
            return RunScene("PcVrWebView");
        }

        // XR 리그는 중력으로 움직이므로 바닥이 없으면 계속 떨어집니다. 3초 뒤에도 바닥(y=0) 근처에 있어야 합니다.
        [UnityTest]
        public IEnumerator RigStaysOnFloor([Values("PcVrWebView", "QuestWebView")] string scene)
        {
            // 헤드셋이 없거나(PC VR) 편집기에서 Android 웹뷰를 못 띄우는(Quest) 오류 로그는 이 시험과 무관합니다.
            LogAssert.ignoreFailingMessages = true;
            yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            _loaded = scene;
            var rig = GameObject.Find("XR Origin (XR Rig)");
            Assert.That(rig, Is.Not.Null, "장면에 XR 리그가 없습니다.");
            var end = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < end)
                yield return null;
            Assert.That(rig.transform.position.y, Is.GreaterThan(-0.1f), "XR 리그가 바닥 아래로 떨어졌습니다.");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_loaded != null)
            {
                var empty = SceneManager.CreateScene("Empty" + Random.Range(0, 1 << 20));
                SceneManager.SetActiveScene(empty);
                yield return SceneManager.UnloadSceneAsync(_loaded);
            }
            var end = Time.realtimeSinceStartup + 20f;
            while (Process.GetProcessesByName("UnityWebBrowser.Engine.Cef").Length > 0 && Time.realtimeSinceStartup < end)
                yield return null;
        }

        private IEnumerator RunScene(string scene)
        {
            yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            _loaded = scene;
            var runner = Object.FindFirstObjectByType<DeviceTestRunner>();
            Assert.That(runner, Is.Not.Null, "장면에 DeviceTestRunner가 없습니다.");

            // 실행기는 패널 구성 다음 프레임에 웹뷰가 없는 환경인지 적습니다(라이브러리 없음, 덮는 방식 웹뷰와 월드 패널).
            for (var i = 0; i < 5; i++)
                yield return null;
            if (runner.Result("page") != null && runner.Result("page").StartsWith("실패: 이 환경"))
                Assert.Ignore("이 환경에서는 이 장면의 웹뷰를 띄울 수 없습니다.");

            var end = Time.realtimeSinceStartup + 60f;
            while (runner.Result("hello") == null && Time.realtimeSinceStartup < end)
                yield return null;
            Assert.That(runner.Result("page"), Does.StartWith("통과"), "시험 화면이 뜨지 않았습니다.");
            Assert.That(runner.Result("hello"), Does.StartWith("통과"), "hello 왕복이 오지 않았습니다.");

            // 이벤트 순서와 이동 막기는 hello 뒤에 자동으로 이어집니다(이동 막기는 앱 안 로컬 웹 서버를 다른 출처로 씁니다).
            end = Time.realtimeSinceStartup + 40f;
            while ((runner.Result("events") == null || runner.Result("nav") == null) && Time.realtimeSinceStartup < end)
                yield return null;
            Assert.That(runner.Result("events"), Does.StartWith("통과"), "연달아 보낸 이벤트가 순서대로 오지 않았습니다.");
            Assert.That(runner.Result("nav"), Does.StartWith("통과"), "이동 막기가 다른 출처에서 되돌아오지 않았습니다.");
        }
    }
}
