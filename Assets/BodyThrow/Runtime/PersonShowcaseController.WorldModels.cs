using System;
using System.Collections;
using UnityEngine;

namespace EarthOL.BodyThrow
{
    /// <summary>One pose/crop shared by an opaque portrait and its independently transparent envelope.</summary>
    public sealed class ShowcaseWorldModel : IDisposable
    {
        public Mesh BodyMesh, ShellMesh;
        public Texture2D BodyTexture, ShellTexture;

        public void Dispose()
        {
            Release(BodyMesh); Release(ShellMesh); Release(BodyTexture); Release(ShellTexture);
            BodyMesh = ShellMesh = null;
            BodyTexture = ShellTexture = null;
        }

        static void Release(UnityEngine.Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(value); else UnityEngine.Object.DestroyImmediate(value);
        }
    }

    public sealed partial class PersonShowcaseController
    {
        /// <summary>Builds the existing Mouse Dried silhouette from frozen inputs, independently of the showcase page.</summary>
        public IEnumerator BuildWorldModel(Texture2D photo, Texture2D sticker, Texture2D shell, PersonPoseData person,
            Rect photoBounds, float cropHeight, Action<ShowcaseWorldModel> completed)
        {
            byte[] alpha = null;
            using (var segmenter = new PersonPhotoSegmenter())
            {
                var segmentation = segmenter.SegmentScheduled(photo, person, photoBounds, mask => alpha = mask);
                try { while (segmentation.MoveNext()) yield return null; }
                finally { (segmentation as IDisposable)?.Dispose(); }
            }
            if (alpha == null) yield break;
            var build = BuildWorldLayers(photo, sticker, shell, alpha, person, photoBounds, cropHeight,
                UnityEngine.Random.Range(0, int.MaxValue), completed);
            try { while (build.MoveNext()) yield return null; }
            finally { (build as IDisposable)?.Dispose(); }
        }

        /// <summary>Shared production/test stage after person segmentation; never reshapes layers independently.</summary>
        public IEnumerator BuildWorldLayers(Texture2D photo, Texture2D sticker, Texture2D shell, byte[] personMask,
            PersonPoseData person, Rect photoBounds, float cropHeight, int seed, Action<ShowcaseWorldModel> completed)
        {
            var model = new ShowcaseWorldModel();
            Texture2D reshaped = null, reshapedShell = null;
            try
            {
                var alpha = (byte[])personMask.Clone();
                model.BodyTexture = ComposeDefeatTexture(photo, sticker, alpha);
                model.ShellTexture = Instantiate(shell);
                var shellPixels = shell.GetPixels32();
                // Geometry occupancy is separate from display opacity: even a 5%-opaque hood must have geometry.
                var geometry = new byte[alpha.Length];
                for (int i = 0; i < geometry.Length; i++)
                    geometry[i] = alpha[i] > 4 || shellPixels[i].a > 4 ? (byte)255 : (byte)0;
                yield return null;
                byte[] reshapedAlpha = null;
                PersonPoseData reshapedPose = null;
                Vector2[] limbDepth = null;
                var composition = PersonShowcasePose.ComposeLayers(model.BodyTexture, geometry, person, photoBounds,
                    m_PoseDistortion, m_LimbClearance, seed,
                    (texture, mask, pose, depth) =>
                    { reshaped = texture; reshapedAlpha = mask; reshapedPose = pose; limbDepth = depth; },
                    model.ShellTexture, texture => reshapedShell = texture);
                try { while (composition.MoveNext()) yield return null; }
                finally { (composition as IDisposable)?.Dispose(); }
                float height = cropHeight;
                if (reshaped != null && reshapedShell != null)
                {
                    height *= reshaped.height / (float)photo.height;
                    DestroyOwned(model.BodyTexture); DestroyOwned(model.ShellTexture);
                    model.BodyTexture = reshaped; reshaped = null;
                    model.ShellTexture = reshapedShell; reshapedShell = null;
                    geometry = reshapedAlpha;
                    person = reshapedPose;
                    photoBounds = new Rect(0f, 0f, 1f, 1f);
                }
                var bodyMask = ApplyLayerCoverage(model.BodyTexture, geometry);
                ApplyLayerCoverage(model.ShellTexture, geometry);
                model.BodyMesh = PersonPhotoSilhouetteBuilder.BuildFromMask(model.BodyTexture, bodyMask, height,
                    person, photoBounds, limbDepth);
                if (model.BodyMesh == null) yield break;
                // Keep the body inside the same envelope even in areas where the shell itself is nearly clear.
                var envelope = new byte[geometry.Length];
                var shellCoverage = model.ShellTexture.GetPixels32();
                for (int i = 0; i < envelope.Length; i++)
                    envelope[i] = bodyMask[i] > 4 || shellCoverage[i].a > 4 ? (byte)255 : (byte)0;
                model.ShellMesh = PersonPhotoSilhouetteBuilder.BuildFromMask(model.ShellTexture, envelope, height,
                    person, photoBounds, limbDepth);
                // The silhouette builder writes geometric coverage into the texture. Restore actual skin opacity.
                model.ShellTexture.SetPixels32(shellCoverage);
                model.ShellTexture.Apply(false, false);
                if (model.ShellMesh == null) yield break;
                var vertices = model.ShellMesh.vertices;
                var normals = model.ShellMesh.normals;
                for (int i = 0; i < vertices.Length; i++) vertices[i] += normals[i] * .006f;
                model.ShellMesh.vertices = vertices;
                model.ShellMesh.RecalculateBounds();
                completed(model);
                model = null;
            }
            finally
            {
                model?.Dispose();
                DestroyOwned(reshaped); DestroyOwned(reshapedShell);
            }
        }

