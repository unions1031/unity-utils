// 음성 샘플 장면(데스크톱·XR)을 코드로 만들고, 팩 설치·Quest 시험 APK 빌드를 돕는 개발용 메뉴·배치 메서드(배포되지 않음)
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.PackageManager.UI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityUtils.Voice;
using UnityUtils.Voice.Editor;

namespace UnityUtils.DevTools.Editor
{
    /// <summary>
    /// 5 <see cref="ImportSample"/>: Voice 샘플 가져오기. 6 <see cref="BuildScenes"/>: 장면을 만들고 Samples~/Voice로 복사.
    /// 7 <see cref="BuildQuest"/>: XR 장면을 Quest 시험 APK로(배포하지 않음). <see cref="InstallPacks"/>: 환경 변수 폴더의 팩 zip을 모두 설치.
    /// </summary>
    public static class VoiceSampleBuilder
    {
        private const string PackageName = "com.unions1031.unity-utils";
        private const string SampleName = "Voice";
        public const string DesktopSceneName = "VoiceDesktop";
        public const string XrSceneName = "VoiceXR";
        private const string SampleAssembly = "UnityUtilsSamples.Voice";
        private const string RigPrefabName = "XR Origin (XR Rig)";
        public const string QuestApk = "Builds/Quest/UnityUtilsVoice.apk";

        [MenuItem("UnityUtils/패키지 내용/5. 음성 샘플 가져오기")]
        public static void ImportSample()
        {
            var sample = FindSample();
            sample.Import(Sample.ImportOptions.OverridePreviousImports | Sample.ImportOptions.HideImportWindow);
            AssetDatabase.Refresh();
            Debug.Log("[VoiceSample] 샘플을 가져왔습니다: " + sample.importPath);
        }

        [MenuItem("UnityUtils/패키지 내용/6. 음성 샘플 장면 만들기")]
        public static void BuildScenes()
        {
            var sample = FindSample();
            if (!sample.isImported)
                throw new InvalidOperationException("음성 샘플을 먼저 가져오세요(메뉴 5).");
            var root = ToAssetPath(sample.importPath);
            Directory.CreateDirectory(Path.Combine(sample.importPath, "Scenes"));
            BuildDesktop(root);
            BuildXr(root);
            AssetDatabase.Refresh();

            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/" + PackageName).resolvedPath;
            var target = Path.Combine(package, "Samples~", "Voice", "Scenes");
            Directory.CreateDirectory(target);
            foreach (var file in Directory.GetFiles(Path.Combine(sample.importPath, "Scenes")))
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
            var folderMeta = Path.Combine(sample.importPath, "Scenes.meta");
            if (File.Exists(folderMeta))
                File.Copy(folderMeta, Path.Combine(package, "Samples~", "Voice", "Scenes.meta"), true);
            Debug.Log("[VoiceSample] 장면을 만들고 Samples~/Voice로 복사했습니다.");
        }

        /// <summary>UNITY_UTILS_VOICE_PACKS 폴더의 팩 zip을 모두 설치합니다(배치용).</summary>
        public static void InstallPacks()
        {
            var folder = Environment.GetEnvironmentVariable("UNITY_UTILS_VOICE_PACKS");
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                throw new InvalidOperationException("UNITY_UTILS_VOICE_PACKS 폴더가 없습니다.");
            foreach (var zip in Directory.GetFiles(folder, "*.zip").OrderBy(x => x))
                Debug.Log("[VoiceSample] 설치: " + VoicePackInstaller.Install(zip));
        }

        /// <summary>가져온 샘플의 XR 장면을 Quest 시험 APK로 빌드합니다. 런타임(android-arm64)·모델 팩이 설치돼 있어야 합니다.</summary>
        [MenuItem("UnityUtils/패키지 내용/7. 음성 Quest 시험 APK 빌드")]
        public static void BuildQuest()
        {
            var sample = FindSample();
            var scene = ToAssetPath(sample.importPath) + "/Scenes/" + XrSceneName + ".unity";
            if (!Directory.Exists(VoicePackInstaller.PluginRoot + "/android-arm64") || !Directory.Exists(VoicePackInstaller.ModelRoot))
                throw new InvalidOperationException("android-arm64 런타임 팩과 모델 팩을 먼저 설치하세요.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            Directory.CreateDirectory(Path.GetDirectoryName(QuestApk));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scene },
                locationPathName = QuestApk,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.Development,
            });
            Debug.Log("[VoiceSample] Quest 빌드 결과: " + report.summary.result + " " + QuestApk + " " + report.summary.totalSize + "B");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }

