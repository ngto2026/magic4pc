# Magic4PC 个人键位版

用 LG Magic Remote 在电视上操作 Windows。电脑通过 HDMI 把桌面显示在电视上，电视上的 Magic4PC 通过局域网把遥控器动作传给电脑。我把最常用的左击和滚动都放在滚轮上，彩色键留给听写、回车、右击和退出。

## 我的遥控器键位

| 遥控器操作 | Windows 上的效果 |
| --- | --- |
| 移动遥控器 | 移动鼠标指针 |
| 按下滚轮中央的确认键 | 鼠标左键单击 |
| 向上或向下转动滚轮 | 鼠标滚轮向上或向下滚动 |
| 红键 | 发送菜单键，触发 Typeless 听写（需先绑定） |
| 绿键 | 回车（Enter） |
| 黄键 | 鼠标右键单击 |
| 蓝键 | Esc |
| 上、下、左、右方向键 | 对应的键盘方向键 |
| 播放键或暂停键（如有） | 切换媒体播放和暂停 |

**用红键听写**时，在 Windows 上打开 Typeless，把听写快捷键设为菜单键（`VK_APPS`，在我的 Typeless 里显示为 `unknown-93`）。点进文本框后就可以用红键听写，声音来自 Typeless 选定的电脑麦克风。

## 安装

### 1. 准备电脑和安装文件

把 Windows x64 电脑通过 HDMI 接到 LG webOS 电视，并让两台设备连入同一局域网。在电脑上准备 .NET 6 SDK（x64）、Python 3.10 或更高版本，以及用于配对和安装电视应用的 [LG webOS CLI](https://webostv.developer.lge.com/develop/tools/cli-installation)。

在本仓库页面选择 **Code → Download ZIP** 并解压，或用 Git 克隆本仓库。从上游下载 `win_install.zip` 和 `me.wouterdek.magic4pc_1.0.0_all.ipk`，把两个文件放到仓库根目录（与本 README 同级）。以下命令都在这个目录的 PowerShell 中运行。[上游 1.0.1 下载页](https://github.com/Wouterdek/magic4pc/releases/tag/1.0.1)

### 2. 构建 Windows 客户端

解压上游 Windows 包取得通信库，再编译带有个人键位的客户端。

```powershell
Expand-Archive -LiteralPath .\win_install.zip -DestinationPath .\personal\vendor
dotnet build .\personal\windows\Magic4PC.Remote.csproj -c Release
```

### 3. 配对电视并安装电视端

在电视应用商店安装 **Developer Mode**，登录 LG 开发者账号并开启 **Dev Mode Status**。电视重启后，重新打开 Developer Mode，开启 **Key Server**。[LG 官方配对图解](https://webostv.developer.lge.com/develop/getting-started/developer-mode-app)

在电脑运行 `ares-setup-device`，选择 `add`，设备名填 `my-tv`，IP 填电视上显示的地址，端口填 `9922`，用户名填 `prisoner`。运行下面第一条命令时，按提示输入电视上显示的配对码（Passphrase），然后生成并安装支持确认键和滚轮的电视包。

```powershell
ares-novacom --device my-tv --getkey
python .\personal\webos\repack.py .\me.wouterdek.magic4pc_1.0.0_all.ipk .\personal\me.wouterdek.magic4pc_1.0.2_all.ipk
ares-install --device my-tv .\personal\me.wouterdek.magic4pc_1.0.2_all.ipk
ares-launch --device my-tv me.wouterdek.magic4pc
```

### 4. 开始使用

在电视上的 Magic4PC 里点左上角齿轮，选择电脑接入的 HDMI 口，保持应用打开。在电脑上启动客户端，它会自动寻找电视。

```powershell
.\personal\windows\bin\Release\net6.0-windows\Magic4PC.Remote.exe
```

看到「已连接 LG 电视」后，晃动遥控器，把指针移到 Windows 的文件图标上，按一下滚轮中央就能选中它。如果光标出现在另一块屏幕上，在客户端的「遥控器要控制的显示器」中选中电视即可。[手动指定电视 IP 等选项](personal/README.md)

## 致谢

感谢 **Wouter De Keersmaecker（Wouterdek）** 开发并开源 Magic4PC，让 LG 遥控器可以直接当作电脑鼠标。我在原作的电视应用和 Windows 通信库基础上，补上了滚轮和确认键的转发，并按自己的习惯调整了键位。[原版 Magic4PC](https://github.com/Wouterdek/magic4pc) · [MIT 许可证](LICENSE)
