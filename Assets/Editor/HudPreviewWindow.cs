#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace EarthOL.EditorTools
{
    /// <summary>
    /// 战斗/自由模式 HUD 的样式预览窗口。
    /// 直接读取 Assets/Resources/Config/ 下的 CombatHud / OverlayHud 配置资产，
    /// 画一个「竖屏手机」示意界面，方便改完配置后快速看颜色/贴图/文案效果。
    /// 注意：这是样式示意（非 1:1 布局），实际游戏里血条/人物框会跟随识别到的人物移动。
    /// </summary>
    public sealed class HudPreviewWindow : EditorWindow
    {
        EarthOL.Combat.CombatHudConfig m_Combat;
        EarthOL.ARCore.OverlayHudConfig m_Overlay;

        Texture2D m_HpLabel, m_HpFrame, m_HpFill, m_ResultArt, m_YouWin;
        Texture2D m_BackIcon, m_CameraIcon, m_SkinIcon;
        Vector2 m_Scroll;

        [MenuItem("Tools/EarthOL/预览：战斗与自由 HUD", false, 44)]
        public static void Open()
        {
            var win = GetWindow<HudPreviewWindow>("HUD 预览（战斗/自由）");
            win.minSize = new Vector2(460f, 620f);
            win.Show();
        }

        void OnEnable() => Reload();

        void Reload()
        {
            m_Combat = AssetDatabase.LoadAssetAtPath<EarthOL.Combat.CombatHudConfig>("Assets/Resources/Config/CombatHud.asset");
            if (m_Combat == null) m_Combat = ScriptableObject.CreateInstance<EarthOL.Combat.CombatHudConfig>();

            m_Overlay = AssetDatabase.LoadAssetAtPath<EarthOL.ARCore.OverlayHudConfig>("Assets/Resources/Config/OverlayHud.asset");
            if (m_Overlay == null) m_Overlay = ScriptableObject.CreateInstance<EarthOL.ARCore.OverlayHudConfig>();

            m_HpLabel = m_Combat.hpLabelArtwork != null ? m_Combat.hpLabelArtwork : Resources.Load<Texture2D>("UI/hp-label");
            m_HpFrame = m_Combat.hpFrameArtwork != null ? m_Combat.hpFrameArtwork : Resources.Load<Texture2D>("UI/hp-frame");
            m_HpFill = m_Combat.hpFillArtwork != null ? m_Combat.hpFillArtwork : Resources.Load<Texture2D>("UI/hp-fill");
            m_ResultArt = m_Combat.resultArtwork != null ? m_Combat.resultArtwork : Resources.Load<Texture2D>("UI/07-result");
            m_YouWin = m_Combat.youWinArtwork != null ? m_Combat.youWinArtwork : Resources.Load<Texture2D>("UI/youwin");
            m_BackIcon = m_Overlay.backIcon != null ? m_Overlay.backIcon : Resources.Load<Texture2D>("UI/btn-back");
            m_CameraIcon = m_Overlay.cameraIcon != null ? m_Overlay.cameraIcon : Resources.Load<Texture2D>("UI/btn-shot");
            m_SkinIcon = m_Overlay.skinIcon != null ? m_Overlay.skinIcon : Resources.Load<Texture2D>("UI/skin-btn");
        }

        void OnGUI()
        {
            if (m_Combat == null || m_Overlay == null) Reload();

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("战斗/自由 HUD 样式预览", EditorStyles.boldLabel);
            if (GUILayout.Button("重新读取配置", GUILayout.Width(120f))) Reload();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.HelpBox(
                "这是「样式示意」，不是 1:1 布局。改完 Assets/Resources/Config/ 下的 CombatHud / OverlayHud 后，点右上角「重新读取配置」刷新。",
                MessageType.Info);

            float canvasW = position.width - 20f;
            float canvasH = canvasW * (2340f / 1080f);

            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);
            DrawScreen("战斗 HUD（顶部按钮 / 血条 / Person框）", canvasW, canvasH, DrawHud);
            EditorGUILayout.Space();
            DrawScreen("结算弹窗", canvasW, canvasH, DrawResult);
            EditorGUILayout.EndScrollView();
        }

        void DrawScreen(string label, float w, float h, System.Action<float, float> draw)
        {
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
            GUILayout.Space(4f);
            var rect = GUILayoutUtility.GetRect(w, h);
            GUI.color = new Color(.078f, .063f, .106f, 1f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.BeginGroup(rect);
            draw(w, h);
            GUI.EndGroup();
        }

        // ------------------------------------------------------------------
        // 战斗 HUD 示意
        // ------------------------------------------------------------------
        void DrawHud(float w, float h)
        {
            float s = Mathf.Max(22f, w * 0.075f);
            float pad = 10f;
            float top = 6f;

            // 顶部按钮行（示意 DrawSharedControls）
            DrawTopButton(new Rect(pad, top, w * 0.34f, s), m_BackIcon, m_Overlay.backButtonText);
            DrawTopButton(new Rect(w * 0.37f, top, w * 0.26f, s), null, m_Overlay.restartButtonText);

            float icon = s;
            DrawIconButton(new Rect(w - icon - pad, top, icon, icon), m_CameraIcon);          // 截图
            DrawIconButton(new Rect(w - icon - pad, top + icon + 4f, icon, icon), null);       // 个人中心
            DrawIconButton(new Rect(w - icon - pad, top + icon * 2f + 8f, icon, icon), m_SkinIcon); // 贴图

            // 检测状态文字
            var status = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(11, Mathf.RoundToInt(w * 0.022f)),
                normal = { textColor = m_Overlay.detectionTextColor }
            };
            GUI.Label(new Rect(pad, top + s * 4f, w - pad * 2f, 26f), "Searching for People   Person 1   YOLO 5.0/5.0 Hz", status);

            // 血条（示意 DrawHealth）
            DrawHealthBar(w, h);

            // 人物框（示意 DrawPersonBox）
            var box = new Rect(w * .5f - w * .16f, h * .36f, w * .32f, h * .22f);
            DrawOutline(box, m_Combat.personBoxThickness, m_Combat.personBoxColor);
        }

        void DrawTopButton(Rect r, Texture2D icon, string label)
        {
            GUI.color = m_Overlay.buttonNormalColor;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
            float iconSide = r.height * .72f;
            if (icon != null)
                GUI.DrawTexture(new Rect(r.x + 4f, r.y + (r.height - iconSide) * .5f, iconSide, iconSide), icon, ScaleMode.ScaleToFit, true);
            var st = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleLeft,
                fontSize = Mathf.Max(11, Mathf.RoundToInt(r.height * .32f)),
                normal = { textColor = m_Overlay.buttonTextColor }
            };
            GUI.Label(new Rect(r.x + iconSide + 8f, r.y, r.width - iconSide - 8f, r.height), label, st);
        }

        void DrawIconButton(Rect r, Texture2D icon)
        {
            GUI.color = m_Overlay.buttonNormalColor;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (icon != null) GUI.DrawTexture(r, icon, ScaleMode.ScaleToFit, true);
        }

        void DrawHealthBar(float w, float h)
        {
            float barW = Mathf.Clamp(w * 0.42f, m_Combat.healthBarMinWidth * (w / 1080f), w * m_Combat.healthBarMaxWidthRatio);
            float labelW = 46f * (w / 1080f);
            float x = w * .5f - (barW + labelW + 8f) * .5f;
            float y = h * 0.16f;

            var labelRect = new Rect(x, y, labelW, 22f);
            var frameRect = new Rect(x + labelW + 8f, y, barW, 22f);
            if (m_HpLabel != null) GUI.DrawTexture(labelRect, m_HpLabel, ScaleMode.ScaleToFit, true);
            if (m_HpFrame != null) GUI.DrawTexture(frameRect, m_HpFrame, ScaleMode.StretchToFill, true);
            else { GUI.color = m_Combat.healthTextColor; GUI.DrawTexture(frameRect, Texture2D.whiteTexture); GUI.color = Color.white; }

            var fillRect = new Rect(frameRect.x + 5f, frameRect.y + 5f, (frameRect.width - 10f) * 0.62f, frameRect.height - 10f);
            if (m_HpFill != null) GUI.DrawTexture(fillRect, m_HpFill, ScaleMode.StretchToFill, true);
            else { GUI.color = m_Combat.healthFillFallbackColor; GUI.DrawTexture(fillRect, Texture2D.whiteTexture); GUI.color = Color.white; }

            var st = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(11, Mathf.RoundToInt(w * 0.022f)),
                normal = { textColor = m_Combat.healthTextColor }
            };
            GUI.Label(new Rect(x, y + 24f, barW + labelW + 8f, 24f), "Person 1  62/100", st);
        }

        void DrawOutline(Rect rect, float thickness, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), Texture2D.whiteTexture);
            GUI.color = prev;
        }

        // ------------------------------------------------------------------
        // 结算弹窗示意
        // ------------------------------------------------------------------
        void DrawResult(float w, float h)
        {
            Color prev = GUI.color;
            GUI.color = m_Combat.resultModalOverlayColor;
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
            GUI.color = prev;

            if (m_ResultArt != null) GUI.DrawTexture(new Rect(0f, 0f, w, h), m_ResultArt, ScaleMode.ScaleAndCrop, true);
            if (m_YouWin != null)
                GUI.DrawTexture(new Rect(w * .5f - w * .22f, h * .10f, w * .44f, h * .06f), m_YouWin, ScaleMode.ScaleToFit, true);

            var st = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Max(13, Mathf.RoundToInt(w * .035f)),
                wordWrap = true,
                normal = { textColor = m_Combat.resultTextColor }
            };
            GUI.Label(new Rect(w * .08f, h * .26f, w * .84f, h * .18f), "Person 1 · 战斗结算\n攻击 12 次  最高连击 5", st);

            // 截图占位（用 resultPhotoBgColor）
            GUI.color = m_Combat.resultPhotoBgColor;
            GUI.DrawTexture(new Rect(w * .12f, h * .48f, w * .76f, h * .20f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float bh = Mathf.Clamp(h * .045f, 44f, 90f);
            GUI.backgroundColor = m_Combat.resultButtonColor;
            GUI.Button(new Rect(w * .10f, h - bh - 40f, w * .80f, bh), m_Combat.resultButtonText);
            GUI.backgroundColor = Color.white;
        }
    }
}
#endif
