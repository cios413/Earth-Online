using System.Collections.Generic;
using EarthOL.BodyThrow;
using EarthOL.Localization;
using EarthOL.Profile;
using UnityEngine;

namespace EarthOL.ARCore
{
    [DefaultExecutionOrder(10000)]
    public sealed class ARCoreModeOverlay : MonoBehaviour
    {
        public static ARCoreModeOverlay Instance { get; private set; }
        static readonly Rect[] s_NoRects = new Rect[0];
        static readonly Color s_FreeTransitionColor = new Color(182f / 255f, 1f, 60f / 255f, 1f);   // 荧光绿 #B6FF3C
        static readonly Color s_CombatTransitionColor = new Color(155f / 255f, 77f / 255f, 1f, 1f);  // 荧光紫 #9B4DFF

        ARCoreMainSceneBootstrap m_Bootstrap;
        Rect[] m_ButtonRects = s_NoRects;
        Rect m_ShowcaseExitRect;
        GameMode m_Mode = GameMode.Deform;
        bool m_StickerSkinPickerOpen;
        Vector2 m_SkinScroll;
        [SerializeField] Texture2D m_AvatarIcon;
        [SerializeField] Texture2D m_CameraIcon;
        [SerializeField] Texture2D m_BackIcon;
        [SerializeField] Texture2D m_SkinIcon;
        ModeSelectUI m_ModeSelect;
        GameHudUI m_Hud;
        ModeTransition m_Transition;
        SettlementUI m_Settlement;
        ShowcaseUI m_Showcase;
        AppMode? m_PendingMode;
        bool m_ReturnTransition;

        [Header("HUD · 顶部按钮文案与文字色")]
        [SerializeField] Color buttonTextColor = Color.white;
        [SerializeField] string backButtonText = "Back";
        [SerializeField] string restartButtonText = "Re-select";
        [SerializeField] string stickerButtonText = "Person\nSticker";
        [SerializeField] string showcaseButtonText = "Mouse Dried";

        [Header("HUD · 按钮高亮色")]
        [SerializeField] Color buttonNormalColor = new Color(.68f, .75f, .82f);
        [SerializeField] Color stickerActiveColor = new Color(.35f, .78f, .72f);
        [SerializeField] Color showcaseActiveColor = new Color(.36f, .62f, .80f);

        [Header("HUD · 展示弹窗文案")]
        [SerializeField] string exitShowcaseText = "Exit";
        [SerializeField] string replaceShowcaseText = "Replace Mouse Dried";
        [SerializeField] string deleteShowcaseText = "Delete Mouse Dried";

        [Header("HUD · 提示/面板")]
        [SerializeField] Color toastBackgroundColor = new Color(0f, 0f, 0f, .6f);
        [SerializeField] Color panelColor = new Color(.055f, .09f, .13f, .98f);
        [SerializeField] Color showcaseDimColor = new Color(.20f, .22f, .24f, .70f);
        [SerializeField] Color detectionTextColor = Color.white;
        [SerializeField] string skinPickerTitle = "Sticker Skin";
        [SerializeField] string skinPickerHint = "Sticker to apply later";
        [SerializeField] string skinPickerBackText = "Back to Deform";
        [SerializeField] string showcaseSidebarTitle = "Mouse Dried";
        [SerializeField] string showcaseSidebarEmptyText = "Long-press a person to grab Mouse Dried";
        bool m_ShowcaseSidebarOpen;
        Vector2 m_ShowcaseSidebarScroll;
        Texture2D m_ShowcaseSidebarBackground;
        Texture2D m_StickerSkinPanelBackground;
        bool m_SidebarDragging;
        int m_SidebarPointer;
        Vector2 m_SidebarLastGui;

        public bool IsStickerSkinPickerOpen => m_StickerSkinPickerOpen && m_Bootstrap != null &&
            m_Bootstrap.SessionActive && m_Bootstrap.SelectedAppMode == AppMode.Free &&
            m_Mode == GameMode.Sticker && !IsShowingShowcase;

