using UnityEngine;

namespace EarthOL.BodyThrow
{
    /// <summary>
    /// 外星人玩偶命中特效：独立覆盖层。
    /// 命中瞬间直接出现完整的不规则荧光绿黏液爆浆：
    /// - 主体在第一帧就达到完整尺寸，不从小圆点慢慢长大。
    /// - 少量黏液团块从主体周围快速向外飞溅。
    /// - 黏液短暂保持形状，带有轻微软弹抖动和下坠尾迹。
    /// - 外部通过 fade 参数控制整体生命周期（约 8 秒后淡出）。
    /// 只管理自己的黏液 Quad，绝不读取或修改被命中投掷物模型及其附着逻辑。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AlienSlimeBurst : MonoBehaviour
    {
        const int MaxBlobs = 8;

        [Header("Animation")]
        [SerializeField] float expandSeconds = .06f;
        [SerializeField] float settleSeconds = .70f;

        [Header("Size")]
        [SerializeField] float peakRadius = .08f;

        [Header("Splash")]
        [SerializeField] float dropSpeedMin = .04f;
        [SerializeField] float dropSpeedMax = .10f;
        [SerializeField] float dropSizeMin = .012f;
        [SerializeField] float dropSizeMax = .028f;

        readonly Vector4[] m_Blobs = new Vector4[MaxBlobs];
        readonly Vector4[] m_Colors = new Vector4[MaxBlobs];
        readonly Vector2[] m_DropDirections = new Vector2[MaxBlobs];
        readonly float[] m_DropSpeeds = new float[MaxBlobs];
        readonly float[] m_DropSizes = new float[MaxBlobs];

        Material m_Material;
        Mesh m_Mesh;
        MeshRenderer m_Renderer;

        Color m_BaseColor = new Color(.46f, 1f, .22f, 1f);
        Color m_DarkColor = new Color(.18f, .68f, .09f, 1f);

        bool m_Configured;

        public bool IsFinished { get; private set; }

        public void Configure(Color slimeColor)
        {
            m_BaseColor = slimeColor.a > 0f
                ? slimeColor
                : new Color(.46f, 1f, .22f, 1f);

            m_DarkColor = Color.Lerp(
                m_BaseColor,
                new Color(.06f, .32f, .02f, 1f),
                .58f
            );

            if (!BuildQuad())
                return;

            SeedDrops();
            m_Configured = true;
        }

        public void RenderImpact(Camera camera, Vector3 cameraLocalPoint, float age, float fade)
        {
            if (!m_Configured || m_Renderer == null)
                return;

            age = Mathf.Max(0f, age);
            fade = Mathf.Clamp01(fade);
            IsFinished = fade <= .001f;

            // 轻微软弹抖动，随时间逐渐减弱。
            float jiggle =
                1f +
                .045f *
                Mathf.Sin(age * 18f) *
                Mathf.Exp(-age * 2.8f);

            // 主体第一帧就显示完整尺寸，外部 fade 控制整体淡出。
            float mainRadius =
                peakRadius *
                jiggle *
                fade;

            Vector2 center = new Vector2(
                cameraLocalPoint.x,
                cameraLocalPoint.y
            );

            Vector2 min = center;
            Vector2 max = center;

            int count = 0;

            // 1. 主体黏液
            if (mainRadius > .0004f)
            {
                float settleProgress = Mathf.Clamp01(
                    (age - expandSeconds) / settleSeconds
                );

                float tail =
                    mainRadius *
                    (.28f + .18f * settleProgress);

                m_Blobs[count] = new Vector4(
                    center.x,
                    center.y,
                    mainRadius,
                    tail
                );

                m_Colors[count] = new Vector4(
                    m_BaseColor.r,
                    m_BaseColor.g,
                    m_BaseColor.b,
                    1f
                );

                Vector2 extent = new Vector2(
                    mainRadius,
                    mainRadius + tail
                );

                min = Vector2.Min(min, center - extent);
                max = Vector2.Max(max, center + extent);

                count++;
            }

            // 2. 四周飞溅的黏液团块
            float splashProgress = Mathf.SmoothStep(
                0f,
                1f,
                Mathf.Clamp01(age / .10f)
            );

            const float InitialSpread = .62f;
            const float AdditionalSpread = .38f;

            for (int i = 0; i < MaxBlobs - 1; i++)
            {
                float travel =
                    m_DropSpeeds[i] *
                    (InitialSpread + AdditionalSpread * splashProgress);

                float gravityDrop = travel * travel * .15f;

                Vector2 pos =
                    center +
                    m_DropDirections[i] * travel +
                    Vector2.down * gravityDrop;

                float dropSize =
                    m_DropSizes[i] *
                    fade *
                    (1f - .18f * splashProgress);

                if (dropSize <= .001f)
                    continue;

                float dropTail =
                    dropSize *
                    .28f *
                    (1f - splashProgress * .45f);

                m_Blobs[count] = new Vector4(
                    pos.x,
                    pos.y,
                    dropSize,
                    dropTail
                );

                Color color = Color.Lerp(
                    m_DarkColor,
                    m_BaseColor,
                    (i % 3) * .35f
                );

                m_Colors[count] = new Vector4(
                    color.r,
                    color.g,
                    color.b,
                    1f
                );

                Vector2 extent = new Vector2(
                    dropSize,
                    dropSize + dropTail
                );

                min = Vector2.Min(min, pos - extent);
                max = Vector2.Max(max, pos + extent);

                count++;
            }

            if (count == 0 || fade <= .001f)
            {
                m_Renderer.enabled = false;
                return;
            }

            m_Renderer.enabled = true;

            // 3. 根据所有黏液团块计算 Quad 范围
            Vector2 size = max - min;

            const float BoundsPadding = .008f;
            min -= Vector2.one * BoundsPadding;
            size += Vector2.one * (BoundsPadding * 2f);

            transform.localPosition = new Vector3(
                min.x,
                min.y,
                cameraLocalPoint.z
            );

            transform.localRotation = Quaternion.identity;
            transform.localScale = new Vector3(size.x, size.y, 1f);

            // 4. 更新 SDF Shader 参数
            m_Material.SetInt("_SlimeCount", count);
            m_Material.SetVectorArray("_SlimeBlobs", m_Blobs);
            m_Material.SetVectorArray("_SlimeColors", m_Colors);
            m_Material.SetVector(
                "_SlimeBounds",
                new Vector4(min.x, min.y, size.x, size.y)
            );
            m_Material.SetFloat(
                "_SlimeBlend",
                Mathf.Max(.006f, size.x * .045f)
            );
        }

        void SeedDrops()
        {
            int seed = (int)(Time.realtimeSinceStartup * 1000f);
            seed ^= GetInstanceID();

            var rng = new System.Random(seed);

            for (int i = 0; i < MaxBlobs - 1; i++)
            {
                float angle =
                    (float)rng.NextDouble() *
                    Mathf.PI * 2f;

                m_DropDirections[i] = new Vector2(
                    Mathf.Cos(angle),
                    Mathf.Sin(angle)
                );

                m_DropSpeeds[i] = Mathf.Lerp(
                    dropSpeedMin,
                    dropSpeedMax,
                    (float)rng.NextDouble()
                );

                m_DropSizes[i] = Mathf.Lerp(
                    dropSizeMin,
                    dropSizeMax,
                    (float)rng.NextDouble()
                );
            }
        }

        bool BuildQuad()
        {
            m_Mesh = new Mesh
            {
                name = "Alien slime burst quad"
            };

            m_Mesh.vertices = new[]
            {
                Vector3.zero,
                Vector3.right,
                new Vector3(1f, 1f, 0f),
                Vector3.up
            };

            m_Mesh.uv = new[]
            {
                Vector2.zero,
                Vector2.right,
                Vector2.one,
                Vector2.up
            };

            m_Mesh.triangles = new[]
            {
                0, 2, 1,
                0, 3, 2
            };

            gameObject.AddComponent<MeshFilter>().sharedMesh = m_Mesh;

            m_Renderer = gameObject.AddComponent<MeshRenderer>();

            Material template = Resources.Load<Material>(
                "Throwables/PersonSlime"
            );

            if (template == null)
            {
                Debug.LogError(
                    "[AlienSlimeBurst] 缺少 Throwables/PersonSlime 材质，外星人命中特效不显示。"
                );
                return false;
            }

            m_Material = new Material(template)
            {
                name = "Alien slime burst",
                hideFlags = HideFlags.DontSave
            };

            m_Renderer.sharedMaterial = m_Material;
            m_Renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Renderer.receiveShadows = false;
            m_Renderer.enabled = false;

            return true;
        }

        void OnDestroy()
        {
            DestroyOwned(m_Mesh);
            DestroyOwned(m_Material);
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
