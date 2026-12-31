# CatCursor Portable · 圆点光标 × 高刷新率定制版

这是基于原版 **CatCursor** 制作的 Windows x64 便携修改版：通过二进制补丁扩展刷新率档位，加入可自定义圆心/边框颜色的**圆点光标**，并把配色窗口嵌入主程序。

> 这不是原版作者的官方发行版，也不包含原版源代码。原版版权与再分发许可情况见文末「来源与许可」。

## 直接下载

| 文件 | 大小 | 说明 |
| --- | --- | --- |
| [dist/CatCursor-Portable.zip](dist/CatCursor-Portable.zip) | 约 448 KB | **推荐下载**。解压即用，包含主程序、首次启动引导和说明 |
| [dist/CatCursor.exe](dist/CatCursor.exe) | 约 964 KB | 单文件主程序，已内置配色界面；也可以直接用这个文件 |

完整校验值见 [docs/SHA256SUMS.txt](docs/SHA256SUMS.txt)。

### 三步开始用

1. 把 `CatCursor-Portable.zip` 解压到一个固定文件夹，不要在压缩包预览窗口里直接运行。
2. 双击 `Start-CatCursor.cmd`（首次启动引导，会写入推荐默认设置），或直接双击 `CatCursor.exe`。
3. 在右下角托盘的猫图标上点右键，就能看到帧率档位和 `Cursor Style`（光标样式）菜单。托盘图标可能被收进 Windows 的「显示隐藏的图标」小箭头里。

首次使用推荐配置为：**165 FPS 档 + 黑心白边圆点光标**。程序是未签名 exe，从网络下载后 Windows SmartScreen 可能提示未知发布者；请先核对校验值，确认来源可信后再选择「更多信息 → 仍要运行」。

## 功能

### 刷新率选项

右键托盘图标 → `Frame Rate Cap`，可选：

**自动高刷 / 30 / 60 / 120 / 144 / 165 FPS**

- 原版只有自动、60、30 等较低档位；此版本新增 **120 / 144 / 165**，并保留自动、30、60 原有的自适应逻辑。
- 显式选择 **120 / 144 / 165** 时，程序会绕过原版的低功耗限档，按所选数字作为目标出帧，不会因为显示器刷新率较低而自动降档。
- 高帧模式会补偿渲染线程的等待间隔，实际帧率仍受 CPU、系统负载、电源计划和屏幕刷新率影响，**165 是目标值，不是硬保证**。
- 帧率设置是全局的，不区分主屏和副屏。若屏幕只有 90Hz，选 165 只会多消耗 CPU，视觉上不会超过 90Hz；更建议自动高刷或 60。

### 圆点光标与十六进制配色

- 自绘 32×32 抗锯齿圆形光标，中心热点为 `(16, 16)`；圆心与外圈边框可以分别设置颜色。默认圆心黑色 `000000`、边框白色 `FFFFFF`。
- 右键托盘图标 → `Cursor Style`（光标样式）→ `圆点光标` 即可启用；原来的几种光标样式仍然保留。
- 选择 `圆点颜色…` 会打开内置配色窗口：
  - 「中心颜色」和「外圈边框」各有一个输入框，输入 **6 位十六进制 RGB**，例如 `F89029`、`2563EB`、`FFFFFF`；`#` 可写可不写，小写会自动转成大写。
  - 输入有效色号后即时预览；点击「应用并预览」后生效，移动鼠标即可看到真实效果。格式无效时只提示错误，不会修改现有颜色。
  - 也支持「点击选色」调用 Windows 调色板，以及经典黑点、白点黑边、红点白边、蓝点白边四个快捷配色。
  - 如果 CatCursor 没在运行，颜色仍可先保存到注册表，下次启动生效。

### 单文件里的配色窗口

配色界面是用 C# WinForms 编写的 `.NET Framework 4.x` 小程序（[源码](src/CatCursorDotSettings.cs)）。编译后作为内嵌组件放进最终 `CatCursor.exe` 新增的 `.ccx` 节；点击 `圆点颜色…` 时，主程序将它临时释放到 `%TEMP%\CatCursorDotUI.exe` 再启动，所以分发时只需要一个 exe，不需要另外携带配色程序。

### 设置保存在哪里

配置仅写入当前用户的 `HKCU\Software\CatCursor`，不修改系统级设置：

| 值名 | 类型 | 默认值 | 作用 |
| --- | --- | --- | --- |
| `FpsCap` | DWORD | `0xA5`（165） | 帧率上限档位，可用 30 / 60 / 120 / 144 / 165 等 |
| `CursorStyle` | DWORD | `4` | `4` 表示自定义圆点光标 |
| `DotFill` | DWORD | `0x000000` | 圆心颜色，格式为 `0xRRGGBB` |
| `DotBorder` | DWORD | `0xFFFFFF` | 外圈边框颜色，格式为 `0xRRGGBB` |

