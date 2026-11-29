using UnityEngine;

namespace EarthOL.BodyThrow
{
    public enum ProjectileHitKind { Alien, Arrow, StickyHand, MouseDry, Brain }

    /// <summary>
    /// 命中特效：纯覆盖层。只负责在独立的 GameObject 上播放道具专属的命中粒子，
    /// 不读取、不修改被命中投掷物模型的 Transform、父级、旋转、缩放或材质。
    /// 由 Person3DThrowController 在相机下的独立对象上创建，并每帧传入命中点。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ProjectileHitEffect : MonoBehaviour
    {
        [SerializeField] float flashSeconds = .16f;
        [SerializeField] float burstSeconds = .55f;

        ProjectileHitKind kind;
        ParticleSystem m_Burst;
        Material m_BurstMaterial;
        bool m_BurstPlayed;

        public bool IsFinished { get; private set; }
        public float TotalImpactSeconds => flashSeconds + burstSeconds;

        public static bool TryResolveKind(string actionId, out ProjectileHitKind kind)
        {
            switch (actionId)
            {
                case "JellyAlien": kind = ProjectileHitKind.Alien; return true;
                case "Arrow": kind = ProjectileHitKind.Arrow; return true;
                case "StickyHand": kind = ProjectileHitKind.StickyHand; return true;
                case "ShowcaseModel": kind = ProjectileHitKind.MouseDry; return true;
                case "Brain": kind = ProjectileHitKind.Brain; return true;
                default: kind = ProjectileHitKind.Alien; return false;
            }
        }

        public void Configure(ProjectileHitKind effectKind)
        {
            kind = effectKind;
            BuildBurst();
        }

        public void RenderFlight(Camera camera, float progress) { }

        /// <summary>cameraLocalPoint 为相机本地坐标下的命中点，与投掷物附着位置一致。</summary>
        public void RenderImpact(Camera camera, Vector3 cameraLocalPoint, float age)
        {
            age = Mathf.Max(0f, age);
            IsFinished = age >= TotalImpactSeconds;

            // 覆盖层只移动自己，绝不触碰被命中的模型。
            transform.localPosition = cameraLocalPoint;
            transform.localRotation = Quaternion.identity;

            if (!m_BurstPlayed && m_Burst != null)
            {
                m_BurstPlayed = true;
                var main = m_Burst.main;
                main.startColor = KindColor(kind);
                m_Burst.Play();
            }
        }

        static Color KindColor(ProjectileHitKind kind)
        {
            switch (kind)
            {
                case ProjectileHitKind.Alien: return new Color(.45f, 1f, .22f, 1f);
                case ProjectileHitKind.Arrow: return new Color(.35f, .80f, 1f, 1f);
                case ProjectileHitKind.StickyHand: return new Color(.50f, 1f, .28f, 1f);
                case ProjectileHitKind.Brain: return new Color(1f, .35f, .65f, 1f);
                default: return new Color(1f, 1f, 1f, 1f);
            }
        }

        void BuildBurst()
        {
            var go = new GameObject("Hit Burst", typeof(ParticleSystem));
            go.transform.SetParent(transform, false);
            m_Burst = go.GetComponent<ParticleSystem>();
            var main = m_Burst.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = .5f;
            main.startSpeed = 1.6f;
            main.startSize = .06f;
            main.maxParticles = 24;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.startColor = Color.white;
            var emission = m_Burst.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)24) });
            var shape = m_Burst.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .08f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Unlit/Transparent");
            m_BurstMaterial = new Material(shader) { mainTexture = SoftCircleTexture() };
            renderer.material = m_BurstMaterial;
        }

        static Texture2D SoftCircleTexture()
        {
            int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float center = (size - 1) * .5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Clamp01(Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center);
                float alpha = (1f - d);
                alpha *= alpha;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        void OnDestroy()
        {
            if (m_BurstMaterial != null) DestroyOwned(m_BurstMaterial);
        }

        static void DestroyOwned(Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }
    }
}
