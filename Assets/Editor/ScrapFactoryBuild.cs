using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

public static class ScrapFactoryBuild
{
    public static void Configure()
    {
        PlayerSettings.companyName = "Scrap Factory";
        PlayerSettings.productName = "Scrap Factory";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"com.scrapfactory.demo");
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel35;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android,false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,new[]{GraphicsDeviceType.OpenGLES3});
        EditorUserBuildSettings.buildAppBundle = false;
        var arcore = UnityEditor.XR.ARCore.ARCoreSettings.GetOrCreateSettings();
        arcore.requirement = UnityEditor.XR.ARCore.ARCoreSettings.Requirement.Required;
        arcore.depth = UnityEditor.XR.ARCore.ARCoreSettings.Requirement.Optional;
        UnityEditor.XR.ARCore.ARCoreSettings.currentSettings = arcore;
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/ARPlacement.unity",true) };
        AssetDatabase.SaveAssets();
    }
    [MenuItem("Scrap Factory/Собрать Android APK")]
    public static void BuildAndroid()
    {
        if(EditorApplication.isPlaying) { Debug.LogWarning("Сначала останови Play Mode."); return; }
        Configure();
        string fileName = $"ScrapFactory-{PlayerSettings.bundleVersion}-{PlayerSettings.Android.bundleVersionCode}.apk";
        string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../Build/Rebuilt", fileName));
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes=new[]{"Assets/Scenes/ARPlacement.unity"},locationPathName=output,target=BuildTarget.Android,
            options=BuildOptions.DetailedBuildReport
        });
        Debug.Log($"APK {report.summary.result}: {output}");
    }
}
