# Garden Launcher iOS — 英 / 越 / 中三语汉化增强版

本仓库是官方项目 **[hanprm9-dot/Garden-Launcher-iOS](https://github.com/hanprm9-dot/Garden-Launcher-iOS)** 的 Fork，完整说明请直接查看仓库根目录的 [README.md](README.md)。

## 包含的核心改动

1. **三语汉化（English / Tiếng Việt / 简体中文）**：原生启动器 850 条中文词典（[LocalizationZh.inc](ModGarden/LocalizationZh.inc)）+ 游戏内 C# 注入翻译（[localization/ilpatch/](localization/ilpatch/)）。
2. **修复武器单点挥两刀 Bug**：修复 `SDViOSTouchControls.dll` 点击虚拟攻击按钮导致剑/匕首同帧连挥两刀的问题。
3. **智能战斗与自动切工具增强**（[GardenCombat.cs](localization/ilpatch/helper/GardenCombat.cs)）：
   - 过滤倒地木乃伊、无虫子杀手的装甲虫、火山钉刺、化蛹蛆虫、潜伏熔岩怪、埋地钻地怪等 0 伤状态；
   - 根据原版附魔公式自动切换克制/增伤武器（虫子杀手、十字军、史莱姆杀手），脱战或遇普通怪后自动切回原主武器；
   - 缩壳岩蟹近身自动切镐子破壳；
   - 区分飞行怪与地面怪（隔石局部寻路，不被石头后的怪卡死移动），并修复石头后的怪抢走 Auto-Tool 镐子优先级的问题。
4. **GitHub Actions 一键出包**：[build-zh-ipa.yml](.github/workflows/build-zh-ipa.yml)。
