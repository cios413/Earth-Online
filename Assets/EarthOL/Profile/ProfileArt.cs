using UnityEngine;

namespace EarthOL.Profile
{
    /// <summary>运行时生成个人中心所需的简单几何贴图与图标（避免依赖外部图片资源）。</summary>
    /// <remarks>内部使用“左上角为原点、y 向下”的坐标，写入时统一翻转，避免图标上下颠倒。</remarks>
    public static class ProfileArt
    {
        public static Sprite ToSprite(Texture2D texture)
        {
            if (texture == null) return null;
            return Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(.5f, .5f));
        }

        /// <summary>优先加载已导入为 Sprite 的资源，找不到时回退到 Texture2D。</summary>
        public static Sprite LoadSprite(string resourcesPath)
        {
            var sprite = Resources.Load<Sprite>(resourcesPath);
            if (sprite != null) return sprite;
            return ToSprite(Resources.Load<Texture2D>(resourcesPath));
        }

        /// <summary>优先加载 Sprite 资源；缺失时用 generator 运行时生成（供未执行预制体生成时兜底）。</summary>
        public static Sprite LoadSprite(string resourcesPath, System.Func<Texture2D> generator)
        {
            var sprite = Resources.Load<Sprite>(resourcesPath);
            if (sprite != null) return sprite;
            var texture = Resources.Load<Texture2D>(resourcesPath);
            if (texture == null && generator != null) texture = generator();
            return ToSprite(texture);
        }

        public static Texture2D Circle(int size, Color fill, Color ring, float ringWidth)
        {
            var texture = NewTexture(size, size);
            var pixels = new Color32[size * size];
            float center = size * .5f;
            float radius = center;
            float inner = Mathf.Max(0f, radius - Mathf.Max(0f, ringWidth));
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(center, center));
                if (d > radius) continue;
                Color color = d >= inner ? ring : fill;
                SetPx(pixels, size, size, x, y, WithAlpha(color, color.a * Mathf.Clamp01(radius - d)));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        public static Texture2D RoundedRect(int width, int height, float radius, Color color)
        {
            var texture = NewTexture(width, height);
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                if (InsideRounded(x + .5f, y + .5f, width, height, radius))
                    SetPx(pixels, width, height, x, y, color);
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        public static Texture2D RoundedTopRect(int width, int height, float radius, Color color)
        {
            var texture = NewTexture(width, height);
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                if (InsideRoundedTop(x + .5f, y + .5f, width, height, radius))
                    SetPx(pixels, width, height, x, y, color);
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        public static Texture2D PersonIcon(int size, Color background, Color foreground)
        {
            var texture = NewTexture(size, size);
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = background;
            float headRadius = size * .20f;
            float headCx = size * .5f, headCy = size * .38f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float fx = x + .5f, fy = y + .5f;
                bool draw = Vector2.Distance(new Vector2(fx, fy), new Vector2(headCx, headCy)) <= headRadius;
                if (!draw && fy >= size * .60f && fy <= size * .82f)
                {
                    float t = (fy - size * .60f) / (size * .22f);
                    float half = size * .16f + size * .20f * (1f - t * t);
                    draw = Mathf.Abs(fx - size * .5f) <= half;
                }
                if (draw) SetPx(pixels, size, size, x, y, foreground);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        public static Texture2D CameraIcon(int size, Color background, Color foreground)
        {
            var texture = NewTexture(size, size);
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = background;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float fx = x + .5f, fy = y + .5f;
                bool body = fx >= size * .12f && fx <= size * .88f && fy >= size * .30f && fy <= size * .78f;
                bool bump = fx >= size * .36f && fx <= size * .64f && fy >= size * .20f && fy <= size * .30f;
                float lensD = Vector2.Distance(new Vector2(fx, fy), new Vector2(size * .5f, size * .54f));
                bool lens = lensD <= size * .20f && lensD >= size * .10f;
                if (body || bump || lens) SetPx(pixels, size, size, x, y, foreground);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        public static Texture2D BookIcon(int size, Color color)
        {
            var texture = NewTexture(size, size);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float fx = x + .5f, fy = y + .5f;
                bool left = fx >= size * .08f && fx <= size * .48f && fy >= size * .14f && fy <= size * .86f;
                bool right = fx >= size * .52f && fx <= size * .92f && fy >= size * .14f && fy <= size * .86f;
                bool spine = fx >= size * .48f && fx <= size * .52f && fy >= size * .14f && fy <= size * .86f;
                if (left || right || spine) SetPx(pixels, size, size, x, y, color);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        public static Texture2D PowerIcon(int size, Color color)
        {
            var texture = NewTexture(size, size);
            var pixels = new Color32[size * size];
            float center = size * .5f, radius = size * .36f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float fx = x + .5f, fy = y + .5f;
                float d = Vector2.Distance(new Vector2(fx, fy), new Vector2(center, center));
                bool ring = d <= radius && d >= radius - size * .07f;
                bool line = Mathf.Abs(fx - center) <= size * .055f && fy <= center && fy >= center - size * .34f;
                if (ring || line) SetPx(pixels, size, size, x, y, color);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        static void SetPx(Color32[] pixels, int width, int height, int x, int y, Color color)
        {
            pixels[(height - 1 - y) * width + x] = color;
        }

        static bool InsideRounded(float x, float y, int width, int height, float radius)
        {
            float min = Mathf.Min(width, height) * .5f;
            float r = Mathf.Clamp(radius, 0f, min);
            if (x < r && y < r) return Vector2.Distance(new Vector2(x, y), new Vector2(r, r)) <= r;
            if (x > width - r && y < r) return Vector2.Distance(new Vector2(x, y), new Vector2(width - r, r)) <= r;
            if (x < r && y > height - r) return Vector2.Distance(new Vector2(x, y), new Vector2(r, height - r)) <= r;
            if (x > width - r && y > height - r) return Vector2.Distance(new Vector2(x, y), new Vector2(width - r, height - r)) <= r;
            return x >= 0f && x <= width && y >= 0f && y <= height;
        }

        static bool InsideRoundedTop(float x, float y, int width, int height, float radius)
        {
            float r = Mathf.Clamp(radius, 0f, width * .5f);
            if (x < r && y < r) return Vector2.Distance(new Vector2(x, y), new Vector2(r, r)) <= r;
            if (x > width - r && y < r) return Vector2.Distance(new Vector2(x, y), new Vector2(width - r, r)) <= r;
            return x >= 0f && x <= width && y >= 0f && y <= height;
        }

        static Texture2D NewTexture(int width, int height)
        {
            return new Texture2D(Mathf.Max(1, width), Mathf.Max(1, height), TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        }

        static Color32 WithAlpha(Color color, float alpha)
        {
            return new Color32((byte)Mathf.RoundToInt(color.r * 255f),
                (byte)Mathf.RoundToInt(color.g * 255f),
                (byte)Mathf.RoundToInt(color.b * 255f),
                (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
        }
    }
}
