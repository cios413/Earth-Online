using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EarthOL.Localization
{
    /// <summary>
    /// 全局本地化应用器：语言切换时遍历场景里的 Text / Image，按本地化表刷新。
    /// 文字用「英→中 / 中→英」双向表；图片按语言从 UI/en/ 或 UI/ 加载（英文缺省回退中文）。
    /// 启动时自动创建常驻对象并监听 <see cref="LocalizationManager.LanguageChanged"/>。
    /// </summary>
    public sealed class UILocalizer : MonoBehaviour
    {
        static readonly HashSet<string> LocalizableImages = new HashSet<string>
        {
            "01-start", "02-register", "02-register-background", "03-login", "mode-bg", "mode-background", "07-result", "youwin",
            "login-confirm", "login-nick", "login-pass",
            "login-username", "login-password",
            "reg-confirm", "reg-confirmpass", "reg-nick", "reg-pass", "reg-avatar",
            "settings-tier", "settings-vibrate", "settings-logout",
            "资源 52", "资源 53",
        };

        static UILocalizer s_Instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoInit()
        {
            if (s_Instance != null) return;
            var go = new GameObject("Localization");
            Object.DontDestroyOnLoad(go);
            s_Instance = go.AddComponent<UILocalizer>();
        }

        void OnEnable() => LocalizationManager.LanguageChanged += ApplyGlobal;
        void OnDisable() => LocalizationManager.LanguageChanged -= ApplyGlobal;
        void Start() => ApplyGlobal();

        public static void ApplyGlobal()
        {
            bool chinese = LocalizationManager.IsChinese;

            foreach (var text in Object.FindObjectsOfType<Text>(true))
            {
                if (text == null) continue;
                var input = text.GetComponentInParent<InputField>();
                if (input != null && text == input.textComponent) continue;
                string cur = text.text;
                string next = chinese ? LocalizationManager.T(cur) : LocalizationManager.ToEnglish(cur);
                if (!string.IsNullOrEmpty(next) && next != cur)
                {
                    text.text = next;
                    text.font = EarthOL.Account.AccountUIBuilder.DefaultFont;
                }
            }

            foreach (var image in Object.FindObjectsOfType<Image>(true))
            {
                if (image == null || image.sprite == null) continue;
                if (!LocalizableImages.Contains(image.sprite.name)) continue;
                string name = image.sprite.name;
                string path = chinese ? "UI/" + name : "UI/en/" + name;
                var sprite = Resources.Load<Sprite>(path);
                if (sprite == null) sprite = Resources.Load<Sprite>("UI/" + name);
                if (sprite != null) image.sprite = sprite;
            }
        }
    }
}
