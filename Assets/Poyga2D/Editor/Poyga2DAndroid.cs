using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// <summary>
/// Android uchun APK yig'ish: Poyga2D → Android APK yig'ish.
/// Unity Hub'da shu Unity versiyasiga "Android Build Support" (OpenJDK, SDK & NDK bilan) moduli o'rnatilgan bo'lishi kerak.
/// Natija: loyiha papkasidagi Builds/Poyga2D.apk
/// </summary>
public static class Poyga2DAndroid
{
    const string ApkPath = "Builds/Poyga2D.apk";

    [MenuItem("Poyga2D/Android sozlamalarini qo'llash")]
    public static void ApplySettings()
    {
        PlayerSettings.companyName = "Poyga2D";
        PlayerSettings.productName = "Poyga 2D";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.poyga2d.game");
        PlayerSettings.bundleVersion = "1.0";
        PlayerSettings.Android.bundleVersionCode = 1;
        // faqat yotiq (landshaft) holat, ikki tomonga ham aylanadi
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
        Debug.Log("Poyga2D: Android sozlamalari qo'llandi (com.poyga2d.game, landshaft, IL2CPP).");
    }

    [MenuItem("Poyga2D/Android APK yig'ish")]
    public static void BuildApk()
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
        {
            EditorUtility.DisplayDialog("Poyga2D — Android",
                "Android Build Support moduli o'rnatilmagan.\n\nUnity Hub → Installs → shu Unity versiyasi → ⚙ → Add modules → " +
                "\"Android Build Support\" (OpenJDK va Android SDK & NDK bilan birga) ni belgilab o'rnating, so'ng Unity'ni qayta oching.",
                "OK");
            return;
        }
        ApplySettings();
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        EditorUserBuildSettings.buildAppBundle = false;   // .apk (Play Market uchun .aab kerak emas)

        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0) scenes = new[] { "Assets/Poyga2D/Scenes/Poyga2D.unity" };
        Directory.CreateDirectory("Builds");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = ApkPath,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None
        });
        var sum = report.summary;
        if (sum.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            Debug.Log($"Poyga2D: APK tayyor → {Path.GetFullPath(ApkPath)} ({sum.totalSize / (1024 * 1024)} MB)");
            EditorUtility.RevealInFinder(ApkPath);
        }
        else Debug.LogError("Poyga2D: APK yig'ilmadi — " + sum.result + ", xatolar: " + sum.totalErrors);
    }
}
