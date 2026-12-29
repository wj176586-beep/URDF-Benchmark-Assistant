# 回归测试

DirectionReuseTest.cs 模拟坐标系成功写入后的面板操作，验证跨关节沿用方向、六种顺序和翻转、当前关节原点、单轴重选、放弃修改、掌根方向、原模板恢复与刷新清空。无需连接 SOLIDWORKS。

CoordinatePicksTest.cs 验证逐次单击、点替换、按轴清除、清除后忽略原选择、Ctrl 兼容、六种顺序与保留另一轴。CoordinatePanelTest.cs 在内存中点击实际轴行的清除按钮，验证原点不变、补选目标、切换轴对和只清方向。

NameSearchTest.cs 检查新特征名称的部分匹配、大小写、清空、无匹配、自定义输入以及筛选后跨步骤沿用同一关节。

TreeSelectionTest.cs 通过模拟接口检查单项和整组选择、按 Ctrl 继续选择、投影补选、手选同名特征、原生命令，以及滚动选项的恢复和失败分支。此测试不连接或写入装配体。

AutoPointPanelTest.cs 在内存中模拟更换圆边、直边、平面和曲面，检查自动取点提示、空选、多选、无效参照、手动模式、名称及辅助点后续步骤。无需连接 SOLIDWORKS。

FixedListTest.cs 可独立编译运行，只引用 HandDatum.dll，检查掌根、两套关节顺序、可选拇指横滚和方向。无需启动 SOLIDWORKS。

FeatureNamesTest.cs 离线检查每个工具与点类型组合的 22 个完整名称。ToolNamesPanelTest.cs 在内存中检查下拉选项、切换工具、可见控件和自定义名称，无需连接 SOLIDWORKS。引用 HandDatum.dll、两个 Interop、System.Windows.Forms.dll 和 System.Drawing.dll。

SelectionMapTest.cs 在内存中验证原点自动匹配、手选优先、方向顺序、同数量换面、原生坐标系选择标记、无效选择与自动端点，引用 HandDatum.dll。

AxisDirectionTest.cs 验证六种手选顺序、翻转组合、右手系及模板方向。AxisPanelTest.cs 在内存中检查独立工具的轴对及复选框、助手方向预览和模板翻转。这两项测试无需 SOLIDWORKS。

涉及装配体的测试仅使用独立 SOLIDWORKS 进程、一次性工作目录和装配体副本。测试会创建特征并保存副本。不要使用正在编辑生产文件的进程。把专用进程号写到该目录的 test.pid，装配副本名称为 O6I_Verify.SLDASM。代码同时核验 PID 和绝对路径。

使用 .NET Framework 4.x x64 编译器，源文件编码 UTF-8。工作目录放入 bin 中的两个 Interop 和 HandDatum.dll。每个测试单独编译，引用同目录 HandDatum.dll 和所需 Interop。按顺序串行运行。

1. CopySession.exe <PID> open 仅在空会话打开指定副本。操作 close 仅关闭测试副本。退出宿主前先保存，并关闭外部工具。测试机曾在 ExitApp 后报告退出异常，现已移除自动退出调用。
2. Probe.exe 按手工特征提取两条边，分别搜索同轴候选。rank 按圆心、直径和同一相邻平面比对，0 表示未命中。
3. Regression.exe 以 QA_ 名称创建 11 组特征，并重建、比较和保存。关闭重开后在工作目录创建 check.only 文件再运行，仅读取回测。
4. `Exporter.exe "路径\SW2URDF.dll"` 调用本机已有导出器的公开轴向方法。请传入实际 DLL 路径并确保依赖齐全。此测试只做关节轴核对。
5. Extra.exe 验证取点、掌根、特殊方向、非法输入与清理。PanelTest.exe 无参数验证取消，single write 验证单边推荐后确认，write save 验证逐次保存。后者会把当前副本内的测试修改一并保存。
6. ComSmoke.exe 在隔离的测试目录中使用 /win32manifest:ComSmoke.manifest 构建，旁置 HandDatum.manifest。两份测试清单中的 publicKeyToken 对应此次发布签名。在其他电脑以新密钥重编后需换成本地程序集的令牌。这个测试只验证类型库和 COM 激活，不能证明实际宿主已加载。

测试中的编号和名称仅用于找回这个 O6I 样本的手工对照。运行时通过几何、原生特征定义和持久引用读取实际输入。