        static byte[] ApplyLayerCoverage(Texture2D texture, byte[] geometry)
        {
            var pixels = texture.GetPixels32();
            var alpha = new byte[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
                alpha[i] = pixels[i].a = (byte)((pixels[i].a * geometry[i] + 127) / 255);
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return alpha;
        }

        /// <summary>The captured UI render is premultiplied. Segment first, then composite and union its coverage.</summary>
        public static Texture2D ComposeDefeatTexture(Texture2D photo, Texture2D sticker, byte[] alpha)
        {
            if (photo == null || sticker == null || sticker.width != photo.width || sticker.height != photo.height ||
                alpha == null || alpha.Length != photo.width * photo.height)
                throw new ArgumentException("Photo, sticker and mask must share the same crop.");
            var pixels = photo.GetPixels32();
            var overlay = sticker.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
            {
                Color background = pixels[i], foreground = overlay[i];
                float baseAlpha = alpha[i] / 255f;
                float coverage = foreground.a + baseAlpha * (1f - foreground.a);
                Color color = coverage > 0f
                    ? (foreground + background * (baseAlpha * (1f - foreground.a))) / coverage : Color.clear;
                color.a = coverage;
                pixels[i] = color;
                alpha[i] = pixels[i].a;
            }
            var result = new Texture2D(photo.width, photo.height, TextureFormat.RGBA32, false)
            { name = "Defeated person photo and sticker", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            result.SetPixels32(pixels);
            result.Apply(false, false);
            return result;
        }

        public Material CreateWorldModelMaterial(Texture2D texture)
        {
            Shader shader = ResolveShowcaseShader();
            if (shader == null) return null;
            var material = CreatePhotoMaterial(shader, texture, "Defeated Mouse Dried material");
            if (material.HasProperty("_SolidContour")) material.SetFloat("_SolidContour", 1f);
            return material;
        }

        public Material CreateWorldShellMaterial(Texture2D texture)
        {
            var template = Resources.Load<Material>("CombatRemainsShell");
            if (template == null) throw new InvalidOperationException("Combat remains shell material is missing.");
            return new Material(template) { name = "Defeated Mouse Dried transparent shell", mainTexture = texture };
        }
    }
}
