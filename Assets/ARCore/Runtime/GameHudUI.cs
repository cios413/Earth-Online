using System;
using UnityEngine;
using UnityEngine.UI;

namespace EarthOL.ARCore
{
    /// <summary>
    /// 战斗/自由模式 HUD 的「静态部分」—— 顶部按钮栏 + 检测状态 + Toast，用 uGUI 预制体承载。
    /// 动态部分（血条/人物框/投掷预览/飘字）仍由 IMGUI 代码绘制。
    /// 预制体：Assets/Resources/UIPrefabs/CombatHud.prefab 与 FreeHud.prefab（由独立菜单生成）。
    /// </summary>
    public sealed class GameHudUI : MonoBehaviour
    {
        public event Action BackClicked;
        public event Action RestartClicked;
        public event Action ProfileClicked;
        public event Action ScreenshotClicked;
        public event Action StickerClicked;
        public event Action ShowcaseClicked;

        [SerializeField] Canvas m_Canvas;
        [SerializeField] Button m_BackButton;
        [SerializeField] Button m_RestartButton;
        [SerializeField] Button m_ProfileButton;
        [SerializeField] Button m_ScreenshotButton;
        [SerializeField] Button m_StickerButton;
        [SerializeField] Button m_ShowcaseButton;
        [SerializeField] Image m_StickerImage;
        [SerializeField] Image m_ShowcaseImage;
        [SerializeField] Text m_DetectionStatus;
        [SerializeField] Text m_Toast;

        float m_ToastUntil;
        AppMode m_Mode = AppMode.Free;
        Color m_StickerRestColor = Color.white;
        Color m_ShowcaseRestColor = Color.white;

        [Header("按钮颜色（可在预制体 Inspector 中修改）")]
        [SerializeField] Color buttonNormalColor = new Color(.68f, .75f, .82f);
        [SerializeField] Color buttonTextColor = Color.white;
        [SerializeField] Color stickerActiveColor = new Color(.35f, .78f, .72f);
        [SerializeField] Color showcaseActiveColor = new Color(.36f, .62f, .80f);

        public bool IsBuilt => m_Canvas != null;

        /// <summary>构建视觉结构并回填序列化引用。编辑器生成预制体时调用。</summary>
        public void BuildUi()
        {
            m_Canvas = EarthOL.Account.AccountUIBuilder.CreateCanvas("GameHudCanvas", 150);
            m_Canvas.transform.SetParent(transform, false);
            var root = EarthOL.Account.AccountUIBuilder.CreateStretchedRoot(m_Canvas.transform, "Root");

            m_BackButton = MakeButton(root, "BackButton", "Back", 25, buttonNormalColor, buttonTextColor, EarthOL.Account.AccountUIBuilder.LoadUISprite("btn-back"));
            PlaceTopLeft((RectTransform)m_BackButton.transform, 21f, 21f, 220f, 65f);

            m_RestartButton = MakeButton(root, "RestartButton", "Re-select", 25, buttonNormalColor, buttonTextColor, null);
            PlaceTopCenter((RectTransform)m_RestartButton.transform, 21f, 176f, 65f);

            m_ProfileButton = MakeButton(root, "ProfileButton", string.Empty, 25, buttonNormalColor, buttonTextColor,
                EarthOL.Profile.ProfileArt.LoadSprite("UI/_profile/person_icon", () => EarthOL.Profile.ProfileArt.PersonIcon(128, new Color(.608f, .302f, 1f, 1f), Color.white)));
            PlaceTopRight((RectTransform)m_ProfileButton.transform, 21f, 21f, 96f, 96f);

            m_ScreenshotButton = MakeButton(root, "ScreenshotButton", string.Empty, 25, buttonNormalColor, buttonTextColor,
                EarthOL.Account.AccountUIBuilder.LoadUISprite("btn-shot"));
            PlaceTopRight((RectTransform)m_ScreenshotButton.transform, 21f, 134f, 96f, 96f);

            m_StickerButton = MakeButton(root, "StickerButton", "Sticker", 20, buttonNormalColor, buttonTextColor,
                EarthOL.Account.AccountUIBuilder.LoadUISprite("skin-btn"));
            m_StickerImage = m_StickerButton.GetComponent<Image>();
            PlaceTopRight((RectTransform)m_StickerButton.transform, 21f, 804f, 91f, 91f);

            m_ShowcaseButton = MakeButton(root, "ShowcaseButton", "", 20, buttonNormalColor, buttonTextColor,
                EarthOL.Account.AccountUIBuilder.LoadUISprite("65"));
            m_ShowcaseImage = m_ShowcaseButton.GetComponent<Image>();
            float showcaseH = 91f * 186f / 138f; // 65.png 138x186，宽度与皮肤按钮一致(91)，高度按比例
            PlaceTopRight((RectTransform)m_ShowcaseButton.transform, 21f, 1027f, 91f, showcaseH);
            var showcaseIcon = (RectTransform)m_ShowcaseButton.transform.Find("Icon");
            if (showcaseIcon != null) { showcaseIcon.offsetMin = Vector2.zero; showcaseIcon.offsetMax = Vector2.zero; }

            m_DetectionStatus = EarthOL.Account.AccountUIBuilder.CreateText(root, "DetectionStatus", string.Empty, 22, Color.white, TextAnchor.UpperLeft);
            PlaceTopLeft((RectTransform)m_DetectionStatus.transform, 21f, 100f, 1038f, 32f);
            m_DetectionStatus.gameObject.SetActive(false);

            m_Toast = EarthOL.Account.AccountUIBuilder.CreateText(root, "Toast", string.Empty, 28, Color.white, TextAnchor.MiddleCenter);
            PlaceTopCenter((RectTransform)m_Toast.transform, 421f, 600f, 64f);
            m_Toast.enabled = false;

            m_Canvas.gameObject.SetActive(true);
        }

