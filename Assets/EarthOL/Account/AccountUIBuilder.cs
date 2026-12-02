using UnityEngine;
using UnityEngine.UI;

namespace EarthOL.Account
{
    /// <summary>
    /// 运行时构建 uGUI 账户界面的静态工具。沿用现有 AR 界面的深色底 + 白字 + 青绿按钮风格。
    /// </summary>
    public static class AccountUIBuilder
    {
        static Font s_Font;

        public static Font DefaultFont
        {
            get
            {
                if (s_Font == null)
                {
                    s_Font = Resources.Load<Font>("Fonts/JT171");
                }
                if (s_Font == null)
                {
                    s_Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    if (s_Font == null) s_Font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                return s_Font;
            }
        }

        public static readonly Color Background = new Color(0.078f, 0.063f, 0.106f, 1f);
        public static readonly Color Panel = new Color(0.12f, 0.09f, 0.16f, 0.98f);
        public static readonly Color Field = new Color(0.05f, 0.04f, 0.08f, 1f);
        public static readonly Color Accent = new Color(0.906f, 0.216f, 0.369f, 1f);
        public static readonly Color AccentDark = new Color(0.76f, 0.14f, 0.29f, 1f);
        public static readonly Color AccentDisabled = new Color(0.35f, 0.31f, 0.39f, 1f);
        public static readonly Color White = Color.white;
        public static readonly Color Error = new Color(1f, 0.42f, 0.36f, 1f);
        public static readonly Color Hint = new Color(0.984f, 0.961f, 0.910f, 1f);
        public static readonly Color Placeholder = new Color(0.55f, 0.60f, 0.66f, 1f);
        public const string OpenEye = "◉";
        public const string ClosedEye = "—";

        public static Canvas CreateCanvas(string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 2340f);
            scaler.matchWidthOrHeight = 0f;

            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        /// <summary>
        /// 优先加载已导入为 Sprite 的 UI 资源（编辑器里可直接序列化进预制体，便于手动编辑）；
        /// 找不到 Sprite 时回退到 Texture2D 并在运行时创建 Sprite。
        /// </summary>
        public static Sprite LoadUISprite(string resourceName)
        {
            string localized = EarthOL.Localization.LocalizationManager.IsChinese ? "UI/" : "UI/en/";
            var sprite = Resources.Load<Sprite>(localized + resourceName);
            if (sprite == null) sprite = Resources.Load<Sprite>("UI/" + resourceName);
            if (sprite != null) return sprite;

            var texture = Resources.Load<Texture2D>("UI/" + resourceName);
            if (texture == null) return null;
            return Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 100f);
        }

        public static void SetInputArtwork(InputField input, string artworkName)
        {
            if (input == null) return;
            var image = input.transform.parent.GetComponent<Image>();
            if (image != null) image.sprite = LoadUISprite(artworkName);
            if (input.textComponent != null) input.textComponent.font = DefaultFont;
        }

        public static Rect BoundsInRoot(RectTransform root, Transform child)
        {
            var corners = new Vector3[4];
            ((RectTransform)child).GetWorldCorners(corners);
            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity), max = -min;
            foreach (var corner in corners)
            {
                Vector2 point = root.InverseTransformPoint(corner);
                min = Vector2.Min(min, point); max = Vector2.Max(max, point);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        public static float BottomFromTop(RectTransform root, Transform child) => root.rect.yMax - BoundsInRoot(root, child).yMin;

        public static void MoveBelow(RectTransform root, Transform child, float top)
        {
            var rect = (RectTransform)child;
            float current = root.rect.yMax - BoundsInRoot(root, child).yMax;
            if (current < top) rect.anchoredPosition += Vector2.down * (top - current);
        }

        public static void SetTopInRoot(RectTransform root, Transform child, float top)
        {
            float current = root.rect.yMax - BoundsInRoot(root, child).yMax;
            ((RectTransform)child).anchoredPosition += Vector2.up * (current - top);
        }

        public const int AccountLinkFontSize = 39;

        public static void PlaceAccountLinkAboveButton(RectTransform root, Button link, Button submit, float feedbackBottom)
        {
            const float gap = 12f, height = 64f;
            float top = feedbackBottom + gap;
            PlaceTopCenter((RectTransform)link.transform, -top, 820f, height);
            var label = link.GetComponentInChildren<Text>();
            FormatMessage(label, AccountLinkFontSize);
            label.resizeTextForBestFit = false;
            SetTopInRoot(root, submit.transform, top + height + gap);
        }

        public static void FormatMessage(Text text, int fontSize = 25)
        {
            text.font = DefaultFont;
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 18;
            text.resizeTextMaxSize = fontSize;
            text.raycastTarget = false;
        }

        /// <summary>确保场景中存在 EventSystem（uGUI 按钮/输入框需要它接收输入）。</summary>
        public static void EnsureEventSystem()
        {
            if (UnityEngine.EventSystems.EventSystem.current != null) return;
            var go = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem));
#if ENABLE_INPUT_SYSTEM
            go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            go.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
#endif
        }

