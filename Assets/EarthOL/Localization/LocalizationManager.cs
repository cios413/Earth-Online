using System;
using System.Collections.Generic;
using UnityEngine;

namespace EarthOL.Localization
{
    /// <summary>语言：英文 / 中文。</summary>
    public enum Language { English = 0, Chinese = 1 }

    /// <summary>
    /// 全局语言管理器（单例静态）。默认英文，切换后持久化到 PlayerPrefs，
    /// 并通过 <see cref="LanguageChanged"/> 广播，让各 UI 刷新文字与图片。
    /// </summary>
    public static class LocalizationManager
    {
        const string kPrefsKey = "earthol.language";

        static Language s_Current = Language.English;
        static bool s_Loaded;

        public static event Action LanguageChanged;

        public static Language Current
        {
            get { if (!s_Loaded) Load(); return s_Current; }
        }

        public static bool IsChinese => Current == Language.Chinese;

        static void Load()
        {
            s_Loaded = true;
            int saved = PlayerPrefs.GetInt(kPrefsKey, (int)Language.English);
            s_Current = saved == (int)Language.Chinese ? Language.Chinese : Language.English;
        }

        public static void SetLanguage(Language lang)
        {
            if (s_Loaded && s_Current == lang) return;
            s_Current = lang;
            s_Loaded = true;
            PlayerPrefs.SetInt(kPrefsKey, (int)lang);
            PlayerPrefs.Save();
            LanguageChanged?.Invoke();
        }

        public static void Toggle() => SetLanguage(IsChinese ? Language.English : Language.Chinese);

        /// <summary>按当前语言返回文案。英文为原文/key，中文时查表返回中文；查不到回退英文。</summary>
        public static string T(string english)
        {
            if (string.IsNullOrEmpty(english) || !IsChinese) return english;
            return ZhByEnglish.TryGetValue(english, out string zh) ? zh : english;
        }

        static Dictionary<string, string> s_EnByChinese;

        /// <summary>中文 → 英文 反向查表（切换回英文时恢复原文）。</summary>
        public static string ToEnglish(string chinese)
        {
            if (string.IsNullOrEmpty(chinese)) return chinese;
            if (s_EnByChinese == null)
            {
                s_EnByChinese = new Dictionary<string, string>();
                foreach (var pair in ZhByEnglish)
                    if (!s_EnByChinese.ContainsKey(pair.Value))
                        s_EnByChinese[pair.Value] = pair.Key;
            }
            return s_EnByChinese.TryGetValue(chinese, out string en) ? en : chinese;
        }