        /// <summary>运行期绑定事件（预制体不序列化代码监听器）。</summary>
        public void Bind()
        {
            if (m_Canvas == null) BuildUi();
            EarthOL.Account.AccountUIBuilder.EnsureEventSystem();
            if (m_DetectionStatus != null) m_DetectionStatus.gameObject.SetActive(false);
            if (m_BackButton != null) m_BackButton.onClick.AddListener(() => BackClicked?.Invoke());
            if (m_RestartButton != null) m_RestartButton.onClick.AddListener(() => RestartClicked?.Invoke());
            if (m_ProfileButton != null) m_ProfileButton.onClick.AddListener(() => ProfileClicked?.Invoke());
            if (m_ScreenshotButton != null) m_ScreenshotButton.onClick.AddListener(() => ScreenshotClicked?.Invoke());
            if (m_StickerButton != null) m_StickerButton.onClick.AddListener(() => StickerClicked?.Invoke());
            if (m_ShowcaseButton != null) m_ShowcaseButton.onClick.AddListener(() => ShowcaseClicked?.Invoke());
            ApplyShowcaseButton65();
            // 记住预制体里手动设的颜色（例如透明），未激活时恢复它而非蓝灰
            if (m_StickerImage != null) m_StickerRestColor = m_StickerImage.color;
            if (m_ShowcaseImage != null) m_ShowcaseRestColor = m_ShowcaseImage.color;
        }

        /// <summary>老鼠干按钮运行时换成 65：宽度与皮肤按钮一致(91)，高度按 65 自身比例，去掉旧文字标签。</summary>
        void ApplyShowcaseButton65()
        {
            if (m_ShowcaseButton == null) return;
            var rect = (RectTransform)m_ShowcaseButton.transform;
            rect.sizeDelta = new Vector2(91f, 91f * 186f / 138f);
            var label = m_ShowcaseButton.transform.Find("Label");
            if (label != null) label.gameObject.SetActive(false);
            // 重新生成的预制体已有 Icon 就不重复；旧预制体用按钮背景图放 65
            if (m_ShowcaseButton.transform.Find("Icon") != null) return;
            if (m_ShowcaseImage != null)
            {
                var sprite = EarthOL.Account.AccountUIBuilder.LoadUISprite("65");
                if (sprite != null)
                {
                    m_ShowcaseImage.sprite = sprite;
                    m_ShowcaseImage.preserveAspect = true;
                    m_ShowcaseImage.color = Color.white;
                }
            }
        }

        public void Show()
        {
            if (m_Canvas == null) BuildUi();
            m_Canvas.gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (m_Canvas != null) m_Canvas.gameObject.SetActive(false);
        }

        public void SetMode(AppMode mode)
        {
            m_Mode = mode;
            if (m_StickerButton != null) m_StickerButton.gameObject.SetActive(mode == AppMode.Free);
            if (m_ShowcaseButton != null) m_ShowcaseButton.gameObject.SetActive(mode == AppMode.Free);
        }

