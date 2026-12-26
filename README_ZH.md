# CU Sandbox

**Casualties: Unknown** 的沙盒模组：想测试什么都可以，你的正式存档永远不会被标记为作弊。

我是在制作另一个模组 CU Emotes 时做出这个沙盒的。我需要在每个角色身上测试我的表情动作，但我还没有解锁所有角色，而靠作弊解锁又会让我的正式存档被标记为作弊。所以我做了一个沙盒：它就在你的正式游戏旁边，但从不碰它。

> 本中文说明为机器翻译，欢迎指正（可以提交 issue，或在模组页面留言）。

**在 Nexus Mods 下载：** https://www.nexusmods.com/scavprototype/mods/1295

[English](README.md) · [Français](README_FR.md)

## 前置要求

- Casualties: Unknown 1.0.2 或 1.1.0 完整版，或免费试玩版，Windows 系统。
  “在我的存档中练习”需要完整版游戏 1.1.0。
- BepInEx 5.4.23.5（Windows x64）：  
  https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.5/BepInEx_win_x64_5.4.23.5.zip
- 不需要其他任何模组。

BepInEx 的详细下载帮助（Assets、常见陷阱）：见本文件末尾的附录。

## 安装

请先关闭游戏：

1. 找到游戏文件夹：在 Steam 中右键点击游戏 > 管理 > 浏览本地文件。
   就是包含 `CasualtiesUnknown.exe` 的那个文件夹。
2. 把 BepInEx 的 .zip 解压到游戏文件夹，启动一次游戏，然后关闭。
3. 打开 CU Sandbox 的 .zip，将 `CUSandbox` 文件夹复制到游戏文件夹中的
   `BepInEx\plugins\`。你会得到 `BepInEx\plugins\CUSandbox\`，里面有 `CUSandbox.dll` 和 `Locales` 文件夹。

**试玩版**：在试玩版的文件夹（`Casualties Unknown Demo`）中按相同步骤操作。
每个游戏都需要各自的 BepInEx 和各自的一份 CU Sandbox。

**卸载**：删除 `BepInEx\plugins\CUSandbox\` 和 `BepInEx\config\heuryus.cusandbox.cfg`
（在每个安装过的游戏中）。如果游戏在沙盒中崩溃过，请先在 CU Sandbox
仍然安装的情况下再启动一次游戏，再删除模组：你的存档会在那时被放回原处。
之后可以删除 `%USERPROFILE%\AppData\LocalLow\Orsoniks\CUSandbox\`（见“你的正式存档是安全的”）。

## 检查安装

通过 Steam 启动游戏，进入一次沙盒，然后退出。与你的文件夹对比：

```
Casualties Unknown\                          (游戏文件夹)
├── CasualtiesUnknown.exe                    (游戏)
├── CasualtiesUnknown_Data\                  (游戏)
├── MonoBleedingEdge\                        (游戏)
├── UnityCrashHandler64.exe                  (游戏)
├── UnityPlayer.dll                          (游戏)
├── .doorstop_version                        (BepInEx)
├── changelog.txt                            (BepInEx)
├── doorstop_config.ini                      (BepInEx)
├── winhttp.dll                              (BepInEx)
└── BepInEx\
    ├── LogOutput.log                        (BepInEx，启动时生成)
    ├── cache\                               (BepInEx，启动时生成)
    ├── config\
    │   ├── BepInEx.cfg                      (BepInEx，启动时生成)
    │   └── heuryus.cusandbox.cfg            (CU Sandbox，启动时生成)
    ├── core\                                (BepInEx，整个文件夹)
    │   ├── 0Harmony.dll, 0Harmony20.dll
    │   ├── BepInEx.dll, BepInEx.Harmony.dll, BepInEx.Preloader.dll
    │   ├── HarmonyXInterop.dll
    │   ├── Mono.Cecil.dll, Mono.Cecil.Mdb.dll, Mono.Cecil.Pdb.dll,
    │   │   Mono.Cecil.Rocks.dll
    │   ├── MonoMod.RuntimeDetour.dll, MonoMod.Utils.dll
    │   └── 0Harmony.xml, BepInEx.xml, BepInEx.Harmony.xml,
    │       BepInEx.Preloader.xml, MonoMod.RuntimeDetour.xml,
    │       MonoMod.Utils.xml
    └── plugins\
        └── CUSandbox\                       (CU Sandbox，整个文件夹)
            ├── CUSandbox.dll
            ├── LICENSE.txt, README.txt, README_FR.txt, README_ZH.txt
            └── Locales\
                ├── EN-heuryus.cusandbox.json
                ├── fr-FR-heuryus.cusandbox.json
                └── zh-CN-heuryus.cusandbox.json
