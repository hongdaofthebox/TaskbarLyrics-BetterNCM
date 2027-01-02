# TaskbarLyrics fork extras (v0.2.7)

这个目录收集本 fork 在任务栏歌词本体之外新增的本地组件。它们与上游 `TaskbarLyrics-BetterNCM` 的更新相互独立，但仍然依赖本 fork 的 `taskbar_lyrics.plugin`。

## 包含内容

### `taskbar-color-only/`

独立 WPF 覆盖层，用来实现“逐字/逐词但只改变颜色”的高亮：

- 当前正在唱的字/词保持原色，并放大到约 1.08 倍；
- 其余未唱文字保持原字号，透明度降到约 50%；
- 放大直接按目标字号重新栅格化，边缘不使用位图拉伸；
- 垂直方向以原文字基线为锚点，当前字不会上下漂移；
- 放大前会把底层未放大的当前字/词挖掉，避免重影；
- 翻译保持静态居中，不跟随每个词左右滑动；
- 原生任务栏歌词窗口在前台时，原生主歌词设透明，翻译也由覆盖层统一绘制；
- 覆盖层异常退出时，插件会恢复原生颜色与内置渐变回退。

目录和文件：

- `Program.cs`：覆盖层源码（.NET Framework 4.8 WPF，C#，无需额外 NuGet 包）；
- `plugin/manifest.json`、`plugin/main.js`：BetterNCM 拦截插件，转发歌词状态和配置，并通过 `http://127.0.0.1:62335` 推送状态。

#### 构建

```powershell
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpf = "$fw\WPF"
& "$fw\csc.exe" /target:winexe /optimize+ /out:TaskbarLyricsColorOverlay.exe `
  /reference:System.dll /reference:System.Core.dll `
  /reference:"$fw\System.Web.Extensions.dll" `
  /reference:"$wpf\PresentationFramework.dll" `
  /reference:"$wpf\PresentationCore.dll" `
  /reference:"$wpf\WindowsBase.dll" `
  /reference:"$fw\System.Xaml.dll" `
  Program.cs
```

#### 安装

1. 将 `TaskbarLyricsColorOverlay.exe` 放到当前用户程序目录并加入当前用户开机自启动；
2. 为当前用户保留 `http://127.0.0.1:62335/` 的 URL ACL；
3. 将 `plugin/` 下的文件打成 BetterNCM `.plugin`（zip，根目录包含 `main.js` 和 `manifest.json`）放入 `betterncm\plugins`；
4. 重启网易云。

### `taskbar-auto-color/`

根据 Windows 浅色/深色主题自动推送任务栏歌词颜色：

- 浅色模式：主歌词 `#1A1A1A`，翻译 `#3D3D3D`；
- 深色模式：恢复白色；
- 每 2 秒检查一次，不依赖用户手动重复配置。

### `lyrics-native-bridge/`

BetterNCM 1.3.4 原生加载器的兼容层：

- 把 `channel.registerCall` 改成每个事件只向原生注册一个分发器，再广播给所有 JS 监听者；
- 防止 RefinedNowPlaying 打开详细播放页时覆盖 TaskbarLyrics 的 `audioplayer.onProgress`/`onPlayState` 回调，导致任务栏歌词冻结；
- 附带补发网易云歌词数据与旧版 `#main-player` 锚点兼容。

对应上游 PR：<https://github.com/Skit1z/BetterNCM/pull/1>。

## 已知限制与风险

- 覆盖层是当前用户会话内的 WPF 常驻进程，实测常驻内存约 90 MB；播放时逐字状态变化会触发重绘。
- 覆盖层没有独立看门狗/自动重启；进程崩溃时歌词回退到原生渐变高亮，而不是继续保持纯变色样式。
- 当前只在 1920×1080、100% 缩放、单显示器、`yyb` 字体下实测；高 DPI、多显示器、更换字体的对齐可能需要额外校准。
- 覆盖层固定为光学居中绘制，暂未同步原生设置中的下划线、删除线和非居中主歌词对齐。
- 覆盖层置顶显示并每 50ms 重新声明置顶，可能覆盖任务栏区域的其他置顶弹窗；原生歌词窗口隐藏或网易云退出时会自动隐藏。
- 本地状态端口 `127.0.0.1:62335` 只在本机监听且允许跨域，没有鉴权，仅建议在可信的本机环境使用。
- 纯 LRC 没有 yrc/klyric 逐字时间轴的歌曲只能整行显示，无法逐字高亮。
- 主歌词颜色使用 `color_primary`，翻译使用 `color_secondary`；若用户关闭高亮或将覆盖层配置改为非自定义模式，应明确检查回退行为。

## 与上游新版本的关系

本 fork 的发布包包含：

1. 上游 v0.2.6 的全部内容；
2. 重新应用到 v0.2.6 上的英文缩写撇号与弯撇号字形修复；
3. `extras/` 中的独立覆盖层、自动配色与加载器兼容插件。

上游发布新版本后，先同步上游 `main`，再重新应用 `src/config.ts`、`src/lyrics.ts` 中的撇号修补并重新构建 `dist/main.js`。`extras/` 独立保留。直接安装官方新版会覆盖原生插件侧的内置改造，但不会删除 WPF 覆盖层程序和独立的自动配色插件。
