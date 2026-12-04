# 陪你看山 · 2026 旗舰电影版宣传片（HyperFrames 工程）

1920×1080 / 30fps / **116 秒**（全新重构 9 幕「黑曜墨翠暗室 × 美术馆宣纸画廊」高定风格，含「围读 · 对照知乎讨论」专属特写镜头，0 error / 0 warning）。
成片：`../output/陪你看山-产品宣传片-动机与功能版.mp4`（路演大屏母版）与 `../output/陪你看山-产品宣传片-轻量上传版.mp4`（1080p `faststart` 平台提交版）。

## 目录

- `index.html` — 根时间线：9 个场景的起止、背景音乐与全部音效。
- `compositions/` — 每场一个文件，样式、标记、GSAP 时间线都在 `<template>` 里。
- `assets/ui/` — 从本机运行的原生软件实截界面（1707×1044，5 张）+ 实机「知乎参考」微距原图（`review-zhihu-ref.png`）。
- `assets/pet/` — 刘看山透明实拍姿态（`idle / wave / thinking / working`）与头像。
- `assets/fonts/` — Noto Sans SC / Noto Serif SC（中文字体随工程走，渲染不依赖系统字体）。
- `assets/audio/bed-cinema-within-our-nature.mp3` — 新古典钢琴与弦乐电影配乐（Scott Buckley《Within Our Nature》，CC-BY 4.0，`www.scottbuckley.com.au`，精准对齐 `1:49.15` 品牌定帧落回独奏钢琴）。
- `assets/sfx/` — 转场与点击音效。
- `SPEC.md` / `SCRIPT.md` — 视觉规格与分镜脚本。

## 改法与重渲染

```powershell
$env:HYPERFRAMES_BROWSER_PATH = "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
cd C:\Users\LENOVO\Desktop\知乎黑客松\promo
node C:\Users\LENOVO\.mv-toolchain\node_modules\hyperframes\bin\hyperframes.mjs lint .
node C:\Users\LENOVO\.mv-toolchain\node_modules\hyperframes\bin\hyperframes.mjs check .
node C:\Users\LENOVO\.mv-toolchain\node_modules\hyperframes\bin\hyperframes.mjs snapshot . --at 42,47.8
node C:\Users\LENOVO\.mv-toolchain\node_modules\hyperframes\bin\hyperframes.mjs render . -o out\kanshan-promo-final.mp4 --quality delivery
```

- 改时长：`index.html` 里每个场景的 `data-start` / `data-duration` 与根节点的 `data-duration`。
- 改文案：`compositions/sN-*.html` 里的文字。
- 换截图：同名替换 `assets/ui/*.png`（保持 1707:1044）。
- 品牌色：`index.html` 的 `data-composition-variables`。

## 音频

底乐采用 Scott Buckley《Within Our Nature》（CC-BY 4.0，`-16 LUFS` 标准化、单次母带柔淡收尾）；音效为转场 whoosh、界面 click、结尾 chime / riser / impact。全片没有旁白，现场讲解或后期配音都能直接叠。
