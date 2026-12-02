using UnityEngine;

namespace EarthOL.Combat
{
    /// <summary>
    /// 战斗 HUD（血条 / 人物框 / 命中反馈 / 结算弹窗）的可编辑配置。
    /// 在 Project 窗口双击 Assets/Resources/Config/CombatHud.asset 即可在 Inspector 中修改，
    /// Play 立即生效且修改会被保存。
    /// </summary>
    [CreateAssetMenu(menuName = "EarthOL/战斗 HUD 配置", fileName = "CombatHud")]
    public sealed class CombatHudConfig : ScriptableObject
    {
        [Header("血条")]
        public Texture2D hpLabelArtwork;
        public Texture2D hpFrameArtwork;
        public Texture2D hpFillArtwork;
        public Color healthTextColor = Color.white;
        public Color healthFillFallbackColor = new Color(.906f, .216f, .369f, 1f);
        public Color healthFlashColor = new Color(1f, .88f, .05f, 1f);
        [Range(100f, 600f)] public float healthBarMinWidth = 140f;
        [Range(0.2f, 0.7f)] public float healthBarMaxWidthRatio = .40f;

        [Header("Person框与命中反馈")]
        public Color personBoxColor = new Color(.35f, .78f, .72f, .9f);
        [Range(1f, 8f)] public float personBoxThickness = 3f;
        public Color feedbackNormalColor = Color.white;
        public Color feedbackCriticalColor = new Color(1f, .45f, .18f);

        [Header("结算弹窗")]
        public Texture2D resultArtwork;
        public Texture2D youWinArtwork;
        public Color resultModalOverlayColor = new Color(0f, 0f, 0f, .82f);
        public Color resultTextColor = new Color(.984f, .961f, .910f, 1f);
        public Color resultButtonColor = new Color(.906f, .216f, .369f, 1f);
        public Color resultPhotoBgColor = new Color(.07f, .08f, .10f, 1f);
        public string resultButtonText = "Re-select";
    }
}
