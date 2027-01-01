using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Builder
{
    const string Scene = "Assets/Main.unity";

    public static void Mac()
    {
        Ready();
        UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.ARM64;
        Make(BuildTarget.StandaloneOSX, "../Build/NuruboMascot.app");
    }
    /// 組み立てるには、Unity の Windows Build Support (Mono) がいる
    public static void Windows()
    {
        Ready();
        // 背景を透明にするには Direct3D 11 がいる(12 は、窓を透かす方法に対応していない)
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        Make(BuildTarget.StandaloneWindows64, "../Build/Windows/NuruboMascot.exe");
    }
    static void Make(BuildTarget target, string to)
    {
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = System.Environment.GetEnvironmentVariable("MASCOT_OUT") ?? to, target = target, targetGroup = BuildTargetGroup.Standalone });
        Debug.Log($"[build] {r.summary.result} {r.summary.totalErrors} errors {r.summary.totalSize / 1000000}MB");
        EditorApplication.Exit(r.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    /// どちらのOSにも共通の設定
    static void Ready()
    {
        PlayerSettings.companyName = "nurubo";
        PlayerSettings.productName = "NuruboMascot";
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "com.nurubo.mascot");
        // マイクを使う理由。macOSが許可を聞くときに出る
        var p = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
        p.FindProperty("microphoneUsageDescription").stringValue = "声で話しかけるときに、マイクを使います。音は保存も送信もしません";
        p.ApplyModifiedPropertiesWithoutUndo();
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 760; PlayerSettings.defaultScreenHeight = 551;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.visibleInBackground = true;
        PlayerSettings.macRetinaSupport = true;
        PlayerSettings.preserveFramebufferAlpha = true;
        PlayerSettings.useFlipModelSwapchain = false;
        PlayerSettings.SplashScreen.show = false;
        for (var i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i); QualitySettings.antiAliasing = 4; QualitySettings.vSyncCount = 0; }

        // 読み込むVRMの材質は、組み立てのときには分からないので、必ず入れておく
        var g = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
        var list = g.FindProperty("m_AlwaysIncludedShaders");
        foreach (var name in new[] { "VRM10/MToon10", "UniGLTF/UniUnlit", "Standard", "Mascot/Floor", "Mascot/Hole", "Mascot/Snack", "Mascot/Food" })
        {
            var s = Shader.Find(name);
            if (s == null) throw new System.Exception("シェーダーがない: " + name);
            if (Enumerable.Range(0, list.arraySize).Any(i => list.GetArrayElementAtIndex(i).objectReferenceValue == s)) continue;
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = s;
        }
        g.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();

        if (!System.IO.File.Exists(Scene)) EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene), Scene);
    }
}
