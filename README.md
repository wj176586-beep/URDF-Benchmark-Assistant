# URDF 基准助手 1.8

在 SOLIDWORKS 顶层装配体中为灵巧手逐个关节创建原生基准点、基准面、坐标系和基准轴，便于后续导出 URDF。助手支持独立窗口和 SOLIDWORKS 加载项两种使用方式。

## 从源码启动

需要 Windows x64、SOLIDWORKS 2025、.NET Framework 4.8 和 PowerShell。仓库提供 C# 源码和构建脚本，首次使用请在项目根目录执行以下命令。

```powershell
.\build.ps1
```

如果 SOLIDWORKS 安装在其他位置，可指定包含 `SolidWorks.Interop.sldworks.dll` 和 `SolidWorks.Interop.swpublished.dll` 的目录。

```powershell
.\build.ps1 -Api "C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\api\redist"
```

构建完成后，在 SOLIDWORKS 打开装配体，再双击 **免安装启动.cmd**。如果想在 SOLIDWORKS 内使用，按[使用说明](使用说明.txt)安装加载项。

## 选择操作方式

- **独立工具** 默认打开，适合逐个关节分步创建。建立掌根时先创建 `hand_base_link.d`，再创建 `hand_base_link.zb`，无需建轴。
- **创建关节** 可检查已有关节，也可以选用已有坐标系作为方向模板，选择两侧同轴圆边，预览后一次创建一个关节的六个基准特征。

## 以中指指尖为例

1. 在「独立工具」的名称框输入 `middle_dip`，选中匹配项。需要辅助点时，先创建两侧圆心 `.p1` 和 `.p2`，再用两侧平面创建中间面 `.plane`，将辅助点投影得到 `.d`。
2. 在「坐标系」中确认原点为 `middle_dip.d`。选择已知的两个轴，逐次单击对应平面或直边。选错时按该轴旁的「清除」再选，助手会保留原点和另一轴。
3. 核对轴向与翻转设置，创建 `middle_dip.zb`。在「基准轴」中确认两侧辅助点和正向端，创建 `middle_dip`。
4. 点「选择下一个关节」。例如接着做 `ring_dip.zb` 时，助手会改用 `ring_dip.d` 作原点，沿用上次的方向参照、选轴顺序和翻转。方向相同时直接创建即可。要换其中一轴，点该行的「清除」再选。

方向只在本次连接中保留，刷新装配体或重启助手会清空。使用已有坐标系作模板时，助手会记住原模板和翻转设置。

关节名称已内置，支持部分匹配和自定义名称。首次操作建议使用装配体副本，默认由用户手动保存。

## 为什么选择 C#

- **直接调用 SOLIDWORKS 接口。** C# 通过 SOLIDWORKS 提供的 Interop 程序集访问面、边和特征。[基准创建模块](src/Writer.cs)调用原生接口时，编译器能提前发现部分参数类型和数量错误。
- **及时响应选点和选面操作。** 助手通过 C# 事件订阅[装配体选择通知](src/CoordinateInput.cs)。例如定义 X 和 Z 轴时，可以依次单击原点和两个面，无需按住 Ctrl。选错 X 轴时，单独清除并重选即可，原点和 Z 轴会保留。
- **两种运行方式共用一套界面。** 独立窗口和 SOLIDWORKS 加载项都使用同一个 [WinForms 面板](src/WorkspacePanel.cs)。修改选轴、翻转或名称匹配逻辑时，只需维护一份代码。
- **便于分发。** [构建脚本](build.ps1)会生成独立程序和加载项 DLL。将完整的 `bin` 目录复制到装有 SOLIDWORKS 2025 和 .NET Framework 4.8 的 Windows x64 电脑上，即可运行独立程序，无需安装 Visual Studio 或 Python。

## 开发与测试

- [src](src/) 包含 WinForms 界面、选择记录、几何计算和 SOLIDWORKS COM 接口。
- [测试说明](tests/README.md) 区分离线测试与需要装配体副本的集成测试。
- 构建结果位于 `bin`。签名密钥在本机生成，模型、运行日志和第三方 DLL 均不随源码提交。
