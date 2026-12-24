using System;
using RoadLife.App;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Menu "Road Life": makes the start scene again from nothing. Tour starts the automatic play-through (see Tour.cs).
public static class ProjectTools
{
    const string Main = "Assets/Scenes/Main.unity";

    static Material Mat(string file, string shader)
    {
        string p = "Assets/Resources/" + file + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, p); }
        EditorUtility.SetDirty(m); return m;
    }

    [MenuItem("Road Life/Rebuild start scene")]
    public static void BuildScene()
    {
        var solid = Mat("Solid", "Universal Render Pipeline/Lit"); solid.SetFloat("_Smoothness", .12f); solid.SetFloat("_Metallic", 0);
        var paint = Mat("Paint", "Universal Render Pipeline/Unlit"); paint.SetFloat("_Surface", 1); paint.SetFloat("_Blend", 0); paint.SetFloat("_SrcBlend", 5); paint.SetFloat("_DstBlend", 10); paint.SetFloat("_ZWrite", 0);
        paint.SetOverrideTag("RenderType", "Transparent"); paint.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); paint.renderQueue = 3000;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cam = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>(); cam.gameObject.AddComponent<AudioListener>(); cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Models.Hex("d9cfbd"); cam.fieldOfView = 28; cam.nearClipPlane = .3f; cam.farClipPlane = 90;
        var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.color = Models.Hex("fff0d6"); sun.intensity = 1.35f; sun.shadows = LightShadows.Soft; sun.shadowStrength = .62f; sun.transform.rotation = Quaternion.Euler(52, -38, 0);
        RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Models.Hex("9aa0a8"); RenderSettings.skybox = null; RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = cam.backgroundColor;
        new GameObject("App").AddComponent<App>().Cam = cam;

        System.IO.Directory.CreateDirectory("Assets/Scenes"); EditorSceneManager.SaveScene(scene, Main);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Main, true) }; AssetDatabase.SaveAssets(); Debug.Log("SCENE_OK");
    }

    // write an Xcode project to unity/Build; signing and installing happen in Xcode
    [MenuItem("Road Life/Export for iPhone")]
    public static void ExportIPhone() => Export("Build/iOS", iOSSdkVersion.DeviceSDK);
    [MenuItem("Road Life/Export for the iPhone simulator")]
    public static void ExportSimulator() => Export("Build/Simulator", iOSSdkVersion.SimulatorSDK);

    static void Export(string to, iOSSdkVersion sdk)
    {
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, "com.waitinghir.roadsurvival");
        PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64; PlayerSettings.iOS.sdkVersion = sdk; bool ok = false;
        try
        {
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Main }, locationPathName = to, target = BuildTarget.iOS, targetGroup = BuildTargetGroup.iOS }).summary;
            ok = r.result == UnityEditor.Build.Reporting.BuildResult.Succeeded; Debug.Log($"EXPORT {r.result}, {r.totalErrors} errors");
#if UNITY_IOS
            var plist = new UnityEditor.iOS.Xcode.PlistDocument(); plist.ReadFromFile(to + "/Info.plist"); plist.root.SetString("CFBundleDevelopmentRegion", "zh-Hant"); plist.root.CreateArray("CFBundleLocalizations").AddString("zh-Hant"); plist.WriteToFile(to + "/Info.plist"); // a Chinese app, not an English one
#endif
        }
        finally { PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK; AssetDatabase.SaveAssets(); }
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    // ROAD_TOUR=<folder for the pictures>: plays the whole app by itself, then quits with 0 when nothing went wrong
    public static void Tour()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ROAD_TOUR"))) throw new Exception("set ROAD_TOUR to a folder");
        EditorSceneManager.OpenScene(Main); EditorApplication.isPlaying = true;
    }
}
