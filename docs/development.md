# 开发与原型验收

[项目首页](../README.md) · [游戏设计](game-design.md) · [开发任务](tasks.md) · [技术架构](architecture.md)

本页记录开发环境、复测方法和验收标准。实际进度与下一步见[开发任务](tasks.md)，协作约定见 [AGENTS.md](../AGENTS.md)。

## 开发环境与分工

**方案 A 已确认。** 当前 Windows 工作站运行编辑器、Codex 和 Blender，开发与试玩在同一台机器上进行。以 C#、URP（通用渲染管线）和电脑上的第一人称 3D 体验为基准。首发平台未定，手机和微信小游戏后续再评估。

**工程基线：** 采用已实测的团结引擎 1.11.4（`2022.3.62t21`），不是国际版 Unity 6。优先复用本机版本；工程建立后，以工程版本文件和包锁文件为准。

### 独立工程实测记录 · 2026-12-30

临时普通 3D 工程 `TuanjieMcpTest` 完成了 12 项验证。以下是可跨会话复用的结论，不依赖临时目录、端口、登录码或客户端脚本。

| 验证 | 实际结果 |
| --- | --- |
| 编辑器与连接 | 批处理建项，通过团结官方包管理器安装 `cn.tuanjie.codely.bridge@1.0.100`。Codely CLI `1.0.0-release.83.bc6bf1b` 完成交互登录后，独立客户端通过 stdio 握手，列出 15 个工具。 |
| 场景、脚本与运行 | 用 MCP 编辑器脚本创建墙、地面、相机和标尺，保存 `Assets/BridgeSmoke.unity`。刷新触发 C# 编译，0 错误、0 警告。两次进入和退出 Play Mode，组件日志和运行时脚本分别读到 2400、2000 mm。 |
| 截图与重启 | 三张 1024 × 640 编辑态主相机图中，墙面中线宽度为 352、293、293 像素。重启后端口变化，新会话重新握手，读回宽 2000、高 2600、厚 100 mm。未测试旧会话无缝续连。 |

这验证了**本机工具能协作**，不代表正式工程已接入。没有配置全局 MCP，也没用该测试验证 URP、Blender 资产导入、Windows 打包或实际键鼠手感。不要把临时场景、测试脚本或缓存复制到正式工程。

## 建项步骤（ENV-01 至 ENV-04）

