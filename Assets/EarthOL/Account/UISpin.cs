using UnityEngine;

namespace EarthOL.Account
{
    /// <summary>让挂载的 UI 元素绕 Z 轴缓慢自转（用于首页装饰元素）。</summary>
    public sealed class UISpin : MonoBehaviour
    {
        public float degreesPerSecond = 18f;
        void Update()
        {
            transform.Rotate(0f, 0f, degreesPerSecond * Time.unscaledDeltaTime);
        }
    }
}
