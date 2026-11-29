using System.Collections.Generic;
using EarthOL.BodyThrow;
using EarthOL.Profile;
using UnityEngine;

namespace EarthOL.ARCore
{
    [DefaultExecutionOrder(10000)]
    public sealed class ARCoreModeOverlay : MonoBehaviour
    {
        public static ARCoreModeOverlay Instance { get; private set; }
        static readonly Rect[] s_NoRects = new Rect[0];

        ARCoreMainSceneBootstrap m_Bootstrap;
        Rect[] m_ButtonRects = s_NoRects;
        Rect m_ShowcaseExitRect;
        GameMode m_Mode = GameMode.Deform;
        bool m_StickerSkinPickerOpen;
        Vector2 m_SkinScroll;
        Texture2D m_AvatarIcon, m_CameraIcon;
        string m_Toast;
        float m_ToastUntil;
        bool m_ShowcaseSidebarOpen;
        Vector2 m_ShowcaseSidebarScroll;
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
                float height = Mathf.Min(Mathf.Max(440f, 800f * scale), Screen.height * .80f);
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

        void ShowToast(string message)
        {
            m_Toast = message;
            m_ToastUntil = Time.unscaledTime + 1.2f;
        }

        void OnGUI()
        {
            if (m_Bootstrap == null) return;
            if (EarthOL.Profile.GameScreenshotStore.HideUiForCapture) return;
            if (EarthOL.Account.AccountUIController.BlocksGameUi) return;
            if (EarthOL.Profile.ProfileCenterController.BlocksGameUi || EarthOL.Profile.ScreenshotPreviewController.BlocksGameUi) return;
            if (!m_Bootstrap.SessionActive) { DrawEntry(); return; }
            bool presenting = IsShowingShowcase;
            if (presenting) DrawShowcaseBackground();
            DrawSharedControls(presenting);
            if (!m_Bootstrap.SessionActive) return;
            if (presenting) DrawShowcaseModel();
            else DrawDetectionStatus();
            m_Bootstrap.FreeWheel.Draw();
            if (IsStickerSkinPickerOpen) DrawStickerSkinPicker();
            DrawShowcaseSidebar();
            m_Bootstrap.CombatController?.DrawOverlay(presenting);
            DrawToast();
        }

        void DrawSharedControls(bool presenting)
        {
            float scale = Mathf.Min(Screen.width / 1260f, Screen.height / 2732f);
            float pad = Mathf.Max(10f, 24f * scale);
            float height = Mathf.Max(44f, 76f * scale);
            float width = Mathf.Max(100f, 176f * scale);
            Rect safe = Screen.safeArea;
            float top = Mathf.Max(pad, Screen.height - safe.yMax + pad);
            var style = new GUIStyle(GUI.skin.button) { fontSize = Mathf.Max(14, Mathf.RoundToInt(25f * scale)), wordWrap = true };
            var rects = new List<Rect>(6);

            var back = new Rect(Mathf.Max(pad, safe.xMin + pad), top, width, height);
            rects.Add(back);
            if (GUI.Button(back, "返回选择", style)) { CloseStickerSkinPicker(); m_Bootstrap.ReturnToSelection(); m_ButtonRects = s_NoRects; return; }

            var detection = new Rect((Screen.width - width) * .5f, top, width, height);
            rects.Add(detection);
            if (GUI.Button(detection, "重新选择", style)) m_Bootstrap.RestartToSelection();

            float iconSide = Mathf.Max(78f, 112f * scale);
            float iconX = Mathf.Min(Screen.width - pad, safe.xMax - pad) - iconSide;
            var profileBtn = new Rect(iconX, top, iconSide, iconSide);
            var shotBtn = new Rect(iconX, profileBtn.yMax + Mathf.Max(14f, 20f * scale), iconSide, iconSide);
            rects.Add(profileBtn); rects.Add(shotBtn);
            EnsureTopIcons();
            if (GUI.Button(profileBtn, GUIContent.none, GUIStyle.none)) OpenProfileCenter();
            GUI.DrawTexture(profileBtn, m_AvatarIcon, ScaleMode.ScaleToFit, true);
            if (GUI.Button(shotBtn, GUIContent.none, GUIStyle.none)) CaptureGameScreenshot();
            GUI.DrawTexture(shotBtn, m_CameraIcon, ScaleMode.ScaleToFit, true);

            float side = Mathf.Max(68f, 106f * scale);
            float x = Mathf.Min(Screen.width - pad, safe.xMax - pad) - side;
            if (m_Bootstrap.SelectedAppMode == AppMode.Free)
            {
                var sticker = new Rect(x, Screen.height * .43f - side * 2f - pad, side, side);
                rects.Add(sticker);
                Color stickerOld = GUI.backgroundColor;
                GUI.backgroundColor = m_Mode == GameMode.Sticker ? new Color(.35f, .78f, .72f) : new Color(.68f, .75f, .82f);
                if (GUI.Button(sticker, "人物\n贴图", style))
                    ToggleStickerSkinPicker();
                GUI.backgroundColor = stickerOld;
            }
            var showcase = new Rect(x, Screen.height * .43f + pad, side, side);
            rects.Add(showcase);
            Color old = GUI.backgroundColor;
            GUI.backgroundColor = m_ShowcaseSidebarOpen ? new Color(.36f, .62f, .80f) : new Color(.68f, .75f, .82f);
            if (GUI.Button(showcase, "老鼠干", style)) ToggleShowcaseSidebar();
            GUI.backgroundColor = old;
            m_ShowcaseExitRect = default;
            if (presenting)
            {
                float replaceWidth = Mathf.Max(280f, 390f * scale);
                Rect preview = m_Bootstrap.ShowcaseController.PreviewRect;
                float exitY = preview.yMax + pad;
                float buttonsTotal = height * 3f + pad * 2f;
                float maxY = Screen.height - buttonsTotal - Mathf.Max(pad, safe.yMin + pad);
                if (exitY > maxY) exitY = Mathf.Max(preview.yMin + pad, maxY);
                m_ShowcaseExitRect = new Rect((Screen.width - width) * .5f, exitY, width, height);
                rects.Add(m_ShowcaseExitRect);
                if (GUI.Button(m_ShowcaseExitRect, "退出展示", style)) m_Bootstrap.ShowcaseController.ExitPresentation();
                var replaceRect = new Rect((Screen.width - replaceWidth) * .5f, m_ShowcaseExitRect.yMax + pad * .5f, replaceWidth, height);
                rects.Add(replaceRect);
                if (GUI.Button(replaceRect, "替换背包中的老鼠干", style))
                {
                    m_Bootstrap.ShowcaseController.PromoteCurrentToLatest();
                    ShowToast("已替换背包中的老鼠干");
                }
                var deleteRect = new Rect((Screen.width - replaceWidth) * .5f, replaceRect.yMax + pad * .5f, replaceWidth, height);
                rects.Add(deleteRect);
                if (GUI.Button(deleteRect, "删除该老鼠干", style))
                {
                    m_Bootstrap.ShowcaseController.RemoveCurrentEntry();
                    m_Bootstrap.ShowcaseController.ExitPresentation();
                }
            }
            m_ButtonRects = rects.ToArray();
        }

