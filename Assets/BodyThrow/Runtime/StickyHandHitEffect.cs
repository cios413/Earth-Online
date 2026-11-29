using UnityEngine;

namespace EarthOL.BodyThrow
{
    /// <summary>
    /// 粘粘手命中特效：独立覆盖层。
    /// 用程序化贴图表现玩具手掌拍击：短暂冲击环、漫画小星星、以及从手掌边缘
    /// 拉出并缓慢回缩的半透明黏液丝。所有视觉都是独立 Quad，绝不修改粘粘手模型。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StickyHandHitEffect : MonoBehaviour
    {
        const int ThreadCount = 4;
        const int StarCount = 3;

        [Header("Timing")]
        [SerializeField] float slapSeconds = .12f;
        [SerializeField] float reboundSeconds = .23f;
        [SerializeField] float holdSeconds = .85f;

        [Header("Slime threads")]
        [SerializeField] float threadMaxLength = .13f;
        [SerializeField] float threadThickness = .012f;
        [SerializeField] Color threadColor = new Color(.60f, 1f, .35f, .85f);

        [Header("Impact feedback")]
        [SerializeField] float starSize = .05f;
        [SerializeField] Color starColor = new Color(1f, .94f, .42f, 1f);

        sealed class Element
        {
            public Transform transform;
            public MeshRenderer renderer;
            public Material material;
            public Color baseColor;
            public Vector2 direction;
        }

        readonly Element[] m_Threads = new Element[ThreadCount];
        readonly Element[] m_Stars = new Element[StarCount];
        Element m_Ring;

        Mesh m_QuadMesh;
        Texture2D m_ThreadTexture;
        Texture2D m_StarTexture;
        Texture2D m_RingTexture;
        bool m_Configured;

        public bool IsFinished { get; private set; }
        public float TotalImpactSeconds =>
            slapSeconds + reboundSeconds + holdSeconds;

        public void Configure()
        {
            Shader shader = LoadShader();
            if (shader == null)
            {
                Debug.LogError("[StickyHandHitEffect] 缺少 EarthOL/PaintSplash Shader。");
                return;
            }

            m_QuadMesh = CreateQuadMesh();
            m_ThreadTexture = GenerateThreadTexture(64);
            m_StarTexture = GenerateSparkleTexture(64);
            m_RingTexture = GenerateRingTexture(64);

            m_Ring = BuildElement("Slap Ring", shader, m_RingTexture, starColor);
            BuildStars(shader);
            BuildThreads(shader);

            m_Configured = true;
        }

        public void RenderImpact(Camera camera, Vector3 cameraLocalPoint, float age, float fade)
        {
            if (!m_Configured)
                return;

            if (!gameObject.activeSelf)
                gameObject.SetActive(true);

            age = Mathf.Max(0f, age);
            fade = Mathf.Clamp01(fade);
            IsFinished = fade <= .001f;

            transform.localPosition = cameraLocalPoint;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            // 1. 拍击冲击环：快速扩张并淡出。
            float ringT = Mathf.Clamp01(age / (slapSeconds + .10f));
            float ringScale = Mathf.Lerp(.03f, .16f, Mathf.SmoothStep(0f, 1f, ringT));
            SetElement(m_Ring, ringScale, ringScale, 1f - ringT);

            // 2. 漫画小星星：命中瞬间弹出并淡出。
            for (int i = 0; i < StarCount; i++)
            {
                float starAge = Mathf.Max(0f, age - .015f * i);
                float pop = 1f + .6f * Mathf.Exp(-starAge * 22f);
                float starAlpha = 1f - Mathf.SmoothStep(.18f, .55f, starAge);
                float size = starSize * pop;
                SetElement(m_Stars[i], size, size, starAlpha);
                m_Stars[i].transform.localPosition =
                    (Vector3)(m_Stars[i].direction * .075f);
            }

            // 3. 黏液丝：先向外拉长（弹性回弹），再缓慢回缩，之后保持吸附，由外部 fade 在约 7 秒后淡出。
            float stretchT = Mathf.Clamp01(age / (slapSeconds + reboundSeconds));
            float stretch = 1f - Mathf.Pow(1f - stretchT, 2f);
            float settle = Mathf.SmoothStep(
                0f,
                1f,
                Mathf.Clamp01((age - slapSeconds - reboundSeconds) / holdSeconds)
            );
            float length = threadMaxLength * stretch * (1f - .38f * settle);

            for (int i = 0; i < ThreadCount; i++)
            {
                var thread = m_Threads[i];
                if (thread == null) continue;
                float angle = Mathf.Atan2(thread.direction.y, thread.direction.x) * Mathf.Rad2Deg;
                thread.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
                thread.transform.localPosition =
                    (Vector3)(thread.direction * (.035f + length * .5f));
                SetElement(thread, Mathf.Max(.001f, length), threadThickness, fade);
            }
        }

        void BuildStars(Shader shader)
        {
            float[] angles = { 35f, 160f, 280f };
            for (int i = 0; i < StarCount; i++)
            {
                float rad = angles[i] * Mathf.Deg2Rad;
                var star = BuildElement("Slap Star " + i, shader, m_StarTexture, starColor);
                star.direction = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                m_Stars[i] = star;
            }
        }

        void BuildThreads(Shader shader)
        {
            float[] angles = { -25f, 205f, 90f, -90f };
            for (int i = 0; i < ThreadCount; i++)
            {
                float rad = angles[i] * Mathf.Deg2Rad;
                var thread = BuildElement("Slime Thread " + i, shader, m_ThreadTexture, threadColor);
                thread.direction = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                m_Threads[i] = thread;
            }
        }

        Element BuildElement(string name, Shader shader, Texture2D texture, Color color)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = m_QuadMesh;
            var renderer = go.GetComponent<MeshRenderer>();
            var material = new Material(shader)
            {
                name = name,
                hideFlags = HideFlags.DontSave
            };
            material.mainTexture = texture;
            material.color = color;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return new Element
            {
                transform = go.transform,
                renderer = renderer,
                material = material,
                baseColor = color
            };
        }

