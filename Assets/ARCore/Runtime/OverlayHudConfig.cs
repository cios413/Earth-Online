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
        public string backButtonText = "返回选择";
        public string restartButtonText = "重新选择";
        public string stickerButtonText = "人物\n贴图";
        public string showcaseButtonText = "老鼠干";

        [Header("按钮高亮色")]
        public Color buttonNormalColor = new Color(.68f, .75f, .82f);
        public Color stickerActiveColor = new Color(.35f, .78f, .72f);
        public Color showcaseActiveColor = new Color(.36f, .62f, .80f);

        [Header("展示弹窗文案")]
        public string exitShowcaseText = "退出展示";
        public string replaceShowcaseText = "替换背包中的老鼠干";
        public string deleteShowcaseText = "删除该老鼠干";

        [Header("提示/面板")]
        public Color toastBackgroundColor = new Color(0f, 0f, 0f, .6f);
        public Color panelColor = new Color(.055f, .09f, .13f, .98f);
        public Color showcaseDimColor = new Color(.20f, .22f, .24f, .70f);
        public Color detectionTextColor = Color.white;
        public string skinPickerTitle = "贴图皮肤";
        public string skinPickerHint = "用于之后生成的贴图";
        public string skinPickerBackText = "返回形变";
        public string showcaseSidebarTitle = "老鼠干";
        public string showcaseSidebarEmptyText = "长按人物以抓取老鼠干";
    }
}