        public Rect StickerSkinPanelRect
        {
            get
            {
                float scale = Mathf.Min(Screen.width / 1260f, Screen.height / 2732f);
                float pad = Mathf.Max(10f, 24f * scale);
                float side = Mathf.Max(68f, 106f * scale);
                float right = Mathf.Min(Screen.width - pad, Screen.safeArea.xMax - pad) - side - pad;
                float width = Mathf.Min(Mathf.Max(200f, Screen.width * .30f), right - pad);
                float height = Mathf.Min(Mathf.Max(500f, 1100f * scale), Screen.height * .90f);
                float top = Mathf.Clamp(Screen.height * .43f - side * 2f - pad,
                    Screen.height - Screen.safeArea.yMax + pad, Screen.height - height - pad);
                return new Rect(Mathf.Max(pad, right - width), top, width, height);
            }
        }

        public static GameMode CurrentMode => Instance != null ? Instance.m_Mode : GameMode.Deform;
        public static bool IsStickerMode => CurrentMode == GameMode.Sticker;
        public static bool IsShowcaseMode => CurrentMode == GameMode.Showcase;
        public static bool IsThrowMode => CurrentMode == GameMode.Throw;
        public static bool IsProjectilePickerOpen => Instance != null && Instance.m_Bootstrap != null &&
            Instance.m_Bootstrap.ThrowController != null && Instance.m_Bootstrap.ThrowController.IsPickerOpen;
        public static bool IsRadialHoldOpen => IsProjectilePickerOpen;
        public static bool WheelControlsPersonInput => Instance != null && Instance.m_Bootstrap != null &&
            Instance.m_Bootstrap.FreeWheel != null && Instance.m_Bootstrap.FreeWheel.ControlsPersonInput;
        public static bool WheelTapToThrowEnabled => Instance != null && Instance.m_Bootstrap != null &&
            Instance.m_Bootstrap.FreeWheel != null && Instance.m_Bootstrap.FreeWheel.TapToThrowEnabled;
        public static bool BlocksWorldInput => IsProjectilePickerOpen || Instance != null &&
            Instance.m_Bootstrap != null && (!Instance.m_Bootstrap.SessionActive ||
                Instance.m_Bootstrap.FreeWheel != null && Instance.m_Bootstrap.FreeWheel.OwnsPointer ||
                Instance.m_Bootstrap.CombatController != null && Instance.m_Bootstrap.CombatController.BlocksInput);
        public void BeginRadialSelection(Vector2 point) { }
        public void UpdateRadialSelection(Vector2 point) { }
        public void EndRadialSelection(bool canceled) { }

        public static bool IsPointOnOverlay(Vector2 screenPosition)
        {
            if (Instance == null) return false;
            if (BlocksWorldInput) return true;
            var guiPoint = new Vector2(screenPosition.x, Screen.height - screenPosition.y);
            if (Instance.m_Bootstrap != null && Instance.m_Bootstrap.FreeWheel != null &&
                Instance.m_Bootstrap.FreeWheel.BlocksPoint(guiPoint)) return true;
            return IsPointOnControls(screenPosition);
        }

        public static bool IsPointOnControls(Vector2 screenPosition)
        {
            if (Instance == null) return false;
            var guiPoint = new Vector2(screenPosition.x, Screen.height - screenPosition.y);
            if (Instance.m_Hud != null && Instance.m_Hud.IsOverClickable(screenPosition)) return true;
            if (Instance.IsStickerSkinPickerOpen && Instance.StickerSkinPanelRect.Contains(guiPoint)) return true;
            if (Instance.m_ShowcaseSidebarOpen && Instance.ShowcaseSidebarRect().Contains(guiPoint)) return true;
            foreach (var rect in Instance.m_ButtonRects) if (rect.Contains(guiPoint)) return true;
            if (Instance.m_Bootstrap != null && Instance.m_Bootstrap.CombatController != null &&
                Instance.m_Bootstrap.CombatController.IsPointOnControls(guiPoint)) return true;
            return false;
        }

        public static bool IsShowcaseExitPoint(Vector2 screenPosition)
        {
            if (Instance == null || !Instance.IsShowingShowcase) return false;
            var guiPoint = new Vector2(screenPosition.x, Screen.height - screenPosition.y);
            return Instance.m_ShowcaseExitRect.Contains(guiPoint);
        }

        public bool IsShowingShowcase => m_Bootstrap != null && m_Bootstrap.ShowcaseController != null &&
            m_Bootstrap.ShowcaseController.IsPresenting;

        public void Configure(ARCoreMainSceneBootstrap bootstrap)
        {
            Instance = this;
            m_Bootstrap = bootstrap;
            ApplyConfig(Resources.Load<OverlayHudConfig>("Config/OverlayHud"));
            m_ModeSelect = CreateModeSelect();
            m_Hud = CreateGameHud();
            m_Transition = gameObject.AddComponent<ModeTransition>();
            m_Settlement = CreateSettlement();
            m_Showcase = CreateShowcase();
        }