        private static void BuildDesktop(string root)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.06f, 0.07f, 0.09f);
            new GameObject("EventSystem", typeof(EventSystem)).AddComponent(SampleType("SampleInputModule"));

            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            var panel = NewPanel(canvas.transform, new Vector2(900f, 960f));
            NewVoice(panel);
            Save(scene, root + "/Scenes/" + DesktopSceneName + ".unity");
        }

        private static void BuildXr(string root)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); // 리그가 중력으로 떨어지지 않게 하는 바닥
            floor.name = "Floor";
            floor.transform.localScale = new Vector3(2f, 1f, 2f);
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(LoadRigPrefab());
            var rigCamera = rig.GetComponentInChildren<Camera>();
            new GameObject("XR Auto Start").AddComponent(SampleType("XrAutoStart"));
            new GameObject("EventSystem", typeof(EventSystem)).AddComponent<XRUIInputModule>();

            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            canvas.GetComponent<Canvas>().worldCamera = rigCamera;
            canvas.AddComponent<TrackedDeviceGraphicRaycaster>();
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(900f, 960f);
            rect.localScale = Vector3.one * 0.001f;
            rect.SetPositionAndRotation(new Vector3(0f, 1.4f, 1.3f), Quaternion.identity);
            var panel = NewPanel(canvas.transform, Vector2.zero);
            panel.anchorMin = Vector2.zero;
            panel.anchorMax = Vector2.one;
            NewVoice(panel);
            Save(scene, root + "/Scenes/" + XrSceneName + ".unity");
        }

        private static RectTransform NewPanel(Transform parent, Vector2 size)
        {
            var panel = (RectTransform)new GameObject("Voice Panel", typeof(RectTransform)).transform;
            panel.SetParent(parent, false);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = size;
            return panel;
        }

        // 음성 제공자(OnDeviceVoice + AudioSource)와 그것만 보고 동작하는 데모 화면을 둡니다.
        private static void NewVoice(RectTransform panel)
        {
            var voice = new GameObject("On-device Voice", typeof(AudioSource)).AddComponent<OnDeviceVoice>();
            voice.GetComponent<AudioSource>().playOnAwake = false;
            var demo = new GameObject("Voice Demo").AddComponent(SampleType("VoiceDemo"));
            var so = new SerializedObject(demo);
            so.FindProperty("provider").objectReferenceValue = voice;
            so.FindProperty("panel").objectReferenceValue = panel;
            so.ApplyModifiedPropertiesWithoutUndo();
            var voiceSo = new SerializedObject(voice);
            voiceSo.FindProperty("audioSource").objectReferenceValue = voice.GetComponent<AudioSource>();
            voiceSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject LoadRigPrefab()
        {
            var guid = AssetDatabase.FindAssets(RigPrefabName + " t:Prefab")
                .FirstOrDefault(g => Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)) == RigPrefabName);
            if (guid == null)
                throw new InvalidOperationException("XR 리그 프리팹이 없습니다. 메뉴 UnityUtils/기기 시험/1단계로 XRI Starter Assets를 가져오세요.");
            return AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
        }

        private static Type SampleType(string name) =>
            Type.GetType("UnityUtilsSamples.Voice." + name + ", " + SampleAssembly)
            ?? throw new InvalidOperationException("샘플 스크립트 " + name + "을 찾지 못했습니다. 샘플을 가져온 뒤 컴파일을 기다리세요.");

        private static Sample FindSample()
        {
            var sample = Sample.FindByPackage(PackageName, null).FirstOrDefault(s => s.displayName == SampleName);
            if (string.IsNullOrEmpty(sample.displayName))
                throw new InvalidOperationException("패키지 샘플 '" + SampleName + "'을 찾지 못했습니다.");
            return sample;
        }

        private static string ToAssetPath(string fullPath)
        {
            var assets = Path.GetFullPath(Application.dataPath);
            var full = Path.GetFullPath(fullPath);
            return "Assets" + full.Substring(assets.Length).Replace('\\', '/');
        }

        private static void Save(Scene scene, string path)
        {
            if (!EditorSceneManager.SaveScene(scene, path))
                throw new InvalidOperationException("장면을 저장하지 못했습니다: " + path);
        }
    }
}
