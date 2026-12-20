// 패키지에 들어가는 프리팹과 샘플 장면을 코드로 만드는 개발용 메뉴·배치 메서드(배포되지 않음)
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.PackageManager.UI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityUtils.WebView;
using Object = UnityEngine.Object;

namespace UnityUtils.DevTools.Editor
{
    /// <summary>
    /// 1 <see cref="BuildPrefabs"/>: 패키지 Prefabs 폴더에 WebView Panel (Screen)·(World), WebView Launcher (Screen)·(World).
    /// 2 <see cref="ImportSample"/>: 샘플을 Assets/Samples로 가져오기(스크립트 컴파일이 필요해 따로 실행).
    /// 3 <see cref="BuildSampleScenes"/>: 가져온 샘플 폴더에 장면을 만들고 패키지 Samples~로 복사.
    /// </summary>
    public static class PackageContentBuilder
    {
        private const string PackageName = "com.unions1031.unity-utils";
        private const string PackageRoot = "Packages/" + PackageName;
        public const string ScreenPrefab = PackageRoot + "/Prefabs/WebView Panel (Screen).prefab";
        public const string WorldPrefab = PackageRoot + "/Prefabs/WebView Panel (World).prefab";
        public const string ScreenLauncherPrefab = PackageRoot + "/Prefabs/WebView Launcher (Screen).prefab";
        public const string WorldLauncherPrefab = PackageRoot + "/Prefabs/WebView Launcher (World).prefab";
        private const string SampleName = "WebView + Bridge";
        private const string SampleFolder = "WebViewBridge";
        public const string DesktopSceneName = "WebViewDesktop";
        public const string XrSceneName = "WebViewXR";
        private const string RigPrefabName = "XR Origin (XR Rig)";
        private const string SampleAssembly = "UnityUtilsSamples.WebViewBridge";

        // ── 프리팹 ─────────────────────────────────────────

        [MenuItem("UnityUtils/패키지 내용/1. 프리팹 만들기")]
        public static void BuildPrefabs()
        {
            Directory.CreateDirectory(Path.Combine(PackagePath(), "Prefabs"));

            // 화면: 1920×1080 기준으로 늘어나는 오버레이 캔버스, 가운데 1280×720 패널
            var screen = NewCanvasRoot("WebView Panel (Screen)", RenderMode.ScreenSpaceOverlay);
            var scaler = screen.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var screenPanel = NewPanel(screen.transform);
            screenPanel.anchorMin = screenPanel.anchorMax = new Vector2(0.5f, 0.5f);
            screenPanel.sizeDelta = new Vector2(1280f, 720f);
            SavePrefab(screen, ScreenPrefab);

            // 월드: 1600×900 단위 = 1.6m × 0.9m
            var world = NewCanvasRoot("WebView Panel (World)", RenderMode.WorldSpace);
            var rect = (RectTransform)world.transform;
            rect.sizeDelta = new Vector2(1600f, 900f);
            rect.localScale = Vector3.one * 0.001f;
            NewPanel(world.transform);
            SavePrefab(world, WorldPrefab);

            // 런처: 구성은 런타임 코드(WebViewLauncher.CreateWorld·CreateScreen)와 같습니다.
            SavePrefab(WebViewLauncher.CreateScreen().gameObject, ScreenLauncherPrefab);
            SavePrefab(WebViewLauncher.CreateWorld().gameObject, WorldLauncherPrefab);
            Debug.Log("[PackageContent] 프리팹을 만들었습니다.");
        }

        private static GameObject NewCanvasRoot(string name, RenderMode mode)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.GetComponent<Canvas>().renderMode = mode;
            return go;
        }

        private static RectTransform NewPanel(Transform parent)
        {
            var rect = Stretch(new GameObject("WebViewPanel", typeof(RectTransform)), parent);
            rect.gameObject.AddComponent<WebViewPanel>();
            return rect;
        }

        private static void SavePrefab(GameObject go, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(go, path, out var ok);
            Object.DestroyImmediate(go);
            if (!ok)
                throw new InvalidOperationException("프리팹을 저장하지 못했습니다: " + path);
        }

        // ── 샘플 ─────────────────────────────────────────

        [MenuItem("UnityUtils/패키지 내용/2. 샘플 가져오기")]
        public static void ImportSample()
        {
            var sample = FindSample();
            sample.Import(Sample.ImportOptions.OverridePreviousImports | Sample.ImportOptions.HideImportWindow);
            AssetDatabase.Refresh();
            Debug.Log("[PackageContent] 샘플을 가져왔습니다: " + sample.importPath);
        }

