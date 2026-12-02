using System.IO;
using UnityEditor;
using UnityEngine;

namespace EarthOL.EditorTools
{
    /// <summary>Creates backgrounds without the baked registration button; the actual button stays a separate UI control.</summary>
    public static class AccountArtworkLayoutFix
    {
        public static void Prepare()
        {
            foreach (string language in new[] { "", "en/" })
            {
                CreateCleanBackground(language, "02-register", "02-register-background", new Rect(.18f, .27f, .64f, .10f), new Vector2(.5f, .5f));
                CreateCleanBackground(language, "mode-bg", "mode-background", new Rect(.08f, .04f, .84f, .09f), new Vector2(.5f, .02f));
                CreateLoginAlias(language, "login-username", language == "" ? "login-pass" : "login-nick");
                CreateLoginAlias(language, "login-password", language == "" ? "login-nick" : "login-pass");
            }
        }

        static void CreateCleanBackground(string language, string sourceName, string name, Rect mask, Vector2 sample)
        {
            string destination = "Assets/Resources/UI/" + language + name + ".png";
            if (File.Exists(destination)) return;
            var source = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/UI/" + language + sourceName + ".png");
            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var image = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, false);
            var previous = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            try
            {
                GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
                Graphics.Blit(source, target); RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0, false);
                Color background = image.GetPixel((int)(source.width * sample.x), (int)(source.height * sample.y));
                int left = Mathf.FloorToInt(source.width * mask.xMin), right = Mathf.CeilToInt(source.width * mask.xMax);
                int bottom = Mathf.FloorToInt(source.height * mask.yMin), top = Mathf.CeilToInt(source.height * mask.yMax);
                var pixels = new Color[(right - left) * (top - bottom)];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = background;
                image.SetPixels(left, bottom, right - left, top - bottom, pixels); image.Apply();
                File.WriteAllBytes(destination, image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous; GL.sRGBWrite = srgb;
                RenderTexture.ReleaseTemporary(target); Object.DestroyImmediate(image);
            }
            AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(destination);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        static void CreateLoginAlias(string language, string name, string source)
        {
            string folder = "Assets/Resources/UI/" + language;
            string destination = folder + name + ".png";
            if (File.Exists(destination)) return;
            // The original Chinese login filenames are reversed; English filenames are already semantic.
            File.Copy(folder + source + ".png", destination);
            AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(destination);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }
    }
}
