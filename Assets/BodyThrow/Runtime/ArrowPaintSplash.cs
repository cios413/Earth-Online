using UnityEngine;

namespace EarthOL.BodyThrow
{
    /// <summary>
    /// 箭命中特效：独立覆盖层，只保留少量不规则的三色颜料液滴。
    /// 命中瞬间液滴向外飞溅，整个液滴群先向上减速、再受重力下落，并在下落过程中淡出。
    /// 不再创建主颜料片 Quad，彻底移除此前出现的方形贴图视觉。
    /// 命中前覆盖层保持禁用，不渲染任何像素。
    /// 复用 MeshRenderer + 透明 Shader 的 3D 透明渲染管线。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArrowPaintSplash : MonoBehaviour
    {
        const int DropletSystemCount = 3;

        [Header("Motion")]
        [SerializeField] float riseSeconds = .3f;
        [SerializeField] float fallSeconds = .8f;
        [SerializeField] float peakHeight = .09f;

        [Header("Droplets")]
        [SerializeField] float dropSizeMin = .018f;
        [SerializeField] float dropSizeMax = .04f;
        [SerializeField] float dropSpeedMin = .18f;
        [SerializeField] float dropSpeedMax = .45f;

        readonly ParticleSystem[] m_Droplets = new ParticleSystem[DropletSystemCount];
        Material m_DropletMaterial;
        Texture2D m_DropletTexture;
        bool m_Configured;
        bool m_HitLogged;
        bool m_FinishedLogged;

        static readonly Color[] Palette =
        {
            new Color(.22f, .82f, 1f),
            new Color(1f, .24f, .62f),
            new Color(.56f, .34f, 1f)
        };

        public bool IsFinished { get; private set; }

        public float TotalImpactSeconds => riseSeconds + fallSeconds;

        public void Configure()
        {
            // 优先从 Resources 加载引用该 Shader 的材质，确保 Android 打包时
            // EarthOL/PaintSplash 不会被裁剪掉（否则 Shader.Find 会返回 null）。
            Material template = Resources.Load<Material>(
                "Throwables/PaintSplash"
            );

            Shader shader = template != null
                ? template.shader
                : Shader.Find("EarthOL/PaintSplash");

            if (shader == null)
            {
                Debug.LogError(
                    "[ArrowPaintSplash] 缺少 EarthOL/PaintSplash Shader，箭命中特效不显示。"
                );
                return;
            }

            m_DropletTexture = GenerateDropletTexture(64);
            if (!BuildDroplets(shader))
                return;

            m_Configured = true;
            Debug.Log("[ArrowPaintSplash] overlay created");
        }

        public void RenderImpact(Camera camera, Vector3 cameraLocalPoint, float age, float fade)
        {
            if (!m_Configured)
                return;

            // 命中前覆盖层保持禁用，第一次命中时才激活，确保投掷与飞行阶段无任何像素。
            if (!gameObject.activeSelf)
                gameObject.SetActive(true);

            age = Mathf.Max(0f, age);
            fade = Mathf.Clamp01(fade);
            IsFinished = fade <= .001f;

            if (!m_HitLogged)
            {
                m_HitLogged = true;
                Debug.Log("[ArrowPaintSplash] hit received");
            }

            if (IsFinished && !m_FinishedLogged)
            {
                m_FinishedLogged = true;
                Debug.Log("[ArrowPaintSplash] effect finished");
            }

            // 抛物线：整个液滴群先向上减速上升，再受重力下落。
            float yOffset;
            if (age < riseSeconds)
            {
                float t = age / riseSeconds;
                yOffset = peakHeight * (1f - (1f - t) * (1f - t));
            }
            else
            {
                float fallTime = Mathf.Min(age - riseSeconds, fallSeconds);
                float gravity = 2f * peakHeight / (fallSeconds * fallSeconds) * 1.15f;
                yOffset = peakHeight - .5f * gravity * fallTime * fallTime;
            }

            // 略放到箭尖之后，保证箭矢主体始终画在颜料上方。
            transform.localPosition = new Vector3(
                cameraLocalPoint.x,
                cameraLocalPoint.y + yOffset,
                cameraLocalPoint.z + .003f
            );

            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            if (m_DropletMaterial != null)
            {
                var tint = Color.white;
                tint.a = fade;
                m_DropletMaterial.SetColor("_Color", tint);

                if (fade > .5f)
                {
                    for (int i = 0; i < DropletSystemCount; i++)
                        if (m_Droplets[i] != null && !m_Droplets[i].isPlaying)
                            m_Droplets[i].Play();
                }
            }
        }

        bool BuildDroplets(Shader shader)
        {
            m_DropletMaterial = new Material(shader)
            {
                name = "Arrow paint droplets",
                hideFlags = HideFlags.DontSave
            };

            m_DropletMaterial.mainTexture = m_DropletTexture;
            m_DropletMaterial.color = Color.white;

            for (int c = 0; c < DropletSystemCount; c++)
            {
                var go = new GameObject("Paint Droplets " + c, typeof(ParticleSystem));
                go.transform.SetParent(transform, false);
                go.transform.localPosition = Vector3.zero;

                var ps = go.GetComponent<ParticleSystem>();
                var main = ps.main;
                main.playOnAwake = false;
                main.loop = false;
                main.startLifetime = 8f;
                main.startSpeed = new ParticleSystem.MinMaxCurve(dropSpeedMin, dropSpeedMax);
                main.startSize = new ParticleSystem.MinMaxCurve(dropSizeMin, dropSizeMax);
                main.maxParticles = 8;
                main.gravityModifier = 0f;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.scalingMode = ParticleSystemScalingMode.Local;
                main.startColor = Palette[c];

                var emission = ps.emission;
                emission.enabled = true;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[]
                {
                    new ParticleSystem.Burst(0f, (short)3)
                });

                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = .035f;

                // 液滴快速飞溅后迅速减速，避免在约 7 秒的生命周期内飞得太远。
                var limit = ps.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.dampen = 2f;

                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.sharedMaterial = m_DropletMaterial;

                m_Droplets[c] = ps;
            }

            return true;
        }

        static Texture2D GenerateDropletTexture(int size)
        {
            // 独立的小型不规则水滴，白色 + Alpha 掩码，由粒子 startColor 着色。
            var texture = new Texture2D(
                size,
                size,
                TextureFormat.RGBA32,
                false
            )
            {
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color32[size * size];
            float half = (size - 1) * .5f;

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x - half) / half;
                float v = (y - half) / half;
                // 纵向拉长，呈现水滴/飞溅细长感。
                float r = Mathf.Sqrt(u * u + v * v * 1.5f);
                float theta = Mathf.Atan2(v, u);

                float radius =
                    .58f +
                    .16f * Mathf.Sin(theta * 3f + 1.2f) +
                    .09f * Mathf.Sin(theta * 7f + 2.8f);

                float edge = .16f;
                float alpha = 1f - Mathf.SmoothStep(
                    radius - edge,
                    radius + edge,
                    r
                );

                pixels[y * size + x] = new Color32(
                    255,
                    255,
                    255,
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f)
                );
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        void OnDestroy()
        {
            DestroyOwned(m_DropletMaterial);
            DestroyOwned(m_DropletTexture);
        }

        static void DestroyOwned(Object value)
        {
            if (value == null)
                return;

            if (Application.isPlaying)
                Destroy(value);
            else
                DestroyImmediate(value);
        }
    }
}