        ModeSelectUI CreateModeSelect()
        {
            var prefab = Resources.Load<GameObject>("UIPrefabs/ModeSelect");
            var ui = prefab != null
                ? Instantiate(prefab).GetComponent<ModeSelectUI>()
                : new GameObject("Mode Select UI").AddComponent<ModeSelectUI>();
            ui.Bind();
            ui.CombatSelected += () => EnterMode(AppMode.Combat);
            ui.FreeSelected += () => EnterMode(AppMode.Free);
            ui.ProfileClicked += OpenProfileCenter;
            return ui;
        }

        /// <summary>选择模式：后台先切到战斗/自由，模式选择继续显示作为遮罩，加载完成后转场盖过去。</summary>
        void EnterMode(AppMode mode)
        {
            if (m_Bootstrap == null || m_Bootstrap.SessionActive || m_PendingMode != null || m_ReturnTransition) return;
            m_PendingMode = mode;
            m_Bootstrap.EnterApp(mode);
        }

        void PlayCoverTransition(AppMode mode)
        {
            if (m_Transition == null || m_Transition.Playing) return;
            var color = mode == AppMode.Combat ? s_CombatTransitionColor : s_FreeTransitionColor;
            m_Transition.Play(color, () => { });
        }

        void UpdatePendingTransition()
        {
            if (m_PendingMode == null || m_Bootstrap == null) return;
            if (m_Bootstrap.IsInitializing || !m_Bootstrap.RuntimeReady) return;
            var mode = m_PendingMode.Value;
            m_PendingMode = null;
            PlayCoverTransition(mode);
        }

        /// <summary>从战斗/自由返回模式选择：先转场盖住 HUD，再切回模式选择。</summary>
        void ReturnWithTransition()
        {
            if (m_Bootstrap == null || m_PendingMode != null || m_ReturnTransition) return;
            if (m_Transition == null || m_Transition.Playing) return;
            m_ReturnTransition = true;
            var color = m_Bootstrap.SelectedAppMode == AppMode.Combat ? s_CombatTransitionColor : s_FreeTransitionColor;
            m_Transition.Play(color, () =>
            {
                m_ReturnTransition = false;
                m_Bootstrap.ReturnToSelection();
            });
        }

        GameHudUI CreateGameHud()
        {
            var prefab = Resources.Load<GameObject>("UIPrefabs/GameHud");
            var ui = prefab != null
                ? Instantiate(prefab).GetComponent<GameHudUI>()
                : new GameObject("Game HUD UI").AddComponent<GameHudUI>();
            ui.Bind();
            ui.BackClicked += () => { CloseStickerSkinPicker(); ReturnWithTransition(); };
            ui.RestartClicked += () => m_Bootstrap.RestartToSelection();
            ui.ProfileClicked += OpenProfileCenter;
            ui.ScreenshotClicked += CaptureGameScreenshot;
            ui.StickerClicked += ToggleStickerSkinPicker;
            ui.ShowcaseClicked += ToggleShowcaseSidebar;
            ui.Hide();
            return ui;
        }

        SettlementUI CreateSettlement()
        {
            var prefab = Resources.Load<GameObject>("UIPrefabs/Settlement");
            var ui = prefab != null
                ? Instantiate(prefab).GetComponent<SettlementUI>()
                : new GameObject("Settlement UI").AddComponent<SettlementUI>();
            ui.Bind();
            ui.RestartClicked += () =>
            {
                ui.Hide();
                m_Bootstrap?.CombatController?.RestartOrContinue();
            };
            ui.Hide();
            return ui;
        }

        public void WireSettlement()
        {
            if (m_Settlement != null && m_Bootstrap != null && m_Bootstrap.CombatController != null)
                m_Bootstrap.CombatController.ResultReady += m_Settlement.Show;
        }

