// 기기 확인용 장면 3개(데스크톱·PC VR·Quest), XR·Android 설정, Quest 빌드를 만드는 에디터 메뉴·배치 메서드
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager.UI;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;
using UnityUtils.WebView;

namespace UnityUtils.DeviceTests.Editor
{
    /// <summary>
    /// 1단계 <see cref="ImportStarterAssets"/>(XRI 샘플 리그 가져오기, 컴파일이 필요해 따로 실행),
    /// 2단계 <see cref="CreateAll"/>(XR·Android 설정과 장면 생성), 3단계 <see cref="BuildQuest"/>(APK).
    /// </summary>
    public static class DeviceTestSetup
    {
        private const string SceneDir = "Assets/DeviceTests/Scenes";
        public const string DesktopScene = SceneDir + "/DesktopWebView.unity";
        public const string PcVrScene = SceneDir + "/PcVrWebView.unity";
        public const string QuestScene = SceneDir + "/QuestWebView.unity";
        public const string QuestApk = "Builds/Quest/UnityUtilsDeviceTest.apk";
        private const string RigPrefabName = "XR Origin (XR Rig)";

        [MenuItem("UnityUtils/기기 시험/1. XR 샘플 리그 가져오기")]
        public static void ImportStarterAssets()
        {
            var sample = Sample.FindByPackage("com.unity.xr.interaction.toolkit", null)
                .FirstOrDefault(s => s.displayName == "Starter Assets");
            if (string.IsNullOrEmpty(sample.displayName))
                throw new InvalidOperationException("XRI Starter Assets 샘플을 찾지 못했습니다.");
            if (!sample.isImported)
                sample.Import(Sample.ImportOptions.OverridePreviousImports | Sample.ImportOptions.HideImportWindow);
            AssetDatabase.Refresh();
            Debug.Log("[DeviceTest] Starter Assets 준비됨: " + sample.importPath);
        }

        [MenuItem("UnityUtils/기기 시험/2. 설정과 장면 만들기")]
        public static void CreateAll()
        {
            ConfigureXr();
            ConfigurePlayer();
            Directory.CreateDirectory(SceneDir);
            CreateDesktopScene();
            CreatePcVrScene();
            CreateQuestScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[DeviceTest] 장면 3개를 만들었습니다.");
        }

