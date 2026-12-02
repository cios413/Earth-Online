using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EarthOL.Profile
{
    /// <summary>截图全屏预览：关闭、左右切换、保存到系统相册、删除。</summary>
    public sealed class ScreenshotPreviewController : MonoBehaviour
    {
        static readonly Color Background = new Color(0.078f, 0.063f, 0.106f, 1f); // #14101B
        static readonly Color Rose = new Color(0.906f, 0.216f, 0.369f, 1f); // #E7375E
        static readonly Color Purple = new Color(0.608f, 0.302f, 1f, 1f); // #9B4DFF
        static readonly Color Cream = new Color(0.984f, 0.961f, 0.910f, 1f);

        public static ScreenshotPreviewController Instance { get; private set; }
        public static bool BlocksGameUi => Instance != null && Instance.Canvas != null && Instance.Canvas.gameObject.activeSelf;

        GameScreenshotStore m_Store;
        List<ScreenshotEntry> m_Entries = new List<ScreenshotEntry>();
        int m_Index = -1;
        float m_ToastUntil;
        bool m_Saving;

        [SerializeField] Canvas m_Canvas;
        [SerializeField] Image m_Image;
        [SerializeField] Text m_Counter;
        [SerializeField] Button m_SaveButton;
        [SerializeField] GameObject m_ConfirmPanel;
        [SerializeField] Text m_Toast;
        [SerializeField] Button m_CloseButton;
        [SerializeField] Button m_PrevButton;
        [SerializeField] Button m_NextButton;
        [SerializeField] Button m_DeleteButton;
        [SerializeField] Button m_CancelButton;
        [SerializeField] Button m_ConfirmButton;

        public Canvas Canvas => m_Canvas;
        public event System.Action Changed;

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        public void Configure(GameScreenshotStore store) => m_Store = store;

        /// <summary>构建视觉结构并回填序列化引用。编辑器生成预制体时调用。</summary>
        public void BuildUi()
        {
            m_Canvas = EarthOL.Account.AccountUIBuilder.CreateCanvas("ScreenshotPreviewCanvas", 310);
            m_Canvas.transform.SetParent(transform, false);
            var scaler = m_Canvas.GetComponent<CanvasScaler>();
            if (scaler != null) scaler.matchWidthOrHeight = 0f;
            var root = EarthOL.Account.AccountUIBuilder.CreateStretchedRoot(m_Canvas.transform, "Root");
            EarthOL.Account.AccountUIBuilder.CreateBackground(root, "Background", Background);

            const float pad = 36f;
            const float topInset = 150f;
            const float bottomInset = 260f;
            const float sideInset = 170f;
            const float border = 8f;

            // 白色描边框（截图整体比边框小一圈，露出白色边）。
            var frame = new GameObject("Frame", typeof(RectTransform));
            frame.transform.SetParent(root, false);
            var frameRect = (RectTransform)frame.transform;
            frameRect.anchorMin = Vector2.zero;
            frameRect.anchorMax = Vector2.one;
            frameRect.offsetMin = new Vector2(sideInset, bottomInset);
            frameRect.offsetMax = new Vector2(-sideInset, -topInset);
            var frameImage = frame.AddComponent<Image>();
            frameImage.color = Color.white;
            frameImage.raycastTarget = false;

            var imageGo = new GameObject("PreviewImage", typeof(RectTransform));
            imageGo.transform.SetParent(frame.transform, false);
            var imageRect = (RectTransform)imageGo.transform;
            imageRect.anchorMin = Vector2.zero;
            imageRect.anchorMax = Vector2.one;
            imageRect.offsetMin = new Vector2(border, border);
            imageRect.offsetMax = new Vector2(-border, -border);
            m_Image = imageGo.AddComponent<Image>();
            m_Image.color = Color.white;
            m_Image.preserveAspect = true;
            m_Image.raycastTarget = false;

            m_CloseButton = MakeGlyphButton(root, "CloseButton", "×", 62, Cream);
            Place(m_CloseButton.transform, Vector2.one, Vector2.one, Vector2.one,
                new Vector2(-pad, -pad), new Vector2(108f, 108f));

            float arrowWidth = 120f;
            float arrowHeight = 160f;
            float arrowOffset = sideInset - arrowWidth - 24f;
            m_PrevButton = MakeButton(root, "PrevButton", "<", 76, Cream);
            Place(m_PrevButton.transform, new Vector2(0f, .5f), new Vector2(0f, .5f), new Vector2(0f, .5f),
                new Vector2(arrowOffset, 0f), new Vector2(arrowWidth, arrowHeight));

            m_NextButton = MakeButton(root, "NextButton", ">", 76, Cream);
            Place(m_NextButton.transform, new Vector2(1f, .5f), new Vector2(1f, .5f), new Vector2(1f, .5f),
                new Vector2(-arrowOffset, 0f), new Vector2(arrowWidth, arrowHeight));

            m_SaveButton = MakeButton(root, "SaveButton", "Save Locally", 30, Rose);
            Place(m_SaveButton.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(pad, 34f), new Vector2(470f, 112f));

            m_DeleteButton = MakeButton(root, "DeleteButton", "Delete Screenshot", 30, Purple);
            Place(m_DeleteButton.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-pad, 34f), new Vector2(470f, 112f));

            m_Counter = EarthOL.Account.AccountUIBuilder.CreateText(root, "Counter", string.Empty, 24, Cream, TextAnchor.UpperCenter);
            Place(m_Counter.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(.5f, 1f),
                new Vector2(0f, -topInset * .5f), new Vector2(0f, 44f));
            ((RectTransform)m_Counter.transform).offsetMin = new Vector2(0f, 0f);
            ((RectTransform)m_Counter.transform).offsetMax = new Vector2(0f, 0f);

            m_Toast = EarthOL.Account.AccountUIBuilder.CreateText(root, "Toast", string.Empty, 28, Cream, TextAnchor.MiddleCenter);
            Place(m_Toast.transform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(.5f, .5f),
                Vector2.zero, Vector2.zero);
            m_Toast.enabled = false;

            BuildConfirmPanel(root);
            // 预制体里保持可见，便于在 Prefab Mode 查看/编辑；运行期由 Bind() 收尾时隐藏。
            m_Canvas.gameObject.SetActive(true);
            m_ConfirmPanel.SetActive(false);
        }

        /// <summary>运行期绑定事件（预制体不序列化代码监听器）。</summary>
        public void Bind()
        {
            if (m_Canvas == null) BuildUi();
            if (m_CloseButton != null)
                Place(m_CloseButton.transform, Vector2.one, Vector2.one, Vector2.one,
                    new Vector2(-36f, -36f), new Vector2(108f, 108f));
            if (m_CloseButton != null) m_CloseButton.onClick.AddListener(Hide);
            if (m_PrevButton != null) m_PrevButton.onClick.AddListener(Prev);
            if (m_NextButton != null) m_NextButton.onClick.AddListener(Next);
            if (m_SaveButton != null) m_SaveButton.onClick.AddListener(SaveToGallery);
            if (m_DeleteButton != null) m_DeleteButton.onClick.AddListener(RequestDelete);
            if (m_CancelButton != null) m_CancelButton.onClick.AddListener(() => m_ConfirmPanel.SetActive(false));
            if (m_ConfirmButton != null) m_ConfirmButton.onClick.AddListener(ConfirmDelete);
            EarthOL.Localization.UILocalizer.ApplyGlobal();

            if (m_Canvas != null) m_Canvas.gameObject.SetActive(false);
        }

        void BuildConfirmPanel(RectTransform root)
        {
            m_ConfirmPanel = new GameObject("ConfirmPanel", typeof(RectTransform));
            m_ConfirmPanel.transform.SetParent(root, false);
            var panelRect = (RectTransform)m_ConfirmPanel.transform;
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;
            var shade = m_ConfirmPanel.AddComponent<Image>();
            shade.color = new Color(0f, 0f, 0f, .72f);
            shade.raycastTarget = true;

            var box = new GameObject("Box", typeof(RectTransform));
            box.transform.SetParent(m_ConfirmPanel.transform, false);
            var boxRect = (RectTransform)box.transform;
            boxRect.anchorMin = new Vector2(.5f, .5f);
            boxRect.anchorMax = new Vector2(.5f, .5f);
            boxRect.sizeDelta = new Vector2(760f, 300f);
            var boxImage = box.AddComponent<Image>();
            boxImage.color = new Color(.12f, .10f, .17f, 1f);
            boxImage.raycastTarget = true;

            var label = EarthOL.Account.AccountUIBuilder.CreateText(box.transform, "Label", "Delete this screenshot?", 30, Cream, TextAnchor.MiddleCenter);
            Place(label.transform, new Vector2(0f, .55f), new Vector2(1f, 1f), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            ((RectTransform)label.transform).offsetMin = Vector2.zero;
            ((RectTransform)label.transform).offsetMax = Vector2.zero;

            m_CancelButton = MakeButton(box.transform, "CancelButton", "Cancel", 28, Purple);
            Place(m_CancelButton.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(20f, 20f), new Vector2(330f, 100f));

            m_ConfirmButton = MakeButton(box.transform, "ConfirmButton", "Confirm Delete", 28, Rose);
            Place(m_ConfirmButton.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-20f, 20f), new Vector2(330f, 100f));

            m_ConfirmPanel.SetActive(false);
        }

        public void Show(List<ScreenshotEntry> entries, int index)
        {
            if (m_Canvas == null) BuildUi();
            m_Entries = entries != null ? new List<ScreenshotEntry>(entries) : new List<ScreenshotEntry>();
            m_Index = m_Entries.Count > 0 ? Mathf.Clamp(index, 0, m_Entries.Count - 1) : -1;
            m_Canvas.gameObject.SetActive(true);
            m_ConfirmPanel.SetActive(false);
            UpdateInputBlock();
            LoadCurrent();
        }

        public void Hide()
        {
            DestroyCurrentTexture();
            if (m_Canvas != null) m_Canvas.gameObject.SetActive(false);
            UpdateInputBlock();
        }

        void LoadCurrent()
        {
            DestroyCurrentTexture();
            if (m_Index < 0 || m_Index >= m_Entries.Count)
            {
                Hide();
                return;
            }
            var texture = m_Store != null ? m_Store.LoadFull(m_Entries[m_Index]) : null;
            if (texture != null)
            {
                m_Image.sprite = ProfileArt.ToSprite(texture);
                m_Image.enabled = true;
            }
            else
            {
                m_Image.enabled = false;
            }
            m_Counter.text = (m_Index + 1) + " / " + m_Entries.Count;
        }

        void Next()
        {
            if (m_Index >= m_Entries.Count - 1) return;
            m_Index++;
            LoadCurrent();
        }

        void Prev()
        {
            if (m_Index <= 0) return;
            m_Index--;
            LoadCurrent();
        }

        void SaveToGallery()
        {
            if (m_Saving || m_Index < 0 || m_Index >= m_Entries.Count) return;
            m_Saving = true;
            m_SaveButton.interactable = false;
            try
            {
                var bytes = m_Store != null ? m_Store.LoadFullBytes(m_Entries[m_Index]) : null;
                if (bytes == null)
                {
                    ShowToast("Save failed: image read error");
                    return;
                }
                string name = "EarthOnline_" + (m_Entries[m_Index].createdAt > 0
                    ? m_Entries[m_Index].createdAt.ToString() : System.DateTime.UtcNow.Ticks.ToString());
                ShowToast(MediaStoreSaver.SavePngToGallery(bytes, name) ? "Saved to gallery" : "Save failed");
            }
            finally
            {
                m_Saving = false;
                m_SaveButton.interactable = true;
            }
        }

        void RequestDelete() => m_ConfirmPanel.SetActive(true);

        void ConfirmDelete()
        {
            m_ConfirmPanel.SetActive(false);
            if (m_Index < 0 || m_Index >= m_Entries.Count || m_Store == null) return;
            m_Store.Delete(m_Entries[m_Index]);
            Changed?.Invoke();
            m_Entries.RemoveAt(m_Index);
            if (m_Entries.Count == 0)
            {
                Hide();
                return;
            }
            if (m_Index >= m_Entries.Count) m_Index = m_Entries.Count - 1;
            LoadCurrent();
        }

        void ShowToast(string message)
        {
            m_Toast.text = message;
            m_Toast.enabled = true;
            m_ToastUntil = Time.unscaledTime + 1.2f;
        }

        void Update()
        {
            if (m_Toast != null && m_Toast.enabled && Time.unscaledTime >= m_ToastUntil) m_Toast.enabled = false;
        }

        void DestroyCurrentTexture()
        {
            if (m_Image != null && m_Image.sprite != null)
            {
                if (m_Image.sprite.texture != null) Destroy(m_Image.sprite.texture);
                Destroy(m_Image.sprite);
            }
            if (m_Image != null) m_Image.sprite = null;
        }

        public static void UpdateInputBlock()
        {
            BodyThrow.BodyPointerFrame.InputBlocked = ProfileCenterController.BlocksGameUi || BlocksGameUi;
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
            colors.pressedColor = color * .7f;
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

        static Button MakeGlyphButton(Transform parent, string name, string glyph, int fontSize, Color glyphColor)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f);
            image.raycastTarget = true;
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0f);
            colors.highlightedColor = new Color(1f, 1f, 1f, .12f);
            colors.pressedColor = new Color(1f, 1f, 1f, .24f);
            colors.disabledColor = new Color(1f, 1f, 1f, 0f);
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
            text.text = glyph;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.color = glyphColor;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            return button;
        }

        static void Place(Transform transform, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            var rect = (RectTransform)transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
        }
    }
}