        ShowcaseUI CreateShowcase()
        {
            var prefab = Resources.Load<GameObject>("UIPrefabs/Showcase");
            var ui = prefab != null
                ? Instantiate(prefab).GetComponent<ShowcaseUI>()
                : new GameObject("Showcase UI").AddComponent<ShowcaseUI>();
            ui.Bind();
            ui.ExitClicked += () => m_Bootstrap?.ShowcaseController?.ExitPresentation();
            ui.ReplaceClicked += () =>
            {
                m_Bootstrap?.ShowcaseController?.PromoteCurrentToLatest();
                ShowToast("Replaced Mouse Dried in backpack");
            };
            ui.DeleteClicked += () =>
            {
                m_Bootstrap?.ShowcaseController?.RemoveCurrentEntry();
                m_Bootstrap?.ShowcaseController?.ExitPresentation();
            };
            ui.Hide();
            return ui;
        }

        void ApplyConfig(OverlayHudConfig config)
        {
            if (config == null) return;
            m_AvatarIcon = config.avatarIcon;
            m_CameraIcon = config.cameraIcon;
            m_BackIcon = config.backIcon;
            m_SkinIcon = config.skinIcon;
            buttonTextColor = config.buttonTextColor;
            backButtonText = config.backButtonText;
            restartButtonText = config.restartButtonText;
            stickerButtonText = config.stickerButtonText;
            showcaseButtonText = config.showcaseButtonText;
            buttonNormalColor = config.buttonNormalColor;
            stickerActiveColor = config.stickerActiveColor;
            showcaseActiveColor = config.showcaseActiveColor;
            exitShowcaseText = config.exitShowcaseText;
            replaceShowcaseText = config.replaceShowcaseText;
            deleteShowcaseText = config.deleteShowcaseText;
            toastBackgroundColor = config.toastBackgroundColor;
            panelColor = config.panelColor;
            showcaseDimColor = config.showcaseDimColor;
            detectionTextColor = config.detectionTextColor;
            skinPickerTitle = config.skinPickerTitle;
            skinPickerHint = config.skinPickerHint;
            skinPickerBackText = config.skinPickerBackText;
            showcaseSidebarTitle = config.showcaseSidebarTitle;
            showcaseSidebarEmptyText = config.showcaseSidebarEmptyText;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public void SelectFeature(GameMode mode) => Apply(mode);

        public void ToggleStickerSkinPicker()
        {
            if (m_Bootstrap == null || !m_Bootstrap.SessionActive || m_Bootstrap.SelectedAppMode != AppMode.Free) return;
            bool open = !IsStickerSkinPickerOpen;
            if (open) m_ShowcaseSidebarOpen = false;
            Apply(GameMode.Sticker);
            m_StickerSkinPickerOpen = open;
            m_SkinScroll = Vector2.zero;
        }

        public bool SelectStickerSkin(string skinId)
        {
            if (!IsStickerSkinPickerOpen || !m_Bootstrap.CartoonCanvas.ApplySkinToSelected(skinId)) return false;
            CloseStickerSkinPicker();
            m_Bootstrap.ClickController.ResetInput();
            return true;
        }

        public void CloseStickerSkinPicker() => m_StickerSkinPickerOpen = false;

        void Apply(GameMode mode)
        {
            if (mode != GameMode.Sticker) CloseStickerSkinPicker();
            m_Mode = mode;
            m_Bootstrap?.SetMode(mode);
        }

        void Update()
        {
            if (m_Bootstrap != null) UpdatePendingTransition();
            if (m_Bootstrap == null || !m_Bootstrap.SessionActive) return;
            UpdateSidebarScroll();
#if ENABLE_INPUT_SYSTEM
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) Apply(GameMode.Deform);
                else if (keyboard.digit3Key.wasPressedThisFrame) Apply(GameMode.Showcase);
            }
#endif
        }

        void UpdateSidebarScroll()
        {
            bool skin = IsStickerSkinPickerOpen;
            bool showcase = m_ShowcaseSidebarOpen && !IsShowingShowcase;
            if (!skin && !showcase) { m_SidebarDragging = false; return; }
            Rect panel = skin ? StickerSkinPanelRect : ShowcaseSidebarRect();
            if (!BodyPointerFrame.TryRead(out var frame)) { m_SidebarDragging = false; return; }
            Vector2 gui = new Vector2(frame.position.x, Screen.height - frame.position.y);
            if (frame.down && panel.Contains(gui))
            {
                m_SidebarDragging = true;
                m_SidebarPointer = frame.id;
                m_SidebarLastGui = gui;
                return;
            }
            if (!m_SidebarDragging || frame.id != m_SidebarPointer) return;
            if (frame.canceled || frame.released) { m_SidebarDragging = false; return; }
            if (frame.held)
            {
                float dy = m_SidebarLastGui.y - gui.y;
                m_SidebarLastGui = gui;
                if (skin) m_SkinScroll.y += dy;
                else m_ShowcaseSidebarScroll.y += dy;
            }
        }

