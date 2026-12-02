using System;
using System.Collections;
using System.IO;
using System.Reflection;
using EarthOL.BodyThrow;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EarthOL.EditorTools
{
    public static class CombatRemainsShellValidation
    {
        public static void ValidateOriginalShowcase()
        {
            typeof(PersonSystemValidation).GetMethod("ReshapedShowcaseValidation", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, null);
            PersonSystemValidation.PersonShowcaseGeometryValidation();
            PersonSystemValidation.SegmentedShowcaseGeometryValidation();
            Debug.Log("[CombatRemainsShellValidation] Original single-layer showcase regression PASS");
        }

        public static void Validate()
        {
            ValidatePoseAlignment();
            ValidateLiveShellCapture();
            var root = new GameObject("Transparent remains GPU validation");
            var target = new RenderTexture(192, 256, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            ShowcaseWorldModel layers = null;
            Material bodyMaterial = null, shellMaterial = null;
            Texture2D image = null, sheet = null;
            RenderTexture previous = RenderTexture.active;
            try
            {
                var showcase = root.AddComponent<PersonShowcaseController>();
                layers = BuildFixture(showcase);
                Check(layers.ShellMesh != null && layers.ShellMesh.vertexCount > 100,
                    "A 20%-opaque shell survives silhouette mesh generation");
                var pixels = layers.ShellTexture.GetPixels32();
                int translucent = 0;
                foreach (var pixel in pixels) if (pixel.a > 5 && pixel.a < 128) translucent++;
                Check(translucent > 1000, "Shell texture retains alpha below the old 50% contour threshold");
                Check(layers.BodyTexture.GetPixel(32, 64).r > .9f && layers.BodyTexture.GetPixel(32, 64).g < .05f,
                    "Skin tint is not flattened into the inner photograph");
                var camera = root.AddComponent<Camera>();
                camera.enabled = false;
                camera.orthographic = true; camera.orthographicSize = 1.1f; camera.aspect = 192f / 256;
                camera.transform.position = new Vector3(0, 0, -3f);
                camera.nearClipPlane = .01f; camera.farClipPlane = 10f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.clear;
                camera.allowHDR = camera.allowMSAA = false;
                camera.cullingMask = 1 << 30;
                camera.targetTexture = target;
                var model = new GameObject("Opaque portrait"); model.layer = 30;
                model.AddComponent<MeshFilter>().sharedMesh = layers.BodyMesh;
                var bodyRenderer = model.AddComponent<MeshRenderer>();
                bodyMaterial = showcase.CreateWorldModelMaterial(layers.BodyTexture);
                bodyRenderer.sharedMaterials = new[] { bodyMaterial, bodyMaterial };
                var shell = new GameObject("Transparent skin"); shell.layer = 30;
                shell.transform.SetParent(model.transform, false);
                shell.AddComponent<MeshFilter>().sharedMesh = layers.ShellMesh;
                var shellRenderer = shell.AddComponent<MeshRenderer>();
                shellMaterial = showcase.CreateWorldShellMaterial(layers.ShellTexture);
                Check(!ShaderUtil.ShaderHasError(shellMaterial.shader), "Independent skin shader compiles");
                shellRenderer.sharedMaterials = new[] { shellMaterial, shellMaterial };
                image = new Texture2D(192, 256, TextureFormat.RGBA32, false, true);
                sheet = new Texture2D(192 * 3, 256, TextureFormat.RGBA32, false, true);
                bodyRenderer.enabled = false;
                Capture(0);
                int visible = 0;
                foreach (var pixel in image.GetPixels32())
                {
                    if (pixel.a < 5) continue;
                    visible++;
                    Check(pixel.a < 100, "GPU render preserves shell transparency instead of forcing opaque alpha");
                }
                Check(visible > 2000, "The shell alone renders even when every source alpha is below 0.5");
                bodyRenderer.enabled = true;
                Capture(1);
                Color center = image.GetPixel(96, 128);
                Check(center.a > .95f && center.r > .15f && center.g > .05f,
                    "The portrait is visible through the independently blended skin");
                bodyRenderer.enabled = false;
                model.transform.rotation = Quaternion.Euler(0, 80, 0);
                Capture(2);
                visible = 0;
                foreach (var pixel in image.GetPixels32()) if (pixel.a > 5 && pixel.a < 100) visible++;
                Check(visible > 150, "Transparent volume remains visible from the side");
                model.transform.rotation = Quaternion.Euler(0, 180, 0);
                Capture(-1);
                visible = 0;
                foreach (var pixel in image.GetPixels32()) if (pixel.a > 5 && pixel.a < 100) visible++;
                Check(visible > 2000, "The reverse face retains the same transparent skin");
                string directory = Path.Combine(Path.GetTempPath(), "opencode");
                Directory.CreateDirectory(directory);
                File.WriteAllBytes(Path.Combine(directory, "CombatRemainsShellValidation.png"), sheet.EncodeToPNG());
                Object.DestroyImmediate(model);
                Debug.Log("[CombatRemainsShellValidation] ALL PASS: low-alpha geometry, separate photo/skin, GPU transparency, side and reverse faces");

                void Capture(int column)
                {
                    camera.Render();
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, 192, 256), 0, 0, false);
                    image.Apply(false, false);
                    if (column >= 0) sheet.SetPixels32(column * 192, 0, 192, 256, image.GetPixels32());
                    sheet.Apply(false, false);
                }
            }
            finally
            {
                RenderTexture.active = previous;
                Object.DestroyImmediate(root);
                target.Release(); Object.DestroyImmediate(target);
                layers?.Dispose();
                if (bodyMaterial != null) Object.DestroyImmediate(bodyMaterial);
                if (shellMaterial != null) Object.DestroyImmediate(shellMaterial);
                if (image != null) Object.DestroyImmediate(image);
                if (sheet != null) Object.DestroyImmediate(sheet);
                var stray = GameObject.Find("Opaque portrait");
                if (stray != null) Object.DestroyImmediate(stray);
            }
        }

        public static ShowcaseWorldModel BuildFixture(PersonShowcaseController showcase)
        {
            var photo = new Texture2D(64, 128, TextureFormat.RGBA32, false);
            var sticker = new Texture2D(64, 128, TextureFormat.RGBA32, false);
            var shell = new Texture2D(64, 128, TextureFormat.RGBA32, false);
            ShowcaseWorldModel result = null;
            try
            {
                var mask = new byte[64 * 128];
                var portrait = new Color32[mask.Length];
                var skin = new Color32[mask.Length];
                for (int y = 0; y < 128; y++) for (int x = 0; x < 64; x++)
                {
                    int i = y * 64 + x;
                    portrait[i] = new Color32(255, 0, 0, 255);
                    if (x >= 16 && x < 48 && y >= 14 && y < 114) mask[i] = 255;
                    if (x >= 8 && x < 56 && y >= 6 && y < 122) skin[i] = new Color32(0, 255, 255, 51);
                }
                photo.SetPixels32(portrait); photo.Apply();
                sticker.SetPixels32(new Color32[mask.Length]); sticker.Apply();
                shell.SetPixels32(skin); shell.Apply();
                Run(showcase.BuildWorldLayers(photo, sticker, shell, mask, null,
                    new Rect(0, 0, 1, 1), 1.7f, 1234, model => result = model));
                Check(result != null, "Production layer builder returns both resources");
                return result;
            }
            finally { Object.DestroyImmediate(photo); Object.DestroyImmediate(sticker); Object.DestroyImmediate(shell); }
        }

        static void ValidateLiveShellCapture()
        {
            var root = new GameObject("Live jelly capture validation");
            Texture2D skin = null, artwork = null;
            try
            {
                var camera = root.AddComponent<Camera>(); camera.enabled = false;
                var tracking = root.AddComponent<PersonTrackingManager>();
                tracking.UpdateDetections(new[] { PersonSystemValidation.FullPose() }, Time.realtimeSinceStartup);
                var canvas = root.AddComponent<Cartoon2DCanvas>(); canvas.Configure(camera, tracking);
                int id = tracking.Persons[0].personId;
                canvas.ActivatePerson(id); canvas.Refresh();
                skin = canvas.CapturePersonSticker(id, new Rect(0, 0, 1, 1), 256, 384, PersonStickerLayer.Shell);
                artwork = canvas.CapturePersonSticker(id, new Rect(0, 0, 1, 1), 256, 384, PersonStickerLayer.Artwork);
                int translucent = 0, shellOnly = 0;
                var pixels = skin.GetPixels32(); var bones = artwork.GetPixels32();
                for (int i = 0; i < pixels.Length; i++)
                {
                    if (pixels[i].a > 5 && pixels[i].a < 128) translucent++;
                    if (pixels[i].a > 5 && bones[i].a == 0) shellOnly++;
                }
                Debug.Log("[CombatRemainsShellValidation] Live shell pixels: translucent=" + translucent + ", envelope=" + shellOnly);
                Check(translucent > 40 && shellOnly > 100,
                    "Actual jelly material captures its clear head interior and envelope outside the bones");
                Debug.Log("[CombatRemainsShellValidation] Live jelly-only capture PASS: translucent=" + translucent + ", envelope=" + shellOnly);
            }
            finally
            {
                Object.DestroyImmediate(root);
                if (skin != null) Object.DestroyImmediate(skin);
                if (artwork != null) Object.DestroyImmediate(artwork);
            }
        }

        static void ValidatePoseAlignment()
        {
            var photo = new Texture2D(64, 128, TextureFormat.RGBA32, false);
            var shell = new Texture2D(64, 128, TextureFormat.RGBA32, false);
            Texture2D warped = null, warpedShell = null;
            try
            {
                var pixels = new Color32[64 * 128]; var skin = new Color32[pixels.Length];
                var mask = new byte[pixels.Length];
                for (int y = 0; y < 128; y++) for (int x = 0; x < 64; x++)
                {
                    int i = y * 64 + x;
                    pixels[i] = new Color32((byte)(x * 4), (byte)(y * 2), 64, 255);
                    skin[i] = pixels[i]; skin[i].a = 51;
                    if (x > 3 && x < 60 && y > 3 && y < 124) mask[i] = 255;
                }
                photo.SetPixels32(pixels); photo.Apply(); shell.SetPixels32(skin); shell.Apply();
                var person = PersonPoseData.FromDetection(PersonSystemValidation.FullPose(), 1f);
                Type type = typeof(PersonShowcaseController).Assembly.GetType("EarthOL.BodyThrow.PersonShowcasePose");
                var compose = type.GetMethod("ComposeLayers", BindingFlags.Static | BindingFlags.NonPublic);
                Action<Texture2D, byte[], PersonPoseData, Vector2[]> receive = (texture, alpha, pose, depth) => warped = texture;
                Action<Texture2D> receiveShell = texture => warpedShell = texture;
                Run((IEnumerator)compose.Invoke(null, new object[] { photo, mask, person, new Rect(0, 0, 1, 1),
                    .85f, .065f, 1234, receive, shell, receiveShell }));
                Check(warped != null && warpedShell != null, "Pose deformation produces both layer images");
                Check(warped.width == warpedShell.width && warped.height == warpedShell.height,
                    "Both layers share padding, crop and scale");
                var body = warped.GetPixels32(); var outside = warpedShell.GetPixels32();
                int compared = 0;
                for (int i = 0; i < body.Length; i++)
                {
                    if (body[i].a < 250 || outside[i].a < 45) continue;
                    Check(Mathf.Abs(body[i].r - outside[i].r) <= 1 && Mathf.Abs(body[i].g - outside[i].g) <= 1,
                        "Inner and outer pixels use the same head/limb/torso deformation sample");
                    Check(outside[i].a < 60, "Pose deformation retains layer opacity independently of silhouette occupancy");
                    compared++;
                }
                Check(compared > 1000, "Shared pose alignment is verified across the deformed image");
                Debug.Log("[CombatRemainsShellValidation] Shared pose sampling PASS: " + compared + " pixels");
            }
            finally
            {
                Object.DestroyImmediate(photo); Object.DestroyImmediate(shell);
                if (warped != null) Object.DestroyImmediate(warped);
                if (warpedShell != null) Object.DestroyImmediate(warpedShell);
            }
        }

        static void Run(IEnumerator routine)
        {
            try { while (routine.MoveNext()) { } }
            finally { (routine as IDisposable)?.Dispose(); }
        }

        static void Check(bool condition, string message)
        { if (!condition) throw new InvalidOperationException("[CombatRemainsShellValidation] FAIL: " + message); }
    }
}