        public static Image CreateBackground(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = true;
            return image;
        }

        public static Image CreateArtworkBackground(Transform parent, string name, string resourceName)
        {
            var image = CreateBackground(parent, name, Color.white);
            var sprite = LoadUISprite(resourceName);
            if (sprite == null)
            {
                Debug.LogWarning("[AccountUI] Missing UI artwork: " + resourceName);
                image.color = Background;
                return image;
            }
            image.sprite = sprite;
            image.preserveAspect = false;
            return image;
        }

        public static InputField CreateArtworkInputField(Transform parent, string name, string artworkName,
            InputField.ContentType contentType)
        {
            var sprite = LoadUISprite(artworkName);
            var bgGo = new GameObject(name + "Artwork", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bgGo.transform.SetParent(parent, false);
            var bgImage = bgGo.GetComponent<Image>();
            if (sprite != null)
            {
                bgImage.sprite = sprite;
                bgImage.preserveAspect = true;
            }
            else bgImage.color = Field;
            bgImage.raycastTarget = false;

            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(InputField));
            var rect = (RectTransform)go.transform;
            rect.SetParent(bgGo.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(42f, 10f);
            rect.offsetMax = new Vector2(-42f, -10f);
            var image = go.GetComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0.01f);

            var input = go.GetComponent<InputField>();
            input.contentType = contentType;
            input.lineType = InputField.LineType.SingleLine;
            input.characterLimit = 64;
            var text = CreateFieldChildText(go.transform, "Text", new Color(0.14f, 0.12f, 0.17f, 1f));
            text.fontSize = 32;
            input.textComponent = text;
            input.targetGraphic = image;
            return input;
        }

