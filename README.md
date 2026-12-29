<div align="center">

<p>
  <strong>简体中文</strong> &nbsp;·&nbsp;
  <a href="README.vi.md">Tiếng Việt</a> &nbsp;·&nbsp;
  <a href="INSTALL.md">安装指南 (EN)</a> &nbsp;·&nbsp;
  <a href="https://github.com/hanprm9-dot/Garden-Launcher-iOS">官方原项目 (Upstream)</a>
</p>

<img src="assets/Garden-Launcher-Icon.png" alt="Garden Launcher Logo" width="104" height="104" />

<h1>Garden Launcher iOS 中文汉化增强版</h1>

<p>
  基于官方开源项目 <a href="https://github.com/hanprm9-dot/Garden-Launcher-iOS">hanprm9-dot/Garden-Launcher-iOS</a> 构建的 <strong>英 / 越 / 简中三语汉化 &amp; 触控战斗优化版</strong>，支持在 iOS / iPadOS 上运行 <strong>星露谷物语 PC 1.6.15 + SMAPI 4.5.2</strong>（0% JIT 开箱即用）。
</p>

<p>
  <a href="https://github.com/xiaolan1624-sudo/Garden-Launcher-iOS/releases">
    <img src="https://img.shields.io/github/v/release/xiaolan1624-sudo/Garden-Launcher-iOS?include_prereleases&style=flat-square&color=2ea44f&label=Release" alt="Latest Release" />
  </a>
  <img src="https://img.shields.io/badge/iOS%20%2F%20iPadOS-16.0%20–%2027+-111827?style=flat-square&logo=apple&logoColor=white" alt="iOS 16-27+" />
  <img src="https://img.shields.io/badge/SMAPI-4.5.2-8957e5?style=flat-square" alt="SMAPI 4.5.2" />
  <img src="https://img.shields.io/badge/语言-EN%20%7C%20VI%20%7C%20简中-0969da?style=flat-square" alt="Languages" />
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/License-MIT-f59e0b?style=flat-square" alt="MIT License" />
  </a>
</p>

</div>

> [!IMPORTANT]
> **100% 纯净开源启动器（不含任何游戏版权文件）**
> 本仓库不包含 ConcernedApe LLC 的任何游戏版权文件或资源。游玩前需自行准备正版 **Stardew Valley PC 1.6.15** 游戏文件（Steam / GOG）。

---

## 本仓库与官方原版（hanprm9-dot/Garden-Launcher-iOS）的区别

本仓库直接 Fork 自官方上游，完整保留原版 **0% JIT Harmony 引擎、Mod Garden 管理、局域网联机、存档互通与内存保护** 等全部核心能力，并额外做了以下 4 项改进：

| 项目 | 官方原版 | 本汉化增强版 |
| :--- | :--- | :--- |
| **界面语言** | 英文 / 越南语双语 | **英文 / 越南语 / 简体中文三语**（启动器 850 条中文词典 + 游戏内触控/商店/联机/存档菜单注入翻译 + 中文更新摘要） |
| **虚拟攻击按钮** | 装备剑或匕首时，轻点 1 下虚拟攻击按钮会在同帧触发 `SetAnotherClick` 导致连挥两刀 | **修复单点挥两刀 Bug**：单点攻击只挥 1 刀，主动连续点击仍可正常连击，长按持续挥刀不受影响 |
| **智能自动攻击与切工具** | 1. 对倒地木乃伊、无虫子杀手时的装甲虫、钉刺、化蛹蛆虫等 0 伤怪仍无限空挥卡移动<br>2. 不会自动切背包克制武器（虫子杀手/十字军）<br>3. 地面怪被石头挡在后面仍原地空挥，且石头后的怪会抢走 Auto-Tool 切镐子优先级 | **全面增强智能战斗与切工具**：<br>1. 过滤倒地木乃伊、无虫子杀手的装甲虫、火山钉刺、化蛹蛆虫、潜伏熔岩怪、埋地钻地怪等不可伤目标<br>2. 按原版附魔增伤倍率自动从背包切出 **虫子杀手 / 十字军 / 史莱姆杀手** 等最优武器，脱战或遇普通怪后**自动切回原主武器**<br>3. **缩壳岩蟹**在近身范围内**自动切镐子破壳**，破壳后切回武器<br>4. 区分**飞行怪**（隔石照打）与**地面怪**（直线+局部寻路判定，被石头封死则不空挥），且石头后面的怪不再抢走 Auto-Tool 切镐子 |
| **云端构建** | 仅发布官方成品 | 内置 **GitHub Actions** 工作流，同步上游后可一键编译原生库、打 IL 补丁、全量校验并自动发布标准版未签名 IPA |

---

## 下载与安装（当前基准：官方 `v3.0.16`）

- 前往本仓库 **[Releases 页面](https://github.com/xiaolan1624-sudo/Garden-Launcher-iOS/releases)** 下载最新版 `Garden-Launcher-3.0.16-iOS16-27-ZH-unsigned.ipa`（0% JIT 标准版，支持 iOS 16.0 – 27+）。
- 下载的 IPA 为**未签名版（unsigned）**，需使用全能签 / AltStore / SideStore / 个人开发证书自签后安装。
- **覆盖安装保数据**：签名时请**保持原 Bundle ID（`com.gardenlauncher.sdvios`）**直接覆盖安装即可保留存档、Mods 和设置，**切勿先卸载**。

---

## 官方发新版后如何同步并一键出包

1. 在 GitHub 本仓库页面点击 **Sync fork → Update branch** 同步官方最新提交。
2. 如官方新版在 `ModGarden/` 或 `ModGarden/SDVMobileControls/` 新增了界面文案，补全对应翻译后推送到 `main`。
3. 进入 GitHub **Actions → Build ZH Standard IPA → Run workflow**：
   - `upstream_tag` 填入官方新版本 Tag（如 `v3.0.17`，或填 `latest` 自动获取最新 Release）
   - 勾选 `publish_release` 后点击运行，约 1 分钟即可在 **Releases** 获取新版本三语汉化 IPA。

---

## 致谢

- 感谢原作者 **[hanprm9-dot/Garden-Launcher-iOS](https://github.com/hanprm9-dot/Garden-Launcher-iOS)** 开发了优秀的 iOS 端星露谷 0% JIT 启动器与 Mod Garden。
- 本项目遵循原仓库 **MIT License** 开源协议。
