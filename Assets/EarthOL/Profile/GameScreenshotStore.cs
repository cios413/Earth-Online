using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace EarthOL.Profile
{
    [Serializable]
    public sealed class ScreenshotEntry
    {
        public string id;
        public long createdAt;
    }

    [Serializable]
    sealed class ScreenshotIndex
    {
        public List<ScreenshotEntry> entries = new List<ScreenshotEntry>();
    }

    /// <summary>
    /// 游戏截图的持久化存储：截图 PNG + 缩略图 PNG + 排序索引 JSON。
    /// 索引顺序即展示顺序，最新截图插入最前；应用重启后从磁盘重建。
    /// </summary>
    public sealed class GameScreenshotStore : MonoBehaviour
    {
        public const string DirectoryName = "GameScreenshots";
        const string IndexFileName = "index.json";
        const int ThumbSide = 256;

        ScreenshotIndex m_Index;
        string m_Directory;

        /// <summary>截图期间置 true，IMGUI 按钮/背包等 UI 会隐藏，只保留相机画面与特效。</summary>
        public static bool HideUiForCapture { get; set; }

        public IReadOnlyList<ScreenshotEntry> Entries => m_Index != null ? m_Index.entries : null;
        public event Action Changed;

        public string SaveDirectory
        {
            get
            {
                if (m_Directory == null)
                {
                    m_Directory = Path.Combine(Application.persistentDataPath, DirectoryName);
                    Directory.CreateDirectory(m_Directory);
                }
                return m_Directory;
            }
        }

        void Awake() => Reload();

        public void Reload()
        {
            m_Index = new ScreenshotIndex();
            string path = IndexPath;
            if (File.Exists(path))
            {
                try
                {
                    var loaded = JsonUtility.FromJson<ScreenshotIndex>(File.ReadAllText(path));
                    if (loaded != null && loaded.entries != null) m_Index = loaded;
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("[Screenshot] 读取索引失败：" + exception.Message);
                }
            }
            m_Index.entries.RemoveAll(entry => entry == null || string.IsNullOrEmpty(entry.id) || !File.Exists(FullPath(entry.id)));
        }

        string IndexPath => Path.Combine(SaveDirectory, IndexFileName);
        string FullPath(string id) => Path.Combine(SaveDirectory, id + ".png");
        string ThumbPath(string id) => Path.Combine(SaveDirectory, id + "_thumb.png");

        public void Capture(Action<bool, ScreenshotEntry> completed = null)
        {
            HideUiForCapture = true;
            StartCoroutine(CaptureRoutine(completed));
        }

        /// <summary>把一张已经截好的图直接加入展示栏（例如战斗结算自动截图）。</summary>
        public ScreenshotEntry AddImage(Texture2D source)
        {
            if (source == null) return null;
            try
            {
                string id = DateTime.UtcNow.Ticks.ToString();
                File.WriteAllBytes(FullPath(id), source.EncodeToPNG());
                var thumb = MakeThumbnail(source, ThumbSide);
                if (thumb != null) File.WriteAllBytes(ThumbPath(id), thumb.EncodeToPNG());
                var entry = new ScreenshotEntry { id = id, createdAt = DateTime.UtcNow.Ticks };
                m_Index.entries.Insert(0, entry);
                SaveIndex();
                Changed?.Invoke();
                return entry;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Screenshot] 添加截图失败：" + exception.Message);
                return null;
            }
        }

        IEnumerator CaptureRoutine(Action<bool, ScreenshotEntry> completed)
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D full = null;
            Texture2D thumb = null;
            try
            {
                full = ScreenCapture.CaptureScreenshotAsTexture();
                if (full == null) throw new InvalidOperationException("屏幕截图未返回图像。");

                string id = DateTime.UtcNow.Ticks.ToString();
                File.WriteAllBytes(FullPath(id), full.EncodeToPNG());

                thumb = MakeThumbnail(full, ThumbSide);
                if (thumb != null) File.WriteAllBytes(ThumbPath(id), thumb.EncodeToPNG());

                var entry = new ScreenshotEntry { id = id, createdAt = DateTime.UtcNow.Ticks };
                m_Index.entries.Insert(0, entry);
                SaveIndex();
                Changed?.Invoke();
                completed?.Invoke(true, entry);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Screenshot] 截图失败：" + exception.Message);
                completed?.Invoke(false, null);
            }
            finally
            {
                HideUiForCapture = false;
                if (full != null) Destroy(full);
                if (thumb != null) Destroy(thumb);
            }
        }

        public Texture2D LoadThumbnail(ScreenshotEntry entry)
        {
            return entry != null ? LoadPng(ThumbPath(entry.id)) : null;
        }

        public Texture2D LoadFull(ScreenshotEntry entry)
        {
            return entry != null ? LoadPng(FullPath(entry.id)) : null;
        }

        public byte[] LoadFullBytes(ScreenshotEntry entry)
        {
            if (entry == null) return null;
            string path = FullPath(entry.id);
            if (!File.Exists(path)) return null;
            try { return File.ReadAllBytes(path); }
            catch (Exception exception) { Debug.LogWarning("[Screenshot] 读取截图失败：" + exception.Message); return null; }
        }

        public bool Delete(ScreenshotEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.id)) return false;
            try
            {
                if (File.Exists(FullPath(entry.id))) File.Delete(FullPath(entry.id));
                if (File.Exists(ThumbPath(entry.id))) File.Delete(ThumbPath(entry.id));
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Screenshot] 删除截图文件失败：" + exception.Message);
                return false;
            }
            m_Index.entries.RemoveAll(item => item != null && item.id == entry.id);
            SaveIndex();
            Changed?.Invoke();
            return true;
        }

        void SaveIndex()
        {
            try { File.WriteAllText(IndexPath, JsonUtility.ToJson(m_Index)); }
            catch (Exception exception) { Debug.LogWarning("[Screenshot] 保存索引失败：" + exception.Message); }
        }

        static Texture2D LoadPng(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!texture.LoadImage(bytes)) { UnityEngine.Object.Destroy(texture); return null; }
                return texture;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Screenshot] 加载图片失败：" + exception.Message);
                return null;
            }
        }

        static Texture2D MakeThumbnail(Texture2D source, int side)
        {
            int sourceWidth = source.width;
            int sourceHeight = source.height;
            if (sourceWidth <= 0 || sourceHeight <= 0) return null;

            // 中心裁成正方形，再缩到 side，用于横向展示栏的方形缩略图。
            int crop = Mathf.Min(sourceWidth, sourceHeight);
            int cropX = (sourceWidth - crop) / 2;
            int cropY = (sourceHeight - crop) / 2;

            var temporary = RenderTexture.GetTemporary(side, side, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Texture2D result = null;
            try
            {
                var cropped = new Texture2D(crop, crop, TextureFormat.RGBA32, false);
                cropped.SetPixels(source.GetPixels(cropX, cropY, crop, crop));
                cropped.Apply(false, false);

                RenderTexture.active = temporary;
                Graphics.Blit(cropped, temporary);
                result = new Texture2D(side, side, TextureFormat.RGBA32, false);
                result.ReadPixels(new Rect(0, 0, side, side), 0, 0);
                result.Apply(false, false);
                UnityEngine.Object.Destroy(cropped);
                return result;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Screenshot] 生成缩略图失败：" + exception.Message);
                if (result != null) UnityEngine.Object.Destroy(result);
                return null;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(temporary);
            }
        }
    }
}
