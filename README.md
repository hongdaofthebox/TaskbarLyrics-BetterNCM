# TaskbarLyrics-BetterNCM

在 Windows 任务栏上实时显示网易云音乐歌词的 BetterNCM 插件

![preview](./preview.jpg)

## 功能特性

- 任务栏歌词窗口：不遮挡任务栏交互（点击穿透），支持窗口对齐方式（自动 / 左对齐 / 居中 / 右对齐）、左右边距
- 主 / 副歌词（翻译或下一句）双行显示，颜色、字号、粗细、斜体、下划线、删除线、文本对齐均可配置
- 行间距可调（-10 ~ +20 px），设置页滑杆实时预览
- 字体下拉框仅列出**真正支持中文**的系统字体（DirectWrite 字形覆盖检测），显示本地化中文名
- 高 DPI 适配：Per-Monitor-V2 DPI 感知，125% / 150% 等缩放下文字清晰不模糊，支持跨显示器拖动
- 配置通过 BetterNCM 文件 API（config.json）持久化，避免客户端退出时 localStorage 写入丢失
- 基于 UI Automation 跟踪任务栏布局变化（图标居中 / 小组件开关 / 分辨率变化时自动重定位）
- 歌词切换淡入淡出动画

## 安装（普通用户）

下载 Release 中的 `taskbar_lyrics.plugin`，放入 BetterNCM 插件目录betterncm\plugins中，重启网易云音乐即可。

## 已知问题

可能存在某些插件与本插件冲突，请尝试将插件更新到最新版。如果还是不行，禁用本插件或者冲突插件后再试。

## 本 fork 的 v0.2.7 增量

- 包含上游 v0.2.6 的全部内容；
- 重新应用英文缩写空格（`she' s`、`you 're`）与 `yyb` 弯撇号宽字形的修复；
- `extras/` 提供浅色/深色自动配色、纯变色逐字/逐词覆盖层与 BetterNCM 多监听兼容插件；
- 逐字覆盖层保留当前词约 1.08 倍放大、基线锚定、清理底层重影，并让翻译保持静态居中；
- 详细实现、构建方式、已知风险及上游新版本升级步骤见 [`extras/README.md`](./extras/README.md)。

本 fork 的发布与上游官方发布相互独立；直接安装官方新版会覆盖原生插件侧的内置修改，请使用本 fork 对应 release 或在同步上游后重新应用补丁。

## 构建（开发者）

```bash
# JS 侧（dist/main.js）
npm install
npm run build

# C++ 侧（native.dll，需要 VS2022+ 与 CMake）
cd cpp
cmake --build build --config Release
```

打包：将 `dist/manifest.json`（插件包内注入路径为 `./main.js`）、`native.dll`、`preview.jpg`、`dist/main.js` 打为 zip 并重命名为 `taskbar_lyrics.plugin`。根目录 `manifest.json` 的 `./dist/main.js` 仅用于源码目录直接调试，不要用于发布包。

## 项目结构

```
cpp/src/          C++ native 插件（Direct2D/DirectWrite 渲染 + UI Automation 任务栏定位）
src/              TypeScript 前端（歌词获取、配置界面、与 native 通信）
dist/             构建产物（main.js）
manifest.json     BetterNCM 插件清单
```

## 致谢 / Acknowledgements

本项目**复刻自 BetterNCM 插件 [Taskbar-Lyrics](https://github.com/mo-jinran/Taskbar-Lyrics)（作者 沫烬染 / mo-jinran）**，在其设计与代码基础上修改和扩展而来。感谢原作者的工作，以及：

- [BetterNCM / chromatic](https://github.com/std-microblock/chromatic) —— 插件运行框架
- [BetterNCM ts-framework](https://github.com/BetterNCM) —— 部分参考其插件配置界面与框架代码

本项目沿袭原项目的 **MIT** 许可证开源（保留原作者版权声明），修改部分同样以 MIT 分发。