        /// <summary>英文 → 中文 对照表。</summary>
        public static readonly Dictionary<string, string> ZhByEnglish = new Dictionary<string, string>
        {
            // 模式 / 通用
            { "Combat", "战斗模式" },
            { "Free", "自由模式" },
            { "Choose a Mode", "选择你的玩法" },
            { "Tap to select mode", "点击选择模式" },
            { "loading", "加载中" },
            { "Preparing camera and person detection...", "正在准备相机与人物识别…" },
            { "Back", "返回选择" },
            { "Re-select", "重新选择" },
            { "Sticker", "贴图" },
            { "Sticker Skin", "贴图皮肤" },
            { "Mouse Dried", "老鼠干" },
            { "Back to Deform", "返回形变" },
            { "Long-press a person to grab Mouse Dried", "长按人物以抓取老鼠干" },
            { "Replaced Mouse Dried in backpack", "已替换背包中的老鼠干" },
            { "Screenshot failed", "截图失败" },
            { "Screenshot saved", "截图已保存" },
            { "Coming Soon", "敬请期待" },
            { "Selected", "已选择" },
            { "Select", "选择" },
            { "Clear", "清空" },
            { "Sticker to apply later", "用于之后生成的贴图" },
            // 检测状态
            { "Loading Model", "加载模型" },
            { "Waiting for Camera", "等待相机" },
            { "Searching for People", "搜索人物" },
            { "Building Model", "生成模型" },
            { "Detection error, retrying", "识别异常，自动重试" },
            { "Detection Error", "识别错误" },
            { "Running", "运行中" },
            { "Throw after detection starts", "开始识别后可投掷" },
            { "Swipe to select · Tap person to throw · Push down to collapse", "左右滑动选物 · 点击人物投掷 · 下推收起" },
            { "Long-press to drag a prop and smack objects", "可以长按将道具拖出以拍打对象" },
            { "Tap to select target", "点击以选择目标" },
            // 展示
            { "Exit", "退出展示" },
            { "Replace Mouse Dried", "替换背包中的老鼠干" },
            { "Delete Mouse Dried", "删除该老鼠干" },
            // 结算
            { "Person Sticker Screenshot", "人物贴图截图" },
            { "Screenshot failed this round", "本回合截图失败" },
            { "No screenshot this round", "本回合暂无截图" },
            { "Person Sticker Screenshot - Save Failed", "人物贴图截图 · 保存失败" },
            { "Person Sticker Screenshot - Saved", "人物贴图截图 · 已保存" },
            { "Attacks ", "攻击 " },
            { " hits    Max Combo ", " 次    最高连击 " },
            { "\nCrits ", "\n暴击 " },
            { " hits    Effective Damage ", " 次    有效伤害 " },
            { "hits", "次" },
            { "Crit ", "暴击 " },
            // 手势
            { "Press", "按压" },
            { "Swipe", "挥扫" },
            { "Throw", "投掷" },
            { "Projectile", "投掷物" },
            { "Person", "人物" },
            { " - Selected", " · 已选择" },
            { " - Tap", " · 点击" },
            { "Tap a person to select", "点击人物选择目标" },
            { "Person lost, tap to re-select", "人物丢失，请重新点击选择" },
            { "No reliable person found, tap again", "未找到可靠的人物，请重新点击" },
            { "Pose detection failed, check logs and re-select", "姿态检测失败，请检查日志后重新选择" },
            { "Selecting person", "正在选择人物" },
            { "Waiting for AR camera", "等待 AR 相机画面" },
            { "Orientation changed, tap the person again", "画面方向已变化，请重新点击人物" },
            // 扫描 / 检测
            { "Scan", "扫描" },
            { "Rescan interval (seconds)", "每隔多久重新扫一次画面（秒）" },
            { "Max objects to list", "一次最多列出几个物体" },
            { "Frame difference threshold (higher = slower)", "画面差异阈值，越大越迟钝" },
            { "Grab Frame", "抓帧" },
            { "Exclude own 3D overlays when grabbing (camera only) to avoid polluting detection", "抓帧时把自己的 3D 叠加物排除掉（只留摄像头画面），避免污染识别" },
            { "Initializing...", "初始化中…" },
            { "Shared tracking not found", "未找到共享跟踪" },
            { "Ready", "就绪" },
            { "Waiting", "等待" },
            { "Test: select first candidate", "测试：选中第一个候选" },
            { "Person/Object Classifier (no model)", "人/物体分类（无模型）" },
            { "Object", "物体" },
            { "Saliency Detection (no model)", "显著性检测（无模型）" },
            { "person", "人" },
            // 账户
            { "Retry Loading Save", "重试读取存档" },
            { "Log Out", "退出登录" },
            { "Exit Game", "退出游戏" },
            { "Connecting to cloud service...", "正在连接云端服务…" },
            { "Checking login status...", "正在检查登录状态…" },
            { "Logging in...", "正在登录…" },
            { "The two passwords do not match.", "两次输入的密码不一致。" },
            { "Registering...", "正在注册…" },
            { "Cloud save initialization failed: ", "云端存档初始化失败：" },
            { "Cloud save authorization failed: ", "云端存档授权失败：" },
            { "Loading cloud save...", "正在读取云端存档…" },
            { "Cloud save data is malformed.", "云端存档格式异常，无法解析。" },
            { "Player", "玩家" },
            { "Tap anywhere to start", "点击任意处开始游戏" },
            { "Failed to load cloud save: ", "读取云端存档失败：" },
            { "\n\nYour progress will not be reset. Check your network and retry, or log out.", "\n\n不会重置你的游戏进度。请检查网络后重试，或退出登录。" },
            { "Account: ", "账号：" },
            { "No account? Register now", "还没有账号？立即注册" },
            { "Back to Login", "返回登录" },
            { "Please enter a username.", "请输入用户名。" },
            { "Username can only contain letters, digits, and - _ .", "用户名只能包含字母、数字以及 - _ ." },
            { "Please enter a password.", "请输入密码。" },
            { "Username must be 3-20 characters.", "用户名长度需为 3–20 个字符。" },
            { "Password must be 8-64 characters.", "密码长度需为 8–64 个字符。" },
            { "Min. 8 characters; include uppercase, lowercase, digits and symbols.", "至少 8 个字符，需包含大写字母、小写字母、数字和符号。" },
            { "Password must include uppercase, lowercase, digits, and symbols.", "密码需包含大写字母、小写字母、数字和符号。" },
            { "Network error, please check your connection and retry.", "网络异常，请检查网络后重试。" },
            { "Too many requests, please try again later.", "操作过于频繁，请稍后再试。" },
            { "This project is not authorized to access the service. Contact an administrator.", "当前工程无权访问该服务，请联系管理员。" },
            { "This username is already registered.", "该用户名已被注册，请更换用户名。" },
            { "Invalid username or password format.", "用户名或密码格式不符合要求。" },
            { "Login failed: account does not exist or wrong password.", "登录失败：该账号不存在或密码错误，请重新登录。" },
            { "Incorrect password. Please try again.", "密码错误，请重新尝试。" },
            { "This account is banned.", "该账号已被封禁。" },
            { "Login state is invalid, please retry.", "当前登录状态异常，请重试。" },
            { "Registration failed, please try again later.", "注册失败，请稍后重试。" },
            { "Login failed, please try again later.", "登录失败，请稍后重试。" },
            { "Initialization failed: project is not linked to Unity cloud, or service config is invalid.", "初始化失败：工程未正确关联 Unity 云项目，或服务配置无效。" },
            { "Initialization failed: network error connecting to Unity services.", "初始化失败：网络异常，无法连接 Unity 服务，请检查网络后重试。" },
            { "Initialization failed, please try again later.", "初始化失败，请稍后重试。" },
            { "Network error, auto-login failed. Check your connection and log in again.", "网络异常，自动登录失败，请检查网络后重新登录。" },
            { "Session expired, please log in again.", "登录会话已失效，请重新登录。" },
            { "Auto-login failed, please log in again.", "自动登录失败，请重新登录。" },
            { "Cloud save is not initialized.", "云端存档尚未初始化。" },
            { "Cloud save is not authorized, please log in again.", "云端存档尚未授权，请重新登录。" },
            { "Network error, cannot access cloud save.", "网络异常，无法访问云端存档。" },
            { "Cloud save does not exist.", "云端存档不存在。" },
            { "Cloud save operation failed, please retry.", "云端存档操作失败，请重试。" },
            { "Service not initialized.", "服务尚未初始化。" },
            // 个人中心
            { "Combat Intensity", "战斗强度" },
            { "Strong", "强" },
            { "Medium", "中" },
            { "Weak", "弱" },
            { "Vibration: On", "震动反馈：开" },
            { "Vibration: ", "震动反馈：" },
            { "On", "开" },
            { "Off", "关" },
            { "No screenshots yet\nTap the camera button to capture", "暂无截图\n点击右上角相机按钮截图" },
            // 截图预览
            { "Save Locally", "保存到本地" },
            { "Delete Screenshot", "删除截图" },
            { "Delete this screenshot?", "确定删除这张截图吗？" },
            { "Cancel", "取消" },
            { "Confirm Delete", "确认删除" },
            { "Save failed: image read error", "保存失败：图片读取失败" },
            { "Saved to gallery", "已保存到系统相册" },
            { "Save failed", "保存失败" },
            // 语言选择
            { "Language", "语言" },
            { "English", "英文" },
            { "Chinese", "中文" },
            { "中文", "中文" },
        };
    }
}
