using System;
using System.IO;
using UnityEngine;

namespace Unity.UOS.Encrypt
{
    /// <summary>Loads the machine-local SDK encryption key without storing a secret in source control.</summary>
    public static class EncryptKey
    {
        static string s_Value;

        public static string Value
        {
            get
            {
                if (!string.IsNullOrEmpty(s_Value)) return s_Value;
                s_Value = Environment.GetEnvironmentVariable("EARTHOL_UOS_ENCRYPTION_KEY");
                if (!string.IsNullOrEmpty(s_Value)) return s_Value;
#if UNITY_EDITOR
                string path = Path.Combine(Application.dataPath, "Resources/LocalUosEncryptionKey.txt");
                if (File.Exists(path)) s_Value = File.ReadAllText(path).Trim();
#else
                var asset = Resources.Load<TextAsset>("LocalUosEncryptionKey");
                if (asset != null) s_Value = asset.text.Trim();
#endif
                return s_Value ?? string.Empty;
            }
            set => s_Value = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Preload() { _ = Value; }
    }
}
