using EarthOL.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace EarthOL.ARCore
{
    /// <summary>
    /// 模式加载界面：全屏背景 loading.png + 底部「loading」文字 + 中间绕几何中心旋转的 63.png。
    /// 由 ARCoreModeOverlay 在模式加载期间显示，加载完成后用圆形转场盖过去。
    /// </summary>
    public sealed class LoadingUI : MonoBehaviour
    {
        [SerializeField] Canvas m_Canvas;
        [SerializeField] RectTransform m_Spinner;
        [SerializeField] Text m_Label;

        public bool IsBuilt => m_Canvas != null;

        public void BuildUi()
        {
            m_Canvas = EarthOL.Account.AccountUIBuilder.CreateCanvas("LoadingCanvas", 600);
            m_Canvas.transform.SetParent(transform, false);
            var root = EarthOL.Account.AccountUIBuilder.CreateStretchedRoot(m_Canvas.transform, "Root");

            EarthOL.Account.AccountUIBuilder.CreateArtworkBackground(root, "Background", "loading");

            // 中间旋转素材
            var spinnerGo = new GameObject("Spinner", typeof(RectTransform));
            spinnerGo.transform.SetParent(root, false);
            var spinnerImage = spinnerGo.AddComponent<Image>();
            var spinnerSprite = EarthOL.Account.AccountUIBuilder.LoadUISprite("63");
            if (spinnerSprite != null) { spinnerImage.sprite = spinnerSprite; spinnerImage.preserveAspect = true; spinnerImage.color = Color.white; }
            spinnerImage.raycastTarget = false;
            m_Spinner = (RectTransform)spinnerGo.transform;
            m_Spinner.anchorMin = m_Spinner.anchorMax = new Vector2(.5f, .5f);
            m_Spinner.pivot = new Vector2(.5f, .5f);
            m_Spinner.anchoredPosition = Vector2.zero;
            m_Spinner.sizeDelta = new Vector2(260f, 260f);

            // 底部 loading 文字
            m_Label = EarthOL.Account.AccountUIBuilder.CreateText(root, "Label", LocalizationManager.T("loading"), 36, Color.white, TextAnchor.MiddleCenter);
            EarthOL.Account.AccountUIBuilder.PlaceTopCenter((RectTransform)m_Label.transform, -2050f, 1080f, 80f);

            m_Canvas.gameObject.SetActive(false);
        }

        public void Show()
        {
            if (m_Canvas == null) BuildUi();
            if (m_Label != null) m_Label.text = LocalizationManager.T("loading");
            m_Canvas.gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (m_Canvas != null) m_Canvas.gameObject.SetActive(false);
        }

        void Update()
        {
            if (m_Canvas != null && m_Canvas.gameObject.activeSelf && m_Spinner != null)
                m_Spinner.Rotate(0f, 0f, -130f * Time.unscaledDeltaTime);
        }
    }
}
