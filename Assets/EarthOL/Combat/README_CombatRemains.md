# 战斗击败后留存老鼠干

在 `ui-ugui-refactor` 分支原有战斗流程上增加，无需修改场景或预制体。`ARCoreMainSceneBootstrap` 在创建共享运行时时自动配置 `CombatRemainsController`。

## 运行行为

1. 战斗控制器判定最后一击并触发 `Defeated` 时，立即复制当前人物 ID、识别框、关键点、朝向和相机位姿，并从 AR 摄像头背景捕获该人物照片。后续建模不再读取当前选择的目标。
2. 复用 `PersonDistanceEstimator`：默认身高 1.7 m，使用显示方向和裁切已校正的相机投影矩阵，按 `深度 = 身高 × 像素焦距 / 人物像素高度` 估算相机前向深度。沿照片裁切中心反投影，得到模型中心的世界坐标。照片周围的留白也按同样比例换算为米，避免模型缩小。
3. 原有击败皮肤显示后，将**该人物自己的**骨骼/头部与外层果冻皮套分别绘制到同一裁切范围的两张图片。捕获时显式复制皮套材质的运行时关节数组、尺寸、头部与混合半径参数。不会把结算窗口、血条、其他人物或整个相机背景烘焙进模型。黑白两次绘制恢复原 UI 材质的半透明覆盖率；骨骼图使用预乘颜色供照片合成，皮套图保留独立直通 Alpha。
4. 先在冻结照片上运行原有人物分割，再叠加骨骼/头部贴图，形成内层照片。`PersonShowcasePose.ComposeLayers` 在一次姿态加工中同时重采样内层和透明皮套，共享头部/肢体变形、肩膀过渡、躯干缩放及最终裁切。原有 `Compose` 接口仍使用单层流程。内外层分别复用 `PersonPhotoSilhouetteBuilder.BuildFromMask` 生成网格，皮套的几何轮廓独立于显示透明度，建模后恢复原始 Alpha，避免被 0.5 轮廓阈值裁掉。
5. 皮套使用资源材质 `CombatRemainsShell` 和独立透明着色器，关闭深度写入，保留原皮套颜色、透明头部、边缘高光，并沿网格法线向外偏移 6 mm。它作为人物模型的子节点与内层一起固定在空间中，具有独立的网格、贴图和材质，不再被内层 `_SolidContour` 强制设为不透明。
6. 模型放在击败时保存的空间位置，作为 AR Camera 的同级对象保存在 XR 坐标系中。空间模型根节点统一缩放为原来的 80%，人物与透明皮套一起缩小，人物位置估算仍使用原有 1.7 m 身高参数。不会跟随相机或之后的人物移动。同一战斗回合仅生成一次，不同回合拥有独立模型和贴图。

选择其他人物、关闭结算、切换交互功能、重新选择目标以及停止/重启人物识别，都保留本次战斗中已生成的模型。建模任务也独立于这些重置操作运行。返回模式选择页面、开始新的应用会话或销毁运行时组件时，取消任务并释放照片、网格和材质。

## 与现有功能的关系

原有伤害、连击、识别、击败皮肤、结算截图、自由模式长按生成人物展示模型和背包收藏继续使用各自原有流程。空间留存模型使用独立资源，不进入背包收藏。生成过程不打开人物展示页，不暂停当前交互；较重的分割和姿态加工通过队列分帧执行。

本功能留存范围为**当前 AR 战斗会话**，不包含退出应用后恢复空间位置的云锚点或地图持久化。距离沿用原估距器默认的 0.4–8 m 范围。人物未完整入镜、坐下或实际身高偏离 1.7 m 时会有估距误差。照片不可用或人物分割未找到对应轮廓时记录 `[CombatRemains]` 日志，原有击败与结算流程继续运行。

## 验证

使用工程指定的 Unity **2022.3.62f3c1**，菜单：`Tools > Earth OL > Validate combat remains`。

批处理：

```powershell
& "C:\Program Files\Unity\Hub\Editor\2022.3.62f3c1\Editor\Unity.exe" -batchmode -quit -projectPath "C:\Users\31290\Earth-Online" -executeMethod EarthOL.EditorTools.CombatRemainsValidation.Validate -logFile "C:\Users\31290\AppData\Local\Temp\opencode\earth-remains-validation.log"
```

验证涵盖合成颜色与人物轮廓、实际 UI 材质 GPU 捕获、人物间隔离、图片方向与坐标、1.7 m 估距、移动相机和丢失识别后位置保持、多目标模型并存及资源释放。

### 本次验证结果

- Unity 2022.3.62f3c1 实际编译完成，新增专项验证输出 `[CombatRemainsValidation] ALL PASS`，批处理退出码 0。
- 透明皮套修复后，新增专项验证和位置/资源验证均输出 `ALL PASS`。真实皮套单独捕获含 891 个低于 50% 不透明度的像素，以及 3603 个骨骼外包裹区域像素；证明捕获内容包含外皮而不只是骨骼。
- 共用姿态变形的 7282 个像素采样对齐检查通过。GPU 验证使用不透明度只有 20% 的皮套，确认其网格未被裁掉、照片可透过外皮显示，正面、80° 侧面和背面仍透明可见。会话清理也检查外层的网格、贴图和材质释放。
- 验证图保存在系统临时目录 `opencode/CombatRemainsShellValidation.png`，从左到右是单独皮套、照片加皮套和侧面皮套。
- 原有单层老鼠干回归通过：`ReshapedShowcaseValidation`、`PersonShowcaseGeometryValidation` 和 `SegmentedShowcaseGeometryValidation`；原有 `Compose` 调用接口保留。
- 原有 `CombatSnapshotValidation` 的断言通过，原有战斗伤害/连击/暴击/回合规则检查通过，原有 `PersonShowcaseGeometryValidation` 和 `SegmentedShowcaseGeometryValidation` 通过。
- 完整 `CombatIntegrationValidation` 未通过：现有 `Person3DThrowValidation` 通过选择下标 3 后查找旧名称 `3D Thrown 4号 · 箭头`，而当前资源目录下标 3 是 `5 · Jelly Alien`，运行时名称使用当前英文显示名。
- 单独运行现有 `ValidateSessions` 停在 `Free mode keeps original controllers and startup is owned by the menu` 断言；日志还报告原有 `Person3DThrowController.cs:62` 字段初始化 `MaterialPropertyBlock` 的 EditMode 构造警告。上述代码未因本功能改动。
- 已有可安装的 Android ARM64 预览版构建入口 `AndroidBuild.BuildDebugPreviewApk`，使用独立包名 `com.DefaultCompany.EarthOLPreview`。手机实拍照片、真实人物分割和移动 AR 相机的端到端效果仍需真机验收。
- 透明皮套修复版 APK 已构建成功：959.1 MB、0 个构建错误，并通过 `adb install -r -g` 更新到 V2307A 手机。重新生成的留存人物使用双层模型；旧会话模型不会自动补上皮套。

真机验收：进入战斗模式，将完整人物 A 击败；沿侧面移动手机观察模型是否固定在击败位置。关闭结算并选择人物 B，再将 B 击败，确认两份模型同时保留各自照片与皮肤；重启识别后复查两份模型；返回模式选择页并重新进入，确认旧会话模型已清理。真实相机照片、分割模型在手机 GPU 上的运行和 AR 移动稳定性需要通过这些步骤验收。
