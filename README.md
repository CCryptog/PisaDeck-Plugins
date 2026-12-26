# PisaDeck 官方插件

[PisaDeck 客户端](https://github.com/CCryptog/PisaDeck) · [下载插件](https://github.com/CCryptog/PisaDeck-Plugins/releases/latest) · [开发文档和 SDK](https://github.com/CCryptog/PisaDeck-SDK)

| 插件 | 功能 | 契约 |
| --- | --- | --- |
| [CeaselessCost](plugins/CeaselessCost) | 在我方浮窗顶部显示无界空宇当前费用 | v2，适配重新编号后的 PisaDeck v0.1.0 |
| [Zephrys](plugins/Zephrys) | 悬停手牌中的了不起的杰弗里斯，查看三张预测牌 | v2，PisaDeck v0.1.0 |

## 安装

在 PisaDeck v0.1.0 的「插件设置 → 发现插件」中下载，或在「从 ZIP 安装」中选择发布页下载的 ZIP。确认来源可信后启用并重启，插件代码具有本机用户权限。早期 v0.2.0 客户端仅支持契约 v1，需要先安装重新编号的客户端。

## 开发与验收

安装 .NET 10 SDK 和 PowerShell 7。使用 `git clone --recurse-submodules https://github.com/CCryptog/PisaDeck-Plugins.git`。普通克隆需要先运行 `git submodule update --init --recursive`。

在仓库根运行 `./tools/package.ps1`，脚本构建项目并验证清单、计数边界、出牌模拟、预测与悬浮区域，输出 dist 下的 ZIP。可在客户端的开发者模式中选择 `plugins/CeaselessCost/bin/Release/net10.0` 进行调试。

## 社区贡献

新插件放在独立的 plugins 子目录中。提交 PR 时说明作者、兼容契约版本、设置、文件和网络访问需求，并补充测试。请勿提交编译产物、凭据、用户数据或原始对局日志。维护者审核代码后在打包脚本中显式加入对应文件。每次正式发布需包含全部在架插件，每个插件一个名为 `PisaDeck.Plugin.名称.zip` 的附件，ZIP 根目录只放 DLL 和 JSON，不能携带 SDK 契约 DLL。

推送 vX.Y.Z 标签触发发布。发布前确认所有插件可用并检查各自的 plugin.json 版本。插件集合标签与客户端、SDK 的版本独立。
