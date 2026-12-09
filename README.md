# 空洞骑士 · 神居血量倍率

按当前白血调整小骑士的体型、战斗判定、伤害、移速、冲刺和跳跃。两个发行包使用同一套默认倍率，可分别修改 1 至 9+ 格白血的每一档。支持 Windows x64 上的《空洞骑士》1.5.78.11833 与 Modding API v77。[官方 Modding API](https://github.com/hk-modding/api/releases/tag/1.5.78.11833-77)

## 选一个发行包

从 [GitHub Releases](https://github.com/18217265596/hollow_knight_scale_by_health/releases/latest) 下载对应文件。

### 独立版 · GodhomeLauncher.exe

1. 将启动器放在一个可写的目录。关闭游戏，双击启动器，选中包含 `hollow_knight.exe` 和 `hollow_knight_Data` 的原版游戏目录。
2. 点 **倍率设置…**，按白血档位填写体型与战斗、移动与冲刺、跳跃高度的百分比。100% 为原版，**恢复默认**可还原表格。保存后在下次通过启动器启动游戏时生效。
3. 点 **安装并启动神居**。启动器复制游戏并在独立副本中部署内置的官方 Modding API 和 Mod。首次部署可离线完成，需要一份游戏副本的空间。后续直接点 **启动神居**。

每次启动以 5 格白血从第五门下方的长椅进入。独立档和倍率设置保存在启动器旁的 `Saves`，可以整目录备份或迁移。Steam 云同步与成就同步在独立副本内关闭。原版游戏和正常存档可继续从 Steam 入口使用。排查启动问题可查看 `Logs/Player.log` 和 `Saves/ModLog.txt`。

### 纯 Mod 版 · GodhomeMaskScale.dll

1. 用 Lumafly 启用 Modding API，再用 **Manual Install（手动安装）**导入下载的 DLL。也可以手动把 DLL 放到游戏的 `hollow_knight_Data/Managed/Mods/GodhomeMaskScale/`。[Lumafly](https://github.com/TheMulhima/Lumafly) · [手动导入支持](https://github.com/TheMulhima/Lumafly/releases)
2. 在游戏的 **Mods（模组）→ Godhome Mask Scale** 中选择战斗、移动或跳跃，再选择血量范围并调整各档。设置由 Modding API 按全局配置保存。同一安装中的神居模式档位共用这套设置。[Modding API 菜单文档](https://hk-modding.github.io/api/articles/menu_api.html)
3. 通过游戏原有入口选择 **神居模式（Godseeker Mode）** 存档。新建神居模式档会从第五门下方的长椅以 5 格白血开局。已有神居模式档继续从自身存档位置加载。纯 Mod 沿用游戏的存档目录，倍率仅在神居模式生效。

## 默认倍率

| 当前白血 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9+ |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 体型与战斗 | 6% | 12% | 25% | 50% | 100% | 200% | 400% | 800% | 1600% |
| 移动与冲刺 | 100% | 100% | 100% | 100% | 100% | 110% | 120% | 130% | 140% |
| 跳跃高度 | 100% | 100% | 100% | 100% | 100% | 120% | 140% | 160% | 180% |

- 体型与战斗倍率作用于小骑士外观、战斗受击盒、骨钉和法术的判定与伤害，以及召唤物的大小和伤害。每次正伤害最低 1 点。
- 移动倍率覆盖横向移速、普通和暗影冲刺距离、冲刺斩突进和水晶冲刺速度。水晶冲刺的蓄力、爆发和拖尾特效跟随体型，蓄力时间沿用原版。
- 坐长椅和进入第五门首战时恢复 5 格白血。启用第五门的躯体束缚时遵守原版血量上限。蓝血照常吸收伤害，倍率按当前白血计算。白血为 0 且仍有蓝血时使用最低档。
- 小骑士外观围绕脚底缩放。地板、墙壁、台阶及场景危险的碰撞尺寸保持原版。
- 启动器可逐点输入 1%–1600% 的战斗倍率和 1%–200% 的移动、跳跃倍率。游戏内菜单在 1%–200% 之间按 1% 调整，战斗倍率在 200% 以上按 10% 调整。

## 从源码构建

准备装有 Modding API v77 的兼容游戏目录，运行以下命令。构建生成 `Build/GodhomeLauncher.exe` 和 `Build/GodhomeMaskScale.dll`。独立版使用的内部 DLL 在 `Build/Standalone/`。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1 `
  -GameRoot 'D:\SteamLibrary\steamapps\common\Hollow Knight' `
  -ApiArchive '.\moddingapi.v77.windows.zip'
```

`-ApiArchive` 接收[官方 Windows v77 ZIP](https://github.com/hk-modding/api/releases/tag/1.5.78.11833-77)。省略时，个人构建的启动器会在需要时下载 API。第三方许可见 `THIRD-PARTY-NOTICES.txt`。
