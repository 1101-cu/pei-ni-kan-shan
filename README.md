# 陪你看山 · Pei Ni Kan Shan

> **2026 知乎黑客松 S3 · 湾区共创季**｜赛道二：**AI × 陪伴与交互**  
> **让有温度的刘看山，走出社区，成为每个人的国民级 AI 伙伴。**

[![Track](https://img.shields.io/badge/知乎黑客松%20S3-赛道二%20AI×陪伴与交互-2E6460)](#)
[![Live Demo](https://img.shields.io/badge/在线体验-GitHub%20Pages%20秒开-C4533C)](https://1101-cu.github.io/pei-ni-kan-shan/)
[![Windows](https://img.shields.io/badge/Windows%20x64-下载桌面完全体%20v1.0.0-1B4B45)](https://github.com/1101-cu/pei-ni-kan-shan/releases/latest)
[![License](https://img.shields.io/badge/License-MIT-C9A978)](./LICENSE)

### 立即体验

- **跨平台在线网页体验版（Mac / 手机 / Windows 零安装秒开）**：https://1101-cu.github.io/pei-ni-kan-shan/
- **Windows x64 原生桌面完全体（含 6 组透明动图悬浮桌宠与系统托盘）**：[点击前往 Releases 下载 `陪你看山-Windows-x64.zip`](https://github.com/1101-cu/pei-ni-kan-shan/releases/latest)
- **完整产品方案说明书**：[`docs/参赛产品方案说明书.md`](./docs/参赛产品方案说明书.md)

---

## 核心战略判断

> **在未来，哪个公司先走通完整的 AI 生态，哪个企业就能走到 AI 商业化的前沿。**

算力可以买，十几年的真实问答买不到。工业革命里，真正把技术带进千家万户的，往往是第一批把产品商业化的人。  
**《陪你看山》**不是五个割裂的小工具，而是把知乎独有的**内容、人格、场景、算力、社区**连成完整闭环的第一步——让**同一个刘看山**，以五种陪伴形态走进日常工作、思考与创作。

---

## 一座工作台，五种陪伴状态

工作台围绕统一闭环打通：**输入任务 → 围读理解 → 带走一句 → 共创或圆桌 → 桌宠跟进 → 模型交付 → 回到围读**（支持 `Ctrl+1` 至 `Ctrl+5` 快捷切换）。

### 1. 发布前围读 · 对照知乎真实讨论
- **五座山对抗式评审**：**温（温柔）**、**陈（考据）**、**阿柚（傲娇）**、**小满（亲历）**、**大鹏（行动）** 按角色卡规则挑出绝对化表述与冗长句式，输出击穿风险 / 记忆点 / 表达温度三项简评。
- **引用直达 & 一键改写**：点击反馈中的「引用句」直接定位左侧原文（内置标点与空白容错匹配），支持改写预览、一键替换、撤销与最近 8 个版本对照恢复。
- **对照知乎真实讨论**：自动从草稿高危原句提取检索词，原生支持**知乎搜索 API** 与本机 `zhihu-cli.exe`（无密钥时一键直达知乎站内搜索），在发出去之前先对照高赞回答与反方观点。

| 发布前围读全景 | 实机「知乎参考」面板 |
| :---: | :---: |
| ![发布前围读](./promo/assets/ui/review.png) | ![知乎参考特写](./promo/assets/ui/review-zhihu-ref.png) |

---

### 2. 深夜圆桌 · 克制的弱社交入口
- **先聊开，再相遇**：选择一位看山 1v1 倾诉，确认仅分享一句**匿名议题**、不曝光个人主页。
- **五步克制退场机制**：`匿名议题 → 双方同意 → 看山开桌 → 主持人主动退场 → 带走一份纪要`。聊开后刘看山主动退到幕后，把空间还给人与人；随时可请回主持人或散桌，纪要里的下一步可直接交给桌宠跟进。

![深夜圆桌](./promo/assets/ui/roundtable.png)

---

### 3. Idea 开源社区 · 打破未来创意垄断的「创意版 GitHub」
- **不给创意定价与评级**：面对未来可能出现的创意垄断与创意被分级定价的隐患，知乎的问答土壤天然适合用开源机制让好点子自由流动。
- **完整创意协作流**：支持从知乎热议痛点一键建仓、四档开放协议（**CC-BY / MIT / CC0 / GPL**）、**Star**、**Fork 派生血缘双向跳转**、版本提交（Commit）、知乎式 **Issues** 讨论（含「请看山来挑刺」）、**PR 共创提案一键 Merge 合并**（自动升版并写入共创者名单），并可一键移交模型分配师生成原型。

![Idea 开源社区](./promo/assets/ui/ideas.png)

---

### 4. 刘看山桌宠与内心日记 · 住进日常的透明伙伴
- **6 组内嵌透明动图**：待机、挥手、犯困、俏皮、办公、思考随状态自然切换，支持 5 种人格随时切换与无边框透明拖拽悬浮，关闭主窗口自动收起到系统托盘持续陪伴。
- **隐私默认克制**：「允许看山分析桌面行为生成待办」**默认关闭**，开启后仅分析受支持应用名称、连续活动时长与文档标题，**不读取屏幕内容**；闲暇时偶发记录有温度的内心日记。

![桌宠与日记](./promo/assets/ui/pet.png)

---

### 5. 多模型分配师 · 跨厂商协同降本提效
- **真正的多模型协作池**：把合适的模型放在合适的位置（轻量快响应做拆解、深度推理做审阅、通用表达做交付），支持**同接口自动探测（`GET /models`）**与**跨厂商独立 Base URL + API Key 混搭**（DeepSeek、通义千问、Kimi、智谱、本机 Ollama，及魔搭 / OpenRouter / AI Horde 免费算力），所有凭证经 Windows DPAPI 加密保存。
- **实时接力与透明回执**：逐环节展示每个岗位调用的具体模型、Token 消耗与耗时，并内置离线可视化对比演示（典型多步任务较单模型 **省 21% Token / 快 24% 耗时**）；交付成品可一键「送去围读」或「交给桌宠跟进」。

![多模型分配师](./promo/assets/ui/dispatch.png)

---

## 工程目录结构

```text
.
├── app/                         # Windows x64 原生桌面完全体（C# / .NET Framework 4.x，零外部依赖）
│   ├── Program.cs               # 主入口、围读引擎、系统托盘与 --self-test 回归测试
│   ├── Workspace.cs             # 五大工作区容器、快捷键与高 DPI 布局
│   ├── Features.cs              # 五座山角色卡规则、本地围读与危机安全护栏
│   ├── Online.cs                # 模型接入、知乎搜索 API / zhihu-cli 联动与 DPAPI 加密
│   ├── ConnectionDialog.cs      # 连接设置与连通性即时测试对话框
│   ├── Dispatch.cs              # 多模型分工可视化对比与计划解析
│   ├── DispatchLive.cs          # 多模型协作池、跨厂商混搭调度与 Token/耗时回执
│   ├── FreeModels.cs            # 魔搭 / OpenRouter / AI Horde 免费算力与模型探测
│   ├── Ideas.cs                 # Idea 开源社区（Fork / Issue / PR Merge / 开源协议持久化）
│   ├── Experiences.cs           # 深夜圆桌 1v1 与双人圆桌退场机制
│   ├── PetWindow.cs             # 无边框透明悬浮刘看山桌宠与右键菜单
│   ├── PetActivity.cs           # 本地空闲检测与克制型行为待办总结
│   ├── Drafts.cs                # 草稿原子落盘与 8 版本改写历史
│   ├── assets/                  # 内嵌刘看山 6 组透明动图、头像与图标
│   └── build.cmd                # 一键调用系统 csc.exe 编译为单文件 x64 可执行程序
├── web/
│   └── index.html               # 跨平台零依赖单文件 Web 体验版（仅 ~175 KB，支持手机 / Mac / Windows）
├── docs/
│   ├── 参赛产品方案说明书.md      # 完整产品定位、知乎生态价值与技术架构说明书
│   ├── 路演逐字稿与评委QA.md      # 决赛路演逐字稿与高频评委问答
│   └── 02-角色卡.md              # 五座看山人格设定与表达红线
├── oauth/
│   ├── OAuth对接方案.md           # 知乎 OAuth 授权接入技术设计方案
│   └── 知乎OAuth接入申请邮件.md   # 知乎开放平台 OAuth 权限申请模板
├── promo/                       # 1080p 30fps 电影级宣传片 HyperFrames 工程源码与分镜文档
│   ├── index.html               # 9 幕 116 秒根时间线
│   ├── compositions/            # s1–s9 各幕独立动画组件（含 s4 围读对照知乎讨论专属特写）
│   ├── assets/ui/               # 本机实跑原生客户端高清截图
│   ├── SCRIPT.md                # 完整分镜脚本
│   └── SPEC.md                  # 视觉与节奏规格书
├── index.html                   # GitHub Pages 根入口（自动跳转至 ./web/）
└── LICENSE                      # MIT 开源协议
```

---

## 快速运行与编译

### 方式一：零安装体验跨平台网页版（Windows / macOS / 手机）
直接用浏览器打开 [`web/index.html`](./web/index.html)（或访问在线 GitHub Pages 体验链接），无需构建与后端，离线即可完整体验 5 大模块与可拖拽刘看山桌宠；点击右上角「连接真 AI」填入 DeepSeek / OpenAI 兼容 Key 即可切换真 AI 多模型协作。

### 方式二：编译运行 Windows x64 原生桌面完全体
需 Windows 10/11（自带 .NET Framework 4.x，无需安装 Visual Studio 或额外 SDK）：

```cmd
:: 1. 一键编译生成单文件可执行程序 Kanshan-Windows-x64.exe
app\build.cmd

:: 2. 运行内置回归自测（覆盖围读、危机护栏、6组动图、行为采样、引用容错、Idea Fork/PR、模型分配等断言）
Kanshan-Windows-x64.exe --self-test

:: 3. 启动桌面应用
Kanshan-Windows-x64.exe
```

> **模型与知乎接口配置**：
> - 未填写任何 Key 时，全部 5 大模块开箱即用本地模式；
> - 点击右上角「连接设置」填入 DeepSeek API Key、任意 OpenAI 兼容 HTTPS 接口，或本机 Ollama (`http://localhost:11434/v1`)，即可启用真 AI 围读、真 AI 圆桌与跨厂商多模型协作；
> - 在同页面填写知乎 Access Secret（或本机安装已授权的 `zhihu-cli.exe`），即可在围读右侧直接抓取知乎站内真实讨论。

---

## 隐私与安全边界

- **本地优先存储**：草稿与最近 8 个改写对照版本（`draft.json`）、日记（`diary.json`）、桌宠状态（`desk.json`）、开源创意仓库（`idea-repos.json`）均采用临时文件原子写盘（`File.Replace`）保存在 `%LOCALAPPDATA%\KanshanNative`。
- **凭据强加密**：所有模型 API Key、多模型协作池配置与知乎凭据均经 **Windows DPAPI** 加密存储，绑定当前系统用户，不写入明文。
- **不读屏承诺**：桌宠「观察前台应用」开关默认关闭，开启后仅采集受支持软件标题与活动时长，绝不截屏或读取屏幕内容。
- **安全护栏**：内置危机信号识别机制，触发时立即退出角色扮演并提示寻求专业支持。

---

## 致谢与协议

- 本项目源码基于 [MIT License](./LICENSE) 开源。
- 宣传片配乐选用 Scott Buckley《Within Our Nature》（CC-BY 4.0，[scottbuckley.com.au](https://www.scottbuckley.com.au)）。
