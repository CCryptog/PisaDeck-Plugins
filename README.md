# PisaDeck 官方插件

[PisaDeck 客户端](https://github.com/CCryptog/PisaDeck) · [下载插件](https://github.com/CCryptog/PisaDeck-Plugins/releases/latest) · [开发文档和 SDK](https://github.com/CCryptog/PisaDeck-SDK)

| 插件 | 功能 | 契约 |
| --- | --- | --- |
| [CardHighlight](plugins/CardHighlight) | 高亮我方牌库里仅剩一张的已知卡牌 | v1 |

## 安装

新版客户端从这里的最新正式发布获取可下载插件。使用 v0.2.0 时可从发布页手动下载 ZIP，在客户端「插件设置 → 打开插件目录」新建独立文件夹并解压。清单和入口 DLL 放在同一层。确认来源可信后启用并重启，插件代码具有本机用户权限。

## 开发与验收

安装 .NET 10 SDK 和 PowerShell 7。使用 `git clone --recurse-submodules https://github.com/CCryptog/PisaDeck-Plugins.git`。普通克隆需要先运行 `git submodule update --init --recursive`。

在仓库根运行 `./tools/package.ps1`，脚本构建项目并验证清单、空牌库和计数边界，输出 dist 下的 ZIP。可在客户端的开发者模式中选择 `plugins/CardHighlight/bin/Release/net10.0` 进行调试。

## 社区贡献

新插件放在独立的 plugins 子目录中。提交 PR 时说明作者、兼容契约版本、设置、文件和网络访问需求，并补充测试。请勿提交编译产物、凭据、用户数据或原始对局日志。维护者审核代码后在打包脚本中显式加入对应文件。每次正式发布需包含全部在架插件，每个插件一个名为 `PisaDeck.Plugin.名称.zip` 的附件，ZIP 根目录只放 DLL 和 JSON，不能携带 SDK 契约 DLL。

推送 vX.Y.Z 标签触发发布。发布前确认所有插件可用并检查各自的 plugin.json 版本。插件集合标签与客户端、SDK 的版本独立。
