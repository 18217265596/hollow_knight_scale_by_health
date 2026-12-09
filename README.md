# 空洞骑士 · 神居血量倍率

独立运行的《空洞骑士》神居练习 Mod。启动后，小骑士会以 **5 格白血**坐在第五门下方的长椅上。坐长椅和进入第五门首战时也会恢复至 5 格白血。游戏进度保存在启动器旁的 `Saves`，日常游玩可继续使用原来的 Steam 或游戏入口。

## 下载与使用

1. 在 [GitHub Releases](https://github.com/18217265596/hollow_knight_scale_by_health/releases/latest) 下载 `GodhomeLauncher.exe`，放在一个可写的目录里。
2. 关闭正在运行的《空洞骑士》，双击启动器，选择包含 `hollow_knight.exe` 和 `hollow_knight_Data` 的本地安装目录。
3. 点击 **安装并启动神居**。程序会检查版本、复制游戏、安装 Mod，并在独立副本里设置存档目录。以后打开同一个程序，点击 **启动神居** 即可。

支持 Windows 10（1809 及以上）和 Windows 11 x64 上的《空洞骑士》 **1.5.78.11833**。发行版内含官方 Windows Modding API v77，首次安装也可以离线完成。程序会校验 API 安装包，安装只写入独立副本。请预留容纳一份游戏副本的磁盘空间。独立副本的 Steam 云存档与成就同步均关闭。[Modding API v77](https://github.com/hk-modding/api/releases/tag/1.5.78.11833-77)

## 白血倍率

| 当前白血 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9+ |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 体型与战斗倍率 | 6% | 12% | 25% | 50% | 100% | 200% | 400% | 800% | 1600% |
| 移速与冲刺增幅 | 0% | 0% | 0% | 0% | 0% | +10% | +20% | +30% | +40% |
| 跳跃高度增幅 | 0% | 0% | 0% | 0% | 0% | +20% | +40% | +60% | +80% |

- 战斗倍率作用于小骑士外观、战斗受击盒、骨钉和法术的判定与伤害、召唤物的体积和伤害。游戏使用整数伤害，每次正伤害最低 1 点。
- 移动增幅覆盖横向移速、普通和暗影冲刺距离、冲刺斩突进及水晶冲刺速度。水晶冲刺的蓄力、爆发和拖尾特效随体型缩放，蓄力时间沿用原版。
- 蓝血照常吸收伤害，所有倍率只看当前白血。白血为 0 但仍有蓝血时，战斗倍率采用最低档。第五门的躯体束缚仍遵守其原版血量上限。
- 小骑士模型围绕脚底缩放。地板、墙壁、台阶和场景危险使用原版尺寸的碰撞判定。

## 存档、日志与构建

- `Saves` 保存独立档。更换电脑时，可将整个 `Saves` 复制到新启动器旁。
- `Logs/Player.log` 与 `Saves/ModLog.txt` 记录独立实例的启动和加载情况。临时游戏副本可以从所选游戏安装目录重建。
- 源码可用 Windows 自带的 .NET Framework 编译器构建。先准备一份已安装 Modding API v77 的兼容游戏目录，再从仓库根目录运行以下命令。构建产物为 `Build/GodhomeLauncher.exe`。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1 `
  -GameRoot 'D:\SteamLibrary\steamapps\common\Hollow Knight' `
  -ApiArchive '.\moddingapi.v77.windows.zip'
```

`-ApiArchive` 使用 [官方发布页](https://github.com/hk-modding/api/releases/tag/1.5.78.11833-77)上的 `moddingapi.v77.windows.zip`。省略时，个人构建会在需要时下载 API。构建读取本地游戏的 API 引用。仓库与启动器均不包含可运行的《空洞骑士》游戏副本。第三方许可见 `THIRD-PARTY-NOTICES.txt`。