        public static Button CreateArtworkButton(Transform parent, string name, string artworkName)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            var sprite = LoadUISprite(artworkName);
            if (sprite != null)
            {
                image.sprite = sprite;
                image.preserveAspect = true;
            }
            else image.color = Accent;
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            return button;
        }

        /// <summary>创建铺满父节点的 RectTransform 根节点。</summary>
        public static RectTransform CreateStretchedRoot(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static Text CreateText(Transform parent, string name, string content, int fontSize, Color color, TextAnchor alignment)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = DefaultFont;
            text.text = content;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        public static Button CreateButton(Transform parent, string name, string label, int fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = Accent;
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;

            var colors = button.colors;
            colors.normalColor = Accent;
            colors.highlightedColor = AccentDark;
            colors.pressedColor = AccentDark;
            colors.disabledColor = AccentDisabled;
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            var labelRect = (RectTransform)labelGo.transform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            var text = labelGo.AddComponent<Text>();
            text.font = DefaultFont;
            text.text = label;
            text.fontSize = fontSize;
            text.color = White;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;

            return button;
        }

        public static Button CreateLinkButton(Transform parent, string name, string label, int fontSize)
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
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.08f);
            colors.pressedColor = new Color(1f, 1f, 1f, 0.16f);
            colors.disabledColor = new Color(1f, 1f, 1f, 0f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            var labelRect = (RectTransform)labelGo.transform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            var text = labelGo.AddComponent<Text>();
            text.font = DefaultFont;
            text.text = label;
            text.fontSize = fontSize;
            text.color = Accent;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;

            return button;
        }

        public static InputField CreateInputField(Transform parent, string name, string placeholderText, InputField.ContentType contentType)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = Field;

            var input = go.AddComponent<InputField>();
            input.contentType = contentType;
            input.lineType = InputField.LineType.SingleLine;
            input.characterLimit = 64;

            var text = CreateFieldChildText(go.transform, "Text", White);
            var placeholder = CreateFieldChildText(go.transform, "Placeholder", Placeholder);
            placeholder.fontStyle = FontStyle.Italic;
            placeholder.text = placeholderText;

            input.textComponent = text;
            input.placeholder = placeholder;
            return input;
        }

        /// <summary>在输入框右侧创建“眼睛”切换按钮：默认闭合（密码为圆点），点击后显示明文并睁开。</summary>
        public static Button CreateEyeToggle(InputField target)
        {
            var go = new GameObject("EyeToggle", typeof(RectTransform));
            go.transform.SetParent(target.transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(1f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(-12f, 0f);
            rect.sizeDelta = new Vector2(56f, 56f);

            var image = go.AddComponent<Image>();
            image.color = new Color(0.4862745f, 1f, 0.3098039f, 1f); // 荧光绿背景 #7CFF4F
            image.raycastTarget = true;

            var button = go.AddComponent<Button>();
            button.targetGraphic = image;

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(go.transform, false);
            var labelRect = (RectTransform)labelGo.transform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            var label = labelGo.AddComponent<Text>();
            label.font = DefaultFont;
            label.fontSize = 30;
            label.color = Color.black; // 黑色图标
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            label.text = ClosedEye;

            return button;
        }

        /// <summary>运行期绑定“眼睛”切换逻辑（预制体不序列化代码监听器，故在 Bind 阶段接线）。</summary>
        public static void WireEyeToggle(Button toggle, InputField target)
        {
            if (toggle == null || target == null) return;
            var label = toggle.GetComponentInChildren<Text>();
            var background = toggle.GetComponent<Image>();
            if (background != null) background.color = new Color(0.4862745f, 1f, 0.3098039f, 1f); // 荧光绿背景
            if (label != null) label.color = Color.black; // 黑色图标
            toggle.onClick.RemoveAllListeners();
            toggle.onClick.AddListener(() =>
            {
                bool visible = target.contentType == InputField.ContentType.Standard;
                target.contentType = visible ? InputField.ContentType.Password : InputField.ContentType.Standard;
                if (label != null) label.text = visible ? ClosedEye : OpenEye;
                target.ForceLabelUpdate();
            });
        }

        /// <summary>运行期绑定“输入框有内容时填充奶油色底”效果（预制体不序列化该监听器）。</summary>
        public static void WireInputFillEffect(InputField input)
        {
            if (input == null) return;
            var image = input.targetGraphic as Image;
            if (image == null) return;
            var clear = new Color(1f, 1f, 1f, 0.01f);
            var cream = new Color(0.984f, 0.961f, 0.910f, 1f);
            input.onValueChanged.RemoveAllListeners();
            input.onValueChanged.AddListener(value => image.color = string.IsNullOrEmpty(value) ? clear : cream);
            image.color = string.IsNullOrEmpty(input.text) ? clear : cream;
        }

        static Text CreateFieldChildText(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(18f, 0f);
            rect.offsetMax = new Vector2(-18f, 0f);

            var text = go.AddComponent<Text>();
            text.font = DefaultFont;
            text.fontSize = 34;
            text.color = color;
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>将元素水平居中锚定到画布顶部，y 为距顶部的负偏移（像素）。</summary>
        public static void PlaceTopCenter(RectTransform rect, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        /// <summary>创建左上角大图自转装饰（首页星球），size 为边长（像素）。</summary>
        public static void CreateSpinningDecor(Transform parent, string name, string resourceName, float size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = Vector2.zero;

            var image = go.AddComponent<Image>();
            var sprite = LoadUISprite(resourceName);
            if (sprite != null)
            {
                image.sprite = sprite;
                image.preserveAspect = true;
                image.color = Color.white;
            }
            else
            {
                Debug.LogWarning("[AccountUI] Missing UI artwork: " + resourceName);
                image.color = new Color(1f, 1f, 1f, 0.05f);
            }
            image.raycastTarget = false;
            go.AddComponent<UISpin>();
        }
    }
}
