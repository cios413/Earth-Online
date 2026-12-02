using System;
using System.IO;
using System.Reflection;
using Unity.UOS.Common;
using Unity.UOS.Encrypt;
using UnityEngine;

namespace EarthOL.EditorTools
{
    public static class PublishConfigurationValidation
    {
        public static void Validate()
        {
            string keyPath = Path.Combine(Application.dataPath, "Resources/LocalUosEncryptionKey.txt");
            if (!File.Exists(keyPath) || EncryptKey.Value != File.ReadAllText(keyPath).Trim())
                throw new InvalidOperationException("Local SDK key was not preserved during credential migration.");
            const string probe = "earth-online-configuration-check";
            if (EncryptManager.Decrypt(EncryptManager.Encrypt(probe)) != probe)
                throw new InvalidOperationException("Local SDK encryption round-trip failed.");
            if (string.IsNullOrEmpty(Settings.AppID) || string.IsNullOrEmpty(Settings.AppSecret))
                throw new InvalidOperationException("Existing local UOS settings no longer decrypt.");
            var lookup = typeof(AndroidBuild).GetMethod("SigningSetting", BindingFlags.NonPublic | BindingFlags.Static);
            if (string.IsNullOrEmpty((string)lookup.Invoke(null, new object[] { "EARTHOL_KEYSTORE_PASSWORD", null })))
                throw new InvalidOperationException("Existing local signing settings were not preserved.");
            Debug.Log("[PublishConfigurationValidation] PASS: local encryption, existing UOS settings and signing lookup; no secret values logged.");
            UILayoutValidation.Validate();
        }
    }
}
