using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using EarthOL.Account;
using EarthOL.ARCore;
using EarthOL.BodyThrow;
using EarthOL.Localization;
using EarthOL.Profile;
using UnityEditor;
using Unity.Services.Core;
using Unity.Services.Authentication;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EarthOL.EditorTools
{
    public static class UILayoutValidation
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [MenuItem("Tools/Earth OL/Validate bilingual UI layout and sidebars")]
        public static void Validate()
        {
            AccountArtworkLayoutFix.Prepare();
            Language language = LocalizationManager.Current;
            var roots = new List<GameObject>();
            var cameraGo = new GameObject("UI layout preview camera");
            var camera = cameraGo.AddComponent<Camera>();
            camera.enabled = false; camera.orthographic = true;
            camera.orthographicSize = 1170f; camera.aspect = 1080f / 2340;
            camera.transform.position = new Vector3(540, 1170, -10);
            camera.nearClipPlane = .01f; camera.farClipPlane = 100;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
            camera.allowHDR = camera.allowMSAA = false;
            var target = new RenderTexture(540, 1170, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = target;
            var originalOverlay = ARCoreModeOverlay.Instance;
            var eventSystem = UnityEngine.EventSystems.EventSystem.current;
            RenderTexture previous = RenderTexture.active;
            try
            {
                var account = Load("AccountUI", roots);
                var login = account.GetComponentInChildren<LoginUI>(true);
                var register = account.GetComponentInChildren<RegisterUI>(true);
                var accountCanvas = account.GetComponentInChildren<Canvas>(true);
                PrepareCanvas(accountCanvas, camera);
                var accountController = account.GetComponent<AccountUIController>();
                ((GameObject)Get(accountController, "m_Loading")).SetActive(false);
                ((GameObject)Get(accountController, "m_ErrorView")).SetActive(false);
                login.Bind(); register.Bind();
                login.Submit += (username, password) => typeof(AccountUIController).GetMethod("OnLoginSubmit", Private)
                    .Invoke(accountController, new object[] { username, password });
                Check(AuthenticationManager.ToChinese(new RequestFailedException(AuthenticationErrorCodes.InvalidParameters, "test"), false)
                    == AuthenticationManager.IncorrectPasswordMessage, "Rejected login credentials use the requested password error");
                Check(AuthenticationManager.ToChinese(new RequestFailedException(CommonErrorCodes.TransportError, "test"), false)
                    != AuthenticationManager.IncorrectPasswordMessage, "Network failures keep their own feedback");
                Check(!AuthenticationManager.ValidateCredentials("SampleUser", "bad").ok &&
                    AuthenticationManager.ValidateCredentials("SampleUser", "bad").message != AuthenticationManager.IncorrectPasswordMessage,
                    "Registration password guidance remains separate from login feedback");
                var modeObject = Load("ModeSelect", roots);
                var mode = modeObject.GetComponent<ModeSelectUI>();
                var modeCanvas = modeObject.GetComponentInChildren<Canvas>(true);
                PrepareCanvas(modeCanvas, camera); mode.Bind(); mode.Show(false);
                var screenshotObject = Load("ScreenshotPreview", roots);
                var screenshot = screenshotObject.GetComponent<ScreenshotPreviewController>();
                PrepareCanvas(screenshotObject.GetComponentInChildren<Canvas>(true), camera); screenshot.Bind();
                var close = (Button)Get(screenshot, "m_CloseButton");
                var closeRect = (RectTransform)close.transform;
                Check(closeRect.anchorMin == Vector2.one && closeRect.anchorMax == Vector2.one && closeRect.anchoredPosition.x < 0,
                    "Screenshot preview close button is anchored in the upper right");
                var hudObject = Load("GameHud", roots);
                var hud = hudObject.GetComponent<GameHudUI>(); hud.Bind(); hud.SetDetectionStatus("Running Person 4 YOLO 5 Hz");
                Check(!((Text)Get(hud, "m_DetectionStatus")).gameObject.activeSelf, "Camera diagnostic line remains hidden");

                Rect[] englishRects = null;
                foreach (var lang in new[] { Language.English, Language.Chinese })
                {
                    LocalizationManager.SetLanguage(lang); UILocalizer.ApplyGlobal();
                    login.gameObject.SetActive(true); register.gameObject.SetActive(false);
                    ((InputField)Get(login, "m_Username")).text = "SampleUser";
                    ((InputField)Get(login, "m_Password")).text = "bad";
                    ((Button)Get(login, "m_LoginButton")).onClick.Invoke();
                    Canvas.ForceUpdateCanvases();
                    var loginRoot = (RectTransform)login.transform;
                    var loginError = (Text)Get(login, "m_Error");
                    var loginName = (InputField)Get(login, "m_Username");
                    var loginPassword = (InputField)Get(login, "m_Password");
                    Check(loginError.text == (lang == Language.Chinese ? "密码错误，请重新尝试。" : "Incorrect password. Please try again."),
                        "Clicking the real login submit button immediately shows the localized password error");
                    Check(loginName.transform.parent.GetComponent<Image>().sprite.name == "login-username" &&
                        loginPassword.transform.parent.GetComponent<Image>().sprite.name == "login-password", "Login labels match their semantic fields");
                    CheckBelow(loginRoot, loginError.transform, loginPassword.transform.parent, "Login error below password field");
                    CheckBelow(loginRoot, ((Button)Get(login, "m_LoginButton")).transform, loginError.transform, "Login button below centered error");
                    var loginLink = (Button)Get(login, "m_RegisterButton");
                    CheckBelow(loginRoot, loginLink.transform, loginError.transform, "Register link below login feedback");
                    CheckBelow(loginRoot, ((Button)Get(login, "m_LoginButton")).transform, loginLink.transform, "Register link above Start Fighting");
                    Check(Mathf.Abs(AccountUIBuilder.BoundsInRoot(loginRoot, loginError.transform).center.x) < 1f,
                        "Login validation feedback is horizontally centered");
                    Capture(accountCanvas, "UI-Login-" + lang, camera, target, roots);

                    login.gameObject.SetActive(false); register.gameObject.SetActive(true);
                    var name = (InputField)Get(register, "m_Username");
                    var password = (InputField)Get(register, "m_Password");
                    var confirm = (InputField)Get(register, "m_Confirm");
                    name.text = "bad name";
                    register.ShowError("Username can only contain letters, digits, and - _ .");
                    Canvas.ForceUpdateCanvases();
                    var registerRoot = (RectTransform)register.transform;
                    var nameError = (Text)Get(register, "m_UsernameError");
                    var hint = (Text)Get(register, "m_PasswordHint");
                    var error = (Text)Get(register, "m_Error");
                    Check(name.transform.parent.GetComponent<Image>().sprite.name == "reg-nick" &&
                        password.transform.parent.GetComponent<Image>().sprite.name == "reg-pass" &&
                        confirm.transform.parent.GetComponent<Image>().sprite.name == "reg-confirmpass", "Registration labels match name, password and confirmation");
                    Rect fieldRect = AccountUIBuilder.BoundsInRoot(registerRoot, name.transform);
                    Rect messageRect = AccountUIBuilder.BoundsInRoot(registerRoot, nameError.transform);
                    Check(fieldRect.Contains(messageRect.min) && fieldRect.Contains(messageRect.max - Vector2.one * .01f),
                        "Username feedback is inside the name input rather than the confirmation field");
                    Check(!AccountUIBuilder.BoundsInRoot(registerRoot, name.textComponent.transform).Overlaps(messageRect),
                        "Inline username feedback does not overlap the typed name");
                    CheckBelow(registerRoot, hint.transform, confirm.transform.parent, "Password rules below confirmation artwork");
                    CheckBelow(registerRoot, error.transform, hint.transform, "Registration feedback below password rules");
                    CheckBelow(registerRoot, ((Button)Get(register, "m_RegisterButton")).transform, error.transform,
                        "Register button below all feedback");
                    Check(register.transform.Find("Background").GetComponent<Image>().sprite.name == "02-register-background",
                        "Registration background contains no baked duplicate submit button");
                    var back = (Button)Get(register, "m_BackButton");
                    CheckBelow(registerRoot, back.transform, error.transform, "Return-to-login link below registration feedback");
                    CheckBelow(registerRoot, ((Button)Get(register, "m_RegisterButton")).transform, back.transform,
                        "Return-to-login link above Join the Fight");
                    Check(back.GetComponentInChildren<Text>().fontSize == loginLink.GetComponentInChildren<Text>().fontSize &&
                        back.GetComponentInChildren<Text>().fontSize == 39 && !back.GetComponentInChildren<Text>().resizeTextForBestFit &&
                        !loginLink.GetComponentInChildren<Text>().resizeTextForBestFit, "Both account links use the same fixed 39-point font");
                    Check(!string.IsNullOrEmpty(nameError.text) && string.IsNullOrEmpty(error.text), "Username errors route only to the name field");
                    Capture(accountCanvas, "UI-Register-Name-" + lang, camera, target, roots);
                    register.ShowError("Password must be 8-64 characters.");
                    Check(string.IsNullOrEmpty(nameError.text) && !string.IsNullOrEmpty(error.text), "Password errors use their own feedback area");
                    Capture(accountCanvas, "UI-Register-Password-" + lang, camera, target, roots);
                    if (lang == Language.Chinese)
                    {
                        Check(error.text.Contains("密码") && hint.text.Contains("至少 8"), "Dynamic registration feedback is translated");
                        Check(LocalizationManager.T("Tap to select target") == "点击以选择目标", "Camera target instruction uses the requested Chinese wording");
                    }

                    var modeRoot = (RectTransform)modeCanvas.transform.Find("Root");
                    var modeHint = (Text)Get(mode, "m_Hint");
                    Check(modeRoot.Find("Background").GetComponent<Image>().sprite.name == "mode-background",
                        "Mode background removes the baked duplicate instruction");
                    int hintCount = 0;
                    foreach (var text in modeRoot.GetComponentsInChildren<Text>(true))
                        if (text.gameObject.activeInHierarchy && LocalizationManager.ToEnglish(text.text) == "Tap to select mode") hintCount++;
                    Check(hintCount == 1, "Exactly one mode-selection instruction remains in either language");
                    foreach (var image in modeRoot.GetComponentsInChildren<Image>(true))
                    {
                        if (image.gameObject.name == "Background") continue;
                        Check(!AccountUIBuilder.BoundsInRoot(modeRoot, image.transform).Overlaps(AccountUIBuilder.BoundsInRoot(modeRoot, modeHint.transform)),
                            "Mode selection instruction clears all foreground artwork: " + image.name);
                    }
                    Capture(modeCanvas, "UI-ModeSelect-" + lang, camera, target, roots);
                    var rects = new[]
                    {
                        AccountUIBuilder.BoundsInRoot(loginRoot, loginError.transform),
                        AccountUIBuilder.BoundsInRoot(registerRoot, nameError.transform),
                        AccountUIBuilder.BoundsInRoot(registerRoot, hint.transform),
                        AccountUIBuilder.BoundsInRoot(registerRoot, error.transform),
                        AccountUIBuilder.BoundsInRoot(modeRoot, modeHint.transform),
                        AccountUIBuilder.BoundsInRoot(loginRoot, loginLink.transform),
                        AccountUIBuilder.BoundsInRoot(registerRoot, back.transform)
                    };
                    if (englishRects == null) englishRects = rects;
                    else for (int i = 0; i < rects.Length; i++) Check(rects[i] == englishRects[i], "English and Chinese use identical feedback rectangles");
                }
                ValidateSidebars(roots);
                Debug.Log("[UILayoutValidation] ALL PASS: bilingual bounds/artwork, error routing, mode hint, screenshot close, hidden diagnostics, sidebar toggles and touch scrolling");
            }
            finally
            {
                foreach (var root in roots) if (root != null) Object.DestroyImmediate(root);
                typeof(ARCoreModeOverlay).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, originalOverlay);
                LocalizationManager.SetLanguage(language);
                RenderTexture.active = previous;
                target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(cameraGo);
                if (eventSystem == null && UnityEngine.EventSystems.EventSystem.current != null)
                    Object.DestroyImmediate(UnityEngine.EventSystems.EventSystem.current.gameObject);
            }
        }

        public static void ValidateExistingFeatures()
        {
            PersonStickerSkinValidation.Validate();
            ShowcaseWorldPlacementValidation.Validate();
            ShowcaseWorldPlacementValidation.ValidateRegressions();
        }

        static void ValidateSidebars(List<GameObject> roots)
        {
            foreach (var size in new[] { new Vector2(900, 2000), new Vector2(1080, 2340), new Vector2(1080, 1920) })
            {
                var panel = ARCoreModeOverlay.SidebarPanelRect(size.x, size.y, new Rect(0, 0, size.x, size.y));
                var list = ARCoreModeOverlay.SidebarListRect(panel);
                Check(Mathf.Abs(panel.width - size.x * .15f) < 1f && panel.Contains(list.min) && panel.Contains(list.max),
                    "Both sidebars share the old skin width halved and a contained vertical list");
            }
            var root = new GameObject("Sidebar interaction validation"); roots.Add(root);
            var bootstrap = root.AddComponent<ARCoreMainSceneBootstrap>();
            var tracking = root.AddComponent<PersonTrackingManager>();
            var cameraObject = new GameObject("Sidebar camera"); cameraObject.transform.SetParent(root.transform, false);
            var camera = cameraObject.AddComponent<Camera>(); camera.enabled = false;
            var cartoons = root.AddComponent<Cartoon2DCanvas>(); cartoons.Configure(camera, tracking);
            roots.Add(((Canvas)Get(cartoons, "m_Canvas")).gameObject);
            var click = root.AddComponent<PersonClickController>(); click.Configure(camera, tracking, cartoons);
            var showcase = root.AddComponent<PersonShowcaseController>(); showcase.Configure(camera, tracking, null);
            SetProperty(bootstrap, "SessionActive", true); SetProperty(bootstrap, "SelectedAppMode", AppMode.Free);
            SetProperty(bootstrap, "CartoonCanvas", cartoons); SetProperty(bootstrap, "ClickController", click);
            SetProperty(bootstrap, "ShowcaseController", showcase);
            var overlay = root.AddComponent<ARCoreModeOverlay>(); Set(overlay, "m_Bootstrap", bootstrap);
            typeof(ARCoreModeOverlay).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, overlay);
            overlay.ToggleStickerSkinPicker();
            Check(overlay.IsStickerSkinPickerOpen && bootstrap.CurrentMode == GameMode.Sticker && click.enabled,
                "First skin click opens sidebar and activates sticker input");
            Check(overlay.SelectStickerSkin("alien") && overlay.IsStickerSkinPickerOpen,
                "Choosing a skin keeps the single-column sidebar open");
            overlay.ToggleStickerSkinPicker();
            Check(!overlay.IsStickerSkinPickerOpen && bootstrap.CurrentMode == GameMode.Deform && !click.enabled,
                "Second skin click closes sidebar and exits sticker input");
            overlay.ToggleShowcaseSidebar();
            Check((bool)Get(overlay, "m_ShowcaseSidebarOpen") && bootstrap.CurrentMode == GameMode.Showcase && (bool)Get(showcase, "m_InteractionEnabled"),
                "First Mouse Dried click opens sidebar and enables its generation feature");
            overlay.ToggleShowcaseSidebar();
            Check(!(bool)Get(overlay, "m_ShowcaseSidebarOpen") && bootstrap.CurrentMode == GameMode.Deform && !(bool)Get(showcase, "m_InteractionEnabled"),
                "Second Mouse Dried click closes sidebar and exits its generation feature");
            overlay.ToggleShowcaseSidebar(); overlay.ToggleStickerSkinPicker();
            Check(!(bool)Get(overlay, "m_ShowcaseSidebarOpen") && overlay.IsStickerSkinPickerOpen, "The two sidebars are mutually exclusive");

            var catalog = Object.Instantiate(cartoons.SkinCatalog);
            try
            {
                var skin = catalog.entries[0]; catalog.entries = new PersonStickerSkin[30];
                for (int i = 0; i < catalog.entries.Length; i++) catalog.entries[i] = skin;
                Set(cartoons, "<SkinCatalog>k__BackingField", catalog);
                Rect list = ARCoreModeOverlay.SidebarListRect(overlay.StickerSkinPanelRect);
                Vector2 origin = list.center;
                overlay.ProcessSidebarPointer(Frame(origin, true, true, false));
                overlay.ProcessSidebarPointer(Frame(origin + Vector2.down * 100, false, true, false));
                overlay.ProcessSidebarPointer(Frame(origin + Vector2.down * 100, false, false, true));
                Check(((Vector2)Get(overlay, "m_SkinScroll")).y > 0 && (int)Get(overlay, "m_SidebarSuppressClickFrame") == Time.frameCount,
                    "Touch drag scrolls vertically and suppresses accidental item selection on release");
            }
            finally { Object.DestroyImmediate(catalog); }
        }

        static BodyPointerFrame Frame(Vector2 gui, bool down, bool held, bool released) => new BodyPointerFrame
        { id = 1, position = new Vector2(gui.x, Screen.height - gui.y), down = down, held = held, released = released };

        static GameObject Load(string name, List<GameObject> roots)
        {
            var prefab = Resources.Load<GameObject>("UIPrefabs/" + name);
            Check(prefab != null, "Production prefab exists: " + name);
            var root = Object.Instantiate(prefab); roots.Add(root); return root;
        }

        static void PrepareCanvas(Canvas canvas, Camera camera)
        {
            canvas.gameObject.SetActive(true); canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = camera;
            canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            var rect = (RectTransform)canvas.transform; rect.sizeDelta = new Vector2(1080, 2340);
            rect.position = new Vector3(540, 1170, 0); rect.localScale = Vector3.one;
            Canvas.ForceUpdateCanvases();
        }

        static void Capture(Canvas canvas, string name, Camera camera, RenderTexture target, List<GameObject> roots)
        {
            foreach (var root in roots) if (root != null)
                foreach (var other in root.GetComponentsInChildren<Canvas>(true)) other.enabled = other == canvas;
            Canvas.ForceUpdateCanvases(); camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            try
            {
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply();
                string directory = Path.Combine(Path.GetTempPath(), "opencode"); Directory.CreateDirectory(directory);
                File.WriteAllBytes(Path.Combine(directory, name + ".png"), image.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(image); }
        }

        static void CheckBelow(RectTransform root, Transform lower, Transform upper, string message)
            => Check(AccountUIBuilder.BoundsInRoot(root, lower).yMax <= AccountUIBuilder.BoundsInRoot(root, upper).yMin - 4f, message);
        static object Get(object target, string field) => target.GetType().GetField(field, Private).GetValue(target);
        static void Set(object target, string field, object value) => target.GetType().GetField(field, Private).SetValue(target, value);
        static void SetProperty(object target, string field, object value) => target.GetType().GetProperty(field).SetValue(target, value);
        static void Check(bool condition, string message)
        { if (!condition) throw new InvalidOperationException("[UILayoutValidation] FAIL: " + message); }
    }
}