        void ToggleShowcaseSidebar()
        {
            m_ShowcaseSidebarOpen = !m_ShowcaseSidebarOpen;
            if (m_ShowcaseSidebarOpen)
            {
                CloseStickerSkinPicker();
                m_ShowcaseSidebarScroll = Vector2.zero;
            }
        }

        void ShowToast(string message) => m_Hud?.ShowToast(LocalizationManager.T(message));

        void OnGUI()
        {
            if (m_Bootstrap == null) return;
            if (EarthOL.Profile.GameScreenshotStore.HideUiForCapture) return;
            if (EarthOL.Account.AccountUIController.BlocksGameUi) return;
            if (EarthOL.Profile.ProfileCenterController.BlocksGameUi || EarthOL.Profile.ScreenshotPreviewController.BlocksGameUi) return;
            bool enterMask = m_PendingMode != null || (m_Transition != null && m_Transition.Playing && !m_ReturnTransition);
            if (enterMask)
            {
                m_ModeSelect?.Show(false);
                m_Hud?.Hide();
                return;
            }
            if (m_ReturnTransition)
            {
                m_ModeSelect?.Hide();
                m_Hud?.Show();
                return;
            }
            if (!m_Bootstrap.SessionActive)
            {
                m_ModeSelect?.Show(m_Bootstrap.IsInitializing);
                m_Hud?.Hide();
                return;
            }
            m_ModeSelect?.Hide();
            m_Hud?.Show();
            m_Hud?.SetMode(m_Bootstrap.SelectedAppMode);
            m_Hud?.SetStickerActive(m_Mode == GameMode.Sticker);
            m_Hud?.SetShowcaseActive(m_ShowcaseSidebarOpen);

            bool presenting = IsShowingShowcase;
            if (presenting) m_Showcase?.Show(); else m_Showcase?.Hide();
            if (!m_Bootstrap.SessionActive) return;
            if (presenting) DrawShowcaseModel();
            else UpdateDetectionStatus();

            // 结算（uGUI 覆盖层）显示时，隐藏 IMGUI 的转盘/锁定框/血条/投掷预览，避免它们盖在结算上面。
            bool settlementShowing = m_Bootstrap.CombatController != null && m_Bootstrap.CombatController.BlocksInput;
            if (!settlementShowing)
            {
                m_Bootstrap.FreeWheel.Draw();
                if (IsStickerSkinPickerOpen) DrawStickerSkinPicker();
                DrawShowcaseSidebar();
                m_Bootstrap.CombatController?.DrawOverlay(presenting);
            }
        }

        void DrawPresentingButtons(bool presenting)
        {
            m_ShowcaseExitRect = default;
            if (!presenting) { m_ButtonRects = s_NoRects; return; }

            float scale = Mathf.Min(Screen.width / 1260f, Screen.height / 2732f);
            float pad = Mathf.Max(10f, 24f * scale);
            float height = Mathf.Max(44f, 76f * scale);
            float width = Mathf.Max(100f, 176f * scale);
            Rect safe = Screen.safeArea;
            var style = new GUIStyle(GUI.skin.button) { fontSize = Mathf.Max(14, Mathf.RoundToInt(25f * scale)), wordWrap = true,
                font = Resources.Load<Font>("Fonts/JT171") };
            var rects = new List<Rect>(6);

            float replaceWidth = Mathf.Max(280f, 390f * scale);
            Rect preview = m_Bootstrap.ShowcaseController.PreviewRect;
            float exitY = preview.yMax + pad;
            float buttonsTotal = height * 3f + pad * 2f;
            float maxY = Screen.height - buttonsTotal - Mathf.Max(pad, safe.yMin + pad);
            if (exitY > maxY) exitY = Mathf.Max(preview.yMin + pad, maxY);
            m_ShowcaseExitRect = new Rect((Screen.width - width) * .5f, exitY, width, height);
            rects.Add(m_ShowcaseExitRect);
            if (GUI.Button(m_ShowcaseExitRect, exitShowcaseText, style)) m_Bootstrap.ShowcaseController.ExitPresentation();
            var replaceRect = new Rect((Screen.width - replaceWidth) * .5f, m_ShowcaseExitRect.yMax + pad * .5f, replaceWidth, height);
            rects.Add(replaceRect);
            if (GUI.Button(replaceRect, replaceShowcaseText, style))
            {
                m_Bootstrap.ShowcaseController.PromoteCurrentToLatest();
                ShowToast("Replaced Mouse Dried in backpack");
            }
            var deleteRect = new Rect((Screen.width - replaceWidth) * .5f, replaceRect.yMax + pad * .5f, replaceWidth, height);
            rects.Add(deleteRect);
            if (GUI.Button(deleteRect, deleteShowcaseText, style))
            {
                m_Bootstrap.ShowcaseController.RemoveCurrentEntry();
                m_Bootstrap.ShowcaseController.ExitPresentation();
            }
            m_ButtonRects = rects.ToArray();
        }

