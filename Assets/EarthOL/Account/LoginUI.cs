using System;
using UnityEngine;
using UnityEngine.UI;
using EarthOL.Localization;

namespace EarthOL.Account
{
    /// <summary>登录页：用户名、密码、登录按钮、注册入口。</summary>
    public sealed class LoginUI : MonoBehaviour
    {
        public event Action<string, string> Submit;
        public event Action GoToRegister;

        [SerializeField] InputField m_Username;
        [SerializeField] InputField m_Password;
        [SerializeField] Text m_Error;
        [SerializeField] Button m_LoginButton;
        [SerializeField] Button m_RegisterButton;
        [SerializeField] Button m_PasswordEye;
        string m_ErrorKey;

        /// <summary>构建视觉结构并回填序列化引用。编辑器生成预制体时调用；运行期仅在预制体缺失时兜底调用。</summary>
        public void Build(Transform parent)
        {
            AccountUIBuilder.CreateArtworkBackground(parent, "Background", "03-login");

            m_Username = AccountUIBuilder.CreateArtworkInputField(parent, "Username", "login-username", InputField.ContentType.Standard);
            AccountUIBuilder.PlaceTopCenter((RectTransform)m_Username.transform.parent, -1050f, 860f, 214f);

            m_Password = AccountUIBuilder.CreateArtworkInputField(parent, "Password", "login-password", InputField.ContentType.Password);
            AccountUIBuilder.PlaceTopCenter((RectTransform)m_Password.transform.parent, -1284f, 860f, 214f);
            m_PasswordEye = AccountUIBuilder.CreateEyeToggle(m_Password);

            m_Error = AccountUIBuilder.CreateText(parent, "Error", string.Empty, 25, AccountUIBuilder.Error, TextAnchor.UpperLeft);
            AccountUIBuilder.PlaceTopCenter((RectTransform)m_Error.transform, -1515f, 820f, 110f);

            m_LoginButton = AccountUIBuilder.CreateArtworkButton(parent, "LoginButton", "login-confirm");
            AccountUIBuilder.PlaceTopCenter((RectTransform)m_LoginButton.transform, -1640f, 600f, 142f);

            m_RegisterButton = AccountUIBuilder.CreateLinkButton(parent, "RegisterLink", "No account? Register now", 26);
            AccountUIBuilder.PlaceTopCenter((RectTransform)m_RegisterButton.transform, -2015f, 700f, 78f);
        }

        /// <summary>运行期绑定事件（预制体不序列化代码监听器）。</summary>
        public void Bind()
        {
            ApplyLayout();
            if (m_LoginButton != null) m_LoginButton.onClick.AddListener(OnLoginClicked);
            if (m_RegisterButton != null) m_RegisterButton.onClick.AddListener(() => GoToRegister?.Invoke());
            AccountUIBuilder.WireEyeToggle(m_PasswordEye, m_Password);
            AccountUIBuilder.WireInputFillEffect(m_Username);
            AccountUIBuilder.WireInputFillEffect(m_Password);
        }

        void OnEnable() => LocalizationManager.LanguageChanged += RefreshLanguage;
        void OnDisable() => LocalizationManager.LanguageChanged -= RefreshLanguage;

        public void ApplyLayout()
        {
            AccountUIBuilder.SetInputArtwork(m_Username, "login-username");
            AccountUIBuilder.SetInputArtwork(m_Password, "login-password");
            Canvas.ForceUpdateCanvases();
            var root = (RectTransform)transform;
            float bottom = Mathf.Max(AccountUIBuilder.BottomFromTop(root, m_Username.transform.parent),
                AccountUIBuilder.BottomFromTop(root, m_Password.transform.parent));
            AccountUIBuilder.FormatMessage(m_Error, 28);
            AccountUIBuilder.PlaceTopCenter(m_Error.rectTransform, -(bottom + 32f), 820f, 110f);
            AccountUIBuilder.PlaceAccountLinkAboveButton(root, m_RegisterButton, m_LoginButton, bottom + 142f);
        }

        void RefreshLanguage()
        {
            AccountUIBuilder.SetInputArtwork(m_Username, "login-username");
            AccountUIBuilder.SetInputArtwork(m_Password, "login-password");
            if (m_Error != null) m_Error.text = LocalizationManager.T(m_ErrorKey);
        }

        void OnLoginClicked()
        {
            ShowError(string.Empty);
            Submit?.Invoke(m_Username.text, m_Password.text);
        }

        public void ShowError(string message)
        {
            m_ErrorKey = LocalizationManager.ToEnglish(message ?? string.Empty);
            m_Error.text = LocalizationManager.T(m_ErrorKey);
        }

        public void SetInteractable(bool interactable)
        {
            m_LoginButton.interactable = interactable;
            m_RegisterButton.interactable = interactable;
            m_Username.interactable = interactable;
            m_Password.interactable = interactable;
        }

        public void ClearFields()
        {
            m_Username.text = string.Empty;
            m_Password.text = string.Empty;
            ShowError(string.Empty);
        }
    }
}