1. **识别工程。** 从仓库根目录检查 `HouseSim/`。没有工程时再建项；若目录非空但缺少版本文件，先查明原因，不覆盖。Windows 常用编辑器路径为 `%ProgramFiles%\Tuanjie\Hub\Editor\2022.3.62t21\Editor\Tuanjie.exe`。已完成本机启动验证，不必重装。若登录或许可失效，由本人处理。
2. **建项并核对渲染管线。** 位置选已有仓库根目录，项目名填 `HouseSim`，不要再初始化一层 Git。已有 `HouseSim/ProjectSettings/ProjectVersion.txt` 时按记录打开，不重新建项。新建时优先用 3D URP 模板；本机预装的普通 `3D` 模板默认使用内置管线，若用它建项，需在包管理器启用 Universal RP（本机带有 `14.2.0-t1`），创建带 Universal Renderer 的 [URP 资源](https://docs.unity.cn/cn/Packages-cn/com.unity.render-pipelines.universal%4014.2/manual/universalrp-asset.html)，在 Graphics 中指定并检查 Quality 是否有覆盖。不要选 `Universal 2D`。
3. **核对 Git。** 在仓库根目录运行 `git status --short --untracked-files=all`。保留 `HouseSim/Assets/` 和对应 `.meta`、`ProjectSettings/`、`Packages/manifest.json` 与 [包锁文件](https://docs.unity3d.com/6000.0/Documentation/Manual/upm-conflicts-auto.html) `Packages/packages-lock.json`。`.gitignore` 已按 `HouseSim/` 配置，`Library/`、`Temp/`、`Logs/`、`UserSettings/` 不应出现在候选文件中。
4. **验证最短循环。** 在正式工程保存 `Assets/HouseSim/Scenes/SmokeTest.unity`。给测试物体挂一段输出尺寸的 C# 脚本，运行、停止、改动后再次运行。检查实际生效的 `GraphicsSettings.currentRenderPipeline` 是 URP、场景无错误材质，控制台无编译错误。保存重开后再次核对尺寸和管线，在[任务清单](tasks.md)记录版本和结果。测试场景与玩家入口分开。

### 正式工程接入与复测（ENV-05）

1. 在正式工程的团结包管理器中核对官方 Bridge 版本。优先使用已验证版本，保留包清单和锁文件。打开工程，等待编译结束和 `Temp/.com-unity-codely.json` 报告就绪。重启后重新发现端口，不提交连接文件。
2. 已有项目级 MCP 工具时直接检查当前连接。否则让 MCP 客户端以仓库根目录为工作目录，通过 stdio 启动下列服务；这不是能单独跑完测试的一次性命令。`codely` 不在 PATH 时检查 `%LOCALAPPDATA%\Programs\Tuanjie Cowork\cli\bin\win32-x64\codely.exe`。不要把用户绝对路径写入共享配置。

   ```powershell
   $project = (Resolve-Path -LiteralPath .\HouseSim).Path
   codely serve unity-mcp --stdio --unity-project-path $project
   ```

3. 握手并枚举工具后，用 `unity_editor` 的 `get_state` 检查编辑器状态，再通过 `exec_editor_script` 只读核对 `Application.dataPath` 指向本仓库的 `HouseSim/Assets`。未确认路径、正在编译、有未保存改动或用户正在试玩时，不执行写操作。若登录提示占用了协议输出，由用户在官方 CLI 中完成登录后再连。
4. 在 `SmokeTest` 中用 `exec_editor_script` 创建宽 2400 mm 的测试墙；改脚本后用 `unity_editor` 的 `refresh` 等待编译。用 `unity_screenshot` 摄取固定视角的主相机画面。进入 Play Mode，用 `exec_runtime_script` 读回实际宽度，用 `unity_console` 核对脚本日志。退出运行后改成 2000 mm 并保存，重复拍摄和读数，重开验证。可和 `ENV-04` 共用这轮操作，分别记录结果。

若 MCP 遇阻，编辑器关闭后可用[团结编辑器命令行](https://docs.unity.cn/cn/tuanjiemanual/Manual/EditorCommandLineArguments.html)的 `-batchmode`、`-executeMethod` 和 `-logFile` 做独立验证。手工或批处理验证可以继续支持灰盒开发，但不能替代 MCP 的通过记录。

## 第一个可操作样板

只做一间等比例的卫生间，用简单形体表示墙、地面、门和浴室柜。先跑通两个小场景，不要求先完成全部工种。

- **贴砖交接。** 在日程里安排贴砖，切到第一人称接手，贴上几块，再交回师傅。切回日程能看到余量减少，回到现场能认出自己贴的那几块砖。与此同时，另一笔材料仍按时到货。
- **门被卡住。** 在两个独立样例中使用相同的门和不同的地面总厚度。先看图纸上的预留，再实际推门：一扇能打开，另一扇在碰到地面时停住。不能靠切换一段预设失败动画来代替尺寸判断。

这一阶段可以用简化的工人和订单数据。先试玩确认方向，再扩为下面的完整卫生间原型。

## 实现建议

**图纸、日程和 3D 场景描述同一个工地。** 计划描述想做什么，施工记录描述已经做了什么。改计划不能抹去已铺的砖，切换视角也不能重新生成一份进度。

| 模块 | 建议做法 |
| --- | --- |
| 房屋与构件 | 用真实尺寸和位置描述墙段、门洞、地面各层、管线、砖格和柜体。由这些数据生成图纸和 3D 几何，只更新受影响的区域。碰撞用实际尺寸，热损失与渗漏用可解释的简化规则。 |
| 日程与委派 | 让工地时钟独立于画面帧率，处理暂停、加速、到货、材料消耗、工人和施工区域占用、固化等待与费用。先跑通不需要手动操作的完整流程。 |
| 手动施工 | 玩家和师傅共用一张工单。按墙段或砖格记录完成量，一处不能被双方同时施工。交接保留已完成部分，材料和费用不重复结算。 |
| 风险与补救 | 在不可逆操作前检查相关部位，提示具体后果。等待决定时只挂起相关工作，加速不能越过提示。补救作为新工单记录，保留原缺陷、支出和剩余影响。 |
| 存档与追溯 | 保留时间、施工事实、未完工单、检查记录和已作出的风险决定。若引入随机事件，保存其状态，避免读档重新抽取结果。 |

## 完整卫生间原型的验收场景

| 试玩方式 | 应观察到的结果 |
| --- | --- |
| 全程只排日程 | 从毛坯到入住试用无需强制手动施工。遇到延期，能看懂缺什么、谁在等、能调整哪些工作。 |
| 拆隔墙、砌墙、贴砖分别中途接手再交回 | 已做部分不变，余量、库存和账单相符。其他独立工作继续；暂停时不推进，恢复存档不重复扣费。 |
| 分别用手动和委派方式在未防水区域铺砖 | 覆盖前均提示风险。可以先安排防水，也可以坚持施工。后者能复现入住渗漏，补救不能恢复缺失的防水层。做好防水但跳过检查不会因此产生缺陷。 |
| 分别改变保温条件、地面总厚度和管线位置 | 固定总厚度比较试暖，固定门底高度比较开门，再改变排水管与抽屉的相对位置。图纸、现场表现和使用反馈能对应到各自原因。 |

试玩后先确认玩家能否说清自己做过的决定、造成的后果和仍可采取的补救，再决定如何扩展到全屋。
