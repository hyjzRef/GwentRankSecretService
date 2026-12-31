# 天梯情报处 / Gwent Rank Secret Service

GWENT: The Witcher Card Game 的本地对手情报插件，支持 Windows。

对局结束后自动记录遇到过的对手、牌组和阵营数据，并支持查看对手资料、管理对手卡组。情报保存在本机；多个账号的数据分开存储，界面统一显示。

> **非官方项目。** 与 CD PROJEKT RED、GOG 或 GWENT 官方无关。使用第三方插件存在风险（包括游戏更新后失效或违反服务条款的可能），请自行评估并备份数据。

当前版本：**v1.0.1**

![主界面](docs/screenshots/main.png)

## 功能

- **对局记录**：自动增量导入最近对局；记录对手、遭遇次数、最后阵营/领袖、首次和最后遭遇时间。
- **对手资料**：查看对手分数、排名、段位、胜负平、各阵营分数、峰值分数和对局统计。
- **对手卡组**：查看已保存的对手牌组、卡牌、人口和领袖。
- **多账号共享视图**：每个账号的原始数据分开保存，启动时读取所有账号并合并显示。
- **数据控制**：「导入全部 / 更新新增」按当前账号的导入状态判断；「清空全部」清除所有本地账号数据。

## 安装

从 GitHub 的 Releases 下载最新便携包，例如 `GwentRankSecretService-v1.0.1-portable.zip`。便携包已经包含 BepInEx、Unity Doorstop 和所需的 .NET 运行时，不需要另外安装。

1. 完全关闭游戏。
2. 把压缩包**里面的内容**解压到 Gwent 游戏目录（与 `Gwent.exe` 同级）：

   ```text
   Gwent.exe
   version.dll
   doorstop_config.ini
   .doorstop_version
   dotnet\
   BepInEx\
   ```

   不要把它解压成一个嵌套子目录。
3. 启动游戏，进入游戏后点击右侧的「情报处」按钮，或按 `F8`。

### 从旧版本升级

- 先删除游戏根目录旧版的 `winhttp.dll`，只保留新版 `version.dll`。
- 覆盖 `BepInEx\plugins\GwentRankSecretService.dll` 和 `BepInEx\config\` 等新版文件。
- 升级不会清除 `BepInEx\plugins\RankSecretService\` 里的本地数据。
- 如果之前自己改过 `BepInEx\config\BepInEx.cfg`，保留其中已有的个人设置；新版默认提供 `UnityLogListening = false`。

如果遇到 `version.dll` 相关兼容问题，可以把游戏根目录的 `version.dll` 改名为 `dxgi.dll` 再试（两者不要同时存在）。这是 Unity Doorstop 官方支持的另一个代理名。

### 禁用与故障回退

- **只禁用插件**：把 `BepInEx\plugins\GwentRankSecretService.dll` 改名为 `GwentRankSecretService.dll.disabled` 后重启游戏。数据保留，改回文件名即可恢复。
- **完全卸载**：退出游戏后删除 `version.dll`、`doorstop_config.ini`、`.doorstop_version`、`dotnet\` 和 `BepInEx\` 即可恢复原版游戏目录；如果 `BepInEx\` 里还有其它插件，请不要连整个目录一起删除。
- 卸载前可备份 `BepInEx\plugins\RankSecretService\` 下的 JSON 文件。

## 使用

### 导入与账号

- **导入全部**：当前账号尚未导入过时显示。首次使用最多读取最近 40 页历史对局。
- **更新新增**：当前账号已经导入过时显示；只读取自上次以来新增的对局。
- 按钮状态只看**当前登录账号自己的导入状态**；别的账号有数据不会让当前账号变成「更新新增」。
- 本地数据按账号保存在 `BepInEx\plugins\RankSecretService\rank_secret_service.<账号ID>.json`。界面展示的是所有账号的合并视图。

### 卡组右键菜单

在「对手卡组」列表的卡组行上右键：

- **删除**：从所有本地账号的存档中移除这套对手卡组；不会删除玩家牌库里的对应牌组。
- **保存到牌库**：保存到游戏玩家牌库，需要你拥有这套牌中的相应卡牌；保存成功并刷新牌库后，可在「手动添加」中选择。

## 数据与隐私

- 插件不提供任何远程服务，也不上传本地数据。
- 插件会使用游戏当前登录会话访问 GWENT / GOG 的官方接口，用于导入对局、获取对手资料、查找昵称。请求范围仅限这些功能。
- 数据存放在 `BepInEx\plugins\RankSecretService\`：每个账号一个 `rank_secret_service.<账号ID>.json`；日志在 `logs\` 子目录。
- 「清空全部」会删除该目录下所有 `rank_secret_service*` 文件（包括账号存档、旧版自动迁移的 legacy 备份和损坏备份）；执行前请自行备份。

## 配置

配置文件：`BepInEx\config\com.dsh.gwent.ranksecretservice.cfg`

| 配置项 | 默认值 | 说明 |
|---|---:|---|
| `General.Enabled` | `true` | 启用/禁用插件（隐藏界面并停止自动记录与更新） |
| `General.KnownOpponentPrompt` | `true` | 遇到已记录同领袖卡组的对手时闪烁「情报处」按钮 |
| `Hotkeys.Open` | `F8` | 打开/关闭面板 |
| `Interface.OpenButtonX` / `OpenButtonY` | `1845` / `117` | 「情报处」按钮的位置 |

`BepInEx\config\BepInEx.cfg` 中提供：

```ini
[Logging]
UnityLogListening = false
```

这是为了避开 BepInEx 6 / Il2CppInterop 在这游戏上的 Unity 日志监听崩溃；不影响本插件日志。

## 兼容性

仅支持 Windows。不支持 macOS、Linux、移动平台。

游戏更新后可能需要更新插件；发现失效请先看游戏根目录的 `BepInEx\LogOutput.log`。

## 从源码构建

需要 .NET 6 SDK，以及已安装好的 Gwent + BepInEx 6 IL2CPP 运行环境。构建时通过 `GwentDir` 指定游戏目录（首次需先启动一次游戏，让 BepInEx 生成 interop 目录）：

```powershell
dotnet build .\src\GwentRankSecretService\GwentRankSecretService.csproj -c Release `
  -p:GwentDir="C:\Path\To\GWENT The Witcher Card Game" `
  -o .\build\ranksecretservice
```

生成的 `GwentRankSecretService.dll` 放到 `BepInEx\plugins\`。

## 致谢

- GWENT 及其素材归 CD PROJEKT RED 所有。
- [BepInEx](https://github.com/BepInEx/BepInEx)
- [Unity Doorstop](https://github.com/NeighTools/UnityDoorstop)
- [Il2CppInterop](https://github.com/BepInEx/Il2CppInterop)
- 以及所有提供反馈的玩家。

## License

[MIT](LICENSE)
