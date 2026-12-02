using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EarthOL.Profile
{
    /// <summary>
    /// 个人中心页面：头像 + 账号昵称 + 截图展示栏 + 战斗强度设置 + 退出登录。
    /// 复用现有账号系统读取昵称，复用战斗系统写入血量档位，不复刻任何用户身份逻辑。
    /// UI 结构现在由可编辑预制体（Assets/Resources/UIPrefabs/ProfileCenter.prefab）承载，
    /// 本控制器通过序列化字段引用控件；仅保留运行期数据刷新与事件绑定。
    /// </summary>
    public sealed class ProfileCenterController : MonoBehaviour
    {
        public static ProfileCenterController Instance { get; private set; }
        public static bool BlocksGameUi => Instance != null && Instance.Canvas != null && Instance.Canvas.gameObject.activeSelf;

        static readonly Color Bg = new Color(0.078f, 0.063f, 0.106f, 1f); // #14101B
        static readonly Color Rose = new Color(0.906f, 0.216f, 0.369f, 1f); // #E7375E
        static readonly Color Purple = new Color(0.608f, 0.302f, 1f, 1f); // #9B4DFF
        static readonly Color Lime = new Color(0.714f, 1f, 0.235f, 1f); // #B6FF3C
        static readonly Color Cream = new Color(0.984f, 0.961f, 0.910f, 1f); // #FBF5E8
        static readonly Color DarkText = new Color(0.11f, 0.09f, 0.15f, 1f);
        static readonly Color Quit = new Color(.34f, .16f, .25f, 1f);

        EarthOL.Account.PlayerDataService m_Data;
        EarthOL.Account.AuthenticationManager m_Auth;
        EarthOL.Combat.PersonCombatController m_Combat;
        GameScreenshotStore m_Store;
        ScreenshotPreviewController m_Preview;

        [SerializeField] Canvas m_Canvas;
        [SerializeField] Text m_Nickname;
        [SerializeField] ScrollRect m_GalleryScroll;
        [SerializeField] RectTransform m_GalleryViewport;
        [SerializeField] RectTransform m_GalleryContent;
        [SerializeField] Text m_GalleryHint;
        [SerializeField] Button m_CloseButton;
        [SerializeField] Button m_QuitButton;
        [SerializeField] Button m_LogoutButton;
        [SerializeField] List<Image> m_IntensityImages = new List<Image>();
        [SerializeField] List<Text> m_IntensityLabels = new List<Text>();
        [SerializeField] List<Button> m_IntensityButtons = new List<Button>();
        [SerializeField] Button m_VibrationButton;
        [SerializeField] Text m_VibrationLabel;
        [SerializeField] Button m_LanguageButton;
        [SerializeField] Text m_LanguageLabel;

        float m_CanvasHeight = 2340f;
        readonly List<ScreenshotEntry> m_ShownEntries = new List<ScreenshotEntry>();
        readonly List<Texture2D> m_ThumbTextures = new List<Texture2D>();

        public Canvas Canvas => m_Canvas;

        void Awake() { Instance = this; }
        void OnDestroy()
        {
            if (m_Preview != null) m_Preview.Changed -= RebuildGallery;
            if (Instance == this) Instance = null;
        }

        public void Configure(EarthOL.Account.PlayerDataService data, EarthOL.Account.AuthenticationManager auth,
            EarthOL.Combat.PersonCombatController combat, GameScreenshotStore store, ScreenshotPreviewController preview)
        {
            m_Data = data;
            m_Auth = auth;
            m_Combat = combat;
            m_Store = store;
            m_Preview = preview;
            if (m_Preview != null) m_Preview.Changed += RebuildGallery;
        }

        /// <summary>构建视觉结构并回填序列化引用。编辑器生成预制体时以固定设计分辨率（1080×2340）构建。</summary>
        public void BuildUi()
        {
            m_Canvas = EarthOL.Account.AccountUIBuilder.CreateCanvas("ProfileCenterCanvas", 300);
            m_Canvas.transform.SetParent(transform, false);
            var scaler = m_Canvas.GetComponent<CanvasScaler>();
            if (scaler != null) scaler.matchWidthOrHeight = 0f; // 以宽度为基准，避免高屏整体放大
            m_CanvasHeight = Application.isPlaying
                ? 1080f * Screen.height / Mathf.Max(1f, Screen.width)
                : 2340f;
            var root = EarthOL.Account.AccountUIBuilder.CreateStretchedRoot(m_Canvas.transform, "Root");
            EarthOL.Account.AccountUIBuilder.CreateBackground(root, "Background", Bg);

            float safeTop = Application.isPlaying
                ? Mathf.Clamp((Screen.height - Screen.safeArea.yMax) / (float)Mathf.Max(1, Screen.height) * m_CanvasHeight, 0f, 160f)
                : 0f;
            float topPad = 48f + safeTop;

            // 头像：导入的图片圆形裁切 + 玫红描边。
            float avatarSize = 1080f * .29f;
            var avatar = new GameObject("Avatar", typeof(RectTransform));
            avatar.transform.SetParent(root, false);
            var avatarRect = (RectTransform)avatar.transform;
            PlaceTopLeft(avatarRect, 48f, topPad, avatarSize, avatarSize);
            BuildAvatar(avatar.transform);

            m_Nickname = EarthOL.Account.AccountUIBuilder.CreateText(root, "Nickname", "Player", 52, Cream, TextAnchor.MiddleLeft);
            var nickRect = (RectTransform)m_Nickname.transform;
            PlaceTopLeft(nickRect, 48f + avatarSize + 36f, topPad, 1080f - (48f + avatarSize + 36f) - 120f, avatarSize);
            m_Nickname.fontStyle = FontStyle.Bold;
            m_Nickname.horizontalOverflow = HorizontalWrapMode.Overflow;

            m_CloseButton = MakeButton(root, "CloseButton", "×", 44, Purple);
            PlaceTopLeft((RectTransform)m_CloseButton.transform, 1080f - 48f - 76f, topPad, 76f, 76f);

            float galleryTop = Mathf.Max(m_CanvasHeight * .21f, topPad + avatarSize + 28f);
            BuildGallery(root, galleryTop);
            float intensityTop = galleryTop + m_CanvasHeight * .226f + 36f;
            BuildIntensity(root, intensityTop);
            BuildVibration(root, intensityTop + 238f + 24f); // 震动开关放在战斗强度下方
            BuildLanguage(root, intensityTop + 238f + 24f + 120f + 24f); // 语言切换
            BuildLogout(root);

            // 预制体里保持可见，便于在 Prefab Mode 查看/编辑；运行期由 Bind() 收尾时隐藏。
            m_Canvas.gameObject.SetActive(true);
        }

        /// <summary>运行期绑定事件（预制体不序列化代码监听器）。</summary>
        public void Bind()
        {
            if (m_Canvas == null) BuildUi();
            if (m_CloseButton != null) m_CloseButton.onClick.AddListener(Hide);
            if (m_QuitButton != null) m_QuitButton.onClick.AddListener(() => Application.Quit());
            if (m_LogoutButton != null) m_LogoutButton.onClick.AddListener(OnLogout);
            for (int i = 0; i < m_IntensityButtons.Count; i++)
            {
                int tier = m_IntensityButtons.Count - 1 - i; // 强=2, 中=1, 弱=0
                var button = m_IntensityButtons[i];
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => ApplyIntensity(tier));
            }
            // 旧预制体里没有震动按钮时，运行时兜底补一个；新预制体已内置，直接接线。
            if (m_VibrationButton == null) BuildVibrationFallback();
            if (m_VibrationButton != null) m_VibrationButton.onClick.AddListener(ToggleVibration);
            if (m_LanguageButton == null) BuildLanguageFallback();
            if (m_LanguageButton != null) m_LanguageButton.onClick.AddListener(ToggleLanguage);

            if (m_Canvas != null) m_Canvas.gameObject.SetActive(false);
        }

        void BuildAvatar(Transform parent)
        {
            var maskGo = new GameObject("AvatarMask", typeof(RectTransform));
            maskGo.transform.SetParent(parent, false);
            var maskRect = (RectTransform)maskGo.transform;
            maskRect.anchorMin = Vector2.zero;
            maskRect.anchorMax = Vector2.one;
            maskRect.offsetMin = Vector2.zero;
            maskRect.offsetMax = Vector2.zero;
            var maskImage = maskGo.AddComponent<Image>();
            maskImage.sprite = ProfileArt.LoadSprite("UI/_profile/avatar_mask",
                () => ProfileArt.Circle(256, Color.white, Color.white, 0f));
            var mask = maskGo.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            var photoGo = new GameObject("AvatarPhoto", typeof(RectTransform));
            photoGo.transform.SetParent(maskGo.transform, false);
            var photoRect = (RectTransform)photoGo.transform;
            photoRect.anchorMin = Vector2.zero;
            photoRect.anchorMax = Vector2.one;
            photoRect.offsetMin = Vector2.zero;
            photoRect.offsetMax = Vector2.zero;
            var photo = photoGo.AddComponent<Image>();
            var avatarSprite = ProfileArt.LoadSprite("Profile/avatar");
            if (avatarSprite != null)
            {
                photo.sprite = avatarSprite;
                photo.preserveAspect = true;
                photo.color = Color.white;
            }
            else
            {
                photo.color = new Color(.28f, .25f, .34f, 1f);
            }
            photo.raycastTarget = false;

            var ringGo = new GameObject("AvatarRing", typeof(RectTransform));
            ringGo.transform.SetParent(parent, false);
            var ringRect = (RectTransform)ringGo.transform;
            ringRect.anchorMin = Vector2.zero;
            ringRect.anchorMax = Vector2.one;
            ringRect.offsetMin = Vector2.zero;
            ringRect.offsetMax = Vector2.zero;
            var ringImage = ringGo.AddComponent<Image>();
            ringImage.sprite = ProfileArt.LoadSprite("UI/_profile/avatar_ring",
                () => ProfileArt.Circle(256, new Color(0f, 0f, 0f, 0f), Rose, 16f));
            ringImage.preserveAspect = true;
            ringImage.raycastTarget = false;
        }

        void BuildGallery(RectTransform root, float top)
        {
            float x = 1080f * .043f;
            float width = 1080f * .92f;
            float height = m_CanvasHeight * .226f;

            var gallery = new GameObject("Gallery", typeof(RectTransform));
            gallery.transform.SetParent(root, false);
            var galleryRect = (RectTransform)gallery.transform;
            PlaceTopLeft(galleryRect, x, top, width, height);
            var galleryImage = gallery.AddComponent<Image>();
            galleryImage.sprite = ProfileArt.LoadSprite("UI/_profile/gallery_bg",
                () => ProfileArt.RoundedRect(Mathf.RoundToInt(width), Mathf.RoundToInt(height), 48f, Cream));

            var book = new GameObject("BookIcon", typeof(RectTransform));
            book.transform.SetParent(root, false);
            var bookRect = (RectTransform)book.transform;
            PlaceTopLeft(bookRect, x - 22f, top - 34f, 116f, 116f);
            var bookImage = book.AddComponent<Image>();
            bookImage.sprite = ProfileArt.LoadSprite("UI/_profile/book_icon",
                () => ProfileArt.BookIcon(128, Purple));
            bookImage.preserveAspect = true;
            bookImage.raycastTarget = false;

            var viewport = new GameObject("Viewport", typeof(RectTransform));
            viewport.transform.SetParent(gallery.transform, false);
            m_GalleryViewport = (RectTransform)viewport.transform;
            m_GalleryViewport.anchorMin = Vector2.zero;
            m_GalleryViewport.anchorMax = Vector2.one;
            m_GalleryViewport.offsetMin = new Vector2(34f, 30f);
            m_GalleryViewport.offsetMax = new Vector2(-34f, -30f);
            viewport.AddComponent<RectMask2D>();
            var viewportImage = viewport.AddComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0f);
            viewportImage.raycastTarget = true;

            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(viewport.transform, false);
            m_GalleryContent = (RectTransform)content.transform;
            m_GalleryContent.anchorMin = new Vector2(0f, .5f);
            m_GalleryContent.anchorMax = new Vector2(0f, .5f);
            m_GalleryContent.pivot = new Vector2(0f, .5f);
            m_GalleryContent.anchoredPosition = Vector2.zero;
            m_GalleryContent.sizeDelta = new Vector2(0f, 0f);

            m_GalleryScroll = gallery.AddComponent<ScrollRect>();
            m_GalleryScroll.content = m_GalleryContent;
            m_GalleryScroll.viewport = m_GalleryViewport;
            m_GalleryScroll.horizontal = true;
            m_GalleryScroll.vertical = false;
            m_GalleryScroll.movementType = ScrollRect.MovementType.Elastic;
            m_GalleryScroll.elasticity = .1f;
            m_GalleryScroll.inertia = true;
            m_GalleryScroll.decelerationRate = .12f;
            m_GalleryScroll.scrollSensitivity = 1f;

            m_GalleryHint = EarthOL.Account.AccountUIBuilder.CreateText(viewport.transform, "Hint",
                "No screenshots yet\nTap the camera button to capture", 28, new Color(.38f, .34f, .28f, 1f), TextAnchor.MiddleCenter);
            var hintRect = (RectTransform)m_GalleryHint.transform;
            hintRect.anchorMin = Vector2.zero;
            hintRect.anchorMax = Vector2.one;
            hintRect.offsetMin = Vector2.zero;
            hintRect.offsetMax = Vector2.zero;
        }

        void BuildIntensity(RectTransform root, float top)
        {
            float x = 48f;
            float width = 1080f - 96f;
            float height = 238f;

            var block = new GameObject("Intensity", typeof(RectTransform));
            block.transform.SetParent(root, false);
            var blockRect = (RectTransform)block.transform;
            PlaceTopLeft(blockRect, x, top, width, height);
            var blockImage = block.AddComponent<Image>();
            blockImage.sprite = ProfileArt.LoadSprite("UI/_profile/intensity_bg",
                () => ProfileArt.RoundedTopRect(Mathf.RoundToInt(width), Mathf.RoundToInt(height), 64f, Lime));
            blockImage.raycastTarget = false;

            var title = EarthOL.Account.AccountUIBuilder.CreateText(block.transform, "Title", "Combat Intensity", 42, DarkText, TextAnchor.MiddleCenter);
            var titleRect = (RectTransform)title.transform;
            PlaceTopLeft(titleRect, 0f, 22f, width, 62f);
            title.fontStyle = FontStyle.Bold;
            var tierSprite = ProfileArt.LoadSprite("UI/settings-tier");
            if (tierSprite != null)
            {
                title.gameObject.SetActive(false);
                var titleArt = new GameObject("TierTitleArtwork", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                titleArt.transform.SetParent(block.transform, false);
                var titleImage = titleArt.GetComponent<Image>();
                titleImage.sprite = tierSprite;
                titleImage.preserveAspect = true;
                titleImage.raycastTarget = false;
                PlaceTopLeft((RectTransform)titleArt.transform, 24f, 14f, 300f, 66f);
            }

            string[] labels = { "Strong", "Medium", "Weak" };
            float buttonWidth = 250f;
            float totalWidth = buttonWidth * 3f + 24f * 2f;
            float startX = (width - totalWidth) * .5f;
            for (int i = 0; i < 3; i++)
            {
                var button = MakeButton(block.transform, "Tier" + labels[i], labels[i], 44, Cream);
                PlaceTopLeft((RectTransform)button.transform, startX + i * (buttonWidth + 24f), 112f, buttonWidth, 92f);
                var image = button.GetComponent<Image>();
                var label = button.GetComponentInChildren<Text>();
                label.color = DarkText;
                m_IntensityImages.Add(image);
                m_IntensityLabels.Add(label);
                m_IntensityButtons.Add(button);
            }
        }

        void BuildVibration(RectTransform root, float top)
        {
            m_VibrationButton = MakeButton(root, "Vibration", "Vibration: On", 42, Purple);
            PlaceTopLeft((RectTransform)m_VibrationButton.transform, 48f, top, 1080f - 96f, 120f);
            m_VibrationLabel = m_VibrationButton.GetComponentInChildren<Text>();
        }

        /// <summary>旧预制体没有震动按钮时的运行时兜底：按「战斗强度」块实际位置动态补一个。</summary>
        void BuildVibrationFallback()
        {
            if (m_Canvas == null) return;
            var root = m_Canvas.transform.Find("Root");
            if (root == null) return;

            var intensityBlock = root.Find("Intensity") as RectTransform;
            float vibrationTop;
            if (intensityBlock != null)
                vibrationTop = -intensityBlock.anchoredPosition.y + intensityBlock.sizeDelta.y + 24f;
            else
                vibrationTop = (Mathf.Max(2340f * .21f, 48f + 1080f * .29f + 28f) + 2340f * .226f + 36f) + 238f + 24f;

            BuildVibration((RectTransform)root, vibrationTop);
        }

        /// <summary>旧预制体没有语言按钮时的运行时兜底：放在震动开关下面。</summary>
        void BuildLanguageFallback()
        {
            if (m_Canvas == null) return;
            var root = m_Canvas.transform.Find("Root");
            if (root == null) return;

            float languageTop;
            if (m_VibrationButton != null)
            {
                var vr = (RectTransform)m_VibrationButton.transform;
                languageTop = -vr.anchoredPosition.y + vr.sizeDelta.y + 24f;
            }
            else
            {
                var intensityBlock = root.Find("Intensity") as RectTransform;
                float vibrationTop = intensityBlock != null
                    ? -intensityBlock.anchoredPosition.y + intensityBlock.sizeDelta.y + 24f
                    : (Mathf.Max(2340f * .21f, 48f + 1080f * .29f + 28f) + 2340f * .226f + 36f) + 238f + 24f;
                languageTop = vibrationTop + 120f + 24f;
            }
            BuildLanguage((RectTransform)root, languageTop);
        }

        void BuildLogout(RectTransform root)
        {
            float safeBottom = Application.isPlaying
                ? Mathf.Clamp(Screen.safeArea.yMin / (float)Mathf.Max(1, Screen.height) * m_CanvasHeight, 0f, 160f)
                : 0f;
            float bottom = 40f + safeBottom;
            float height = 126f;
            float quitY = m_CanvasHeight - bottom - height;
            m_QuitButton = BuildBottomAction(root, "Quit", "Exit Game", Quit, quitY);
            m_LogoutButton = BuildBottomAction(root, "Logout", "Log Out", Rose, quitY - 16f - height);
        }

        Button BuildBottomAction(RectTransform root, string name, string label, Color color, float y)
        {
            float width = 1080f - 96f;
            float height = 126f;
            var block = new GameObject(name, typeof(RectTransform));
            block.transform.SetParent(root, false);
            var blockRect = (RectTransform)block.transform;
            PlaceTopLeft(blockRect, 48f, y, width, height);
            var blockImage = block.AddComponent<Image>();
            string artPath = name == "Logout" ? "UI/_profile/logout_bg" : "UI/_profile/quit_bg";
            blockImage.sprite = ProfileArt.LoadSprite(artPath,
                () => ProfileArt.RoundedRect(Mathf.RoundToInt(width), Mathf.RoundToInt(height), 40f, color));
            blockImage.raycastTarget = true;
            var button = block.AddComponent<Button>();
            button.targetGraphic = blockImage;

            if (name == "Logout")
            {
                var icon = new GameObject("PowerIcon", typeof(RectTransform));
                icon.transform.SetParent(block.transform, false);
                var iconRect = (RectTransform)icon.transform;
                iconRect.anchorMin = new Vector2(0f, .5f);
                iconRect.anchorMax = new Vector2(0f, .5f);
                iconRect.pivot = new Vector2(0f, .5f);
                iconRect.anchoredPosition = new Vector2(width * .28f, 0f);
                iconRect.sizeDelta = new Vector2(62f, 62f);
                var iconImage = icon.AddComponent<Image>();
                iconImage.sprite = ProfileArt.LoadSprite("UI/_profile/power_icon",
                    () => ProfileArt.PowerIcon(128, Color.white));
                iconImage.preserveAspect = true;
                iconImage.raycastTarget = false;
            }

            var labelText = EarthOL.Account.AccountUIBuilder.CreateText(block.transform, name + "Label", label, 42, Color.white, TextAnchor.MiddleCenter);
            var labelRect = (RectTransform)labelText.transform;
            labelRect.anchorMin = new Vector2(0f, .5f);
            labelRect.anchorMax = new Vector2(0f, .5f);
            labelRect.pivot = new Vector2(0f, .5f);
            labelRect.anchoredPosition = new Vector2(name == "Logout" ? width * .36f : 0f, 0f);
            labelRect.sizeDelta = new Vector2(name == "Logout" ? width * .45f : width, 70f);
            labelText.fontStyle = FontStyle.Bold;
            labelText.alignment = TextAnchor.MiddleCenter;

            return button;
        }

        public void Show()
        {
            if (m_Canvas == null) BuildUi();
            Refresh();
            m_Canvas.gameObject.SetActive(true);
            UpdateInputBlock();
        }

        public void Hide()
        {
            if (m_Canvas != null) m_Canvas.gameObject.SetActive(false);
            UpdateInputBlock();
        }

        void Refresh()
        {
            string nickname = "Player";
            if (m_Data != null && m_Data.HasData && !string.IsNullOrEmpty(m_Data.DisplayName)) nickname = m_Data.DisplayName;
            else if (m_Auth != null && !string.IsNullOrEmpty(m_Auth.LastUsername)) nickname = m_Auth.LastUsername;
            m_Nickname.text = nickname;
            RebuildGallery();
            RefreshIntensity();
            RefreshVibration();
            RefreshLanguage();
        }

        void RebuildGallery()
        {
            foreach (var child in new List<Transform>(GetChildren(m_GalleryContent))) Destroy(child.gameObject);
            foreach (var texture in m_ThumbTextures) if (texture != null) Destroy(texture);
            m_ThumbTextures.Clear();
            m_ShownEntries.Clear();

            if (m_Store != null && m_Store.Entries != null)
                foreach (var entry in m_Store.Entries)
                    if (entry != null) m_ShownEntries.Add(entry);

            m_GalleryHint.gameObject.SetActive(m_ShownEntries.Count == 0);
            float gap = 20f;
            float viewportHeight = m_GalleryViewport != null && m_GalleryViewport.rect.height > 1f
                ? m_GalleryViewport.rect.height : 420f;
            float viewportWidth = m_GalleryViewport != null && m_GalleryViewport.rect.width > 1f
                ? m_GalleryViewport.rect.width : 925f;

            // 先按真实照片比例算出每个格子的宽度与总宽
            float[] widths = new float[m_ShownEntries.Count];
            float contentWidth = 0f;
            for (int i = 0; i < m_ShownEntries.Count; i++)
            {
                var texture = m_Store != null ? m_Store.LoadThumbnail(m_ShownEntries[i]) : null;
                m_ThumbTextures.Add(texture);
                float aspect = (texture != null && texture.height > 0) ? (float)texture.width / texture.height : 1f;
                float w = Mathf.Clamp(viewportHeight * aspect, 90f, viewportHeight * 2.2f);
                widths[i] = w;
                contentWidth += w;
            }
            if (m_ShownEntries.Count > 1) contentWidth += gap * (m_ShownEntries.Count - 1);
            m_GalleryContent.sizeDelta = new Vector2(Mathf.Max(viewportWidth, contentWidth), 0f);

            float x = 0f;
            for (int i = 0; i < m_ShownEntries.Count; i++)
            {
                var entry = m_ShownEntries[i];
                var cellGo = new GameObject("Thumb", typeof(RectTransform));
                cellGo.transform.SetParent(m_GalleryContent, false);
                var cellRect = (RectTransform)cellGo.transform;
                cellRect.anchorMin = new Vector2(0f, .5f);
                cellRect.anchorMax = new Vector2(0f, .5f);
                cellRect.pivot = new Vector2(0f, .5f);
                float w = widths[i];
                cellRect.anchoredPosition = new Vector2(x, 0f);
                cellRect.sizeDelta = new Vector2(w, viewportHeight);
                x += w + gap;

                var cellImage = cellGo.AddComponent<Image>();
                cellImage.color = new Color(.90f, .86f, .78f, 1f);
                var cellButton = cellGo.AddComponent<Button>();
                cellButton.targetGraphic = cellImage;

                var texture = m_ThumbTextures[i];
                if (texture != null)
                {
                    cellImage.sprite = ProfileArt.ToSprite(texture);
                    cellImage.preserveAspect = true;
                }
                int captured = i;
                cellButton.onClick.AddListener(() => OpenPreview(captured));
            }
        }

        void RefreshIntensity()
        {
            int tier = m_Combat != null ? m_Combat.HealthTier : 1;
            int selected = tier == 2 ? 0 : tier == 0 ? 2 : 1;
            for (int i = 0; i < m_IntensityImages.Count; i++)
            {
                bool isSelected = i == selected;
                m_IntensityImages[i].color = isSelected ? Cream : new Color(0f, 0f, 0f, 0f);
                m_IntensityLabels[i].color = DarkText;
            }
        }

        void ApplyIntensity(int tier)
        {
            if (m_Combat != null) m_Combat.SetHealthTier(tier);
            RefreshIntensity();
        }

        void ToggleVibration()
        {
            VibrationFeedback.Enabled = !VibrationFeedback.Enabled;
            RefreshVibration();
        }

        void RefreshVibration()
        {
            if (m_VibrationLabel != null)
                m_VibrationLabel.text = "Vibration: " + (VibrationFeedback.Enabled ? "On" : "Off");
        }

        void BuildLanguage(RectTransform root, float top)
        {
            m_LanguageButton = MakeButton(root, "Language", "Language: English", 42, Purple);
            PlaceTopLeft((RectTransform)m_LanguageButton.transform, 48f, top, 1080f - 96f, 120f);
            m_LanguageLabel = m_LanguageButton.GetComponentInChildren<Text>();
        }

        void ToggleLanguage()
        {
            EarthOL.Localization.LocalizationManager.Toggle();
            RefreshLanguage();
        }

        void RefreshLanguage()
        {
            if (m_LanguageLabel != null)
                m_LanguageLabel.text = EarthOL.Localization.LocalizationManager.IsChinese
                    ? "语言：中文" : "Language: English";
        }

        void OpenPreview(int index)
        {
            if (m_ShownEntries.Count == 0 || m_Preview == null) return;
            m_Preview.Show(m_ShownEntries, index);
        }

        void OnLogout()
        {
            Hide();
            var ui = EarthOL.Account.AccountUIController.Instance;
            if (ui != null) ui.Logout();
            else if (m_Auth != null) m_Auth.SignOut();
        }

        public static void UpdateInputBlock()
        {
            BodyThrow.BodyPointerFrame.InputBlocked = BlocksGameUi || ScreenshotPreviewController.BlocksGameUi;
        }

        static List<Transform> GetChildren(Transform parent)
        {
            var list = new List<Transform>();
            foreach (Transform child in parent) list.Add(child);
            return list;
        }

        static Button MakeButton(Transform parent, string name, string label, int fontSize, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = color;
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = color;
            colors.highlightedColor = color * .9f;
            colors.pressedColor = color * .72f;
            colors.disabledColor = new Color(color.r, color.g, color.b, .45f);
            colors.fadeDuration = .08f;
            button.colors = colors;

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            var labelRect = (RectTransform)labelGo.transform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            var text = labelGo.AddComponent<Text>();
            text.font = EarthOL.Account.AccountUIBuilder.DefaultFont;
            text.text = label;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            return button;
        }

        static void PlaceTopLeft(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
