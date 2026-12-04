#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace EarthOL.EditorTools
{
    /// <summary>
    /// 一键把「代码运行时生成的 uGUI」转成「可在 Hierarchy/Inspector 手动编辑的预制体」。
    ///
    /// 用法：菜单 Tools → EarthOL → 生成可编辑 uGUI 预制体（已存在则跳过，不覆盖）。
    /// 生成后会在 Assets/Resources/UIPrefabs/ 下得到四个可编辑预制体：
    ///   - AccountUI.prefab          登录 / 注册 / 加载 / 错误页
    ///   - ProfileCenter.prefab      个人中心
    ///   - ScreenshotPreview.prefab  截图预览
    ///   - ModeSelect.prefab         模式选择
    /// 运行时脚本会优先实例化这些预制体，并通过序列化字段引用其中的控件；
    /// 你在编辑器里拖动、改颜色、改文字后保存预制体即可生效。
    /// 注意：重新生成默认不会覆盖你手改过的预制体；只有「强制重新生成」才会重置。
    /// </summary>
    public static class EditableUIBuilder
    {
        const string MenuRoot = "Tools/EarthOL/";
        const string UIPrefabFolder = "Assets/Resources/UIPrefabs";
        const string ProfileArtFolder = "Assets/Resources/UI/_profile";
        const string GoldenFolder = "Assets/Editor/UIPrefabGolden";

        [MenuItem(MenuRoot + "生成可编辑 uGUI 预制体（已存在则跳过，不覆盖）", false, 0)]
        public static void BuildAll() => BuildPrefabs(false);

        [MenuItem(MenuRoot + "强制重新生成 uGUI 预制体（覆盖手动修改）", false, 1)]
        public static void ForceBuildAll() => BuildPrefabs(true);

        [MenuItem(MenuRoot + "生成战斗与自由 HUD 预制体（独立，不碰其它预制体）", false, 2)]
        public static void BuildGameHud()
        {
            EnsureFolder(UIPrefabFolder);
            ImportHudIconsAsSprites();
            MaterializeHudIcons();
            AssetDatabase.Refresh();
            BuildGameHudPrefab();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[EarthOL] 战斗/自由 HUD 预制体已生成到 " + UIPrefabFolder + "/GameHud.prefab");
        }

        /// <summary>把当前 UIPrefabs 里的手改预制体快照成「黄金模板」；之后「强制重新生成」会复制模板而不是从代码重建。</summary>
        [MenuItem(MenuRoot + "把手改预制体存为黄金模板", false, 3)]
        public static void SnapshotGolden()
        {
            EnsureFolder(GoldenFolder);
            foreach (var name in new[] { "AccountUI", "ModeSelect", "ScreenshotPreview", "ProfileCenter", "Settlement", "Showcase", "GameHud" })
            {
                string src = UIPrefabFolder + "/" + name + ".prefab";
                string dst = GoldenFolder + "/" + name + ".prefab";
                if (File.Exists(src)) File.Copy(src, dst, true);
            }
            AssetDatabase.Refresh();
            Debug.Log("[EarthOL] 已把手改预制体存为黄金模板 → " + GoldenFolder);
        }

        static readonly string[] HudIconAssets =
        {
            "Assets/Resources/UI/btn-back.png",
            "Assets/Resources/UI/btn-shot.png",
            "Assets/Resources/UI/skin-btn.png",
        };

        static void ImportHudIconsAsSprites()
        {
            foreach (var asset in HudIconAssets) ImportAsSprite(asset);
        }

        static void MaterializeHudIcons()
        {
            WritePng("person_icon", EarthOL.Profile.ProfileArt.PersonIcon(128, new Color(.608f, .302f, 1f, 1f), Color.white), false);
        }

        static void BuildGameHudPrefab()
        {
            string path = UIPrefabFolder + "/GameHud.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
            {
                Debug.Log("[EarthOL] 已存在 GameHud.prefab，跳过生成以保留你的修改。如需重置请删除该文件后重跑。");
                return;
            }
            var go = new GameObject("Game HUD");
            var controller = go.AddComponent<EarthOL.ARCore.GameHudUI>();
            controller.BuildUi();
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }

        static void BuildPrefabs(bool overwrite)
        {
            EnsureFolder(UIPrefabFolder);
            EnsureFolder(ProfileArtFolder);

            ImportAllUiTexturesAsSprites();
            MaterializeProfileArt(overwrite);
            AssetDatabase.Refresh();

            BuildAccountUIPrefab(overwrite);
            BuildModeSelectPrefab(overwrite);
            BuildScreenshotPreviewPrefab(overwrite);
            BuildProfileCenterPrefab(overwrite);
            BuildSettlementPrefab(overwrite);
            BuildShowcasePrefab(overwrite);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[EarthOL] " + (overwrite ? "已强制重新生成" : "可编辑 uGUI 预制体已Ready（已存在的已跳过，保留你的修改）") + " → " + UIPrefabFolder);
        }

        [MenuItem(MenuRoot + "仅导入 UI 图片为 Sprite", false, 20)]
        public static void ImportSpritesOnly()
        {
            ImportAllUiTexturesAsSprites();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[EarthOL] UI 图片已全部导入为 Sprite。");
        }

        [MenuItem(MenuRoot + "预览：账户 UI（登录/注册）", false, 40)]
        public static void PreviewAccountUI() => OpenPrefabInStage("AccountUI");

        [MenuItem(MenuRoot + "预览：个人中心", false, 41)]
        public static void PreviewProfileCenter() => OpenPrefabInStage("ProfileCenter");

        [MenuItem(MenuRoot + "预览：截图预览", false, 42)]
        public static void PreviewScreenshotPreview() => OpenPrefabInStage("ScreenshotPreview");

        [MenuItem(MenuRoot + "预览：模式Select", false, 43)]
        public static void PreviewModeSelect() => OpenPrefabInStage("ModeSelect");

        [MenuItem(MenuRoot + "预览：战斗与自由 HUD（预制体）", false, 45)]
        public static void PreviewGameHud() => OpenPrefabInStage("GameHud");

        [MenuItem(MenuRoot + "生成 HUD 配置资产", false, 50)]
        public static void CreateHudConfigs()
        {
            EnsureFolder("Assets/Resources/Config");
            CreateConfigAsset<EarthOL.Combat.CombatHudConfig>("Assets/Resources/Config/CombatHud.asset");
            CreateConfigAsset<EarthOL.ARCore.OverlayHudConfig>("Assets/Resources/Config/OverlayHud.asset");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[EarthOL] HUD 配置资产已生成到 Assets/Resources/Config（已存在则不覆盖）。");
        }

        static void CreateConfigAsset<T>(string path) where T : ScriptableObject
        {
            if (AssetDatabase.LoadAssetAtPath<T>(path) != null) return;
            var asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
        }

        static void OpenPrefabInStage(string prefabName)
        {
            string path = UIPrefabFolder + "/" + prefabName + ".prefab";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null)
            {
                Debug.LogError("[EarthOL] 未找到预制体 " + path + "，请先运行「生成可编辑 uGUI 预制体」。");
                return;
            }
            AssetDatabase.OpenAsset(asset);
        }

        // ------------------------------------------------------------------
        // 目录
        // ------------------------------------------------------------------
        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string name = Path.GetFileName(path);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        // ------------------------------------------------------------------
        // Sprite 导入
        // ------------------------------------------------------------------
        // 仅导入「账户/个人中心」实际会用到的图片，避免改动战斗 HUD / 模式选择等其它界面。
        static readonly string[] AccountArtAssets =
        {
            "Assets/Resources/UI/01-start.png",
            "Assets/Resources/UI/02-register.png",
            "Assets/Resources/UI/03-login.png",
            "Assets/Resources/UI/login-confirm.png",
            "Assets/Resources/UI/login-nick.png",
            "Assets/Resources/UI/login-pass.png",
            "Assets/Resources/UI/reg-avatar.png",
            "Assets/Resources/UI/reg-confirm.png",
            "Assets/Resources/UI/reg-confirmpass.png",
            "Assets/Resources/UI/reg-nick.png",
            "Assets/Resources/UI/reg-pass.png",
            "Assets/Resources/UI/res24.png",
            "Assets/Resources/UI/settings-tier.png",
            "Assets/Resources/UI/mode-bg.png",
            "Assets/Resources/UI/icon-ship.png",
            "Assets/Resources/UI/icon-earth.png",
            "Assets/Resources/Profile/avatar.png",
            "Assets/Resources/UI/loading.png",
            "Assets/Resources/UI/63.png",
            "Assets/Resources/UI/65.png",
        };

        static readonly string[] EnArtAssets =
        {
            "Assets/Resources/UI/en/01-start.png",
            "Assets/Resources/UI/en/02-register.png",
            "Assets/Resources/UI/en/03-login.png",
            "Assets/Resources/UI/en/mode-bg.png",
            "Assets/Resources/UI/en/login-confirm.png",
            "Assets/Resources/UI/en/login-nick.png",
            "Assets/Resources/UI/en/login-pass.png",
            "Assets/Resources/UI/en/reg-confirm.png",
            "Assets/Resources/UI/en/reg-confirmpass.png",
            "Assets/Resources/UI/en/reg-nick.png",
            "Assets/Resources/UI/en/reg-pass.png",
        };

        static void ImportAllUiTexturesAsSprites()
        {
            foreach (var asset in AccountArtAssets) ImportAsSprite(asset);
            foreach (var asset in EnArtAssets) ImportAsSprite(asset);
        }

        static void ImportAsSprite(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
        }

        // ------------------------------------------------------------------
        // 个人中心的程序化贴图 → 落盘为 PNG 资源，便于预制体序列化
        // 尺寸/颜色与 ProfileCenterController.BuildUi 的设计分辨率（1080×2340）一致。
        // ------------------------------------------------------------------
        static void MaterializeProfileArt(bool overwrite)
        {
            var rose = new Color(0.906f, 0.216f, 0.369f, 1f);
            var purple = new Color(0.608f, 0.302f, 1f, 1f);
            var lime = new Color(0.714f, 1f, 0.235f, 1f);
            var cream = new Color(0.984f, 0.961f, 0.910f, 1f);
            var quit = new Color(.34f, .16f, .25f, 1f);

            WritePng("avatar_mask", EarthOL.Profile.ProfileArt.Circle(256, Color.white, Color.white, 0f), overwrite);
            WritePng("avatar_ring", EarthOL.Profile.ProfileArt.Circle(256, new Color(0f, 0f, 0f, 0f), rose, 16f), overwrite);
            WritePng("gallery_bg", EarthOL.Profile.ProfileArt.RoundedRect(994, 529, 48f, cream), overwrite);
            WritePng("book_icon", EarthOL.Profile.ProfileArt.BookIcon(128, purple), overwrite);
            WritePng("intensity_bg", EarthOL.Profile.ProfileArt.RoundedTopRect(984, 238, 64f, lime), overwrite);
            WritePng("power_icon", EarthOL.Profile.ProfileArt.PowerIcon(128, Color.white), overwrite);
            WritePng("quit_bg", EarthOL.Profile.ProfileArt.RoundedRect(984, 126, 40f, quit), overwrite);
            WritePng("logout_bg", EarthOL.Profile.ProfileArt.RoundedRect(984, 126, 40f, rose), overwrite);
        }

        static void WritePng(string name, Texture2D texture, bool overwrite)
        {
            if (texture == null) return;
            string path = ProfileArtFolder + "/" + name + ".png";
            if (overwrite || !File.Exists(path))
            {
                File.WriteAllBytes(path, texture.EncodeToPNG());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                ImportAsSprite(path);
            }
            Object.DestroyImmediate(texture);
        }

        // ------------------------------------------------------------------
        // 构建预制体
        // ------------------------------------------------------------------
        static void BuildAccountUIPrefab(bool overwrite)
        {
            var go = new GameObject("AccountUI");
            var controller = go.AddComponent<EarthOL.Account.AccountUIController>();
            controller.BuildUi();
            SavePrefab(go, "AccountUI", overwrite);
        }

        static void BuildModeSelectPrefab(bool overwrite)
        {
            var go = new GameObject("Mode Select");
            var controller = go.AddComponent<EarthOL.ARCore.ModeSelectUI>();
            controller.BuildUi();
            SavePrefab(go, "ModeSelect", overwrite);
        }

        static void BuildProfileCenterPrefab(bool overwrite)
        {
            var go = new GameObject("Profile Center");
            var controller = go.AddComponent<EarthOL.Profile.ProfileCenterController>();
            controller.BuildUi();
            SavePrefab(go, "ProfileCenter", overwrite);
        }

        static void BuildSettlementPrefab(bool overwrite)
        {
            var go = new GameObject("Settlement");
            var controller = go.AddComponent<EarthOL.ARCore.SettlementUI>();
            controller.BuildUi();
            SavePrefab(go, "Settlement", overwrite);
        }

        static void BuildShowcasePrefab(bool overwrite)
        {
            var go = new GameObject("Showcase");
            var controller = go.AddComponent<EarthOL.ARCore.ShowcaseUI>();
            controller.BuildUi();
            SavePrefab(go, "Showcase", overwrite);
        }

        static void BuildScreenshotPreviewPrefab(bool overwrite)
        {
            var go = new GameObject("Screenshot Preview");
            var controller = go.AddComponent<EarthOL.Profile.ScreenshotPreviewController>();
            controller.BuildUi();
            SavePrefab(go, "ScreenshotPreview", overwrite);
        }

        static void SavePrefab(GameObject go, string prefabName, bool overwrite)
        {
            string path = UIPrefabFolder + "/" + prefabName + ".prefab";
            if (!overwrite && AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
            {
                Debug.Log("[EarthOL] 已存在 " + path + "，跳过生成以保留你的手动修改。如需重置请用「强制重新生成 uGUI 预制体」。");
                Object.DestroyImmediate(go);
                return;
            }

            // 强制重新生成：优先用「黄金模板」（手改版）恢复，而不是从代码重建，保住手改。
            if (overwrite)
            {
                string golden = GoldenFolder + "/" + prefabName + ".prefab";
                if (File.Exists(golden))
                {
                    Object.DestroyImmediate(go);
                    File.Copy(golden, path, true);
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                    Debug.Log("[EarthOL] 已用黄金模板恢复 " + prefabName + "（保留手改）。");
                    return;
                }
            }

            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }
    }
}
#endif
