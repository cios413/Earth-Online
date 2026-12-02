using System;
using System.Collections.Generic;
using System.IO;
using EarthOL.ARCore;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace EarthOL.EditorTools
{
    /// <summary>Builds Android packages with Unity's toolchain and locally supplied signing credentials.</summary>
    public static class AndroidBuild
    {
        const string kScenePath = "Assets/Scenes/ARCoreMainScene.unity";
        const string kOutputDir = "Builds";
        const string kApkName = "地球ol.apk";
        const string kPackageName = "com.DefaultCompany.Myproject";
        const string kPreviewApkName = "地球ol-手改版.apk";
        const string kPreviewPackageName = "com.DefaultCompany.EarthOLPreview";

        [MenuItem("Tools/Earth OL/⑤ 打 Android APK（真机试用）", false, 20)]
        public static void MenuBuild() => Build(false, kApkName, "地球ol", kPackageName);

        public static void BuildApk() => Build(false, kApkName, "地球ol", kPackageName);
        public static void BuildPreviewApk() => Build(false, kPreviewApkName, "地球ol-手改版", kPreviewPackageName);
        public static void BuildDebugPreviewApk() => Build(false, kPreviewApkName, "地球ol-手改版", kPreviewPackageName, true);
        public static void BuildDevelopmentApk() => Build(true, kApkName, "地球ol", kPackageName);

        static string SigningSetting(string name, string fallback = null)
        {
            string value = Environment.GetEnvironmentVariable(name);
            if (!string.IsNullOrEmpty(value)) return value;
            string root = Path.GetDirectoryName(Application.dataPath);
            string path = Path.Combine(root ?? ".", ".local-secrets", "build-signing.env");
            if (File.Exists(path))
                foreach (string line in File.ReadAllLines(path))
                {
                    int separator = line.IndexOf('=');
                    if (separator > 0 && line.Substring(0, separator).Trim() == name)
                        return line.Substring(separator + 1).Trim();
                }
            return fallback;
        }

        static void ConfigureSigning(bool debugSigning)
        {
            PlayerSettings.Android.useCustomKeystore = !debugSigning;
            if (debugSigning) return;
            string password = SigningSetting("EARTHOL_KEYSTORE_PASSWORD");
            if (string.IsNullOrEmpty(password))
                throw new InvalidOperationException("Set EARTHOL_KEYSTORE_PASSWORD or configure .local-secrets/build-signing.env before a signed build. BuildDebugPreviewApk requires no signing secret.");
            PlayerSettings.Android.keystoreName = SigningSetting("EARTHOL_KEYSTORE_PATH", "earthol.keystore");
            PlayerSettings.Android.keystorePass = password;
            PlayerSettings.Android.keyaliasName = SigningSetting("EARTHOL_KEY_ALIAS", "earthol");
            PlayerSettings.Android.keyaliasPass = SigningSetting("EARTHOL_KEY_PASSWORD", password);
        }

        static void Build(bool development, string apkName, string productName, string appIdentifier, bool debugSigning = false)
        {
            var root = Path.GetDirectoryName(Application.dataPath) ?? ".";
            var outputDir = Path.Combine(root, kOutputDir);
            Directory.CreateDirectory(outputDir);
            var apkPath = Path.Combine(outputDir, apkName);

            EditorUserBuildSettings.buildAppBundle = false;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.productName = productName;
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, appIdentifier);
            ConfigureSigning(debugSigning);

            AssetDatabase.Refresh();
            AssetDatabase.ImportAsset("Assets/Editor/AppIcon.png", ImportAssetOptions.ForceUpdate);
            var appIcon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Editor/AppIcon.png");
            if (appIcon != null)
            {
                PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Android, new[] { appIcon }, IconKind.Application);
                Debug.Log("[Earth OL] App 图标已设置为外星人头像。");
            }
            else Debug.LogWarning("[Earth OL] 未找到 AppIcon.png，将使用默认图标。");

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            AssetDatabase.ImportAsset(kScenePath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene(kScenePath, OpenSceneMode.Single);
            ARCoreReferenceLibrarySetup.EnsureLibrary();

            int sceneBootstrapCount = Object.FindObjectsOfType<ARCoreMainSceneBootstrap>(true).Length;
            Debug.Log($"[Earth OL] 构建前场景检查: ARCoreMainSceneBootstrap={sceneBootstrapCount}");
            if (sceneBootstrapCount == 0)
                throw new Exception("[Earth OL] ARCore 场景缺少 ARCoreMainSceneBootstrap，拒绝构建。");
            var buildFlags = development ? BuildOptions.Development | BuildOptions.AllowDebugging : BuildOptions.None;
            buildFlags |= BuildOptions.CleanBuildCache;
            var options = new BuildPlayerOptions
            {
                scenes = new[] { kScenePath }, locationPathName = apkPath,
                target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = buildFlags
            };
            BuildSummary summary = BuildPipeline.BuildPlayer(options).summary;
            var lines = new List<string>
            {
                "=== Android 构建结果 ===",
                "类型: " + (development ? "Development" : "Release") + (debugSigning ? " (debug 签名)" : " (keystore 签名)"),
                "结果: " + summary.result, "输出: " + summary.outputPath,
                "大小: " + (summary.totalSize / 1048576.0).ToString("F1") + " MB",
                "错误数: " + summary.totalErrors, "耗时: " + summary.totalTime
            };
            if (summary.result == BuildResult.Succeeded)
            {
                lines.Add("构建前场景: ARCoreMainSceneBootstrap=" + sceneBootstrapCount);
                lines.Add("包名: " + PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android));
                lines.Add("架构: ARM64=" + ((PlayerSettings.Android.targetArchitectures & AndroidArchitecture.ARM64) != 0)
                    + " ARMv7=" + ((PlayerSettings.Android.targetArchitectures & AndroidArchitecture.ARMv7) != 0));
                lines.Add("最低 Android 版本(API): " + (int)PlayerSettings.Android.minSdkVersion);
            }
            WriteReport(lines);
            if (summary.result != BuildResult.Succeeded) throw new Exception("[Earth OL] Android 构建失败：" + summary.result);
            Debug.Log("[Earth OL] APK 已生成：" + apkPath);
        }

        static void WriteReport(List<string> lines)
        {
            try
            {
                string root = Path.GetDirectoryName(Application.dataPath) ?? ".";
                Directory.CreateDirectory(Path.Combine(root, "Logs"));
                File.WriteAllText(Path.Combine(root, "Logs", "build_report.txt"), string.Join("\n", lines), System.Text.Encoding.UTF8);
            }
            catch (Exception exception) { Debug.LogWarning("[Earth OL] 写构建报告失败：" + exception.Message); }
        }
    }
}
