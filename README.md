# 空洞骑士 · 神居血量倍率

一个用于《空洞骑士》神居模式的练习 Mod。小骑士的**当前白血**决定体型、战斗判定、伤害、移速、冲刺和跳跃。默认 5 格白血对应原版数值。血量低时战斗体型缩小，血量高时体型变大，移动和跳跃随之增强。可以分别修改 1 至 9+ 格白血的每一档。

支持 **Windows x64、《空洞骑士》1.5.78.11833 和 Modding API v77**。[Modding API v77 发布页](https://github.com/hk-modding/api/releases/tag/1.5.78.11833-77)

## 下载和选版本

| | 独立启动器 | 纯 Mod |
| --- | --- | --- |
| 下载文件 | [GodhomeLauncher.exe](https://github.com/18217265596/hollow_knight_scale_by_health/releases/latest/download/GodhomeLauncher.exe) | [GodhomeMaskScale.dll](https://github.com/18217265596/hollow_knight_scale_by_health/releases/latest/download/GodhomeMaskScale.dll) |
| 适合 | 从原版游戏目录部署一份独立的神居练习环境 | 已经在用 Mod 管理器，想把这个 Mod 加入现有安装 |
| 游戏入口 | 双击启动器，自动进入独立神居档 | 从原有游戏入口加载 Mod，再选择神居模式档 |
| 倍率设置 | 启动器的 **倍率设置…** | 游戏主菜单的 **选项 → Mods → Godhome Mask Scale** |
| 存档位置 | 启动器旁的 `Saves` | 游戏原有的存档目录 |
| 安装空间 | 需要额外容纳一份游戏副本 | 在现有游戏目录中安装 DLL |

历史版本和更新说明见 [GitHub Releases](https://github.com/18217265596/hollow_knight_scale_by_health/releases)。

## 独立版安装与启动

1. 关闭正在运行的《空洞骑士》。将 `GodhomeLauncher.exe` 放到游戏目录之外、有写入权限的文件夹，例如 `D:\Games\GodhomePractice`。
2. 找到原版游戏目录。Steam 可以从库中右键游戏，选择 **管理 → 浏览本地文件**。
3. 双击启动器，点 **选择目录…**。选择同时包含 `hollow_knight.exe`、`UnityPlayer.dll` 和 `hollow_knight_Data` 的那一级文件夹。
4. 点 **安装并启动神居**。首次部署会检查版本、复制本地游戏、在副本里安装所需的 Modding API 和 Mod，再配置独立存档路径。发行版内置官方 API 安装包，可以离线完成这一步。
5. 启动后，小骑士会以 5 格白血出现在第五门下方的长椅。下次运行同一个启动器，点 **启动神居**即可复用已部署的副本和独立档。日常游玩继续使用原来的 Steam 或游戏入口。

独立副本只加载随启动器安装的神居 Mod，并关闭 Steam 云存档与成就同步。选中的原版安装目录用于读取游戏文件，部署写入独立副本。

### 在启动器调整倍率

点 **倍率设置…**，每行对应一个当前白血档位，每列对应一类倍率。输入整数百分比，**100** 为原版，**175** 表示原版的 1.75 倍。点 **保存**，关闭已打开的游戏后从启动器重新进入，便会读取新设置。**恢复默认**会重置表格，点 **保存**后才会写入。

### 升级、备份与迁移

| 文件或目录 | 用途 |
| --- | --- |
| `Saves/` | 独立神居档、倍率设置和 Mod 日志。备份进度时复制整个目录 |
| `Saves/Multipliers.txt` | 保存过自定义倍率后生成，由启动器读取 |
| `GameFolder.txt` | 记录所选游戏目录和当前游戏副本 |
| `Logs/Player.log` | 独立游戏的 Unity 日志，可用于定位启动问题 |
| `Saves/ModLog.txt` | Modding API 的加载日志 |

升级时，关闭游戏后把新 EXE 放到原启动器所在目录，保留旁边的 `Saves`。新版本可能会重建游戏副本。搬到另一台电脑时，将 EXE 和整个 `Saves` 放在一起，再选择那台电脑上的游戏目录即可。游戏副本通常在 `%TEMP%\GodhomeMaskScale`，可从游戏安装目录重建。

## 纯 Mod 版安装与启动

### 用 Lumafly 导入

1. 关闭游戏，打开 Lumafly 并选择正确的《空洞骑士》安装目录。确认对应游戏版本的 Modding API 已启用。
2. 在 Lumafly 的 **Manual Install（手动安装）**中选择下载的 `GodhomeMaskScale.dll`。确认导入后启用 **Godhome Mask Scale**。
3. 从常用入口启动游戏。在主菜单打开 **选项 → Mods → Godhome Mask Scale**，确认设置页可以打开。
4. 选择 **神居模式（Godseeker Mode）**存档。新建神居模式档会以 5 格白血从第五门下方的长椅开局。已有神居模式档会从自身存档位置载入。倍率生效范围是独立的神居模式，普通剧情档中的神居仍按原版规则运行。

[Lumafly 项目与说明](https://github.com/TheMulhima/Lumafly) · [Lumafly 发行页](https://github.com/TheMulhima/Lumafly/releases)

### 直接安装 DLL

已安装并启用 Modding API v77 时，可关闭游戏，将 DLL 放到以下位置，然后重新启动。升级时用新版 DLL 覆盖同一路径下的文件。通过 Lumafly 安装的版本可在管理器中禁用或卸载。

```text
<游戏安装目录>/
└── hollow_knight_Data/
    └── Managed/
        └── Mods/
            └── GodhomeMaskScale/
                └── GodhomeMaskScale.dll
```

### 在游戏内设置倍率

在 **选项 → Mods → Godhome Mask Scale** 中选择一类。每类分为 **1–5** 和 **6–9+** 两页。选中对应的 `Mask` 或 `Masks` 行，用左右方向键切换百分比。

| 菜单名称 | 调整内容 |
| --- | --- |
| **Combat & Size** | 体型、战斗受击盒、攻击范围、法术和召唤物判定及伤害 |
| **Movement & Dash** | 横向移速、普通和暗影冲刺距离、冲刺斩突进、水晶冲刺速度 |
| **Jump Height** | 普通跳跃与二段跳的上升高度 |

设置由 Modding API 随游戏正常退出保存，同一游戏安装里的神居模式档共用一套。配置文件名为 `MaskScaleMod.GlobalSettings.json`，Windows 通常可在 `%USERPROFILE%\AppData\LocalLow\Team Cherry\Hollow Knight` 下找到。想恢复全部默认值时，可关闭游戏，将这个文件改名备份，再启动游戏。[Modding API 菜单文档](https://hk-modding.github.io/api/articles/menu_api.html)

## 玩法与默认倍率

| 当前白血 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9+ |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 体型与战斗 | 6% | 12% | 25% | 50% | 100% | 200% | 400% | 800% | 1600% |
| 移动与冲刺 | 100% | 100% | 100% | 100% | 100% | 110% | 120% | 130% | 140% |
| 跳跃高度 | 100% | 100% | 100% | 100% | 100% | 120% | 140% | 160% | 180% |

例如，默认 **6 格白血**时体型与战斗数值为原版的 **2 倍**，移速与冲刺为 **1.10 倍**，跳跃高度为 **1.20 倍**。默认 **4 格白血**时体型与战斗是原版的一半，移动、冲刺和跳跃沿用原版。自定义后，每一行按保存的数值计算。

- **血量规则**。倍率取当前白血，不取血量上限。蓝血照常吸收伤害。白血为 0 且仍有蓝血时用 1 血档，9 格及以上共用 9+ 档。
- **长椅与第五门**。坐长椅或进入第五门首战时恢复到 5 格白血。第五门启用躯体束缚时，仍受原版的血量上限约束。
- **体型、碰撞与伤害**。小骑士外观围绕脚底缩放。战斗受击盒、骨钉攻击、法术和召唤物随体型与战斗倍率调整。地板、墙壁、台阶及场景危险沿用原版碰撞尺寸。正伤害仍以整数结算，最低 1 点。
- **移动和冲刺**。移动倍率适用于横向移速、普通与暗影冲刺距离、冲刺斩突进和水晶冲刺速度。水晶冲刺的蓄力、爆发、拖尾特效跟随体型，蓄力时间沿用原版。墙壁仍然会挡住冲刺，实际冲刺距离取决于可用空间。

| 自定义范围 | 独立版 GUI | 纯 Mod 菜单 |
| --- | --- | --- |
| 体型与战斗 | 1%–1600%，按 1% 输入 | 1%–200% 每档差 1 个百分点，210%–1600% 每档差 10 个百分点 |
| 移动与冲刺 | 1%–200%，按 1% 输入 | 1%–200%，每档差 1 个百分点 |
| 跳跃高度 | 1%–200%，按 1% 输入 | 1%–200%，每档差 1 个百分点 |

## 常见问题

| 现象 | 排查方法 |
| --- | --- |
| 启动器提示目录无效或版本不兼容 | 从 Steam 的 **浏览本地文件**重新找游戏根目录，核对游戏版本 `1.5.78.11833`。 |
| 独立版首次安装停在复制阶段 | 确认缓存所在磁盘有足够空间，可容纳一份游戏副本。查看启动器界面的状态或报错。 |
| 游戏选项中没有 **Mods** | 在 Lumafly 检查游戏安装路径和 API 启用状态，退出游戏后重新打开。 |
| 有 **Mods**，但找不到 **Godhome Mask Scale** | 检查导入的文件名、安装路径和启用状态。手动安装时确认 DLL 放在 `Managed/Mods/GodhomeMaskScale/` 下。 |
| 普通剧情档进入神居后倍率没变化 | 回到存档选择，使用游戏的 **神居模式**存档，或从独立启动器进入练习档。 |
| 倍率调整后没看到预期变化 | 核对当前白血、所改的档位和倍率列。独立版需通过启动器重新打开游戏。纯 Mod 的菜单配置可在正常退出后检查对应 JSON。 |

反馈问题时可附上使用的发行包、游戏和 Modding API 版本、复现步骤，以及相关的 `ModLog.txt` 或 `Player.log`。[提交问题](https://github.com/18217265596/hollow_knight_scale_by_health/issues)

## 从源码构建

在 Windows 上准备一个已安装 Modding API v77 的兼容游戏目录，并下载官方 `moddingapi.v77.windows.zip`。从仓库根目录运行以下命令。`-GameRoot` 用于读取编译所需的游戏与 API 引用。`-ApiArchive` 用于把官方 API 包内置到启动器，省略时个人构建的启动器会在需要时下载 API。[官方构建依赖](https://github.com/hk-modding/api/releases/tag/1.5.78.11833-77)

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1 `
  -GameRoot 'D:\SteamLibrary\steamapps\common\Hollow Knight' `
  -ApiArchive '.\moddingapi.v77.windows.zip'
```

| 构建产物 | 用法 |
| --- | --- |
| `Build/GodhomeLauncher.exe` | 独立版发行文件 |
| `Build/GodhomeMaskScale.dll` | 可导入 Lumafly 的纯 Mod |
| `Build/Standalone/GodhomeMaskScale.dll` | 随独立启动器内置的 DLL |

第三方许可见 [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)。