```

其他模组会在旁边加入自己的文件（例如 `plugins\` 里的 `Together` 文件夹）。
试玩版的文件夹（`Casualties Unknown Demo`）结构相同。

进入沙盒时，CU Sandbox 还会在游戏存档文件夹（`...\Orsoniks\CasualtiesUnknown\`）旁边创建
`%USERPROFILE%\AppData\LocalLow\Orsoniks\CUSandbox\`：会话期间你的存档副本保存在这里。

## 使用方法

- **从主菜单进入沙盒**：点击睡袋脚边的玩偶（我亲手画的）。在某些节日活动期间玩偶会隐藏，
  这时版本号上方会显示一个文字按钮 **沙盒模式**。
- **选择角色**：三个角色都可选，包括需要通过游玩解锁的两个。它们在你的正式游戏里仍然保持未解锁。
- **选择地点**：**训练实验室**（教程房间，作为空的测试房间），或第 **1 到 9** 层的真实地层，
  带有真实的地形结构。
- **设置光照**（漆黑一片、勉强可见、明亮），在真实地层中还可以选择允许哪些自然生成：
  生物、陷阱、地面物品、幸存者、地层随机效果、辐射。
- **生成物品、敌人和场景物件**（容器、植物、陷阱、机器、矿物）：按 **F3** 打开菜单，
  样式与游戏的制作菜单相同。点击即可放置，最远 60 米。对着空中点击时，敌人会落到下方的地面。
  如果某个位置不行，会有提示说明原因（“太远了”“下方没有地面”……）。
- **成年棘背兽**（Elder thornback，第 5 层的首领）在“敌对生物”标签页中：一次只能有一只，
  只能放在地层中，并且要远离世界边缘和建筑结构。
- F3 菜单的 **液体** 标签页：手持一个液体容器（水壶、瓶子、桶……），点击一种液体，
  容器会先被清空，再装满这种液体。
- **在我的存档中练习**（完整版 1.1.0）：在启动界面选择你的一个存档，在沙盒中游玩它的副本，
  带着它的角色、地层和物品栏，从你离开的地方继续。你的正式存档只会被读取，永远不会被修改。
- **玩家能力**（F3 菜单的“玩家”标签页）：不死、自由飞行（游戏自带的飞行；按住左 Shift
  可以 4 倍速飞行）和全部治疗。飞行时不会受到攻击、陷阱和射击的伤害；液体、温度和身体状况仍然有效。
- 沙盒中**所有制作配方都已解锁**。
- **随时离开，不会死亡**：在暂停菜单中点“退出”，或在地层结束时点“退出”。在第 9 层底部，
  “继续”会被拒绝（“第9层：沙盒模式的最底层”）。
- **语言**：英语、法语和简体中文，跟随游戏语言。
- **在试玩版中**：同样的玩偶、启动界面和 F3 菜单，但仅限于试玩版中能遇到的内容：
  只有 Experiment，训练实验室或第 **1 到 5** 层，F3 菜单中有 282 种物品、7 种敌人
  （包括成年棘背兽）、液体以及第 1 到 5 层的场景物件。全部治疗同样可用。试玩版中没有“在我的存档中练习”。
- **点赞提醒**：一次会话结束后，每天最多一次，会显示一条小提示，建议你在 Nexus 上为模组点赞（endorse）。
  只有点击时才会打开 Nexus 页面；“不再显示”会永久关闭它。

## 你的正式存档是安全的

- 沙盒从不保存游戏。
- 进入沙盒时会复制你的存档文件夹，离开时放回原处；即使按了 Alt+F4 或游戏崩溃也一样
  （会在下次启动时放回）。副本保存在 `%USERPROFILE%\AppData\LocalLow\Orsoniks\CUSandbox\`。
- “在我的存档中练习”加载的是所选存档的**副本**。原存档只会被读取（复制前后都会检查），永远不会被修改。
- **完整版和试玩版共用同一个存档文件夹**、同样的设置和进度：在其中一个游戏中游玩
  可能会覆盖或删除另一个的存档。这是游戏本身的机制，不是 CU Sandbox 造成的。沙盒副本也是共用的，
  两个游戏都能放回你的存档。其中一个打开时，另一个会拒绝启动沙盒（“请关闭另一个游戏”）。
- 如果你在崩溃之后、CU Sandbox 放回存档之前玩了一局正式游戏，旧副本**不会**覆盖你较新的存档：
  它会被移到一旁，菜单顶部的橙色提示会告诉你它在哪里。
- 沙盒中成就被屏蔽，即使安装了 'No Cheats' Bypasser 也一样。
- 你的死亡次数和进度（到达的最深地层、结局、已解锁角色、教程）永远不会被改动。
- 在沙盒中使用控制台指令不会让你的正式存档被标记为作弊。少数会保存或清除进度的指令会被屏蔽
  （“沙盒模式中已禁用 …”），跳到第 9 层以下也会被屏蔽。
- 如果某项存档保护无法生效（例如游戏更新之后），沙盒会拒绝启动，而不是在没有保护的情况下运行。

## 剧透提醒

启动界面上写着“可使用游戏的大部分内容”，具体是指：
沙盒会给你全部三个角色（包括需要通过游玩解锁的两个）、第 1 到 9 层（即使你从未到达过）、
所有制作配方，以及游戏后期的物品和敌人。如果你还没有探索过这款游戏，可能会剧透一些发现。
最大的惊喜仍然受到保护：第 9 层以下的内容和所有结局都无法进入，剧情物品也不会出现在菜单中。
在试玩版中，内容不会超出试玩版本身展示的范围（第 1 到 5 层）。

## 兼容性

已与 QoL Unknown、'No Cheats' Bypasser 和 Item Spawner (Community Update) 一起测试。

- **QoL Unknown**：它的自动存档在沙盒中仍会写入。CU Sandbox 会显示一条简短提示，
  并在会话结束时放回你的存档。
- **Item Spawner**：它的作弊设置保存在它自己的配置中，在你的正式游戏里仍然有效。
  这是 Item Spawner 的行为，不是 CU Sandbox 造成的：离开前请关掉它们。
- **Casualties Together**：可以继续安装着，但完整的沙盒目前只支持单人。
  - **完整版**：请使用 Together 的最新版本（旧版本会被拒绝：“Casualties: Together 版本过旧”）。
    Together 启用时，沙盒只能在只有你一个人的多人大厅中启动，而且只有一块平坦的测试地面，
    使用大厅的角色，没有 F3 菜单。想要完整的沙盒，请停用 Together（见“常见问题”）。
  - **试玩版**：接受 Together 5.4.1（试玩版对应的版本），但必须**停用**它才能使用沙盒。
  - **在我的存档中练习**仅限单人：请停用 Together 后使用（Together 启用时该按钮为灰色）。
  - 启用或停用 Together 的设置是**两个游戏共用的**：在其中一个中停用，另一个也会停用。
  - 真正的合作沙盒已在计划中。

## 常见问题

- **`BepInEx\config\` 里没有 `heuryus.cusandbox.cfg`**：
  - 完全没有 `BepInEx\config` 文件夹：BepInEx 没有启动。请确认 `winhttp.dll` 就在
    `CasualtiesUnknown.exe` 旁边（不在子文件夹里）。
  - 否则：请确认 `CUSandbox` 文件夹直接位于 `BepInEx\plugins\` 中
    （而不是 `BepInEx\plugins\CUSandbox\CUSandbox\`）。
    `BepInEx\LogOutput.log` 中应包含 `Loading [CU Sandbox 1.2.0.0]`。
- **主菜单没有玩偶**：在版本号上方找文字按钮 **沙盒模式**（节日活动会隐藏玩偶）。
- **“在试玩版中，请先停用 Casualties: Together”**：试玩版中 Together 已启用。按下面的方法停用；
  想重新启用时，使用 **MP MOD** 按钮。注意这个设置与完整版共用。
- **“Casualties: Together 版本过旧，无法使用 CU Sandbox”**（完整版）：请把 Together 更新到最新版本。
- **“请关闭另一个游戏（完整版或试玩版）”**：完整版和试玩版同时打开了。请关闭其中一个：它们共用你的存档。
- **菜单顶部出现橙色提示**：一份旧的存档副本被移到了一旁，而没有被放回（通常是在崩溃后又玩了一局正式游戏）。
  你当前的存档会被保留。提示中给出了旧副本所在的文件夹：如果想找回它，请按提示操作；否则可以删除该文件夹。
- **“请先创建多人大厅”**：Casualties Together 已启用。你可以独自创建一个多人大厅
  （只有平坦的测试地面，没有 F3 菜单），或者停用 Together 来使用完整的沙盒：
  1. 在主菜单打开设置，点击 **停用多人模式模组**（英文界面为 Deactivate Multiplayer Mod）：
     游戏会重启，不再加载 Together；
  2. 在沙盒中游玩；
  3. 想重新启用 Together，点击主菜单左下角的 **MP MOD** 按钮（游戏会重启）。
- **“在我的存档中练习”按钮为灰色**：Casualties Together 已启用。请按上面的方法停用。
  在试玩版或游戏 1.0.2 版本中没有练习功能（“练习需要完整版游戏 1.1.0”）。
- **“暂不支持多人”** 或 **“仅房主可以开始”**：大厅里还有其他玩家，或者你加入了别人的大厅。
  只有你独自担任房主时，沙盒才能启动。
- **“沙盒不可用：缺少一项存档保护。”**：游戏发生了变化（通常是游戏更新后），某项保护无法生效，
  因此不会启动任何内容。详情见 `BepInEx\LogOutput.log`。请等待 CU Sandbox 更新。
- **按 F3 没有反应**：F3 菜单只在单人沙盒中打开。如果有东西挡住（暂停、控制台、健康面板、交易……），
  屏幕上会显示原因：关闭它后再按 F3。如果没有任何提示：
  - 在笔记本电脑上，F 键可能需要配合 **Fn**：请按 **Fn + F3**；
  - 某个覆盖层（Discord、NVIDIA、AMD）可能占用了 F3：请修改它的快捷键；
  - 或者在 `BepInEx\config\heuryus.cusandbox.cfg` 中用 `OpenKey` 换一个按键（见“可选：设置”）。
- **游戏在沙盒中崩溃了**：在 CU Sandbox 仍然安装的情况下重新启动游戏，你的存档会在启动时放回。
  如果你同时拥有完整版和试玩版，在安装了 CU Sandbox 的情况下重新启动其中任意一个即可：两者共用同一份副本。

## 已知限制

- **飞行还不是真正的上帝模式**：岩浆、酸液、辐射和身体状况仍然会影响你。
- **其他模组直接造成的伤害**在不死或飞行时仍可能伤到你。
- **合作**：见“兼容性”。启用 Together 时，沙盒是只有你一个人的大厅中的平坦地面。
- **紧贴墙壁一次生成 5 个**（F3 的“场景物件”和“敌对生物”）有时只会放下 4 个，并显示提示：请离墙稍远一点再放置。
- 文字按钮 **沙盒模式**（只在玩偶隐藏时显示）的位置可能离版本号稍远。
- **成年棘背兽**还不能放在训练实验室中：它出现时会挖出一个大洞，而训练实验室太小（“请在某一层中尝试”）。
- **在我的存档中练习**：如果存档中有某个之后被移除的模组的物品，可能无法完整加载（游戏会打开控制台）。请先把那个模组装回去。

## 后续计划

- 与 Casualties Together 配合的合作沙盒
- 医疗实验室：带着你选择的伤势开始
- 真正的上帝模式
- 在训练实验室中放置成年棘背兽
- 在 F3 菜单中切换地层
- 新的启动界面，显示每个地层的横幅
- 地层随机效果和事件
- NPC 标签页和其他模组的物品
- 可选的防剧透模式

## 可选：设置

游玩时不需要改动。请在游戏关闭时用文本编辑器修改 `BepInEx\config\heuryus.cusandbox.cfg`。

| 分区 | 键 | 默认值 | 含义 |
|---|---|---|---|
| `[Menu]` | `OpenKey` | `F3` | 打开生成菜单的按键（仅限单人沙盒） |
| `[Reminder]` | `EndorsementReminder` | `true` | `false` = 不再显示点赞提醒（与“不再显示”相同） |
| `[Reminder]` | `EndorsementLastShown` | （空） | 上次显示提醒的日期（每天最多一次）；由模组填写 |

`[Debug]` 分区（`VerboseLog`、`SimulerFiletManquant`、`SimulerDemo`）是开发工具：请保持原样。

## 翻译

英文和法文由我本人撰写。**简体中文为机器翻译，欢迎母语者帮助改进。**也欢迎新增其他语言。
模组的所有文本都在 `BepInEx\plugins\CUSandbox\Locales\` 中，每种语言一个 JSON 文件
（例如 `zh-CN-heuryus.cusandbox.json`）：请在模组页面留言或提交 issue 分享你的文件，
我会把它加入模组，并在致谢中写上你的名字。

## 致谢

- **Orsoniks**，Casualties: Unknown 的开发者。CU Sandbox 是非官方的同人模组。
- **BepInEx** 和 **HarmonyX**。
- Casualties: Unknown 的模组社区。
- 同一作者的另一个模组：**CU Emotes**，在 Casualties: Unknown 中表达自己的表情轮盘。
  欢迎看看！https://www.nexusmods.com/scavprototype/mods/971

## 关于 AI

由 heuryus 设计、测试和调整。代码由 AI（Anthropic 的 Claude）在我的指导下生成：
我设计模组、做出所有决定，并在游戏中测试每个版本，包括故意制造的崩溃，以及安装了热门模组的游玩。主菜单上的玩偶是我在 Procreate 中亲手画的：
没有任何 AI 生成的图像。中文翻译为机器翻译：欢迎指正（提交 issue 或在模组页面留言）。

## 从源码编译

需要 .NET SDK 和已安装的游戏。然后在 `mod\CUSandbox` 中运行：`dotnet build -c Release`。
如果游戏不在 Steam 的默认文件夹
（`C:\Program Files (x86)\Steam\steamapps\common\Casualties Unknown`），请加上
`-p:GameDir="<你的游戏文件夹>"`。编译时从游戏文件夹读取游戏的 DLL，本项目不包含任何游戏 DLL。
结果为 `mod\CUSandbox\bin\Release\net48\CUSandbox.dll`，请自行复制到
`BepInEx\plugins\CUSandbox\`。

## 许可证

MIT © heuryus。见 [LICENSE](LICENSE)。玩偶图画是 heuryus 以 Casualties: Unknown 中的一个角色创作的同人作品，
不受 MIT 许可证约束。

## 附录：BepInEx 下载帮助

### BepInEx 5.4.23.5

1. 打开 5.4.23.5 版本的官方页面：  
   https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5
2. 向下滚动到 “Assets” 部分（如果是收起的，点击 “Assets”）。
3. 点击 `BepInEx_win_x64_5.4.23.5.zip` 下载。  
   直接链接：https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.5/BepInEx_win_x64_5.4.23.5.zip

常见陷阱：

- “Source code (zip)” 和 “Source code (tar.gz)” 是源代码，不是程序：不要下载。
- `BepInEx_win_x86_...` 是 32 位版本：游戏需要 x64。linux、macos 和 Patcher 文件也不适用于 Windows。
- 发布页面顶部显示的是更新的版本（5.4.23.6 或更高）：请使用 5.4.23.5，CU Sandbox 是用这个版本测试的。
- BepInEx 6（6.0.0-pre，“Bleeding Edge” 版本）无法与本模组配合使用。