        void EnsureTopIcons()
        {
            if (m_AvatarIcon == null)
                m_AvatarIcon = EarthOL.Profile.ProfileArt.PersonIcon(128, new Color(0.608f, 0.302f, 1f, 1f), Color.white);
            if (m_CameraIcon == null)
                m_CameraIcon = EarthOL.Profile.ProfileArt.CameraIcon(128, new Color(0.906f, 0.216f, 0.369f, 1f), Color.white);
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
                m_Toast = "截图失败";
                m_ToastUntil = Time.unscaledTime + 1.2f;
                return;
            }
            store.Capture((ok, entry) =>
            {
                m_Toast = ok ? "截图已保存" : "截图失败";
                m_ToastUntil = Time.unscaledTime + 1.2f;
            });
        }

        void DrawToast()
        {
            if (string.IsNullOrEmpty(m_Toast)) return;
            if (Time.unscaledTime >= m_ToastUntil) { m_Toast = null; return; }
            float scale = Mathf.Min(Screen.width / 1260f, Screen.height / 2732f);
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(16, Mathf.RoundToInt(28f * scale)),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };
            float width = Mathf.Min(Screen.width * .8f, 600f);
            float height = 64f;
            var rect = new Rect((Screen.width - width) * .5f, Screen.height * .18f, width, height);
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, .6f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
            GUI.Label(rect, m_Toast, style);
        }

        void DrawStickerSkinPicker()
        {
            Rect panel = StickerSkinPanelRect;
            float gap = Mathf.Max(8f, panel.width * .045f);
            float header = Mathf.Max(32f, panel.height * .11f);
            Color previous = GUI.color;
            GUI.color = new Color(.055f, .09f, .13f, .98f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = previous;
            var title = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(16, Mathf.RoundToInt(panel.width * .078f)),
                alignment = TextAnchor.MiddleLeft, normal = { textColor = Color.white } };
            GUI.Label(new Rect(panel.x + gap, panel.y + gap, panel.width * .65f, header), "贴图皮肤", title);
            if (GUI.Button(new Rect(panel.xMax - gap - header, panel.y + gap, header, header), "×"))
            { CloseStickerSkinPicker(); return; }
            var hint = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(12, Mathf.RoundToInt(panel.width * .052f)),
                wordWrap = true, normal = { textColor = new Color(.71f, .83f, .89f) } };
            GUI.Label(new Rect(panel.x + gap, panel.y + header + gap, panel.width - gap * 2, header), "用于之后生成的贴图", hint);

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
                    !skin.Available ? "敬请期待" : current ? "已选择" : "选择", hint);
            }
            GUI.EndScrollView();
            if (selected) return;
            if (GUI.Button(new Rect(panel.x + gap, panel.yMax - header - gap, panel.width - gap * 2, header), "返回形变"))
                Apply(GameMode.Deform);
        }

        void DrawShowcaseSidebar()
        {
            if (!m_ShowcaseSidebarOpen || m_Bootstrap == null || m_Bootstrap.ShowcaseController == null || IsShowingShowcase)
                return;
            var entries = m_Bootstrap.ShowcaseController.Entries;
            Rect panel = ShowcaseSidebarRect();
            Color previous = GUI.color;
            GUI.color = new Color(.055f, .09f, .13f, .98f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = previous;
            float gap = Mathf.Max(8f, panel.width * .045f);
            float header = Mathf.Max(32f, panel.height * .11f);
            var title = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(16, Mathf.RoundToInt(panel.width * .078f)),
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = Color.white }
            };
            GUI.Label(new Rect(panel.x + gap, panel.y + gap, panel.width * .65f, header), "老鼠干", title);
            if (GUI.Button(new Rect(panel.xMax - gap - header, panel.y + gap, header, header), "×"))
            { m_ShowcaseSidebarOpen = false; return; }

            if (entries == null || entries.Count == 0)
            {
                var empty = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.Max(16, Mathf.RoundToInt(panel.width * .06f)),
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true,
                    normal = { textColor = Color.white }
                };
                GUI.Label(new Rect(panel.x + gap, panel.y + header + gap, panel.width - gap * 2f, panel.height - header - gap * 2f),
                    "长按人物以抓取老鼠干", empty);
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
            float height = Mathf.Min(Mathf.Max(440f, 800f * scale), Screen.height * .80f);
            float top = Mathf.Clamp(Screen.height * .43f - side * 2f - pad,
                Screen.height - Screen.safeArea.yMax + pad, Screen.height - height - pad);
            return new Rect(Mathf.Max(pad, right - width), top, width, height);
        }

        void DrawEntry()
        {
            m_ButtonRects = s_NoRects;
            Color previous = GUI.color;
            GUI.color = new Color(.06f, .09f, .14f, 1f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previous;
            float width = Mathf.Min(Screen.width * .80f, 700f);
            float x = (Screen.width - width) * .5f;
            float height = Mathf.Clamp(Screen.height * .085f, 80f, 140f);
            var title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(Mathf.Clamp(Screen.width * .055f, 28f, 58f)),
                normal = { textColor = Color.white } };
            GUI.Label(new Rect(x, Screen.height * .23f, width, height), "Earth Online", title);
            var button = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(height * .30f) };
            bool wasEnabled = GUI.enabled;
            GUI.enabled = !m_Bootstrap.IsInitializing;
            if (GUI.Button(new Rect(x, Screen.height * .40f, width, height), "战斗模式", button))
                m_Bootstrap.EnterApp(AppMode.Combat);
            if (GUI.Button(new Rect(x, Screen.height * .40f + height * 1.3f, width, height), "自由模式", button))
                m_Bootstrap.EnterApp(AppMode.Free);
            GUI.enabled = wasEnabled;
            var subtitle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(Mathf.Clamp(height * .19f, 15f, 25f)), wordWrap = true,
                normal = { textColor = new Color(.75f, .82f, .89f) } };
            GUI.Label(new Rect(x, Screen.height * .40f + height * 2.8f, width, height),
                m_Bootstrap.IsInitializing ? "正在准备相机与人物识别…" : "选择你的玩法", subtitle);
        }

        void DrawDetectionStatus()
        {
            var manager = m_Bootstrap != null ? m_Bootstrap.DetectionManager : null;
            if (manager == null) return;
            float scale = Mathf.Min(Screen.width / 1260f, Screen.height / 2732f);
            float pad = Mathf.Max(10f, 24f * scale);
            float top = Mathf.Max(pad, Screen.height - Screen.safeArea.yMax + pad) + Mathf.Max(44f, 76f * scale) + pad * .5f;
            string state = manager.State switch
            {
                PersonDetectionState.LoadingModel => "加载模型",
                PersonDetectionState.WaitingForCamera => "等待相机",
                PersonDetectionState.SearchingForPeople => "搜索人物",
                PersonDetectionState.BuildingShowcase => "生成模型",
                PersonDetectionState.Error => manager.RecoveringFromRuntimeError ? "识别异常，自动重试" : "识别错误",
                _ => "运行中"
            };
            string text = $"{state}   人物 {manager.TrackedPersonCount}   " +
                $"YOLO {manager.MeasuredDetectionFramesPerSecond:F1}/{manager.EffectiveDetectionFramesPerSecond:F1} Hz";
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(Mathf.Clamp(Screen.height * .014f, 15f, 22f)),
                normal = { textColor = Color.white }
            };
            GUI.Label(new Rect(pad, top, Screen.width - pad * 2f, 32f), text, style);
        }

        static void DrawShowcaseBackground()
        {
            Color previous = GUI.color;
            GUI.color = new Color(.20f, .22f, .24f, .70f);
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