        public void SetStickerActive(bool active) => Tint(m_StickerImage, active ? stickerActiveColor : m_StickerRestColor);

        public void SetShowcaseActive(bool active) => Tint(m_ShowcaseImage, active ? showcaseActiveColor : m_ShowcaseRestColor);

        void Tint(Image image, Color color)
        {
            if (image != null) image.color = color;
        }

        public void SetDetectionStatus(string text)
        {
            if (m_DetectionStatus != null)
            { m_DetectionStatus.text = string.Empty; m_DetectionStatus.gameObject.SetActive(false); }
        }

        public void ShowToast(string message)
        {
            if (m_Toast == null) return;
            m_Toast.text = message ?? string.Empty;
            m_Toast.enabled = true;
            m_ToastUntil = Time.unscaledTime + 1.2f;
        }

        /// <summary>屏幕点是否落在某个可点击的 HUD 按钮上（用于拦截 AR 世界输入）。</summary>
        public bool IsOverClickable(Vector2 screenPosition)
        {
            return IsButtonHit(m_BackButton, screenPosition) ||
                   IsButtonHit(m_RestartButton, screenPosition) ||
                   IsButtonHit(m_ProfileButton, screenPosition) ||
                   IsButtonHit(m_ScreenshotButton, screenPosition) ||
                   IsButtonHit(m_StickerButton, screenPosition) ||
                   IsButtonHit(m_ShowcaseButton, screenPosition);
        }

        static bool IsButtonHit(Button button, Vector2 screenPosition)
        {
            if (button == null || !button.gameObject.activeInHierarchy) return false;
            return RectTransformUtility.RectangleContainsScreenPoint((RectTransform)button.transform, screenPosition, null);
        }

        void Update()
        {
            if (m_Toast != null && m_Toast.enabled && Time.unscaledTime >= m_ToastUntil) m_Toast.enabled = false;
        }

        // ------------------------------------------------------------------
        // 构建辅助
        // ------------------------------------------------------------------
        static Button MakeButton(Transform parent, string name, string label, int fontSize, Color bg, Color fg, Sprite icon)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = bg;
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;

            if (icon != null)
            {
                var iconGo = new GameObject("Icon", typeof(RectTransform));
                iconGo.transform.SetParent(go.transform, false);
                var iconImage = iconGo.AddComponent<Image>();
                iconImage.sprite = icon;
                iconImage.preserveAspect = true;
                iconImage.color = Color.white;
                iconImage.raycastTarget = false;
                if (string.IsNullOrEmpty(label))
                {
                    Stretch(iconGo.transform, 8f);
                }
                else
                {
                    var ir = (RectTransform)iconGo.transform;
                    ir.anchorMin = new Vector2(0f, .5f);
                    ir.anchorMax = new Vector2(0f, .5f);
                    ir.pivot = new Vector2(0f, .5f);
                    ir.anchoredPosition = new Vector2(10f, 0f);
                    ir.sizeDelta = new Vector2(48f, 48f);
                }
            }

            if (!string.IsNullOrEmpty(label))
            {
                var labelGo = new GameObject("Label", typeof(RectTransform));
                labelGo.transform.SetParent(go.transform, false);
                var lr = (RectTransform)labelGo.transform;
                if (icon != null)
                {
                    lr.anchorMin = Vector2.zero;
                    lr.anchorMax = Vector2.one;
                    lr.offsetMin = new Vector2(64f, 0f);
                    lr.offsetMax = new Vector2(-8f, 0f);
                }
                else
                {
                    Stretch(labelGo.transform, 6f);
                }
                var text = labelGo.AddComponent<Text>();
                text.font = EarthOL.Account.AccountUIBuilder.DefaultFont;
                text.text = label;
                text.fontSize = fontSize;
                text.color = fg;
                text.alignment = TextAnchor.MiddleCenter;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.raycastTarget = false;
            }

            return button;
        }

        static void Stretch(Transform t, float inset)
        {
            var r = (RectTransform)t;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(inset, inset);
            r.offsetMax = new Vector2(-inset, -inset);
        }

        static void PlaceTopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        static void PlaceTopCenter(RectTransform rt, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, 1f);
            rt.pivot = new Vector2(.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        static void PlaceTopRight(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }
    }
}
