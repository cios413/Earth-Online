using System;
using System.IO;
using UnityEngine;

namespace EarthOL.Profile
{
    /// <summary>把 PNG 字节写入 Android 系统相册（MediaStore）。编辑器/其它平台回退到本机图片目录。</summary>
    public static class MediaStoreSaver
    {
        public static bool SavePngToGallery(byte[] pngBytes, string displayName)
        {
            if (pngBytes == null || pngBytes.Length == 0) return false;
#if UNITY_ANDROID && !UNITY_EDITOR
            return SaveAndroid(pngBytes, displayName);
#else
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "EarthOnline");
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(Path.Combine(dir, Sanitize(displayName) + ".png"), pngBytes);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[MediaStore] Save failed：" + exception.Message);
                return false;
            }
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static bool SaveAndroid(byte[] pngBytes, string displayName)
        {
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (activity == null)
                    {
                        Debug.LogError("[MediaStore] currentActivity 为 null");
                        return false;
                    }

                    var resolver = activity.Call<AndroidJavaObject>("getContentResolver");
                    if (resolver == null)
                    {
                        Debug.LogError("[MediaStore] ContentResolver 为 null");
                        return false;
                    }

                    string fileName = Sanitize(displayName) + ".png";
                    int sdk = GetSdkInt();
                    using (var collection = new AndroidJavaClass("android.provider.MediaStore$Images$Media")
                        .GetStatic<AndroidJavaObject>("EXTERNAL_CONTENT_URI"))
                    using (var values = new AndroidJavaObject("android.content.ContentValues"))
                    {
                        values.Call("put", "_display_name", fileName);
                        values.Call("put", "title", displayName);
                        values.Call("put", "mime_type", "image/png");
                        if (sdk >= 29)
                        {
                            values.Call("put", "relative_path", "Pictures/");
                        }

                        AndroidJavaObject item;
                        try
                        {
                            item = resolver.Call<AndroidJavaObject>("insert", collection, values);
                        }
                        catch (Exception insertException)
                        {
                            Debug.LogError("[MediaStore] insert 异常：" + insertException);
                            return false;
                        }
                        if (item == null)
                        {
                            Debug.LogError("[MediaStore] MediaStore insert 返回 null");
                            return false;
                        }

                        AndroidJavaObject stream = null;
                        try
                        {
                            stream = resolver.Call<AndroidJavaObject>("openOutputStream", item);
                            if (stream == null)
                            {
                                Debug.LogError("[MediaStore] openOutputStream 返回 null");
                                return false;
                            }

                            const int ChunkSize = 64 * 1024;
                            for (int offset = 0; offset < pngBytes.Length; offset += ChunkSize)
                            {
                                int length = Math.Min(ChunkSize, pngBytes.Length - offset);
                                byte[] chunk = new byte[length];
                                Buffer.BlockCopy(pngBytes, offset, chunk, 0, length);
                                stream.Call("write", chunk, 0, length);
                            }
                            stream.Call("flush");
                            stream.Call("close");
                        }
                        catch (Exception writeException)
                        {
                            Debug.LogError("[MediaStore] 写流异常：" + writeException);
                            return false;
                        }
                        finally
                        {
                            if (stream != null) stream.Dispose();
                        }

                    }
                }
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError("[MediaStore] 保存到系统相册失败：" + exception);
                return false;
            }
        }

        static int GetSdkInt()
        {
            try
            {
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                    return version.GetStatic<int>("SDK_INT");
            }
            catch
            {
                return 29;
            }
        }
#endif

        static string Sanitize(string name)
        {
            if (string.IsNullOrEmpty(name)) name = "EarthOnline_Screenshot";
            foreach (char ch in System.IO.Path.GetInvalidFileNameChars())
                name = name.Replace(ch, '_');
            return name;
        }
    }
}