        void EnsureTopIcons()
        {
            if (m_AvatarIcon == null)
                m_AvatarIcon = EarthOL.Profile.ProfileArt.PersonIcon(128, new Color(0.608f, 0.302f, 1f, 1f), Color.white);
            if (m_CameraIcon == null) m_CameraIcon = Resources.Load<Texture2D>("UI/btn-shot");
            if (m_CameraIcon == null) m_CameraIcon = EarthOL.Profile.ProfileArt.CameraIcon(128, new Color(0.906f, 0.216f, 0.369f, 1f), Color.white);
            if (m_BackIcon == null) m_BackIcon = Resources.Load<Texture2D>("UI/btn-back");
        }

        void OpenProfileCenter()
        {
            var profile = m_Bootstrap != null ? m_Bootstrap.ProfileCenter : null;
            if (profile != null) profile.Show();
        }

        void CaptureGameScreenshot()
        {
            var store = m_Bootstrap != null ? m_Bootstrap.ScreenshotStore : null;
            if (store == null)
            {
                ShowToast("Screenshot failed");
                return;
            }
            store.Capture((ok, entry) => ShowToast(ok ? "Screenshot saved" : "Screenshot failed"));
        }

        void DrawStickerSkinPicker()
        {
            Rect panel = StickerSkinPanelRect;
            float gap = Mathf.Max(8f, panel.width * .045f);
            float header = Mathf.Max(32f, panel.height * .11f);
            Color previous = GUI.color;
            if (m_StickerSkinPanelBackground == null)
            {
                m_StickerSkinPanelBackground = Resources.Load<Texture2D>("UI/资源 53");
                if (m_StickerSkinPanelBackground == null)
                {
                    var sprite = Resources.Load<Sprite>("UI/资源 53");
                    if (sprite != null) m_StickerSkinPanelBackground = sprite.texture;
                }
            }
            if (m_StickerSkinPanelBackground != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(panel, m_StickerSkinPanelBackground, ScaleMode.StretchToFill);
            }
            else
            {
                GUI.color = panelColor;
                GUI.DrawTexture(panel, Texture2D.whiteTexture);
            }
            GUI.color = previous;
            var title = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(16, Mathf.RoundToInt(panel.width * .078f)),
                font = Resources.Load<Font>("Fonts/JT171"),
                alignment = TextAnchor.MiddleLeft, normal = { textColor = buttonTextColor } };
            GUI.Label(new Rect(panel.x + gap, panel.y + gap, panel.width * .65f, header), skinPickerTitle, title);
            if (GUI.Button(new Rect(panel.xMax - gap - header, panel.y + gap, header, header), "×"))
            { CloseStickerSkinPicker(); return; }
            var hint = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(12, Mathf.RoundToInt(panel.width * .052f)),
                font = Resources.Load<Font>("Fonts/JT171"),
                wordWrap = true, normal = { textColor = new Color(.71f, .83f, .89f) } };
            GUI.Label(new Rect(panel.x + gap, panel.y + header + gap, panel.width - gap * 2, header), skinPickerHint, hint);

            var catalog = m_Bootstrap.CartoonCanvas.SkinCatalog;
            var skins = catalog != null ? catalog.entries : null;
            Rect list = new Rect(panel.x + gap, panel.y + header * 2 + gap * 2,
                panel.width - gap * 2, panel.height - header * 3 - gap * 5);
            float rowHeight = Mathf.Max(72f, panel.width * .42f);
            int count = skins != null ? skins.Length : 0;
            m_SkinScroll = GUI.BeginScrollView(list, m_SkinScroll, new Rect(0, 0, list.width - 18f, count * (rowHeight + gap)));
            bool selected = false;
            for (int i = 0; i < count; i++)
            {
                var skin = skins[i];
                if (skin == null) continue;
                Rect row = new Rect(0, i * (rowHeight + gap), list.width - 18f, rowHeight);
                bool current = m_Bootstrap.CartoonCanvas.SelectedSkinId == skin.id;
                GUI.color = skin.Available ? current ? new Color(.16f, .50f, .46f) : new Color(.16f, .22f, .29f)
                    : new Color(.12f, .15f, .19f);
                GUI.DrawTexture(row, Texture2D.whiteTexture); GUI.color = previous;
                bool wasEnabled = GUI.enabled; GUI.enabled = wasEnabled && skin.Available;
                if (GUI.Button(row, GUIContent.none, GUIStyle.none)) selected = SelectStickerSkin(skin.id);
                GUI.enabled = wasEnabled;
                Rect icon = new Rect(row.x + gap, row.y + gap, row.height - gap * 2, row.height - gap * 2);
                if (skin.headArtwork != null)
                {
                    var sprite = skin.headArtwork; var uv = sprite.textureRect;
                    uv = new Rect(uv.x / sprite.texture.width, uv.y / sprite.texture.height,
                        uv.width / sprite.texture.width, uv.height / sprite.texture.height);
                    GUI.DrawTextureWithTexCoords(icon, sprite.texture, uv);
                }
                else GUI.Label(icon, "?", new GUIStyle(title) { alignment = TextAnchor.MiddleCenter });
                float textX = icon.xMax + gap;
                GUI.Label(new Rect(textX, row.y + gap, row.xMax - textX - gap, row.height * .48f), skin.displayName, title);
                GUI.Label(new Rect(textX, row.y + row.height * .52f, row.xMax - textX - gap, row.height * .40f),
                    !skin.Available ? "Coming Soon" : current ? "Selected" : "Select", hint);
            }
            GUI.EndScrollView();
            if (selected) return;

            // 底部：清空（恢复默认皮肤）+ 返回形变
            float bottomY = panel.yMax - header - gap;
            float bottomWidth = panel.width - gap * 2f;
            float halfWidth = (bottomWidth - gap) * .5f;
            if (GUI.Button(new Rect(panel.x + gap, bottomY, halfWidth, header), "Clear"))
            {
                m_Bootstrap.CartoonCanvas.ApplySkinToSelected(PersonStickerSkinCatalog.DefaultSkinId);
                m_Bootstrap.ClickController.ResetInput();
            }
            if (GUI.Button(new Rect(panel.x + gap + halfWidth + gap, bottomY, halfWidth, header), skinPickerBackText))
                Apply(GameMode.Deform);
        }

        void DrawShowcaseSidebar()
        {
            if (!m_ShowcaseSidebarOpen || m_Bootstrap == null || m_Bootstrap.ShowcaseController == null || IsShowingShowcase)
                return;
            var entries = m_Bootstrap.ShowcaseController.Entries;
            Rect panel = ShowcaseSidebarRect();
            Color previous = GUI.color;
            if (m_ShowcaseSidebarBackground == null)
            {
                m_ShowcaseSidebarBackground = Resources.Load<Texture2D>("UI/资源 52");
                if (m_ShowcaseSidebarBackground == null)
                {
                    var sprite = Resources.Load<Sprite>("UI/资源 52");
                    if (sprite != null) m_ShowcaseSidebarBackground = sprite.texture;
                }
            }
            if (m_ShowcaseSidebarBackground != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(panel, m_ShowcaseSidebarBackground, ScaleMode.StretchToFill);
            }
            else
            {
                GUI.color = panelColor;
                GUI.DrawTexture(panel, Texture2D.whiteTexture);
            }
            GUI.color = previous;
            float gap = Mathf.Max(8f, panel.width * .045f);
            float header = Mathf.Max(32f, panel.height * .11f);
            var title = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(16, Mathf.RoundToInt(panel.width * .078f)),
                font = Resources.Load<Font>("Fonts/JT171"),
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = Color.white }
            };
            GUI.Label(new Rect(panel.x + gap, panel.y + gap, panel.width * .65f, header), showcaseSidebarTitle, title);
            var arrowStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.Max(18, Mathf.RoundToInt(panel.width * .09f)),
                font = Resources.Load<Font>("Fonts/JT171"),
                alignment = TextAnchor.MiddleCenter
            };
            if (GUI.Button(new Rect(panel.xMax - gap - header, panel.y + gap, header, header), "»", arrowStyle))
            { m_ShowcaseSidebarOpen = false; return; }

            if (entries == null || entries.Count == 0)
            {
                var empty = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.Max(16, Mathf.RoundToInt(panel.width * .06f)),
                    font = Resources.Load<Font>("Fonts/JT171"),
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true,
                    normal = { textColor = Color.white }
                };
                GUI.Label(new Rect(panel.x + gap, panel.y + header + gap, panel.width - gap * 2f, panel.height - header - gap * 2f),
                    showcaseSidebarEmptyText, empty);
                return;
            }

            const int columns = 2;
            float cell = (panel.width - gap * 2f - gap) / columns;
            int rows = Mathf.CeilToInt(entries.Count / (float)columns);
            Rect list = new Rect(panel.x + gap, panel.y + header + gap, panel.width - gap * 2f, panel.height - header - gap * 2f);
            m_ShowcaseSidebarScroll = GUI.BeginScrollView(list, m_ShowcaseSidebarScroll,
                new Rect(0f, 0f, list.width - 18f, rows * (cell + gap)));
            int clicked = -1;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry == null) continue;
                int column = i % columns, row = i / columns;
                Rect cellRect = new Rect(column * (cell + gap), row * (cell + gap), cell, cell);
                GUI.color = new Color(.16f, .22f, .29f);
                GUI.DrawTexture(cellRect, Texture2D.whiteTexture);
                GUI.color = previous;
                if (entry.Preview != null) GUI.DrawTexture(cellRect, entry.Preview, ScaleMode.ScaleToFit, true);
                if (GUI.Button(cellRect, GUIContent.none, GUIStyle.none)) clicked = i;
            }
            GUI.EndScrollView();
            if (clicked >= 0 && clicked < entries.Count)
            {
                m_ShowcaseSidebarOpen = false;
                m_Bootstrap.ShowcaseController.BeginShowcase(entries[clicked]);
            }
        }

        Rect ShowcaseSidebarRect()
        {
            float scale = Mathf.Min(Screen.width / 1260f, Screen.height / 2732f);
            float pad = Mathf.Max(10f, 24f * scale);
            float side = Mathf.Max(68f, 106f * scale);
            float right = Mathf.Min(Screen.width - pad, Screen.safeArea.xMax - pad) - side - pad;
            float width = Mathf.Min(Mathf.Max(250f, Screen.width * .38f), right - pad);
            float height = Mathf.Min(Mathf.Max(500f, 1100f * scale), Screen.height * .90f);
            float top = Mathf.Clamp(Screen.height * .43f - side * 2f - pad,
                Screen.height - Screen.safeArea.yMax + pad, Screen.height - height - pad);
            return new Rect(Mathf.Max(pad, right - width), top, width, height);
        }

        void UpdateDetectionStatus()
        {
            var manager = m_Bootstrap != null ? m_Bootstrap.DetectionManager : null;
            if (manager == null) { m_Hud?.SetDetectionStatus(string.Empty); return; }
            string state = manager.State switch
            {
                PersonDetectionState.LoadingModel => LocalizationManager.T("Loading Model"),
                PersonDetectionState.WaitingForCamera => LocalizationManager.T("Waiting for Camera"),
                PersonDetectionState.SearchingForPeople => LocalizationManager.T("Searching for People"),
                PersonDetectionState.BuildingShowcase => LocalizationManager.T("Building Model"),
                PersonDetectionState.Error => manager.RecoveringFromRuntimeError ? LocalizationManager.T("Detection error, retrying") : LocalizationManager.T("Detection Error"),
                _ => LocalizationManager.T("Running")
            };
            string text = $"{state}   {LocalizationManager.T("Person")} {manager.TrackedPersonCount}   " +
                $"YOLO {manager.MeasuredDetectionFramesPerSecond:F1}/{manager.EffectiveDetectionFramesPerSecond:F1} Hz";
            m_Hud?.SetDetectionStatus(text);
        }

        void DrawShowcaseBackground()
        {
            Color previous = GUI.color;
            GUI.color = showcaseDimColor;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        void DrawShowcaseModel()
        {
            Texture preview = m_Bootstrap.ShowcaseController.PreviewTexture;
            if (preview == null) return;
            var rect = m_Bootstrap.ShowcaseController.PreviewRect;
            GUI.DrawTexture(rect, preview, ScaleMode.ScaleToFit, true);
        }
    }
}
