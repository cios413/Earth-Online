using System;
using UnityEngine;
using UnityEngine.UI;
using EarthOL.Localization;

namespace EarthOL.Account
{
    /// <summary>注册页：用户名、密码、确认密码、注册按钮、返回登录入口与密码保存提示。</summary>
    public sealed class RegisterUI : MonoBehaviour
    {
        public event Action<string, string, string> Submit;
        public event Action GoToLogin;

        [SerializeField] InputField m_Username;
        [SerializeField] InputField m_Password;
        [SerializeField] InputField m_Confirm;
        [SerializeField] Text m_Error;
        [SerializeField] Button m_RegisterButton;
        [SerializeField] Button m_BackButton;
        [SerializeField] Button m_PasswordEye;
        [SerializeField] Button m_ConfirmEye;
        [SerializeField] Text m_UsernameError;
        [SerializeField] Text m_PasswordHint;
        string m_ErrorKey, m_UsernameErrorKey;
        const string PasswordHint = "Min. 8 characters; include uppercase, lowercase, digits and symbols.";

        /// <summary>构建视觉结构并回填序列化引用。编辑器生成预制体时调用；运行期仅在预制体缺失时兜底调用。</summary>
        public void Build(Transform parent)
        {
            AccountUIBuilder.CreateArtworkBackground(parent, "Background", "02-register-background");

            var avatarSprite = AccountUIBuilder.LoadUISprite("reg-avatar");
            if (avatarSprite != null)
            {
                var avatar = new GameObject("AvatarArtwork", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                avatar.transform.SetParent(parent, false);
                var avatarImage = avatar.GetComponent<Image>();
                avatarImage.sprite = avatarSprite;
                avatarImage.preserveAspect = true;
                AccountUIBuilder.PlaceTopCenter((RectTransform)avatar.transform, -425f, 310f, 230f);
            }

            m_Username = AccountUIBuilder.CreateArtworkInputField(parent, "Username", "reg-nick", InputField.ContentType.Standard);
            AccountUIBuilder.PlaceTopCenter((RectTransform)m_Username.transform.parent, -1005f, 860f, 214f);

            m_Password = AccountUIBuilder.CreateArtworkInputField(parent, "Password", "reg-pass", InputField.ContentType.Password);
            AccountUIBuilder.PlaceTopCenter((RectTransform)m_Password.transform.parent, -1215f, 860f, 214f);
            m_PasswordEye = AccountUIBuilder.CreateEyeToggle(m_Password);

            m_Confirm = AccountUIBuilder.CreateArtworkInputField(parent, "Confirm", "reg-confirmpass", InputField.ContentType.Password);
            AccountUIBuilder.PlaceTopCenter((RectTransform)m_Confirm.transform.parent, -1425f, 860f, 214f);
            m_ConfirmEye = AccountUIBuilder.CreateEyeToggle(m_Confirm);

            m_PasswordHint = AccountUIBuilder.CreateText(parent, "Hint",
                PasswordHint,
                22, AccountUIBuilder.Hint, TextAnchor.UpperLeft);
            AccountUIBuilder.PlaceTopCenter(m_PasswordHint.rectTransform, -1640f, 780f, 90f);

            m_Error = AccountUIBuilder.CreateText(parent, "Error", string.Empty, 23, AccountUIBuilder.Error, TextAnchor.UpperLeft);
            AccountUIBuilder.PlaceTopCenter((RectTransform)m_Error.transform, -1690f, 780f, 45f);

            m_RegisterButton = AccountUIBuilder.CreateArtworkButton(parent, "RegisterButton", "reg-confirm");
            AccountUIBuilder.PlaceTopCenter((RectTransform)m_RegisterButton.transform, -1745f, 600f, 142f);

            m_BackButton = AccountUIBuilder.CreateLinkButton(parent, "BackLink", "Back to Login", 24);
            AccountUIBuilder.PlaceTopCenter((RectTransform)m_BackButton.transform, -2015f, 700f, 78f);
        }

        /// <summary>运行期绑定事件（预制体不序列化代码监听器）。</summary>
        public void Bind()
        {
            ApplyLayout();
            if (m_RegisterButton != null) m_RegisterButton.onClick.AddListener(OnRegisterClicked);
            if (m_BackButton != null) m_BackButton.onClick.AddListener(() => GoToLogin?.Invoke());
            AccountUIBuilder.WireEyeToggle(m_PasswordEye, m_Password);
            AccountUIBuilder.WireEyeToggle(m_ConfirmEye, m_Confirm);
            AccountUIBuilder.WireInputFillEffect(m_Username);
            AccountUIBuilder.WireInputFillEffect(m_Password);
            AccountUIBuilder.WireInputFillEffect(m_Confirm);
            m_Username.onValueChanged.AddListener(_ => ShowUsernameError(string.Empty));
        }

        void OnEnable() => LocalizationManager.LanguageChanged += RefreshLanguage;
        void OnDisable() => LocalizationManager.LanguageChanged -= RefreshLanguage;

        public void ApplyLayout()
        {
            RefreshInputArtwork();
            if (m_PasswordHint == null) m_PasswordHint = transform.Find("Hint")?.GetComponent<Text>();
            if (m_PasswordHint == null)
                m_PasswordHint = AccountUIBuilder.CreateText(transform, "Hint", PasswordHint, 24, AccountUIBuilder.Hint, TextAnchor.MiddleCenter);
            if (m_UsernameError == null)
                m_UsernameError = AccountUIBuilder.CreateText(m_Username.transform, "UsernameError", string.Empty, 21, AccountUIBuilder.Error, TextAnchor.MiddleLeft);
            AccountUIBuilder.FormatMessage(m_UsernameError, 21);
            m_UsernameError.alignment = TextAnchor.MiddleLeft;
            var inline = m_UsernameError.rectTransform;
            inline.anchorMin = Vector2.zero; inline.anchorMax = new Vector2(1f, .52f);
            inline.offsetMin = new Vector2(18, 0); inline.offsetMax = new Vector2(-18, 0);
            Canvas.ForceUpdateCanvases();
            var root = (RectTransform)transform;
            AccountUIBuilder.SetTopInRoot(root, m_Password.transform.parent,
                AccountUIBuilder.BottomFromTop(root, m_Username.transform.parent) + 16f);
            AccountUIBuilder.SetTopInRoot(root, m_Confirm.transform.parent,
                AccountUIBuilder.BottomFromTop(root, m_Password.transform.parent) + 16f);
            float bottom = Mathf.Max(AccountUIBuilder.BottomFromTop(root, m_Username.transform.parent),
                Mathf.Max(AccountUIBuilder.BottomFromTop(root, m_Password.transform.parent),
                    AccountUIBuilder.BottomFromTop(root, m_Confirm.transform.parent)));
            AccountUIBuilder.FormatMessage(m_PasswordHint, 24);
            AccountUIBuilder.PlaceTopCenter(m_PasswordHint.rectTransform, -(bottom + 12f), 820f, 70f);
            AccountUIBuilder.FormatMessage(m_Error, 25);
            AccountUIBuilder.PlaceTopCenter(m_Error.rectTransform, -(bottom + 90f), 820f, 60f);
            AccountUIBuilder.PlaceAccountLinkAboveButton(root, m_BackButton, m_RegisterButton, bottom + 150f);
            RefreshLanguage();
        }

        void RefreshInputArtwork()
        {
            var background = transform.Find("Background")?.GetComponent<Image>();
            if (background != null)
                background.sprite = AccountUIBuilder.LoadUISprite("02-register-background") ?? AccountUIBuilder.LoadUISprite("02-register");
            AccountUIBuilder.SetInputArtwork(m_Username, "reg-nick");
            AccountUIBuilder.SetInputArtwork(m_Password, "reg-pass");
            AccountUIBuilder.SetInputArtwork(m_Confirm, "reg-confirmpass");
        }

        void RefreshLanguage()
        {
            RefreshInputArtwork();
            if (m_PasswordHint != null) m_PasswordHint.text = LocalizationManager.T(PasswordHint);
            if (m_Error != null) m_Error.text = LocalizationManager.T(m_ErrorKey);
            if (m_UsernameError != null) m_UsernameError.text = LocalizationManager.T(m_UsernameErrorKey);
        }

        void OnRegisterClicked()
        {
            ShowError(string.Empty);
            Submit?.Invoke(m_Username.text, m_Password.text, m_Confirm.text);
        }

        public void ShowError(string message)
        {
            string key = LocalizationManager.ToEnglish(message ?? string.Empty);
            if (key.IndexOf("username", StringComparison.OrdinalIgnoreCase) >= 0 &&
                key.IndexOf("password", StringComparison.OrdinalIgnoreCase) < 0)
            { ShowUsernameError(key); return; }
            ShowUsernameError(string.Empty);
            m_ErrorKey = key;
            m_Error.text = LocalizationManager.T(key);
        }

        public void ShowUsernameError(string message)
        {
            m_UsernameErrorKey = LocalizationManager.ToEnglish(message ?? string.Empty);
            if (m_UsernameError == null) ApplyLayout();
            m_UsernameError.text = LocalizationManager.T(m_UsernameErrorKey);
            bool visible = !string.IsNullOrEmpty(m_UsernameErrorKey);
            var text = m_Username.textComponent.rectTransform;
            text.anchorMin = new Vector2(0f, visible ? .52f : 0f); text.anchorMax = Vector2.one;
            text.offsetMin = new Vector2(18, 0); text.offsetMax = new Vector2(-18, 0);
            if (visible) { m_ErrorKey = string.Empty; m_Error.text = string.Empty; }
        }

        public void SetInteractable(bool interactable)
        {
            m_RegisterButton.interactable = interactable;
            m_BackButton.interactable = interactable;
            m_Username.interactable = interactable;
            m_Password.interactable = interactable;
            m_Confirm.interactable = interactable;
        }

        public void ClearFields()
        {
            m_Username.text = string.Empty;
            m_Password.text = string.Empty;
            m_Confirm.text = string.Empty;
            ShowError(string.Empty);
        }
    }
}
