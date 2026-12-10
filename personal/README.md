# 我的 LG Magic Remote 键位

这套配置使用 Magic4PC 1.0.1 的通信库。电视端转发确认键和滚轮事件，Windows Forms 客户端把它们转换为鼠标和键盘输入。

| LG 遥控器 | Windows 操作 |
| --- | --- |
| 移动遥控器 | 移动所选显示器上的光标 |
| 按下滚轮（确认） | 鼠标左键 |
| 上下转动滚轮 | 垂直滚动 |
| 红键 | 发送菜单键 `VK_APPS`，对应这套配置的 Typeless 听写快捷键 `unknown-93` |
| 绿键 | 回车 |
| 黄键 | 鼠标右键 |
| 蓝键 | Esc |
| 方向键 | 对应的 Windows 方向键 |
| 播放、暂停键（配备时） | 播放或暂停媒体 |

Typeless 需要在 Windows 上运行，并将听写快捷键设为菜单键。听写使用 Typeless 选定的电脑麦克风。电视端的齿轮可打开 Magic4PC 设置，选择电脑接入的 HDMI 口。

## 准备上游文件

从 [Magic4PC 1.0.1 发行页](https://github.com/Wouterdek/magic4pc/releases/tag/1.0.1) 下载 `win_install.zip` 和 `me.wouterdek.magic4pc_1.0.0_all.ipk`。以下命令从仓库根目录运行，假设这两个文件放在当前目录。

## 构建并启动 Windows 客户端

使用 Windows x64 和带 Windows Desktop 支持的 .NET 6 SDK。程序默认从解压目录读取上游 DLL。

```powershell
Expand-Archive -LiteralPath .\win_install.zip -DestinationPath .\personal\vendor
dotnet build .\personal\windows\Magic4PC.Remote.csproj -c Release
.\personal\windows\bin\Release\net6.0-windows\Magic4PC.Remote.exe
```

启动时会在局域网发现电视。要指定一台电视，可将它的 IPv4 地址作为唯一的命令行参数传给 `Magic4PC.Remote.exe`。如果已经解压过上游 DLL，可在构建时用 `-p:Upstream=路径` 指定包含 `magic4pc.dll` 的目录。

## 构建并安装电视端

使用 Python 3.10 或更高版本。`webos/repack.py` 将同目录下的 `confirm.js` 加入原版 IPK，生成此个人版本 `1.0.2`。脚本针对上述发行页提供的 `1.0.0` 电视包。

```powershell
python .\personal\webos\repack.py .\me.wouterdek.magic4pc_1.0.0_all.ipk .\personal\me.wouterdek.magic4pc_1.0.2_all.ipk
```

按照 [LG 开发者模式说明](https://webostv.developer.lge.com/develop/getting-started/developer-mode-app) 配对电视。如果你给设备取名为 `my-tv`，运行以下命令安装并启动。让电脑和电视连接到同一局域网，并在使用遥控器时保持电视端 Magic4PC 打开。

```powershell
ares-install --device my-tv .\personal\me.wouterdek.magic4pc_1.0.2_all.ipk
ares-launch --device my-tv me.wouterdek.magic4pc
```
