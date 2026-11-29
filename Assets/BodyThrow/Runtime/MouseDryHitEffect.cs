using UnityEngine;

namespace EarthOL.BodyThrow
{
    /// <summary>
    /// 老鼠干命中特效：以头部为圆心的大幅度左右摇晃（无骨骼，纯数学旋转），
    /// 并附少量漫画震动线。老鼠干本体（photo-person sheet）由本组件直接驱动，
    /// 附着锚点（root）与 0.16 缩放保持不变。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MouseDryHitEffect : MonoBehaviour
    {
        const int ShakeCount = 4;

        [Header("Swing")]
        [SerializeField] float maxAngle = 25f;
        [SerializeField] float swingSpeed = 7f;
        [SerializeField] float swingDecay = 1.5f;

        [Header("Head pivot")]
        [SerializeField, Range(0.05f, 0.35f)] float headFraction = .18f;

        [Header("Shake lines")]
        [SerializeField] float shakeSize = .045f;
        [SerializeField] Color shakeColor = new Color(1f, .96f, .6f, 1f);

        sealed class Shake
        {
            public Transform transform;
            public MeshRenderer renderer;
            public Material material;
            public Vector2 offset;
            public float angle;
        }

        Transform m_Model;
        Vector3 m_HeadLocal;
        float m_VisualScale = .16f;
        Quaternion m_BaseRotation = Quaternion.identity;
        bool m_BaseCaptured;

        readonly Shake[] m_Shakes = new Shake[ShakeCount];
        Mesh m_QuadMesh;
        Texture2D m_ShakeTexture;
        bool m_Configured;

        public bool IsFinished { get; private set; }

        public void Configure(Transform model, float visualScale)
        {
            m_Model = model;
            m_VisualScale = visualScale;

            var filter = model != null ? model.GetComponentInChildren<MeshFilter>(true) : null;
            if (filter != null && filter.sharedMesh != null)
            {
                Bounds b = filter.sharedMesh.bounds;
                m_HeadLocal = new Vector3(b.center.x, b.max.y - b.size.y * headFraction, b.center.z);
            }
            else
            {
                m_HeadLocal = new Vector3(0f, .3f, 0f);
            }

            Shader shader = LoadShader();
            if (shader == null)
            {
                Debug.LogError("[MouseDryHitEffect] 缺少 EarthOL/PaintSplash Shader。");
                return;
            }

            m_QuadMesh = CreateQuadMesh();
            m_ShakeTexture = GenerateShakeTexture(64);
            BuildShakes(shader);
            m_Configured = true;
        }

        public void RenderImpact(Camera camera, Vector3 cameraLocalPoint, float age, float fade)
        {
            if (!m_Configured || m_Model == null)
                return;

            if (!gameObject.activeSelf)
                gameObject.SetActive(true);

            age = Mathf.Max(0f, age);
            fade = Mathf.Clamp01(fade);
            IsFinished = fade <= .001f;

            if (!m_BaseCaptured)
            {
                m_BaseCaptured = true;
                m_BaseRotation = m_Model.localRotation;
            }

            // 逐渐衰减的弹性摆动：立即向一侧摆到较大角度，随后交替并减弱。
            float theta = maxAngle
                * Mathf.Cos(age * swingSpeed)
                * Mathf.Exp(-age * swingDecay);

            Quaternion swing = Quaternion.Euler(0f, 0f, theta);
            Quaternion nextRotation = swing * m_BaseRotation;
            m_Model.localRotation = nextRotation;
            m_Model.localPosition = (m_BaseRotation * m_HeadLocal) - (nextRotation * m_HeadLocal);

            // 覆盖层本身放在命中点。
            transform.localPosition = cameraLocalPoint;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            // 震动线：摆动幅度越大越明显，随摆动衰减而淡出。
            float intensity = Mathf.Clamp01(Mathf.Abs(theta) / maxAngle);
            Vector2 head = new Vector2(m_HeadLocal.x, m_HeadLocal.y) * m_VisualScale;
            for (int i = 0; i < ShakeCount; i++)
            {
                var shake = m_Shakes[i];
                if (shake == null) continue;
                Vector2 pos = head + shake.offset;
                shake.transform.localPosition = new Vector3(pos.x, pos.y, .002f);
                shake.transform.localRotation = Quaternion.Euler(0f, 0f, shake.angle);
                float size = shakeSize * (0.8f + .3f * intensity);
                var c = shakeColor;
                c.a = intensity * fade;
                shake.material.SetColor("_Color", c);
                shake.transform.localScale = new Vector3(size, size, 1f);
                shake.renderer.enabled = c.a > .004f;
            }
        }

        void BuildShakes(Shader shader)
        {
            Vector2[] offsets =
            {
                new Vector2(-.09f, .02f),
                new Vector2(-.07f, -.02f),
                new Vector2(.09f, .02f),
                new Vector2(.07f, -.02f)
            };
            float[] angles = { 18f, -12f, -18f, 12f };
            for (int i = 0; i < ShakeCount; i++)
            {
                var go = new GameObject("Shake Line " + i, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = m_QuadMesh;
                var renderer = go.GetComponent<MeshRenderer>();
                var material = new Material(shader) { name = "MouseDry shake", hideFlags = HideFlags.DontSave };
                material.mainTexture = m_ShakeTexture;
                material.color = shakeColor;
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.enabled = false;
                m_Shakes[i] = new Shake
                {
                    transform = go.transform,
                    renderer = renderer,
                    material = material,
                    offset = offsets[i],
                    angle = angles[i]
                };
            }
        }

        static Shader LoadShader()
        {
            Material template = Resources.Load<Material>("Throwables/PaintSplash");
            return template != null ? template.shader : Shader.Find("EarthOL/PaintSplash");
        }

        static Mesh CreateQuadMesh()
        {
            var mesh = new Mesh { name = "MouseDry shake quad" };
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

        static Texture2D GenerateShakeTexture(int size)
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
                // 短而细的略微弯曲的线条。
                float curve = v - (0.22f * u * u - 0.12f);
                float alpha = 1f - Mathf.SmoothStep(.035f, .12f, Mathf.Abs(curve));
                float taper = 1f - Mathf.SmoothStep(.55f, 1f, Mathf.Abs(u));
                alpha *= taper;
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
            DestroyOwned(m_ShakeTexture);
            foreach (var s in m_Shakes)
                if (s != null) DestroyOwned(s.material);
        }

        static void DestroyOwned(Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) Destroy(value);
            else DestroyImmediate(value);
        }
    }
}
