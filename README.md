# Rx-自媒体工作台

在一台 Windows 电脑上切换多个自媒体账号，按账号定位筛选内容、整理选题和安排发布。支持 Chrome 和 Edge。每个账号使用独立的浏览器资料目录，首次登录由本人完成，发布由本人操作。

## 下载 V2.8.2

适用于 Windows 10 / 11 x64，需 .NET Framework 4.8。首次使用推荐免安装版。

| 文件 | 使用方式 |
| --- | --- |
| [免安装版](https://github.com/Rxing0225/Rx-MediaDesk/releases/download/v2.8.2/Rx-MediaDesk-2.8.2-portable-win-x64.zip) | 完整解压到本地可写目录，保留 `portable.ini`，双击程序。资料保存在程序旁。 |
| [安装程序](https://github.com/Rxing0225/Rx-MediaDesk/releases/download/v2.8.2/Rx-MediaDesk-2.8.2-setup-win-x64.exe) | 为当前 Windows 用户安装，可创建快捷方式。 |
| [单文件程序](https://github.com/Rxing0225/Rx-MediaDesk/releases/download/v2.8.2/Rx-MediaDesk-2.8.2-win-x64.exe) | 直接运行，使用当前 Windows 用户的工作台数据目录。 |
| [完整源码](https://github.com/Rxing0225/Rx-MediaDesk/releases/download/v2.8.2/Rx-MediaDesk-2.8.2-source-full.zip) | 含视频组件，可离线编译。 |

[版本说明与第三方组件源码](https://github.com/Rxing0225/Rx-MediaDesk/releases/tag/v2.8.2) · [SHA-256 校验值](https://github.com/Rxing0225/Rx-MediaDesk/releases/download/v2.8.2/SHA256SUMS.txt) · [使用说明](docs/使用说明.txt)

本版程序未做数字签名。升级前先从托盘退出旧版并备份本机资料。请勿把已使用的免安装目录发给他人，换电脑时请下载原始压缩包。视频组件首次使用会解压并校验，无需额外安装 Python。

## 从账号到第一条选题

1. 在「我的账号」中添加账号，选平台和浏览器，打开浏览器后手动登录。再次点击账号名可以回到对应窗口。
2. 在「创作助手」选择账号，点「账号画像」。新号可以写一句创作方向，已有账号可以导入作品并修订定位。
3. 打开「热点发现」，查看文章、视频、X 帖子或热门 Skill 的摘要和推荐依据。点击卡片打开详情，再决定是否加入选题。公开摘录的覆盖范围取决于来源。
4. 在「选题与排期」中编辑标题、调整发布时间，手动发布后记录表现。对标账号可以单独开启更新提醒。

视频详情的「一键下载」和侧栏「视频下载」共用队列。请仅保存有权下载的内容。网站的登录、地域和内容保护限制可能导致下载失败。

## 本地数据和模型

账号登录资料保留在本机。刷新公开订阅、记录选题和排期无需模型。按需在「设置」添加自己的模型服务并分配任务。调用模型时，工作台会将所选材料和任务所需的上下文发送到用户指定的服务，可能产生费用。默认在工作台运行期间每 30 分钟刷新公开来源，可在设置中调整间隔或关闭自动分析。第三方技能只展示说明，工作台不会自动安装。

## 构建与运行

在 Windows x64 PowerShell 中运行。使用完整源码包时，视频组件已经包含在内。通过 Git 克隆或下载 GitHub 自动生成的源码时，先运行一次恢复脚本。脚本会下载本版本的完整源码包，核对 SHA-256，只提取 `src/engine.zip`。

```powershell
.\restore-engine.ps1
.\build.ps1
.\package.ps1
```

已有完整源码包时，可在克隆目录执行 `.\restore-engine.ps1 -SourceZip <本地压缩包路径>`。编译工具为 .NET Framework 4.8 的 Framework64 编译器。

输出在 out。首次使用时从 V2 本机文件读取已有资料，独立写出 studio.v21.json、providers.json，保留 V2 原文件。旧版与新版不会同步新增的对话和模型。单文件版默认共用 V1 的本机账号目录。免安装 ZIP 版需要完整解压，依赖 portable.ini。详见 [使用说明](docs/使用说明.txt)。

## 模块位置

- Layout、Desk、Dialogs、Browser、Data 处理窗口、账号和运营记录。Windows 进程查询按本工具配置目录匹配窗口，不读取登录数据库。
- Chat、Flow、Insights 和 Board 负责对话、对标选择、选题库、热点和排期。日常操作先在本地识别，不执行模型返回的脚本或指令。
- Materials 处理 XLSX、CSV、字幕、可访问的公开主页文字，以及通过内置 FFmpeg 进行视频采样。
- Welcome、Frame 负责首页、操作引导、多显示器工作区调整和对话框尺寸。
- Settings、ModelEditor、Studio、Wire 处理自定义 API、每任务模型分配、DPAPI 密钥、分析和对话。官方模型能力及用量请以各服务商为准。
- Storage 实现本地目录选择、逐文件校验、切换和快照回退。普通版的路径指针位于默认目录旁，免安装版位于程序目录。修改位置后两处不会合并。请勿把本机数据、浏览器资料、密钥、缓存或路径指针加入源码。
- Radar 读取 RSS / Atom。AiHot 调用匿名只读的 JSON 接口，使用 gzip、条件请求、缓存和本机限流。数据由运行者直连取得，不设公共中转，也不在仓库提供数据集。

## 发现、提醒和视频工具

Explore 与 Reading 提供推荐、预览、解释和模型分析。Collection 读取公开订阅、榜单与当前账号窗口可见的作品链接。Discover 只在本机保存分账号反馈。Watch 处理 X 地区趋势和按作者去重的更新提醒。Library 提供选题卡片、看板与日历。Covers 将浏览缓存和已保存预览分开管理。

Editorial 使用地区趋势、公开订阅和 AIHOT 摘要筛选单条内容，按具体技能读取 skills.sh 公开说明及安装数据。工作台不执行外部技能。Downloads 独立实现链接清理、任务队列、画质选择、取消和视频轨道检查。下载流程参考 [视频下载技能](https://github.com/dudachun/video-downloader/blob/main/SKILL.md) 和 [分享链接处理示例](https://github.com/zyipeng/video-downloader/blob/main/SKILL.md)。

RuntimeTools 从当前程序集解压经过 SHA-256 校验的 Windows x64 视频组件。主程序、安装程序和免安装版本均内置 yt-dlp、FFmpeg、FFprobe 及 Deno。构建时需要源码包中的 src/engine.zip 和 src/engine.sha256。组件版本、许可证与下载地址见压缩包中的 COMPONENTS.txt、SOURCES.txt 和许可文件。程序不会把已有浏览器的身份凭证交给下载器。站点解析能力取决于本机工具版本、网络及原平台是否允许访问。不要公开真实下载或本机的图片缓存、备份、位置记录。

## 测试

```powershell
.\build.ps1 -TestBuild
.\out\Check.exe
.\out\Check.exe ui
.\out\Check.exe expand
.\out\Check.exe discover
.\out\Check.exe daily
.\out\Check.exe flow
.\out\Check.exe stress
.\out\Check.exe studio
.\out\Check.exe browser
.\tests\release.ps1
```

测试使用临时目录。expand 会读取公开 X 趋势并使用 MDN 的 flower.mp4 验证实际下载与视频轨道，不依赖已安装的视频工具。discover 读取真实公开榜单和订阅，验证封面、卡片、反馈、缓存与跨平台选题。来源暂时不可用时，联网测试可能失败。daily 验证新号首次选题、切号与附件保护、按账号保留历史、搜索和分页、迁移取消与回退、恢复主文件。flow 覆盖账号导入、预览、任务分类、材料隔离、重试、带时间排期和复盘。用例采用示例数据和模拟接口，不调用个人模型配置。stress 在临时目录模拟 360 轮滚动订阅，不代表实际运行时长。ui 验证默认模型迁移、地址变更保护、模型建议列表、窗口限高、缩放和界面耗时。studio 会请求公开订阅和 AIHOT 服务，模型测试仅使用桩或回环地址。可选测试文件为 out/test-video.mp4 和 out/test-sheet.xlsx（包含 title 表头和 TestWork 值），原始媒体文件不随源码分发。browser 使用回环服务器和三个独立测试窗口验证目录迁移前后的持久性，不使用实际平台账号。release 在临时目录提取安装资源并测试快捷方式，用仅含 Windows 系统目录的 PATH 运行发布程序的真实下载和轨道检查。

## 来源与分发边界

[项目选型](docs/项目选型.md) 和 [V1 选型](docs/V1选型.md) 记录了参考对象。V1 中移植的浏览器目录与安装位置查找逻辑保留 [MIT 声明](src/NOTICE.txt)，程序中可在使用帮助的第三方许可中查看。没有纳入第三方 Skill 的原始提示词、商业标志或安装程序。

[AIHOT 接入说明](https://aihot.news/agent) 与 [使用规则](https://aihot.news/terms) 独立适用。工作台只作为本地使用的客户端，不授予 AIHOT 数据、服务、品牌或第三方作品的再分发权。公开源码时排除真实运行缓存与个人配置。若向外提供数据、白标、面向外部的问答服务或商业化，应先按其规则取得相应授权。

Rxing C.05 原始资产由项目方提供，品牌权利由权利人保留。项目新增代码尚未指定开源许可证。第三方组件各自的许可与署名见 [组件说明](docs/components/COMPONENTS.txt) 和 [第三方声明](src/NOTICE.txt)。打包脚本只收录编译与测试需要的源码、必要图标及说明，避免直接上传整个工作目录。


## 视频组件的复核与替换

使用源码包自带的归档可直接构建。视频组件随完整源码包分发，仓库保留文件哈希清单。不要上传本机运行目录。

替换内置组件时先在项目外的独立目录准备好受信任的 x64 程序、配套 DLL、对应许可及来源清单。完整核对各组件发布方的校验值。以下命令从新目录生成新的归档和清单，验证后再由维护者替换源码目录中的同名文件。

```powershell
$dir = (Resolve-Path '.\engine-components').Path
$files = Get-ChildItem -LiteralPath $dir -File | Sort-Object Name
$files | ForEach-Object { (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() + ' ' + $_.Name } | Set-Content -Encoding ASCII .\engine.sha256
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($dir,(Join-Path $PWD 'engine.zip'))
```

