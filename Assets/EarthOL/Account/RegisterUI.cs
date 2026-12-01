using System;
using UnityEngine;
using UnityEngine.UI;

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

        /// <summary>构建视觉结构并回填序列化引用。编辑器生成预制体时调用；运行期仅在预制体缺失时兜底调用。</summary>
        public void Build(Transform parent)
        {
            AccountUIBuilder.CreateArtworkBackground(parent, "Background", "02-register");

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

            var hint = AccountUIBuilder.CreateText(parent, "Hint",
                "Password must include uppercase, lowercase, digits, and symbols.",
                22, AccountUIBuilder.Hint, TextAnchor.UpperLeft);
            AccountUIBuilder.PlaceTopCenter((RectTransform)hint.transform, -1640f, 780f, 55f);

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
            if (m_RegisterButton != null) m_RegisterButton.onClick.AddListener(OnRegisterClicked);
            if (m_BackButton != null) m_BackButton.onClick.AddListener(() => GoToLogin?.Invoke());
            AccountUIBuilder.WireEyeToggle(m_PasswordEye, m_Password);
            AccountUIBuilder.WireEyeToggle(m_ConfirmEye, m_Confirm);
            AccountUIBuilder.WireInputFillEffect(m_Username);
            AccountUIBuilder.WireInputFillEffect(m_Password);
            AccountUIBuilder.WireInputFillEffect(m_Confirm);
        }

        void OnRegisterClicked()
        {
            ShowError(string.Empty);
            Submit?.Invoke(m_Username.text, m_Password.text, m_Confirm.text);
        }

        public void ShowError(string message) => m_Error.text = message ?? string.Empty;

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
            m_Error.text = string.Empty;
        }
    }
}
