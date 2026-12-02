using System;
using EarthOL.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace EarthOL.ARCore
{
    /// <summary>
    /// 模式选择界面（战斗模式 / 自由模式）。原来是 IMGUI 每帧绘制，
    /// 现在改为 uGUI 预制体（Assets/Resources/UIPrefabs/ModeSelect.prefab），
    /// 可在 Hierarchy/Inspector 中手动编辑背景、标题、两张卡片与副标题。
    /// </summary>
    public sealed class ModeSelectUI : MonoBehaviour
    {
        public event Action CombatSelected;
        public event Action FreeSelected;
        public event Action ProfileClicked;

        [SerializeField] Canvas m_Canvas;
        [SerializeField] Text m_Title;
        [SerializeField] Image m_CombatIcon;
        [SerializeField] Image m_FreeIcon;
        [SerializeField] Button m_CombatButton;
        [SerializeField] Button m_FreeButton;
        [SerializeField] Text m_Subtitle;
        [SerializeField] Text m_Hint;
        [SerializeField] Button m_ProfileButton;

        public bool IsBuilt => m_Canvas != null;

        static readonly Color Lime = new Color(.714f, 1f, .235f, 1f);
        static readonly Color Cream = new Color(.984f, .961f, .910f, 1f);
        static readonly Color Card = new Color(.18f, .12f, .23f, .93f);

        /// <summary>构建视觉结构并回填序列化引用。编辑器生成预制体时调用。</summary>
        public void BuildUi()
        {
            m_Canvas = EarthOL.Account.AccountUIBuilder.CreateCanvas("ModeSelectCanvas", 100);
            m_Canvas.transform.SetParent(transform, false);
            var root = EarthOL.Account.AccountUIBuilder.CreateStretchedRoot(m_Canvas.transform, "Root");

            EarthOL.Account.AccountUIBuilder.CreateArtworkBackground(root, "Background", "mode-background");

            m_Title = EarthOL.Account.AccountUIBuilder.CreateText(root, "Title", "Earth Online", 70, Lime, TextAnchor.MiddleCenter);
            m_Title.fontStyle = FontStyle.Bold;
            EarthOL.Account.AccountUIBuilder.PlaceTopCenter((RectTransform)m_Title.transform, -480f, 1080f, 110f);

            const float cardWidth = 388f;
            const float cardHeight = 620f;
            const float gap = 38f;
            const float cardTop = 936f;
            const float half = gap * .5f + cardWidth * .5f;

            m_CombatButton = BuildCard(root, "CombatCard", "Combat", "icon-ship", out m_CombatIcon);
            EarthOL.Account.AccountUIBuilder.PlaceTopCenter((RectTransform)m_CombatButton.transform, -cardTop, cardWidth, cardHeight);
            ((RectTransform)m_CombatButton.transform).anchoredPosition = new Vector2(-half, -cardTop);

            m_FreeButton = BuildCard(root, "FreeCard", "Free", "icon-earth", out m_FreeIcon);
            EarthOL.Account.AccountUIBuilder.PlaceTopCenter((RectTransform)m_FreeButton.transform, -cardTop, cardWidth, cardHeight);
            ((RectTransform)m_FreeButton.transform).anchoredPosition = new Vector2(half, -cardTop);

            m_Subtitle = EarthOL.Account.AccountUIBuilder.CreateText(root, "Subtitle", "Choose a Mode", 40, Cream, TextAnchor.MiddleCenter);
            EarthOL.Account.AccountUIBuilder.PlaceTopCenter((RectTransform)m_Subtitle.transform, -1650f, 1080f, 70f);

            BuildProfileButton(root);

            // 预制体里保持可见，便于在 Prefab Mode 查看/编辑；运行期由 OnGUI 控制显隐。
            m_Canvas.gameObject.SetActive(true);
        }

        /// <summary>运行期绑定事件与输入系统（预制体不序列化代码监听器）。</summary>
        void BuildProfileButton(RectTransform root)
        {
            if (m_ProfileButton != null || root == null) return;
            var profileGo = new GameObject("ProfileButton", typeof(RectTransform));
            profileGo.transform.SetParent(root, false);
            var profileRect = (RectTransform)profileGo.transform;
            profileRect.anchorMin = new Vector2(1f, 1f);
            profileRect.anchorMax = new Vector2(1f, 1f);
            profileRect.pivot = new Vector2(1f, 1f);
            profileRect.anchoredPosition = new Vector2(-21f, -21f);
            profileRect.sizeDelta = new Vector2(96f, 96f);
            // 背景：与战斗/自由 HUD 顶部按钮同色
            var bgImage = profileGo.AddComponent<Image>();
            bgImage.color = new Color(.68f, .75f, .82f);
            var iconGo = new GameObject("Icon", typeof(RectTransform));
            iconGo.transform.SetParent(profileGo.transform, false);
            var iconImage = iconGo.AddComponent<Image>();
            var personSprite = EarthOL.Profile.ProfileArt.LoadSprite("UI/_profile/person_icon",
                () => EarthOL.Profile.ProfileArt.PersonIcon(128, new Color(.608f, .302f, 1f, 1f), Color.white));
            if (personSprite != null) { iconImage.sprite = personSprite; iconImage.preserveAspect = true; iconImage.color = Color.white; }
            else iconImage.color = new Color(1f, 1f, 1f, .2f);
            iconImage.raycastTarget = false;
            var iconRect = (RectTransform)iconGo.transform;
            iconRect.anchorMin = Vector2.zero;
            iconRect.anchorMax = Vector2.one;
            iconRect.offsetMin = new Vector2(10f, 10f);
            iconRect.offsetMax = new Vector2(-10f, -10f);
            m_ProfileButton = profileGo.AddComponent<Button>();
            m_ProfileButton.targetGraphic = bgImage;
            m_ProfileButton.transition = Selectable.Transition.None;
        }

        void BuildHint(RectTransform root)
        {
            if (m_Hint != null || root == null) return;
            m_Hint = root.Find("Hint")?.GetComponent<Text>();
            if (m_Hint != null) return;
            m_Hint = EarthOL.Account.AccountUIBuilder.CreateText(root, "Hint",
                LocalizationManager.T("Tap to select mode"), 34, Cream, TextAnchor.MiddleCenter);
            EarthOL.Account.AccountUIBuilder.PlaceTopCenter((RectTransform)m_Hint.transform, -1800f, 1080f, 70f);
        }

        public void Bind()
        {
            if (m_Canvas == null) BuildUi();
            var scaler = m_Canvas.GetComponent<CanvasScaler>();
            if (scaler != null) scaler.matchWidthOrHeight = 1f;
            EarthOL.Account.AccountUIBuilder.EnsureEventSystem();
            if (m_CombatButton != null) m_CombatButton.onClick.AddListener(() => CombatSelected?.Invoke());
            if (m_FreeButton != null) m_FreeButton.onClick.AddListener(() => FreeSelected?.Invoke());
            if (m_ProfileButton == null && m_Canvas != null) BuildProfileButton(m_Canvas.transform.Find("Root") as RectTransform);
            if (m_ProfileButton != null) m_ProfileButton.onClick.AddListener(() => ProfileClicked?.Invoke());
            if (m_Hint == null && m_Canvas != null) BuildHint(m_Canvas.transform.Find("Root") as RectTransform);
            Canvas.ForceUpdateCanvases();
            LayoutHint();
            UILocalizer.ApplyGlobal();
        }

        void OnEnable() => LocalizationManager.LanguageChanged += LayoutHint;
        void OnDisable() => LocalizationManager.LanguageChanged -= LayoutHint;

        void LayoutHint()
        {
            if (m_Hint == null || m_Canvas == null) return;
            var root = m_Canvas.transform.Find("Root") as RectTransform;
            if (root == null) return;
            var background = root.Find("Background")?.GetComponent<Image>();
            if (background != null)
                background.sprite = EarthOL.Account.AccountUIBuilder.LoadUISprite("mode-background") ?? EarthOL.Account.AccountUIBuilder.LoadUISprite("mode-bg");
            foreach (var text in root.GetComponentsInChildren<Text>(true))
                if (text != m_Hint && LocalizationManager.ToEnglish(text.text) == "Tap to select mode") text.gameObject.SetActive(false);
            float bottom = 0f;
            if (m_CombatButton != null) bottom = Mathf.Max(bottom, EarthOL.Account.AccountUIBuilder.BottomFromTop(root, m_CombatButton.transform));
            if (m_FreeButton != null) bottom = Mathf.Max(bottom, EarthOL.Account.AccountUIBuilder.BottomFromTop(root, m_FreeButton.transform));
            if (m_Subtitle != null) bottom = Mathf.Max(bottom, EarthOL.Account.AccountUIBuilder.BottomFromTop(root, m_Subtitle.transform));
            EarthOL.Account.AccountUIBuilder.FormatMessage(m_Hint, 34);
            EarthOL.Account.AccountUIBuilder.PlaceTopCenter(m_Hint.rectTransform, -(bottom + 64f), Mathf.Max(200f, root.rect.width - 120f), 90f);
            m_Hint.text = LocalizationManager.T("Tap to select mode");
        }

        public void Show(bool initializing)
        {
            if (m_Canvas == null) BuildUi();
            m_Canvas.gameObject.SetActive(true);
            LayoutHint();
            SetInitializing(initializing);
        }

        public void Hide()
        {
            if (m_Canvas != null) m_Canvas.gameObject.SetActive(false);
        }

        public void SetInitializing(bool initializing)
        {
            if (m_Subtitle != null) m_Subtitle.text = initializing ? LocalizationManager.T("Preparing camera and person detection...") : LocalizationManager.T("Choose a Mode");
            if (m_CombatButton != null) m_CombatButton.interactable = !initializing;
            if (m_FreeButton != null) m_FreeButton.interactable = !initializing;
        }

        Button BuildCard(RectTransform parent, string name, string label, string iconName, out Image iconImage)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = Card;
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;

            var iconGo = new GameObject("Icon", typeof(RectTransform));
            iconGo.transform.SetParent(go.transform, false);
            iconImage = iconGo.AddComponent<Image>();
            var sprite = EarthOL.Account.AccountUIBuilder.LoadUISprite(iconName);
            if (sprite != null) { iconImage.sprite = sprite; iconImage.preserveAspect = true; iconImage.color = Color.white; }
            else iconImage.color = new Color(1f, 1f, 1f, .2f);
            iconImage.raycastTarget = false;
            var iconRect = (RectTransform)iconImage.transform;
            iconRect.anchorMin = new Vector2(.5f, 1f);
            iconRect.anchorMax = new Vector2(.5f, 1f);
            iconRect.pivot = new Vector2(.5f, 1f);
            iconRect.anchoredPosition = new Vector2(0f, -24f);
            iconRect.sizeDelta = new Vector2(300f, 300f);

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            var labelRect = (RectTransform)labelGo.transform;
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(1f, 0f);
            labelRect.pivot = new Vector2(.5f, 0f);
            labelRect.offsetMin = new Vector2(8f, 40f);
            labelRect.offsetMax = new Vector2(-8f, 120f);
            var labelText = labelGo.AddComponent<Text>();
            labelText.font = EarthOL.Account.AccountUIBuilder.DefaultFont;
            labelText.text = label;
            labelText.fontSize = 40;
            labelText.fontStyle = FontStyle.Bold;
            labelText.color = Cream;
            labelText.alignment = TextAnchor.MiddleCenter;
            labelText.raycastTarget = false;

            return button;
        }
    }
}