        [MenuItem("UnityUtils/패키지 내용/3. 샘플 장면 만들기")]
        public static void BuildSampleScenes()
        {
            var sample = FindSample();
            if (!sample.isImported)
                throw new InvalidOperationException("샘플을 먼저 가져오세요(메뉴 2).");
            var root = ToAssetPath(sample.importPath);
            Directory.CreateDirectory(Path.Combine(sample.importPath, "Scenes"));

            BuildDesktop(root);
            BuildXr(root);
            AssetDatabase.Refresh();

            // 만든 장면(.unity·.meta)을 패키지 Samples~로 복사합니다. 나머지 샘플 파일은 Samples~가 원본입니다.
            var target = Path.Combine(PackagePath(), "Samples~", SampleFolder, "Scenes");
            Directory.CreateDirectory(target);
            foreach (var file in Directory.GetFiles(Path.Combine(sample.importPath, "Scenes")))
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
            var folderMeta = Path.Combine(sample.importPath, "Scenes.meta");
            if (File.Exists(folderMeta))
                File.Copy(folderMeta, Path.Combine(PackagePath(), "Samples~", SampleFolder, "Scenes.meta"), true);
            Debug.Log("[PackageContent] 샘플 장면을 만들고 Samples~로 복사했습니다.");
        }

        public const string SampleQuestApk = "Builds/Quest/UnityUtilsSample.apk";

