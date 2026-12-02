using UnityEngine;

namespace EarthOL
{
    /// <summary>震动反馈全局开关（本地持久化，默认开）。</summary>
    public static class VibrationFeedback
    {
        const string kKey = "eol.vibration.enabled";

        public static bool Enabled
        {
            get => PlayerPrefs.GetInt(kKey, 1) == 1;
            set { PlayerPrefs.SetInt(kKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }
    }
}
