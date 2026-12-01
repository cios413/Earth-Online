using System;
using UnityEngine;
using UnityEngine.UI;

namespace EarthOL.ARCore
{
    /// <summary>老鼠干展示界面（uGUI 可编辑预制体）：退出展示 / 替换 / 删除 三个按钮。</summary>
    public sealed class ShowcaseUI : MonoBehaviour
    {
        public event Action ExitClicked;
        public event Action ReplaceClicked;
        public event Action DeleteClicked;

        [SerializeField] Canvas m_Canvas;
        [SerializeField] Image m_Background;
        [SerializeField] Button m_ExitButton;
        [SerializeField] Button m_ReplaceButton;
        [SerializeField] Button m_DeleteButton;

        static readonly Color Accent = new Color(.906f, .216f, .369f, 1f);

        public bool IsBuilt => m_Canvas != null;

        public void BuildUi()
        {
            m_Canvas = EarthOL.Account.AccountUIBuilder.CreateCanvas("ShowcaseCanvas", 500);
            m_Canvas.transform.SetParent(transform, false);
            var root = EarthOL.Account.AccountUIBuilder.CreateStretchedRoot(m_Canvas.transform, "Root");

            // 全屏背景（可编辑：在预制体里换颜色或图片资源）
            var bgGo = new GameObject("Background", typeof(RectTransform));
            bgGo.transform.SetParent(root, false);
            var bgRect = (RectTransform)bgGo.transform;
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            m_Background = bgGo.AddComponent<Image>();
            m_Background.color = new Color(0f, 0f, 0f, .6f);
            m_Background.raycastTarget = false;

            m_ExitButton = EarthOL.Account.AccountUIBuilder.CreateButton(root, "ExitButton", "Exit", 30);
            if (m_ExitButton.targetGraphic is Image exitBg) exitBg.color = Accent;
            EarthOL.Account.AccountUIBuilder.PlaceTopCenter((RectTransform)m_ExitButton.transform, -1660f, 420f, 90f);

            m_ReplaceButton = EarthOL.Account.AccountUIBuilder.CreateButton(root, "ReplaceButton", "Replace Mouse Dried", 28);
            EarthOL.Account.AccountUIBuilder.PlaceTopCenter((RectTransform)m_ReplaceButton.transform, -1770f, 720f, 90f);

            m_DeleteButton = EarthOL.Account.AccountUIBuilder.CreateButton(root, "DeleteButton", "Delete Mouse Dried", 28);
            EarthOL.Account.AccountUIBuilder.PlaceTopCenter((RectTransform)m_DeleteButton.transform, -1880f, 720f, 90f);

            m_Canvas.gameObject.SetActive(true);
        }

        public void Bind()
        {
            if (m_Canvas == null) BuildUi();
            EarthOL.Account.AccountUIBuilder.EnsureEventSystem();
            if (m_ExitButton != null) m_ExitButton.onClick.AddListener(() => ExitClicked?.Invoke());
            if (m_ReplaceButton != null) m_ReplaceButton.onClick.AddListener(() => ReplaceClicked?.Invoke());
            if (m_DeleteButton != null) m_DeleteButton.onClick.AddListener(() => DeleteClicked?.Invoke());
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
    }
}