        /// <summary>가져온 샘플의 XR 장면을 Quest APK로 빌드합니다(TLab·IL2CPP·Android 평문 설정 확인용).</summary>
        [MenuItem("UnityUtils/패키지 내용/4. 샘플 Quest APK 빌드")]
        public static void BuildSampleQuest()
        {
            var sample = FindSample();
            var scene = ToAssetPath(sample.importPath) + "/Scenes/" + XrSceneName + ".unity";
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            Directory.CreateDirectory(Path.GetDirectoryName(SampleQuestApk));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scene },
                locationPathName = SampleQuestApk,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.Development,
            });
            Debug.Log("[PackageContent] 샘플 Quest 빌드 결과: " + report.summary.result + " " + SampleQuestApk);
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }

        private static void BuildDesktop(string root)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(PhysicsRaycaster)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.06f, 0.07f, 0.09f);
            camera.transform.position = new Vector3(0f, 1f, -3.2f);
            NewLight();
            NewEventSystem(xr: false);

            // 패널은 런처가 화면 오른쪽 아래에 열므로 큐브는 화면 가운데에 둡니다.
            var site = NewSite(root);
            var panel = NewLauncher(ScreenLauncherPrefab, site);
            NewDemo(panel, site, new Vector3(0f, 0.9f, 0f), 0.8f);
            Save(scene, root + "/Scenes/" + DesktopSceneName + ".unity");
        }

        private static void BuildXr(string root)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            NewLight();
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); // 리그가 중력으로 떨어지지 않게 하는 바닥
            floor.name = "Floor";
            floor.transform.localScale = new Vector3(2f, 1f, 2f);
            floor.AddComponent(SampleType("TintRenderer"));
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(LoadRigPrefab());
            var rigCamera = rig.GetComponentInChildren<Camera>();
            rigCamera.gameObject.AddComponent<TrackedDevicePhysicsRaycaster>();
            new GameObject("XR Auto Start").AddComponent(SampleType("XrAutoStart"));
            NewEventSystem(xr: true);

            // 패널은 런처가 시선 오른쪽 앞에 열므로 큐브는 왼쪽 앞에 둡니다. 카메라·레이 입력은 런처와 XRI 어댑터가 붙입니다.
            var site = NewSite(root);
            var panel = NewLauncher(WorldLauncherPrefab, site);
            NewDemo(panel, site, new Vector3(-0.6f, 1.25f, 1.4f), 0.35f);
            Save(scene, root + "/Scenes/" + XrSceneName + ".unity");
        }

        private static LocalWebSite NewSite(string root)
        {
            var site = new GameObject("Local Web Site").AddComponent<LocalWebSite>();
            var so = new SerializedObject(site);
            var files = so.FindProperty("files");
            var entries = new[] { ("/index.html", "index.html"), ("/data.json", "data.json") };
            files.arraySize = entries.Length;
            for (var i = 0; i < entries.Length; i++)
            {
                var element = files.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("path").stringValue = entries[i].Item1;
                var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(root + "/Web/" + entries[i].Item2)
                            ?? throw new InvalidOperationException("샘플 웹 파일이 없습니다: " + entries[i].Item2);
                element.FindPropertyRelative("asset").objectReferenceValue = asset;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return site;
        }

        // 패키지 런처 프리팹을 그대로 놓고 자식 패널에 샘플 사이트만 연결합니다.
        private static WebViewPanel NewLauncher(string prefab, LocalWebSite site)
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefab));
            var panel = root.GetComponent<WebViewLauncher>().Panel;
            SetupPanel(panel, site);
            return panel;
        }

        private static void SetupPanel(WebViewPanel panel, LocalWebSite site)
        {
            var so = new SerializedObject(panel);
            so.FindProperty("site").objectReferenceValue = site;
            so.FindProperty("url").stringValue = "/index.html";
            // 편집기 Play에서 CEF GPU 프로세스가 죽는 PC(0xC0000135)가 있어 샘플은 샌드박스를 끕니다. 패키지 기본값은 켜짐 그대로.
            so.FindProperty("disableSandbox").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // 큐브(누르면 웹에 이벤트) + 위에 3D 글자 + 데모 스크립트(웹 명령 등록)
        private static void NewDemo(WebViewPanel panel, LocalWebSite site, Vector3 cubePosition, float size)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Cube";
            cube.transform.position = cubePosition;
            cube.transform.localScale = Vector3.one * size;
            cube.transform.rotation = Quaternion.Euler(20f, 30f, 0f);
            var clickable = cube.AddComponent(SampleType("ClickableCube"));

            var label = new GameObject("Label").AddComponent<TextMesh>();
            label.transform.position = cubePosition + Vector3.up * (size * 0.95f + 0.1f);
            label.text = "안녕하세요";
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontSize = 96;
            label.characterSize = size * 0.06f;
            label.color = Color.white;
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;

            var demo = new GameObject("WebView Demo").AddComponent(SampleType("WebViewDemo"));
            var so = new SerializedObject(demo);
            so.FindProperty("panel").objectReferenceValue = panel;
            so.FindProperty("site").objectReferenceValue = site;
            so.FindProperty("cube").objectReferenceValue = cube.GetComponent<Renderer>();
            so.FindProperty("label").objectReferenceValue = label;
            so.ApplyModifiedPropertiesWithoutUndo();

            var clicked = (UnityEvent)clickable.GetType()
                .GetField("clicked", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(clickable);
            UnityEventTools.AddVoidPersistentListener(clicked, (UnityAction)Delegate.CreateDelegate(typeof(UnityAction), demo, "OnCubeClicked"));
            EditorUtility.SetDirty(clickable);
        }

        private static void NewEventSystem(bool xr)
        {
            var go = new GameObject("EventSystem", typeof(EventSystem));
            if (xr)
                go.AddComponent<XRUIInputModule>();
            else
                go.AddComponent(SampleType("SampleInputModule"));
        }

        private static void NewLight()
        {
            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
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
            Type.GetType("UnityUtilsSamples.WebViewBridge." + name + ", " + SampleAssembly)
            ?? throw new InvalidOperationException("샘플 스크립트 " + name + "을 찾지 못했습니다. 샘플을 가져온 뒤 컴파일을 기다리세요.");

        private static Sample FindSample()
        {
            var sample = Sample.FindByPackage(PackageName, null).FirstOrDefault(s => s.displayName == SampleName);
            if (string.IsNullOrEmpty(sample.displayName))
                throw new InvalidOperationException("패키지 샘플 '" + SampleName + "'을 찾지 못했습니다.");
            return sample;
        }

        private static string PackagePath() =>
            UnityEditor.PackageManager.PackageInfo.FindForAssetPath(PackageRoot).resolvedPath;

        private static string ToAssetPath(string fullPath)
        {
            var assets = Path.GetFullPath(Application.dataPath);
            var full = Path.GetFullPath(fullPath);
            return "Assets" + full.Substring(assets.Length).Replace('\\', '/');
        }

        private static RectTransform Stretch(GameObject go, Transform parent)
        {
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static void Save(Scene scene, string path)
        {
            if (!EditorSceneManager.SaveScene(scene, path))
                throw new InvalidOperationException("장면을 저장하지 못했습니다: " + path);
        }
    }
}