        [MenuItem("UnityUtils/기기 시험/3. Quest APK 빌드")]
        public static void BuildQuest()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            Directory.CreateDirectory(Path.GetDirectoryName(QuestApk));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { QuestScene },
                locationPathName = QuestApk,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.Development,
            });
            Debug.Log("[DeviceTest] Quest 빌드 결과: " + report.summary.result + " " + QuestApk);
            // 데스크톱·PC VR 장면을 바로 Play할 수 있게 Windows 대상으로 되돌립니다.
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }

        // OpenXR: Windows는 PC VR 장면이 직접 켜고(자동 시작 끔), Android(Quest)는 자동 시작.
        private static void ConfigureXr()
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget))
            {
                Directory.CreateDirectory("Assets/XR");
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }
            foreach (var group in new[] { BuildTargetGroup.Standalone, BuildTargetGroup.Android })
            {
                if (!perTarget.HasSettingsForBuildTarget(group))
                    perTarget.CreateDefaultSettingsForBuildTarget(group);
                if (!perTarget.HasManagerSettingsForBuildTarget(group))
                    perTarget.CreateDefaultManagerSettingsForBuildTarget(group);
                var general = perTarget.SettingsForBuildTarget(group);
                general.InitManagerOnStart = group == BuildTargetGroup.Android;
                XRPackageMetadataStore.AssignLoader(general.Manager, "UnityEngine.XR.OpenXR.OpenXRLoader", group);
                EditorUtility.SetDirty(general);
                EditorUtility.SetDirty(general.Manager);

                FeatureHelpers.RefreshFeatures(group);
                var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
                settings.GetFeature<OculusTouchControllerProfile>().enabled = true;
                var touchPlus = settings.GetFeature<MetaQuestTouchPlusControllerProfile>();
                if (touchPlus != null)
                    touchPlus.enabled = true;
                if (group == BuildTargetGroup.Android)
                    settings.GetFeature<MetaQuestFeature>().enabled = true;
                EditorUtility.SetDirty(settings);
            }
            EditorUtility.SetDirty(perTarget);
        }

        private static void ConfigurePlayer()
        {
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.example.unityutils.devicetest");
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            // UWB는 IL2CPP를 지원하지 않습니다(별도 엔진 프로세스).
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.runInBackground = true;
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(DesktopScene, true),
                new EditorBuildSettingsScene(PcVrScene, true),
                new EditorBuildSettingsScene(QuestScene, true),
            };
        }

        // ── 장면 ─────────────────────────────────────────

        private const string ScreenPrefab = "Packages/com.unions1031.unity-utils/Prefabs/WebView Launcher (Screen).prefab";
        private const string WorldPrefab = "Packages/com.unions1031.unity-utils/Prefabs/WebView Launcher (World).prefab";

        // 세 장면 모두 패키지 런처 프리팹(WebView Launcher)을 그대로 놓고 주소만 바꿉니다. 웹뷰 라이브러리는 패널이 실행할 때 고릅니다.
        // 페이지는 패널이 숨어 있어도 시작할 때 열리고, 클릭·입력 시험은 "웹뷰" 버튼으로 패널을 연 뒤 합니다.
        private static void CreateDesktopScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            var launcher = NewLauncher(ScreenPrefab);
            var status = NewCanvas("Status Canvas", RenderMode.ScreenSpaceOverlay);
            var scaler = status.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            NewRunner(launcher, NewStatusText(status.transform, new Vector2(0.02f, 0.04f), new Vector2(0.6f, 0.96f)), runHttpCheck: false);
            Save(scene, DesktopScene);
        }

        private static void CreatePcVrScene()
        {
            var scene = NewXrScene(out var rig);
            rig.AddComponent<XrStarter>();
            NewRunner(NewLauncher(WorldPrefab), NewWorldStatus(), runHttpCheck: false);
            Save(scene, PcVrScene);
        }

        private static void CreateQuestScene()
        {
            var scene = NewXrScene(out var rig);
            NewRunner(NewLauncher(WorldPrefab), NewWorldStatus(), runHttpCheck: true);
            Save(scene, QuestScene);
        }

        private const string TestUrl = "https://example.com/";
        // 이 개발 PC에서는 CEF 샌드박스 안 GPU 프로세스가 DLL을 못 찾고 죽습니다(0xC0000135). 편집기·Windows(UWB)에서만 쓰이고 Quest(TLab)는 무시합니다.
        private const bool DisableSandbox = true;

        private static Scene NewXrScene(out GameObject rig)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            NewLight();
            NewFloor();
            rig = NewRig();
            new GameObject("EventSystem", typeof(EventSystem), typeof(XRUIInputModule));
            return scene;
        }

        private static WebViewLauncher NewLauncher(string prefab)
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefab));
            var launcher = root.GetComponent<WebViewLauncher>();
            SetField(launcher.Panel, "url", TestUrl);
            SetField(launcher.Panel, "disableSandbox", DisableSandbox);
            return launcher;
        }

        // 결과판은 정면 왼쪽에 고정합니다(0.6m × 0.45m, 1.3m 앞). 패널은 시선 오른쪽 앞에 열리므로 겹치지 않습니다.
        private static Text NewWorldStatus()
        {
            var canvas = NewCanvas("Status Canvas", RenderMode.WorldSpace);
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(600f, 450f);
            rect.localScale = Vector3.one * 0.001f;
            rect.SetPositionAndRotation(new Vector3(-0.55f, 1.35f, 1.2f), Quaternion.Euler(0f, -24f, 0f));
            return NewStatusText(canvas.transform, Vector2.zero, Vector2.one);
        }

        private static GameObject NewRig()
        {
            var guid = AssetDatabase.FindAssets(RigPrefabName + " t:Prefab")
                .FirstOrDefault(g => Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)) == RigPrefabName);
            if (guid == null)
                throw new InvalidOperationException("XR 리그 프리팹이 없습니다. 메뉴 1단계(XR 샘플 리그 가져오기)를 먼저 실행하세요.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            return (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        }

        // XRI 리그는 CharacterController와 중력으로 움직여 충돌체가 없으면 계속 떨어집니다. 20m × 20m 바닥을 y=0에 둡니다.
        private static void NewFloor()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.localScale = new Vector3(2f, 1f, 2f);
        }

        private static void NewLight()
        {
            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private static Canvas NewCanvas(string name, RenderMode mode)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = mode;
            go.AddComponent<CanvasScaler>();
            return canvas;
        }

        private static RectTransform NewRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Text NewStatusText(Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var back = NewRect("Status", parent, anchorMin, anchorMax);
            back.gameObject.AddComponent<Image>().color = new Color(0.1f, 0.1f, 0.12f, 1f);
            var textRect = NewRect("Text", back, Vector2.zero, Vector2.one);
            textRect.offsetMin = new Vector2(16f, 16f);
            textRect.offsetMax = new Vector2(-16f, -16f);
            var text = textRect.gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 22;
            text.color = Color.white;
            text.text = "UnityUtils 기기 시험\n대기";
            text.raycastTarget = false;
            return text;
        }

        private static void NewRunner(WebViewLauncher launcher, Text status, bool runHttpCheck)
        {
            var runner = new GameObject("DeviceTestRunner").AddComponent<DeviceTestRunner>();
            SetField(runner, "panel", launcher.Panel);
            SetField(runner, "launcher", launcher);
            SetField(runner, "statusText", status);
            SetField(runner, "runHttpCheck", runHttpCheck);
        }

        private static void Save(Scene scene, string path)
        {
            if (!EditorSceneManager.SaveScene(scene, path))
                throw new InvalidOperationException("장면을 저장하지 못했습니다: " + path);
        }

        private static void SetField(UnityEngine.Object target, string name, object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(name) ?? throw new InvalidOperationException(target.GetType().Name + "에 " + name + " 필드가 없습니다.");
            switch (value)
            {
                case UnityEngine.Object obj: prop.objectReferenceValue = obj; break;
                case bool b: prop.boolValue = b; break;
                case int i when prop.propertyType == SerializedPropertyType.Enum: prop.enumValueIndex = i; break;
                case int i: prop.intValue = i; break;
                case string s: prop.stringValue = s; break;
                case Vector2Int v: prop.vector2IntValue = v; break;
                default: throw new ArgumentException("지원하지 않는 값 형식입니다: " + value.GetType().Name);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
