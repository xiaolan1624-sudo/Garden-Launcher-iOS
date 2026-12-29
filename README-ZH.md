# Garden Launcher iOS — 英 / 越 / 中三语汉化版

本仓库是官方项目 **[hanprm9-dot/Garden-Launcher-iOS](https://github.com/hanprm9-dot/Garden-Launcher-iOS)** 的 Fork，用于维护 **英文 / 越南语 / 简体中文** 三语汉化、额外 Bug 修复以及通过 GitHub Actions 自动构建未签名标准版 IPA。

## 主要改动

1. **三语汉化（English / Tiếng Việt / 简体中文）**
   - 原生启动器（`ModGarden/*.m`）：首次启动语言卡片、设置分段控件、右上角语言切换 pill、850 条中文词典，以及中文更新摘要（`summary_zh`）支持，语言配置同步写入 `NSUserDefaults` 与 `Documents/.garden/sdv_lang.cfg`。
   - 游戏内注入文案（`localization/ilpatch/`）：使用 Mono.Cecil 对 `SDVMobileControls.dll`、`SDViOSTouchControls.dll`、`SDViOS.dll` 进行 IL 补丁与全量合法性校验。
2. **修复武器单点挥两刀 Bug**
   - 修复 `SDViOSTouchControls.dll` 中 `TouchDelegatingModHooks.OnGame1_UpdateControlInput` 在点击虚拟攻击按钮后，同一帧在 `base.OnGame1_UpdateControlInput` 之后又触发 `SetAnotherClick` + `leftClick` 导致剑和匕首单点攻击挥刀两次的问题。

## 后续官方发新版时如何同步与出包

1. 在 GitHub 本仓库页面点击 **Sync fork → Update branch** 同步官方最新提交（或本地 `git fetch upstream && git merge upstream/main`）。
2. 如官方新版在 `ModGarden/` 或 `ModGarden/SDVMobileControls/` 新增了界面文案，补全对应翻译后推送到 `main`。
3. 打开 GitHub **Actions → Build ZH Standard IPA → Run workflow**：
   - `upstream_tag` 填新版本 Tag（如 `v3.0.17`，或填 `latest` 自动拉取官方最新 Release）
   - `publish_release` 勾选 `true`
   - 运行完成后即可在 **Releases** 下载对应的三语未签名标准版 IPA。

## 安装说明

- 下载的 IPA 为**未签名版**（`unsigned`），请使用个人签名工具签名后安装。
- 签名时请**不要修改 Bundle ID**（保持 `com.gardenlauncher.sdvios`），直接覆盖安装即可保留存档、Mods 与设置。
