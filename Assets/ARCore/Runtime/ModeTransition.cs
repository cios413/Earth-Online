using UnityEngine;

namespace EarthOL.ARCore
{
    /// <summary>模式选择时的圆形放大转场（自由=荧光绿，战斗=荧光紫）。</summary>
    [DisallowMultipleComponent]
    public sealed class ModeTransition : MonoBehaviour
    {
        const float Duration = 0.35f;

        Texture2D m_Circle;
        Color m_Color = Color.white;
        float m_StartTime = -1f;
        System.Action m_OnCovered;

        public bool Playing => m_OnCovered != null;

        /// <summary>播放圆形放大转场；圆形盖满屏幕后调用 onCovered。</summary>
        public void Play(Color color, System.Action onCovered)
        {
            m_Color = color;
            m_OnCovered = onCovered;
            m_StartTime = Time.unscaledTime;
        }

        void OnGUI()
        {
            if (m_OnCovered == null) return;

            float cover = Mathf.Clamp01((Time.unscaledTime - m_StartTime) / Duration);
            float maxRadius = Mathf.Max(Screen.width, Screen.height) * 0.75f;
            float radius = Mathf.Lerp(0.02f, maxRadius, cover);

            if (m_Circle == null) m_Circle = CreateCircle();

            var previous = GUI.color;
            GUI.color = m_Color;
            GUI.DrawTexture(new Rect(Screen.width * 0.5f - radius, Screen.height * 0.5f - radius,
                radius * 2f, radius * 2f), m_Circle);
            GUI.color = previous;

            if (cover >= 1f)
            {
                var action = m_OnCovered;
                m_OnCovered = null;
                action?.Invoke();
            }
        }

        static Texture2D CreateCircle()
        {
            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            var center = new Vector2(size * 0.5f, size * 0.5f);
            float radius = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                    pixels[y * size + x] = d <= radius ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            texture.wrapMode = TextureWrapMode.Clamp;
            return texture;
        }
    }
}
