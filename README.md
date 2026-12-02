# Earth Online

Unity AR 工程，包含注册/登录、用户云存档、个人中心、截图收集、自由模式与战斗模式、人物识别、皮肤及老鼠干收藏、空间模型留存、中英文本地化 UI。

## 打开工程

使用 Unity **2022.3.62f3c1**。Android 构建需要该版本的 Android Build Support（SDK、NDK、OpenJDK）。用 Unity Hub 打开仓库根目录，等待 `Packages/manifest.json` 中的 AR Foundation、Sentis、Unity Authentication、UOS Launcher 和 Cloud Save 依赖解析。

入口场景：`Assets/Scenes/ARCoreMainScene.unity`。所有运行时脚本、UI 预制体、图片、材质、模型、字体、场景、包清单与 ProjectSettings 均在仓库中。

## 注册、登录与云存档配置

账户实现位于 `Assets/EarthOL/Account/`，不依赖个人中心 UI 才能注册或登录。注册/登录通过 Unity Authentication；云存档通过 UOS Cloud Save，并按当前登录的 PlayerId 隔离。使用自己的 Unity 账号关联/授权当前 Unity 云项目，在服务控制台启用用户名密码登录。

实际 UOS 凭据、加密后的 SDK 配置、SDK 加密密钥、Android 签名密码和 keystore 是本地配置，不进入 Git。`.env.example` 仅列出配置项，不包含真实值。

旧 Vuforia 许可配置 `Assets/Resources/VuforiaConfiguration.asset` 同样留在本地；当前主场景使用 AR Foundation/ARCore，不依赖该旧许可配置。

首次配置：

1. 在仓库根目录执行 `python Tools/prepare_local_credentials.py`。它创建被 Git 忽略的 `Assets/Resources/LocalUosEncryptionKey.txt`，不会输出密钥值。
2. 在 Unity 的 `UOS > Launcher` 中配置自己的 AppID、AppSecret、AppServiceSecret 和环境。SDK 在本地生成 `Assets/Resources/UOSSettings.asset` 及 `Assets/Editor/UOSEnvironments.asset`，这些文件及其 `.meta` 被忽略。
3. 若由项目拥有者单独提供本地配置，应让 UOSSettings、UOSEnvironments 与 LocalUosEncryptionKey 三者配套，避免密文与解密密钥不一致。不要用 SDK 的 Regenerate Encrypt Key 菜单覆盖已提交的无密钥读取器；需要变更加密配置时先备份本地配置并重新配置。

`EncryptKey.Value` 从环境变量或本地 Resources 文本读取，源码没有密钥常量。手机运行所需的本地 SDK 配置会随本机构建进入安装包，Git 仓库不分发它们。未配置云服务时，账户 UI 会显示初始化/授权错误；它不会伪造成功或创建匿名替代账号。

## Android 构建

- 本地预览：执行 `EarthOL.EditorTools.AndroidBuild.BuildDebugPreviewApk`，输出 `Builds/地球ol-手改版.apk`，包名 `com.DefaultCompany.EarthOLPreview`，不需要正式签名密钥。
- 正式签名：配置 `.env.example` 列出的 `EARTHOL_KEYSTORE_*` / `EARTHOL_KEY_*` 环境变量，或写入被忽略的 `.local-secrets/build-signing.env`，再执行 `BuildApk` / `BuildPreviewApk`。keystore 文件留在本地。

预览构建命令示例：

```powershell
& "C:\Program Files\Unity\Hub\Editor\2022.3.62f3c1\Editor\Unity.exe" -batchmode -quit -buildTarget Android -projectPath "C:\path\Earth-Online" -executeMethod EarthOL.EditorTools.AndroidBuild.BuildDebugPreviewApk -logFile "C:\path\build.log"
```

`Library/`、`Temp/`、`Builds/`、日志、IDE 生成文件和本地凭据不属于工程源码，不进入 Git。APK 需要在完成本地云配置后构建。

## 功能与验证说明

- [自由模式展示退出后抛物线飞行及空间留存](Assets/BodyThrow/README_FreeShowcasePlacement.md)
- [战斗击败留存与透明皮套](Assets/EarthOL/Combat/README_CombatRemains.md)
- [中英文账户、截图与侧边栏 UI 调整及验证结果](Assets/EarthOL/README_UI_Layout.md)

Unity 可执行验证入口：`EarthOL.EditorTools.UILayoutValidation.Validate`、`ShowcaseWorldPlacementValidation.Validate`、`ShowcaseWorldPlacementValidation.ValidateRegressions`。详细说明中保留了未通过的较广范围皮肤 GPU 检查记录。自动 UI 检查使用测试文本，不提交真实注册请求。

`Li` 分支按项目拥有者要求，以当前完整工程快照强制更新，不沿用原 `Li` 分支的旧提交历史。实际密钥和本机生成文件不在工程快照中。
