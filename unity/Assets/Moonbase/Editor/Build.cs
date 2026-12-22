using System;
using System.IO;
using System.Linq;
using ByteDance.PICO.XR;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;

namespace Moonbase.EditorTools
{
    /// <summary>
    /// Sets the project up and builds the APK, from the Moonbase menu or from unity/build.ps1. Setup can be run again at any
    /// time: it only puts back what the game needs.
    /// </summary>
    public static class Build
    {
        const string Dir = "Assets/Moonbase/Settings", ScenePath = "Assets/Moonbase/Moonbase.unity", AppId = "com.moonbasemanaged.astronaut";

        [MenuItem("Moonbase/1. Set up the project")]
        public static void Setup()
        {
            Directory.CreateDirectory(Dir); Player(); Pipeline(); Xr(); Pico(); Scene(); AssetDatabase.SaveAssets(); Debug.Log("Moonbase: the project is set up.");
        }

        [MenuItem("Moonbase/2. Build the APK")]
        public static void Apk()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android) throw new BuildFailedException("Switch to Android first: File > Build Profiles > Android, or start Unity with -buildTarget Android.");
            if (!File.Exists(ScenePath)) Setup(); string arg = Arg("-apk"), apk = arg ?? "Builds/MoonbaseManaged.apk"; Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(apk)));
            // Sign with your own key when one is given (never put the key or its passwords in the repository); otherwise Unity's debug key.
            string store = Environment.GetEnvironmentVariable("MOONBASE_KEYSTORE"); PlayerSettings.Android.useCustomKeystore = !string.IsNullOrEmpty(store);
            if (PlayerSettings.Android.useCustomKeystore) { PlayerSettings.Android.keystoreName = store; PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("MOONBASE_KEYSTORE_PASS"); PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("MOONBASE_KEY_ALIAS"); PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("MOONBASE_KEY_PASS"); }
            EditorUserBuildSettings.buildAppBundle = false; var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = apk, target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = Has("-development") ? BuildOptions.Development : BuildOptions.None });
            if (report.summary.result != BuildResult.Succeeded) throw new BuildFailedException("The build failed with " + report.summary.totalErrors + " errors: see the log above."); Debug.Log("Moonbase: built " + Path.GetFullPath(apk));
        }
        static string Arg(string name) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        static bool Has(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        static void Player()
        {
            var android = NamedBuildTarget.Android; PlayerSettings.companyName = "Moonbase Managed"; PlayerSettings.productName = "Moonbase Managed"; PlayerSettings.SetApplicationIdentifier(android, AppId); if (PlayerSettings.bundleVersion == "0.1" || PlayerSettings.bundleVersion == "0.1.0") PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.colorSpace = ColorSpace.Linear; PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP); PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)29; PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 }); PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft; PlayerSettings.Android.forceInternetPermission = true; PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
            var defines = PlayerSettings.GetScriptingDefineSymbols(android).Split(';').Where(d => d != "").ToList(); if (!defines.Contains("ENABLE_PICO_XR_SDK")) { defines.Add("ENABLE_PICO_XR_SDK"); PlayerSettings.SetScriptingDefineSymbols(android, string.Join(";", defines)); }
            Edit(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0], ("activeInputHandler", 1)); // the new Input System
        }

        static void Pipeline()
        {
            string path = Dir + "/Moonbase_URP.asset"; var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset == null)
            {
                var data = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(data, Dir + "/Moonbase_Renderer.asset"); ResourceReloader.ReloadAllNullIn(data, UniversalRenderPipelineAsset.packagePath); EditorUtility.SetDirty(data); asset = UniversalRenderPipelineAsset.Create(data); AssetDatabase.CreateAsset(asset, path);
            }
            // The headset's budget: 4x MSAA, one shadow map for the sun, no HDR, nothing after the scene.
            Edit(asset, ("m_MSAA", 4), ("m_SupportsHDR", false), ("m_ShadowDistance", 32f), ("m_ShadowCascadeCount", 1), ("m_MainLightShadowsSupported", true), ("m_MainLightShadowmapResolution", 2048), ("m_AdditionalLightsRenderingMode", 0), ("m_ShadowDepthBias", 1f), ("m_ShadowNormalBias", 1f), ("m_SoftShadowsSupported", false), ("m_RequireDepthTexture", false), ("m_RequireOpaqueTexture", false));
            GraphicsSettings.defaultRenderPipeline = asset; int was = QualitySettings.GetQualityLevel(); for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = asset; } QualitySettings.SetQualityLevel(was, false);
        }

        static void Xr()
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget per) || per == null) { per = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>(); AssetDatabase.CreateAsset(per, Dir + "/XRGeneralSettings.asset"); EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, per, true); }
            const BuildTargetGroup g = BuildTargetGroup.Android; if (!per.HasSettingsForBuildTarget(g)) per.CreateDefaultSettingsForBuildTarget(g); if (!per.HasManagerSettingsForBuildTarget(g)) per.CreateDefaultManagerSettingsForBuildTarget(g);
            var m = per.ManagerSettingsForBuildTarget(g); per.SettingsForBuildTarget(g).InitManagerOnStart = true; if (!m.activeLoaders.Any(l => l is PXR_Loader) && !XRPackageMetadataStore.AssignLoader(m, typeof(PXR_Loader).FullName, g)) throw new BuildFailedException("Could not switch on the PICO loader. Check Project Settings > XR Plug-in Management > Android > PICO."); EditorUtility.SetDirty(per);
        }

        static void Pico()
        {
            const string key = "ByteDance.PICO.XR.Settings"; if (!EditorBuildSettings.TryGetConfigObject(key, out PXR_Settings s) || s == null) { s = ScriptableObject.CreateInstance<PXR_Settings>(); AssetDatabase.CreateAsset(s, Dir + "/PXR_Settings.asset"); EditorBuildSettings.AddConfigObject(key, s, true); }
            s.stereoRenderingModeAndroid = PXR_Settings.StereoRenderingModeAndroid.Multiview; EditorUtility.SetDirty(s);
            var c = PXR_ProjectSetting.GetProjectConfig(); if (c == null) { Debug.LogWarning("Moonbase: PICO's project settings are made once Android is the active platform. Run set-up again after switching."); return; } c.handTracking = true; c.handTrackingSupportType = HandTrackingSupport.ControllersAndHands; c.openMRC = false; EditorUtility.SetDirty(c);
        }

        static void Scene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); var rig = new GameObject("XR Origin"); var offset = new GameObject("Camera Offset"); offset.transform.SetParent(rig.transform, false); var eye = new GameObject("Main Camera") { tag = "MainCamera" }; eye.transform.SetParent(offset.transform, false); eye.transform.localPosition = new Vector3(0, 1.65f, 0); var cam = eye.AddComponent<Camera>(); eye.AddComponent<AudioListener>(); cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            var o = rig.AddComponent<XROrigin>(); o.Camera = cam; o.CameraFloorOffsetObject = offset; o.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor; o.CameraYOffset = 1.5f; var p = rig.AddComponent<PXR_Manager>(); p.openMRC = false;
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; var app = rig.AddComponent<App>(); app.view = cam; app.sun = sun; RenderSettings.skybox = null; if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new BuildFailedException("Could not save " + ScenePath); EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        // Settings that have no public property.
        static void Edit(UnityEngine.Object o, params (string name, object value)[] to)
        {
            var s = new SerializedObject(o); foreach (var (name, value) in to) { var p = s.FindProperty(name); if (p == null) { Debug.LogWarning("Moonbase: this version of Unity has no setting " + name); continue; } if (value is bool b) p.boolValue = b; else if (value is float f) p.floatValue = f; else if (value is int n) p.intValue = n; }
            s.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(o);
        }
    }
}
