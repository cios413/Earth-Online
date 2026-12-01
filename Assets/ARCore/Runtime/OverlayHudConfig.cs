using UnityEngine;

namespace EarthOL.ARCore
{
    /// <summary>
    /// 模式选择后的 HUD（顶部按钮 / 高亮色 / 展示弹窗 / 提示面板）的可编辑配置。
    /// 在 Project 窗口双击 Assets/Resources/Config/OverlayHud.asset 即可在 Inspector 中修改，
    /// Play 立即生效且修改会被保存。
    /// </summary>
    [CreateAssetMenu(menuName = "EarthOL/HUD 覆盖层配置", fileName = "OverlayHud")]
    public sealed class OverlayHudConfig : ScriptableObject
    {
        [Header("顶部按钮图标")]
        public Texture2D avatarIcon;
        public Texture2D cameraIcon;
        public Texture2D backIcon;
        public Texture2D skinIcon;

        [Header("顶部按钮文案与文字色")]
        public Color buttonTextColor = Color.white;
        public string backButtonText = "Back";
        public string restartButtonText = "Re-select";
        public string stickerButtonText = "Person\nSticker";
        public string showcaseButtonText = "Mouse Dried";

        [Header("按钮高亮色")]
        public Color buttonNormalColor = new Color(.68f, .75f, .82f);
        public Color stickerActiveColor = new Color(.35f, .78f, .72f);
        public Color showcaseActiveColor = new Color(.36f, .62f, .80f);

        [Header("展示弹窗文案")]
        public string exitShowcaseText = "Exit";
        public string replaceShowcaseText = "Replace Mouse Dried";
        public string deleteShowcaseText = "Delete Mouse Dried";

        [Header("提示/面板")]
        public Color toastBackgroundColor = new Color(0f, 0f, 0f, .6f);
        public Color panelColor = new Color(.055f, .09f, .13f, .98f);
        public Color showcaseDimColor = new Color(.20f, .22f, .24f, .70f);
        public Color detectionTextColor = Color.white;
        public string skinPickerTitle = "Sticker Skin";
        public string skinPickerHint = "Sticker to apply later";
        public string skinPickerBackText = "Back to Deform";
        public string showcaseSidebarTitle = "Mouse Dried";
        public string showcaseSidebarEmptyText = "Long-press a person to grab Mouse Dried";
    }
}