`Start-CatCursor.cmd` 只在此 Windows 账户尚无已保存的光标样式时写入推荐默认值，之后不会覆盖你自己的设置。

### 开机自启与移动文件夹

默认不会开机自启。需要时在托盘菜单中打开 `Launch at Startup`，对应 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 下的 `CatCursor` 项，记录的是当前 exe 的完整路径。如果之后移动了文件夹，请先在旧位置关掉自启，再在新位置重新打开。

### 运行环境与已知限制

- Windows 64 位（x64）；无需安装，主要功能无需管理员权限。
- 内置配色窗口需要系统自带的 .NET Framework 4.x（Windows 10/11 通常已经自带）。
- 主程序基于第三方未签名二进制修改而来，没有代码签名证书；SmartScreen 提示属于预期现象。
- 这是全局帧率目标，不按显示器分别适配；高刷档会增加 CPU 占用、耗电和发热，风扇声明显或卡顿时请降到 120 / 60 或自动高刷。

## 仓库内容

```text
CatCursor-Portable/
├─ README.md                         本文件
├─ dist/
│  ├─ CatCursor.exe                  最终单文件主程序
│  └─ CatCursor-Portable.zip         可分享的便携压缩包
├─ portable/
│  ├─ README.txt                     随压缩包分发的使用说明
│  └─ Start-CatCursor.cmd            首次启动引导
├─ src/
│  ├─ catcursor_build_v2.py          最终补丁构建脚本（入口）
│  ├─ catcursor_build.py             底层 PE 补丁函数与早期高刷实验
│  ├─ CatCursorDotSettings.cs        配色窗口 C# WinForms 源码
│  ├─ CatCursorDotSettings.exe       编译后的配色组件，构建时嵌入 exe
│  ├─ build.ps1                      PowerShell 一键构建脚本
│  └─ requirements.txt               Python 依赖版本
└─ docs/
   ├─ RELEASE_NOTES.md               版本说明与验证记录
   └─ SHA256SUMS.txt                 文件校验值
```

## 从补丁源码构建

仓库里是**完整的补丁源码**，不是原版 CatCursor 的完整源码。最终 exe 由「原版未修改二进制 + 补丁脚本 + 配色组件」生成。原版二进制属于第三方软件，**没有放进本仓库**；仓库中的 `dist/CatCursor.exe` 是已经打好补丁的成品，可直接下载使用。

需要重新构建时：

1. 准备 Python 3.11 x64，安装依赖：`python -m pip install -r src/requirements.txt`
2. 自备与补丁匹配的原版 CatCursor 备份（962,560 字节），其 SHA-256 必须为：

   ```text
   56744b5a39e7a02139df306210be2e5ef97340b3a719c694d72728537500b0b5
   ```

   将它放到 `src/CatCursor.original.exe`（已被 `.gitignore` 忽略），构建时也可通过 `CATCURSOR_ORIGINAL` 环境变量或 `-Original` 参数指定其他位置。
3. 在 `src` 目录运行：

   ```powershell
   .\build.ps1
   ```

   默认输出 `src\build\CatCursor.exe`，也可以运行 `.\build.ps1 -Output D:\out\CatCursor.exe`。或直接运行 `python src\catcursor_build_v2.py src\build\CatCursor.exe`。

构建脚本会校验原版哈希和每一处待替换字节，任何不匹配都会中止，避免把补丁打到错误版本上。仓库附带的 `src/CatCursorDotSettings.exe`（SHA-256 `2c03471e32f477c8daa42bd2e96c0906fbe7096cefbbe56d5ca18a1c9bbc7dd5`）正是发布版内嵌的配色组件；用它构建可逐字节复现 `dist/CatCursor.exe`（SHA-256 `276b9c62a1db374f9376faa15f6c8c0edc5727ad6a355478211a6c8c8a0db031`）。也可以用 .NET Framework 4.x 的 `csc.exe` 从 `CatCursorDotSettings.cs` 重新编译；由于编译器生成的时间戳/MVID 不同，重新编译的组件哈希及最终 exe 哈希会不同，但功能相同。

补充：`catcursor_build.py` 直接运行时会生成早期仅含高刷新补丁的实验版，它**不是**发布版；`catcursor_build_v2.py` 才包含圆点光标、内置配色和菜单修复。

## 来源与许可

- 原版 CatCursor 是第三方软件，本项目与其原作者没有关联，也未获得官方背书。
- 原版版权和再分发许可未明确；本仓库公开的是用户授权的修改版及补丁源码，**没有附带开源许可证**，也不表示原版作者授权了任何用途。下载、分享或商用前请自行确认你有权使用相应二进制。
- 修改部分包括：刷新率校验范围与高刷档位、帧间隔等待补偿、显式高刷绕过低功耗限档、自定义圆点光标渲染与配色注册表读写、配色 WinForms 界面及其单文件内嵌机制，以及光标样式菜单的跳转修复。
- 本软件按现状提供，不附带任何明示或暗示担保；使用风险由使用者自行承担。
