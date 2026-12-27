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

    static Material Mat(string file, string shader, string keyword = null, float src = 1, float dst = 0, float push = 0, int queue = -1)
    {
        string p = "Assets/Resources/" + file + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, p); }
        m.shader = Shader.Find(shader); m.shaderKeywords = keyword == null ? new string[0] : new[] { keyword }; m.renderQueue = queue;
        if (m.HasProperty("_Src")) { m.SetFloat("_Src", src); m.SetFloat("_Dst", dst); m.SetFloat("_Push", push); m.SetFloat("_ZW", dst > 0 ? 0 : 1); }
        EditorUtility.SetDirty(m); return m;
    }

    // the materials of the street-corner look (Resources/Art), and the renderer settings it needs
    static void Art()
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath("Assets/Resources/Art/paper.png"); ti.sRGBTexture = true; ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.anisoLevel = 4; ti.maxTextureSize = 2048; ti.wrapMode = TextureWrapMode.Clamp; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport();
        Mat("Art/Street", "Road/Street"); { var m = Mat("Art/Moving", "Road/Street"); m.SetFloat("_Local", 1); m.SetFloat("_Cull", 0); } Mat("Art/Ground", "Road/Street", "_GROUND");
        Mat("Art/Print", "Road/Street", "_PRINT", 5, 10, -2, 2450).SetTexture("_Paper", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Art/paper.png"));
        for (int i = 1; i <= 6; i++) Mat("Art/Mark" + i, "Road/Marks").SetFloat("_Kind", i);
        Mat("Art/Sky", "Road/Sky"); Mat("Art/Veil", "Road/Veil");
        // the island: a map of heights, not a picture, so nothing may be rounded off or turned into sRGB
        var im = (TextureImporter)AssetImporter.GetAtPath("Assets/Resources/Art/island.png"); im.sRGBTexture = false; im.isReadable = true; im.npotScale = TextureImporterNPOTScale.None; im.mipmapEnabled = true; im.wrapMode = TextureWrapMode.Clamp; im.textureCompression = TextureImporterCompression.Uncompressed; im.anisoLevel = 4; im.SaveAndReimport();
        var lo = (TextureImporter)AssetImporter.GetAtPath("Assets/Resources/Art/logo.png"); lo.alphaIsTransparency = true; lo.mipmapEnabled = true; lo.npotScale = TextureImporterNPOTScale.None; lo.wrapMode = TextureWrapMode.Clamp; lo.textureCompression = TextureImporterCompression.Uncompressed; lo.SaveAndReimport();
        foreach (bool clouds in new[] { false, true }) { var m = Mat(clouds ? "Art/IsleClouds" : "Art/Isle", "Road/Isle", queue: clouds ? 3000 : 2000); m.SetTexture("_Map", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Art/island.png")); m.SetFloat("_Puff", clouds ? 1 : 0); }

        var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/MobileURP.asset"); var o = new SerializedObject(urp); void set(string n, int v) { var q = o.FindProperty(n); if (q == null) throw new Exception("no setting " + n); if (q.propertyType == SerializedPropertyType.Float) q.floatValue = v; else if (q.propertyType == SerializedPropertyType.Boolean) q.boolValue = v != 0; else q.intValue = v; }
        set("m_MainLightShadowmapResolution", 2048); set("m_ShadowDistance", 46); set("m_SoftShadowsSupported", 1); set("m_SoftShadowQuality", 2); set("m_RequireDepthTexture", 1); o.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(urp);

        // dark corners where things touch
        var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/MobileRenderer.asset");
        if (!rd.rendererFeatures.Exists(f => f is ScreenSpaceAmbientOcclusion)) { var f = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>(); f.name = "Corners"; AssetDatabase.AddObjectToAsset(f, rd); rd.rendererFeatures.Add(f); rd.SetDirty(); EditorUtility.SetDirty(rd); AssetDatabase.SaveAssets(); }
        Mat("Art/Lens", "Road/Lens"); if (!rd.rendererFeatures.Exists(f => f is FullScreenPassRendererFeature)) { var f = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>(); f.name = "Lens"; AssetDatabase.AddObjectToAsset(f, rd); rd.rendererFeatures.Add(f); }
        // before the marks on the ground and the buttons: those stay sharp
        var lens = (FullScreenPassRendererFeature)rd.rendererFeatures.Find(f => f is FullScreenPassRendererFeature); lens.passMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Art/Lens.mat"); lens.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingTransparents; lens.fetchColorBuffer = true; lens.requirements = ScriptableRenderPassInput.Depth; EditorUtility.SetDirty(lens); rd.SetDirty(); EditorUtility.SetDirty(rd);
        var so = new SerializedObject(rd.rendererFeatures.Find(f => f is ScreenSpaceAmbientOcclusion)); var st = so.FindProperty("m_Settings");
        st.FindPropertyRelative("Source").enumValueIndex = 0; st.FindPropertyRelative("Downsample").boolValue = true; st.FindPropertyRelative("Intensity").floatValue = 2.2f; st.FindPropertyRelative("Radius").floatValue = .16f; st.FindPropertyRelative("Falloff").floatValue = 60; st.FindPropertyRelative("Samples").enumValueIndex = 1; st.FindPropertyRelative("BlurQuality").enumValueIndex = 0; so.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Road Life/Rebuild start scene")]
    public static void BuildScene()
    {
        Art();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cam = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>(); cam.gameObject.AddComponent<AudioListener>(); cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Models.Hex("d9cfbd"); cam.fieldOfView = 40; cam.nearClipPlane = .3f; cam.farClipPlane = 90;
        var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.color = Models.Hex("fff0d6"); sun.intensity = 1.35f; sun.shadows = LightShadows.Soft; sun.shadowStrength = 1; sun.transform.rotation = Quaternion.Euler(52, -38, 0);
        RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Models.Hex("9aa0a8"); RenderSettings.skybox = null; RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = cam.backgroundColor;
        var sky = GameObject.CreatePrimitive(PrimitiveType.Quad); sky.name = "Sky"; UnityEngine.Object.DestroyImmediate(sky.GetComponent<Collider>()); sky.transform.SetParent(cam.transform, false); sky.transform.localPosition = Vector3.forward * 85; sky.transform.localScale = new Vector3(140, 140, 1); var sr = sky.GetComponent<MeshRenderer>(); sr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Art/Sky.mat"); sr.shadowCastingMode = ShadowCastingMode.Off;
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
        // the duck, for every size and for the store (made with ROAD_ICON, see Tour.cs)
        var ic = (TextureImporter)AssetImporter.GetAtPath("Assets/Icon.png"); if (ic.textureCompression != TextureImporterCompression.Uncompressed) { ic.textureCompression = TextureImporterCompression.Uncompressed; ic.mipmapEnabled = false; ic.alphaSource = TextureImporterAlphaSource.None; ic.SaveAndReimport(); }
        PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icon.png") }, IconKind.Any);
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, "com.waitinghir.roadsurvival");
        PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64; PlayerSettings.iOS.sdkVersion = sdk; bool ok = false;
        try
        {
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Main }, locationPathName = to, target = BuildTarget.iOS, targetGroup = BuildTargetGroup.iOS }).summary;
            ok = r.result == UnityEditor.Build.Reporting.BuildResult.Succeeded; Debug.Log($"EXPORT {r.result}, {r.totalErrors} errors");
#if UNITY_IOS
            var plist = new UnityEditor.iOS.Xcode.PlistDocument(); plist.ReadFromFile(to + "/Info.plist"); plist.root.SetString("CFBundleDevelopmentRegion", "zh-Hant"); plist.root.CreateArray("CFBundleLocalizations").AddString("zh-Hant"); plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false); plist.WriteToFile(to + "/Info.plist"); // a Chinese app, not an English one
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
