using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace EarthOL.BodyThrow
{
    public enum PersonStickerLayer { All, Artwork, Shell }

    /// <summary>Renders one overlay rig into a transparent crop without other people, UI or the camera background.</summary>
    internal static class PersonStickerCapture
    {
        public static Texture2D Capture(Cartoon2DRig rig, Rect screenBounds, int width, int height,
            PersonStickerLayer layer = PersonStickerLayer.All)
        {
            if (rig == null || screenBounds.width <= 0f || screenBounds.height <= 0f || width <= 0 || height <= 0)
                return null;
            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var commands = new CommandBuffer { name = "Capture defeated person's sticker" };
            var owned = new List<Object>();
            var meshes = new List<Mesh>();
            var materials = new List<Material>();
            var transforms = new List<Matrix4x4>();
            RenderTexture previous = RenderTexture.active;
            bool previousSrgb = GL.sRGBWrite;
            Texture2D result = null;
            try
            {
                // Hierarchy order is also the overlay canvas draw order (jelly, bones, head).
                foreach (var graphic in rig.GetComponentsInChildren<Graphic>())
                {
                    if (!graphic.isActiveAndEnabled || graphic.canvasRenderer.cull) continue;
                    bool shell = rig.JellyShell != null && graphic is RawImage &&
                        graphic.material == rig.JellyShell.RuntimeMaterial;
                    if (layer == PersonStickerLayer.Artwork && shell || layer == PersonStickerLayer.Shell && !shell) continue;
                    var source = graphic.canvasRenderer.GetMesh();
                    if (source == null || source.vertexCount == 0) continue;
                    var mesh = Object.Instantiate(source);
                    owned.Add(mesh);
                    var material = new Material(graphic.materialForRendering);
                    owned.Add(material);
                    if (shell)
                    {
                        // Runtime arrays are not serialized material properties. Preserve the frozen envelope explicitly.
                        material.SetVectorArray("_JellySegments", graphic.material.GetVectorArray("_JellySegments"));
                        material.SetVectorArray("_JellyRadii", graphic.material.GetVectorArray("_JellyRadii"));
                        material.SetVector("_JellySize", graphic.material.GetVector("_JellySize"));
                        material.SetVector("_JellyHead", graphic.material.GetVector("_JellyHead"));
                        material.SetFloat("_JellyBlend", graphic.material.GetFloat("_JellyBlend"));
                        material.SetFloat("_TrackingAlpha", graphic.material.GetFloat("_TrackingAlpha"));
                    }
                    material.mainTexture = graphic.mainTexture;
                    if (material.HasProperty("_Color")) material.SetColor("_Color", graphic.canvasRenderer.GetColor());
                    meshes.Add(mesh);
                    materials.Add(material);
                    transforms.Add(graphic.transform.localToWorldMatrix);
                }
                var readback = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
                owned.Add(readback);
                Color32[] Render(Color background)
                {
                    commands.Clear();
                    commands.SetRenderTarget(target);
                    commands.ClearRenderTarget(true, true, background);
                    commands.SetViewProjectionMatrices(Matrix4x4.identity,
                        Matrix4x4.Ortho(screenBounds.xMin, screenBounds.xMax, screenBounds.yMin, screenBounds.yMax, -1000f, 1000f));
                    for (int i = 0; i < meshes.Count; i++)
                        commands.DrawMesh(meshes[i], transforms[i], materials[i], 0, 0);
                    GL.sRGBWrite = false;
                    Graphics.ExecuteCommandBuffer(commands);
                    RenderTexture.active = target;
                    readback.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                    readback.Apply(false, false);
                    return readback.GetPixels32();
                }
                // Existing UI shaders blend alpha as SrcAlpha too. Recover true coverage from two
                // backgrounds so translucent jelly/head artwork retains its original RGB appearance.
                var black = Render(Color.black);
                var white = Render(Color.white);
                for (int i = 0; i < black.Length; i++)
                {
                    Color dark = black[i], light = white[i];
                    float alpha = Mathf.Clamp01(1f - ((light.r - dark.r) + (light.g - dark.g) + (light.b - dark.b)) / 3f);
                    Color color = alpha > .002f ? dark / alpha : Color.clear;
                    if (QualitySettings.activeColorSpace == ColorSpace.Linear) color = color.gamma;
                    // Inner artwork is consumed by the premultiplied compositor. The separate shell
                    // uses straight alpha, retained through resampling and the transparent world shader.
                    if (layer != PersonStickerLayer.Shell) color *= alpha;
                    color.a = alpha;
                    black[i] = color;
                }
                result = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { name = "Defeat sticker crop", wrapMode = TextureWrapMode.Clamp };
                result.SetPixels32(black);
                result.Apply(false, false);
                return result;
            }
            catch
            {
                DestroyOwned(result);
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
                GL.sRGBWrite = previousSrgb;
                commands.Release();
                RenderTexture.ReleaseTemporary(target);
                foreach (var value in owned) DestroyOwned(value);
            }
        }

        static void DestroyOwned(Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) Object.Destroy(value); else Object.DestroyImmediate(value);
        }
    }
}
