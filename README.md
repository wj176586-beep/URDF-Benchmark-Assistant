# URDF 基准助手 1.6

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

## 以中指指尖为例

1. 在「独立工具」的名称框输入 `middle_dip`，选中匹配项。需要辅助点时，先创建两侧圆心 `.p1` 和 `.p2`，再用两侧平面创建中间面 `.plane`，将辅助点投影得到 `.d`。
2. 在「坐标系」中确认原点为 `middle_dip.d`。选择已知的两个轴，逐次单击对应平面或直边。选错时按该轴旁的「清除」再选，助手会保留原点和另一轴。
3. 核对轴向与翻转设置，创建 `middle_dip.zb`。在「基准轴」中确认两侧辅助点和正向端，创建 `middle_dip`。

关节名称已内置，支持部分匹配和自定义名称。首次操作建议使用装配体副本，默认由用户手动保存。

## 开发与测试

- [src](src/) 包含 WinForms 界面、选择记录、几何计算和 SOLIDWORKS COM 接口。
- [测试说明](tests/README.md) 区分离线测试与需要装配体副本的集成测试。
- 构建结果位于 `bin`。签名密钥在本机生成，模型、运行日志和第三方 DLL 均不随源码提交。
