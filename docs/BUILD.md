# 从源码构建和测试 Lunar

想直接使用桌宠，请回到[安装说明](../README.md)。下面的步骤只供需要查看、修改或重新编译程序的人使用。

## 构建环境

使用 64 位 Windows 10 或 11、.NET Framework 4.8 或 4.8.1 和 PowerShell。脚本调用 Windows 中 .NET Framework 附带的 C# 编译器和 WPF 组件，没有需要下载的第三方包。构建时不需要管理员权限。务必先审阅来源不明的代码和脚本。

在仓库根目录打开 PowerShell，确认当前文件夹中有 `src` 和 `README.md` 后执行下列命令。

```powershell
.\src\build.ps1 -OutFile 'Lunar桌宠.exe'
```

生成的文件在 `src\Lunar桌宠.exe`。脚本先切换到自己的目录，所以相对输出路径以 `src` 为准。为避免覆盖正在使用的文件，请在独立的源码目录中构建。程序嵌入了图集、图标和设置界面。自建的程序没有数字签名。

如果提示找不到 `csc.exe`，请检查是否使用 64 位 Windows、.NET Framework 4.8 或更高的 4.x 版本，以及对应的 WPF 组件。如果设备的执行策略禁止运行脚本，请遵守设备管理要求，向管理员申请获准的构建环境。

## 运行回归测试

需要带图形桌面的普通用户会话。测试会短暂显示透明窗口，建议在桌面空闲时运行，运行时别主动切换前台窗口。测试程序使用单独的配置目录和临时快捷方式，在程序内模拟按键和权限交接。它不会申请管理员权限、修改 Windows 启动目录或启动游戏。

```powershell
.\src\build.ps1 -TestBuild -OutFile 'Check.exe'
$here = (Resolve-Path -LiteralPath '.\src').Path
foreach ($mode in @('pinned', 'unpinned')) {
    $p = Start-Process -FilePath (Join-Path $here 'Check.exe') -WorkingDirectory $here -ArgumentList "test-$mode", $mode -WindowStyle Hidden -Wait -PassThru
    Get-Content -LiteralPath (Join-Path $here "test-$mode\checks.log") -Encoding UTF8 -Tail 8
    if ($p.ExitCode -ne 0) { throw "Failed: $mode" }
}
```

两份日志最后一行都应以 `PASS` 开头。日志和设置界面预览会保存在 `src/test-pinned/`、`src/test-unpinned/` 等测试目录中。测试覆盖键帽状态、方向与睡眠动画、星轨、启动快捷方式、置顶、窗口交接和旧版偏好迁移。实际游戏兼容性、Windows 安全拦截和真实登录启动需要在相应环境单独验证。

## 代码导航

| 想了解什么 | 到哪里看 |
| --- | --- |
| 程序入口、托盘、主循环、窗口消息 | `Program.cs`、`Native.cs`、`Menu.cs` |
| 已选键接收、输入状态、预设和本地存储 | `KeyInput.cs`、`Pet.config.cs` |
| 眨眼、轻微转头、呼吸、星轨及绘制 | `Motion.cs`、`Expression.cs`、`Orbit.cs`、`Paint.cs` |
| 设置界面、选键和颜色 | `Panel.xaml`、`Panel.cs`、`Colors.cs`、`ColorPage.cs` |
| 游戏模式和登录启动 | `GameMode.cs`、`GamePage.cs`、`StartupLink.cs`、`app.manifest` |
| 编译命令和检查项目 | `build.ps1`、`Tests.cs` |

## 修改和发布

- 欢迎提交可复现的问题或小范围改动。涉及全局按键显示时，请保留用户关闭输入接收的能力，避免引入按键历史、敏感日志或模拟按键。提交前请检查截图和文件中是否含有私人信息。
- 更换角色时，图集应保持 1536 × 2288 像素，分为 8 列、11 行，每格 192 × 208 像素。脸部特征、星轨位置和各行动作布局与原图有关，还要调整相应代码。使用原素材时请参阅[素材使用说明](../ASSETS.md)。
- 发布时同步更新程序集版本、使用说明、标签和校验值。请勿把测试程序、个人偏好、证书、测试日志一起提交。GitHub 的网页上传需要手动核对待上传文件。
- 发布包内保留 MIT 许可和素材条款。若对 EXE 签名，应在签名完成后再打包并计算 SHA-256。不同时间重新编译生成的文件可能具有不同的校验值。
