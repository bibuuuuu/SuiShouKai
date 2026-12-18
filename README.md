<div align="center">
  <img src="orb.png" width="42" alt="随手开 · SuiShouKai">
  <h1>随手开 · SuiShouKai</h1>
  <p>常用文件夹和程序，跟着鼠标走。<br>Open your favorite folders and apps right beside your cursor.</p>
  <p><strong>Windows 10 / 11 · v1.5.0 · C# / WPF</strong></p>
  <p><a href="https://github.com/bibuuuuu/SuiShouKai/raw/refs/heads/main/SuiShouKai-1.5.0-Windows.zip"><strong>下载便携版 · Download ZIP</strong></a>　·　<a href="#中文">中文</a>　·　<a href="#english">English</a>　·　<a href="#build">构建 / Build</a></p>
  <img src="panel.png" width="304" alt="随手开列表，最近打开的项目素材固定在第一行 · Launcher with the most recent folder pinned at the top">
</div>

## 中文

随手开是一个免安装的 Windows 快捷启动器。鼠标移动时，小球跟在旁边。停一下，等绿边亮起，移到小球上点击就能打开列表。刚打开过的项目文件夹会留在首行，方便你在编辑、导出和查看文件之间来回切换。

### 第一次使用

1. 解压便携版到有写入权限的文件夹，双击 `随手开.exe`。无需管理员权限。
2. 点「添加路径」选择文件夹、程序、文件或快捷方式，也可以从资源管理器拖入多个项目。
3. 点名称打开。点右侧「⋯」即可改名、排序、换图标或移除入口。移除入口会保留原文件。

| 想做什么 | 怎么操作 |
| --- | --- |
| 让列表一直跟着鼠标 | 在标题栏「⋯」里选「列表跟随」。点「−」回到悬浮球模式。 |
| 把列表固定在屏幕一角 | 拖动标题栏到目标位置。再点图钉恢复跟随。 |
| 更快点到小球 | 右键小球 →「静止时间」。默认 80 毫秒，可调 20～2000 毫秒。 |
| 重新打开上一个入口 | 点首行「最近打开」。它在滚动和重启后仍保留，换一项后原入口回到手动排序的位置。 |
| 找回窗口或退出 | 点击托盘图标显示列表，右键可退出。若快捷键注册成功，也可按 `Ctrl + Alt + Q`。 |

[中文完整使用说明](guide.zh-CN.txt) · [静止时间设置预览](delay.png)

**配置与截图**　入口路径、图标缩略图和设置保存在同目录的 `随手开.xml`。升级前先从托盘退出，替换程序并保留 XML。分享程序时请勿附上个人配置。悬浮球和列表不占用 Alt+Tab 切换位。在 Windows 10 2004 及以上版本，程序会请求系统将它们排除在截图之外。部分截屏工具仍可能拍到窗口，需要时可先隐藏到托盘。

## English

SuiShouKai is a portable Windows launcher. A small button follows your pointer. Pause until its rim turns green, then move onto it and click. The last shortcut you opened stays at the top, so you can return to a project folder after exporting a file without browsing the same folders again.

### Quick start

1. Extract the ZIP into a writable folder and run `随手开.exe`. No installation or administrator privileges are required. **The app interface is in Simplified Chinese.**
2. Click **添加路径** (Add path) to choose a folder, app, file or shortcut. You can also drag several items from File Explorer onto the panel.
3. Click a name to open it. Use the **⋯** beside a shortcut to rename, reorder, change its icon or remove it. Removing a shortcut leaves the original file intact.

| Goal | Action |
| --- | --- |
| Keep the list beside the pointer | Open **⋯** in the title bar and choose **列表跟随**. Click **−** to return to the floating button. |
| Keep the list in one place | Drag the title bar to pin it. Click the pin to resume following. |
| Reach the button sooner | Right-click it and choose **静止时间**. The default pause is 80 ms. Choose any value from 20 to 2,000 ms. |
| Reopen the last item | Click the first row marked **最近打开**. It stays visible while scrolling and survives a restart. The previous item returns to its original position. |
| Show the panel or quit | Click the tray icon to show the panel. Right-click it to quit. Use `Ctrl + Alt + Q` if the tray tooltip shows the shortcut. |

**Settings and capture**　The app stores paths, icon thumbnails and preferences in `随手开.xml` next to the executable. Quit from the tray before updating and keep the XML file when replacing the executable. Leave it out when sharing the app. The overlay stays out of Alt+Tab. On Windows 10 version 2004 and later, it requests capture exclusion. Some capture tools may still include it. Use **隐藏到托盘** to hide it before a screenshot.

## Build

在 64 位 Windows 上，从项目根目录运行以下命令。脚本使用 .NET Framework 自带的 C# 编译器和 WPF，生成 `app.ico` 和 `随手开.exe`。

On 64-bit Windows, run the following command from the repository root. The script uses the .NET Framework C# compiler and WPF to generate `app.ico` and `随手开.exe`.

```powershell
powershell.exe -NoProfile -File .\build.ps1
```

**便携版校验值 · Portable ZIP SHA-256**

```text
B7AAF7C40690B774A3BACC62D997D8559482328ABEEC92DFB819DE8E99F62FEA
```