        static void SetElement(Element element, float sx, float sy, float alpha)
        {
            if (element == null || element.renderer == null || element.material == null)
                return;
            element.transform.localScale = new Vector3(sx, sy, 1f);
            var c = element.baseColor;
            c.a = alpha;
            element.material.SetColor("_Color", c);
            element.renderer.enabled = alpha > .004f && sx > .0001f;
        }

        static Shader LoadShader()
        {
            Material template = Resources.Load<Material>("Throwables/PaintSplash");
            return template != null ? template.shader : Shader.Find("EarthOL/PaintSplash");
        }

        static Mesh CreateQuadMesh()
        {
            var mesh = new Mesh { name = "Effect quad" };
            mesh.vertices = new[]
            {
                new Vector3(-.5f, -.5f, 0f),
                new Vector3(.5f, -.5f, 0f),
                new Vector3(-.5f, .5f, 0f),
                new Vector3(.5f, .5f, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            };
            mesh.triangles = new[] { 0, 1, 2, 1, 3, 2 };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            return mesh;
        }

        static Texture2D GenerateThreadTexture(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float half = (size - 1) * .5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x - half) / half;
                float v = (y - half) / half;
                float band = Mathf.Abs(v);
                float taper = Mathf.SmoothStep(0f, 1f, Mathf.Abs(u) * 1.7f);
                float alpha = (1f - Mathf.SmoothStep(.03f, .10f, band)) * (1f - .72f * taper);
                pixels[y * size + x] = new Color32(
                    255, 255, 255,
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f)
                );
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        static Texture2D GenerateSparkleTexture(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float half = (size - 1) * .5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x - half) / half;
                float v = (y - half) / half;
                float core = Mathf.Exp(-(u * u + v * v) * 22f);
                float rayH = Mathf.Exp(-(v * v) * 70f - Mathf.Abs(u) * 2.6f);
                float rayV = Mathf.Exp(-(u * u) * 70f - Mathf.Abs(v) * 2.6f);
                float alpha = Mathf.Clamp01(Mathf.Max(core, rayH, rayV));
                pixels[y * size + x] = new Color32(
                    255, 255, 255,
                    (byte)Mathf.RoundToInt(alpha * 255f)
                );
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        static Texture2D GenerateRingTexture(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float half = (size - 1) * .5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x - half) / half;
                float v = (y - half) / half;
                float r = Mathf.Sqrt(u * u + v * v);
                float ring = Mathf.Abs(r - .68f);
                float alpha = 1f - Mathf.SmoothStep(.025f, .09f, ring);
                pixels[y * size + x] = new Color32(
                    255, 255, 255,
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f)
                );
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        void OnDestroy()
        {
            DestroyOwned(m_QuadMesh);
            DestroyOwned(m_ThreadTexture);
            DestroyOwned(m_StarTexture);
            DestroyOwned(m_RingTexture);
            foreach (var e in m_Threads) if (e != null) DestroyOwned(e.material);
            foreach (var e in m_Stars) if (e != null) DestroyOwned(e.material);
            if (m_Ring != null) DestroyOwned(m_Ring.material);
        }

        static void DestroyOwned(Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) Destroy(value);
            else DestroyImmediate(value);
        }
    }
}
