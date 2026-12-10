using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Magic4PC;
using WindowsInput = PInvoke.User32;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        using var instance = new Mutex(true, @"Local\Magic4PC.Remote", out bool firstInstance);
        if (!firstInstance)
            return;

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string? address = args.Length == 1 && IPAddress.TryParse(args[0], out var parsed)
            && parsed.AddressFamily == AddressFamily.InterNetwork ? parsed.ToString() : null;
        Application.Run(new RemoteWindow(address));
    }
}

internal sealed class RemoteWindow : Form
{
    private const int OkButton = 13;
    private const int RedButton = 403;
    private const int GreenButton = 404;
    private const int YellowButton = 405;
    private const int ScrollUp = 0x10001;
    private const int ScrollDown = 0x10002;
    private const int WheelDelta = 120;

    private readonly CancellationTokenSource lifetime = new();
    private readonly Label status = new() { AutoSize = true, Text = "正在连接 LG 电视…" };
    private readonly Label activity = new() { AutoSize = true };
    private readonly Label wheelActivity = new() { AutoSize = true };
    private readonly ComboBox displays = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 255 };
    private readonly HashSet<int> heldControls = new();
    private string? address;
    private string? tvMac;
    private Point? lastRemotePosition;
    private bool movementVerified;
    private bool okClickReceived;
    private bool typelessShortcutSent;
    private bool enterSent;
    private bool rightClickReceived;
    private bool scrollUpReceived;
    private bool scrollDownReceived;

    public RemoteWindow(string? address)
    {
        this.address = address;
        Text = "Magic4PC Remote";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(440, 205);
        MinimumSize = new Size(420, 235);
        var layout = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, AutoScroll = true, Padding = new Padding(18)
        };
        status.Font = new Font(SystemFonts.MessageBoxFont!.FontFamily, 13, FontStyle.Bold);
        status.Margin = new Padding(3, 3, 3, 12);
        layout.Controls.Add(status);
        layout.Controls.Add(new Label { AutoSize = true, Text = "遥控器要控制的显示器" });
        foreach (var screen in Screen.AllScreens)
        {
            var item = new DisplayChoice(screen);
            displays.Items.Add(item);
            if (screen.Primary)
                displays.SelectedItem = item;
        }
        layout.Controls.Add(displays);
        displays.SelectedIndexChanged += (_, _) => lastRemotePosition = null;
        layout.Controls.Add(new Label
        {
            AutoSize = true, Text = "滚轮按下左击，上下转动滚动。红键听写，绿键回车，黄键右击。",
            Margin = new Padding(3, 11, 3, 4)
        });
        layout.Controls.Add(activity);
        layout.Controls.Add(wheelActivity);
        Controls.Add(layout);
        Shown += async (_, _) => await ConnectAndStreamAsync(lifetime.Token);
        FormClosing += (_, _) =>
        {
            lifetime.Cancel();
            ReleaseControls();
        };
    }

    private async Task ConnectAndStreamAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    using var client = await ConnectAsync(cancellationToken);
                    status.Text = $"已连接 LG 电视（{client.DeviceInfo.IPAddress}）";
                    await foreach (var update in client.StreamRemoteUpdates(cancellationToken))
                        ApplyUpdate(update);
                }
                catch (Exception error) when (IsDisconnected(error))
                {
                    if (!cancellationToken.IsCancellationRequested)
                        status.Text = "等待电视上的 Magic4PC，正在重连…";
                }
                finally
                {
                    ReleaseControls();
                }

                await Task.Delay(800, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
    }

    private async Task<MagicClient> ConnectAsync(CancellationToken cancellationToken)
    {
        if (address is not null)
        {
            using var directTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            directTimeout.CancelAfter(TimeSpan.FromSeconds(2));
            try
            {
                return await SubscribeAsync(new DeviceInfo
                {
                    IPAddress = address, Port = MagicClient.DefaultSubscriptionPort
                }, directTimeout.Token);
            }
            catch (Exception error) when (!cancellationToken.IsCancellationRequested && IsDisconnected(error)) { }
        }

        using var discoveryTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        discoveryTimeout.CancelAfter(TimeSpan.FromSeconds(4));
        await foreach (var device in MagicClient.FindAvailableDevices(_ => { }, discoveryTimeout.Token))
        {
            if (tvMac is not null && !string.Equals(tvMac, device.Mac, StringComparison.OrdinalIgnoreCase))
                continue;

            var client = await SubscribeAsync(device, discoveryTimeout.Token);
            tvMac = device.Mac;
            address = device.IPAddress;
            return client;
        }

        throw new ConnectionLostException();
    }

    private static Task<MagicClient> SubscribeAsync(DeviceInfo device, CancellationToken cancellationToken) =>
        MagicClient.Connect(device, 33, new[] { MagicClient.SensorDataField.Coordinate }, cancellationToken);

    private static bool IsDisconnected(Exception error) => error.GetBaseException() is
        OperationCanceledException or ObjectDisposedException or SocketException or ConnectionLostException;

    private void ApplyUpdate(IRemoteUpdate update)
    {
        if (update is RemoteTransformUpdate transform)
        {
            var screen = (displays.SelectedItem as DisplayChoice)?.Screen ?? Screen.PrimaryScreen;
            if (screen is null)
                return;

            var bounds = screen.Bounds;
            var target = new Point(
                bounds.Left + (int)(Math.Clamp(transform.coordinate.x / 1920f, 0f, 1f) * (bounds.Width - 1)),
                bounds.Top + (int)(Math.Clamp(transform.coordinate.y / 1080f, 0f, 1f) * (bounds.Height - 1)));
            if (target == lastRemotePosition)
                return;
            lastRemotePosition = target;
            var previous = Cursor.Position;
            if (previous != target)
                Cursor.Position = target;
            if (!movementVerified && previous != target && Cursor.Position == target)
            {
                movementVerified = true;
                ShowActivity();
            }
        }
        else if (update is RemoteInputUpdate input)
        {
            if (input.keyCode is ScrollUp or ScrollDown)
            {
                if (input.isDown)
                    ScrollWindows(input.keyCode == ScrollUp);
            }
            else if (SetControl(input.keyCode, input.isDown) && !input.isDown)
            {
                if (input.keyCode == OkButton)
                    okClickReceived = true;
                if (input.keyCode == RedButton)
                    typelessShortcutSent = true;
                if (input.keyCode == GreenButton)
                    enterSent = true;
                if (input.keyCode == YellowButton)
                    rightClickReceived = true;
                ShowActivity();
            }
        }
    }

    private void ScrollWindows(bool up)
    {
        var wheel = new WindowsInput.INPUT { type = WindowsInput.InputType.INPUT_MOUSE };
        wheel.Inputs.mi.dwFlags = WindowsInput.MOUSEEVENTF.MOUSEEVENTF_WHEEL;
        wheel.Inputs.mi.mouseData = unchecked((uint)(up ? WheelDelta : -WheelDelta));
        if (WindowsInput.SendInput(1, new[] { wheel }, Marshal.SizeOf<WindowsInput.INPUT>()) != 1)
            return;

        scrollUpReceived |= up;
        scrollDownReceived |= !up;
        wheelActivity.Text = (scrollUpReceived, scrollDownReceived) switch
        {
            (true, true) => "Windows 已收到滚轮向上和向下",
            (true, false) => "Windows 已收到滚轮向上",
            _ => "Windows 已收到滚轮向下"
        };
    }

    private void ShowActivity()
    {
        var verified = new List<string>();
        if (movementVerified) verified.Add("光标已响应");
        if (okClickReceived) verified.Add("收到确认键左击");
        if (typelessShortcutSent) verified.Add("已发送 Typeless 快捷键");
        if (enterSent) verified.Add("已发送绿键回车");
        if (rightClickReceived) verified.Add("收到黄键右击");
        activity.Text = string.Join(" · ", verified);
    }

    private bool SetControl(int code, bool down)
    {
        if (down ? !heldControls.Add(code) : !heldControls.Remove(code))
            return false;

        if (code is OkButton or YellowButton)
        {
            bool left = code == OkButton;
            var mouseCommand = (left, down) switch
            {
                (true, true) => WindowsInput.mouse_eventFlags.MOUSEEVENTF_LEFTDOWN,
                (true, false) => WindowsInput.mouse_eventFlags.MOUSEEVENTF_LEFTUP,
                (false, true) => WindowsInput.mouse_eventFlags.MOUSEEVENTF_RIGHTDOWN,
                _ => WindowsInput.mouse_eventFlags.MOUSEEVENTF_RIGHTUP
            };
            WindowsInput.mouse_event(mouseCommand, 0, 0, 0, IntPtr.Zero);
            return true;
        }

        WindowsInput.VirtualKey? key = code switch
        {
            RedButton => WindowsInput.VirtualKey.VK_APPS,
            GreenButton => WindowsInput.VirtualKey.VK_RETURN,
            406 => WindowsInput.VirtualKey.VK_ESCAPE,
            37 => WindowsInput.VirtualKey.VK_LEFT,
            38 => WindowsInput.VirtualKey.VK_UP,
            39 => WindowsInput.VirtualKey.VK_RIGHT,
            40 => WindowsInput.VirtualKey.VK_DOWN,
            19 or 415 => WindowsInput.VirtualKey.VK_MEDIA_PLAY_PAUSE,
            _ => null
        };
        if (key is null)
            return false;

        var input = new WindowsInput.INPUT { type = WindowsInput.InputType.INPUT_KEYBOARD };
        input.Inputs.ki.wVk = key.Value;
        input.Inputs.ki.dwFlags = down ? 0 : WindowsInput.KEYEVENTF.KEYEVENTF_KEYUP;
        if (code == RedButton)
        {
            // The local Typeless Dictate binding is Windows key code 93 (the extended Menu key).
            input.Inputs.ki.wScan = (WindowsInput.ScanCode)0x5D;
            input.Inputs.ki.dwFlags |= WindowsInput.KEYEVENTF.KEYEVENTF_EXTENDED_KEY;
        }
        return WindowsInput.SendInput(1, new[] { input }, Marshal.SizeOf<WindowsInput.INPUT>()) == 1;
    }

    private void ReleaseControls()
    {
        foreach (var code in heldControls.ToArray())
            SetControl(code, false);
    }

    private sealed record DisplayChoice(Screen Screen)
    {
        public override string ToString() => $"{Screen.DeviceName}  {Screen.Bounds.Width} × {Screen.Bounds.Height}";
    }
}
