using System;
using System.Collections.Generic;
using EarthOL.ARCore;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace EarthOL.EditorTools
{
    /// <summary>
    /// 一键打 Android APK（给真机试用）。
    /// 用的是 Unity 自带的 SDK / NDK / OpenJDK，签名用 debug keystore，可以直接侧载安装。
    /// </summary>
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

        /// <summary>打一个「手改预览版」：换包名独立安装，不会覆盖桌面上的「地球ol」。</summary>
        public static void BuildPreviewApk() => Build(false, kPreviewApkName, "地球ol-手改版", kPreviewPackageName);

        /// <summary>带脚本调试信息的开发版，出问题时方便 adb logcat / 调试器</summary>
        public static void BuildDevelopmentApk() => Build(true, kApkName, "地球ol", kPackageName);

        static void Build(bool development, string apkName, string productName, string appIdentifier)
        {
            var root = System.IO.Path.GetDirectoryName(Application.dataPath) ?? ".";
            var outputDir = System.IO.Path.Combine(root, kOutputDir);
            System.IO.Directory.CreateDirectory(outputDir);

            var apkPath = System.IO.Path.Combine(outputDir, apkName);

            // APK 而不是 AAB，方便直接安装
            EditorUserBuildSettings.buildAppBundle = false;

            // ARCore 5.1.6 requires OpenGLES3 for this project. Keep one
            // predictable backend for all devices and reduce the camera/readback
            // workload in the runtime bootstrap and pose tracker.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,
                new[] { GraphicsDeviceType.OpenGLES3 });

            // App 名称（手机桌面显示的名字）
            PlayerSettings.productName = productName;

            // 包名（区分不同 App；预览版换包名，独立安装不覆盖正式版）
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, appIdentifier);

            // 正式签名（可发送给他人安装）
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = "earthol.keystore";
            PlayerSettings.Android.keystorePass = "earthol123456";
            PlayerSettings.Android.keyaliasName = "earthol";
            PlayerSettings.Android.keyaliasPass = "earthol123456";

            // 设置 App 图标为外星人头像（深紫黑底）
            AssetDatabase.Refresh();
            AssetDatabase.ImportAsset("Assets/Editor/AppIcon.png", ImportAssetOptions.ForceUpdate);
            var appIcon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Editor/AppIcon.png");
            if (appIcon != null)
            {
                PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Android, new[] { appIcon }, IconKind.Application);
                Debug.Log("[Earth OL] App 图标已设置为外星人头像。");
            }
            else
            {
                Debug.LogWarning("[Earth OL] 未找到 AppIcon.png，将使用默认图标。");
            }

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

            // 构建前强制重新导入场景，排除"导入缓存过期"导致打进旧场景的可能，并记录编辑器实际看到的组件数
            AssetDatabase.ImportAsset(kScenePath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.Refresh();

            var scene = EditorSceneManager.OpenScene(kScenePath, OpenSceneMode.Single);

            ARCoreReferenceLibrarySetup.EnsureLibrary();

            int sceneBootstrapCount = Object.FindObjectsOfType<ARCoreMainSceneBootstrap>(true).Length;
            Debug.Log($"[Earth OL] 构建前场景检查: ARCoreMainSceneBootstrap={sceneBootstrapCount}");

            if (sceneBootstrapCount == 0)
                throw new Exception(
                    "[Earth OL] ARCore 场景缺少 ARCoreMainSceneBootstrap，拒绝构建。");

            var buildFlags = development
                ? BuildOptions.Development | BuildOptions.AllowDebugging
                : BuildOptions.None;

            // 强制不用增量缓存：之前 Unity 的增量构建一直复用旧的场景产物，
            // 无论场景怎么改，打出来的包里都是旧数据（白色硬边方块、戳不动）。
            buildFlags |= BuildOptions.CleanBuildCache;

            var options = new BuildPlayerOptions
            {
                scenes = new[] { kScenePath },
                locationPathName = apkPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = buildFlags
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            var lines = new List<string>
            {
                "=== Android 构建结果 ===",
                "类型: " + (development ? "Development" : "Release(debug 签名)"),
                "结果: " + summary.result,                "输出: " + summary.outputPath,
                "大小: " + (summary.totalSize / 1048576.0).ToString("F1") + " MB",
                "错误数: " + summary.totalErrors,
                "耗时: " + summary.totalTime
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

            if (summary.result != BuildResult.Succeeded)
                throw new Exception("[Earth OL] Android 构建失败：" + summary.result);

            Debug.Log("[Earth OL] APK 已生成：" + apkPath);
        }

        static void WriteReport(List<string> lines)
        {
            try
            {
                var root = System.IO.Path.GetDirectoryName(Application.dataPath);
                var path = System.IO.Path.Combine(root ?? ".", "Logs", "build_report.txt");
                System.IO.File.WriteAllText(path, string.Join("\n", lines.ToArray()), System.Text.Encoding.UTF8);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Earth OL] 写构建报告失败：" + exception.Message);
            }
        }
    }
}
