using UnityEngine;
using EarthOL.BodyThrow;

namespace EarthOL.Combat
{
    /// <summary>World copies own their resources, independently of combat results and showcase collection entries.</summary>
    public sealed class CombatRemainsAssets : MonoBehaviour
    {
        ShowcaseWorldModel m_Layers;
        Material m_Material, m_ShellMaterial;
        Mesh m_GravestoneMesh;
        Material m_GravestoneMaterial;

        public void Initialize(ShowcaseWorldModel layers, Material material, Material shellMaterial)
        { m_Layers = layers; m_Material = material; m_ShellMaterial = shellMaterial; }

        public void SetGravestone(Mesh mesh, Material material)
        { m_GravestoneMesh = mesh; m_GravestoneMaterial = material; }

        public void Release()
        {
            m_Layers?.Dispose();
            m_Layers = null;
            DestroyOwned(m_Material); DestroyOwned(m_ShellMaterial);
            m_Material = m_ShellMaterial = null;
            DestroyOwned(m_GravestoneMesh); DestroyOwned(m_GravestoneMaterial);
            m_GravestoneMesh = null; m_GravestoneMaterial = null;
        }

        void OnDestroy() => Release();

        static void DestroyOwned(Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }
    }
}
