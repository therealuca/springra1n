using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyTitle(Program.AppName)]
[assembly: AssemblyProduct(Program.AppName)]
[assembly: AssemblyDescription("Restart SpringBoard over USB from Windows.")]

internal static class Program
{
    internal const string AppName = "springra1n";

    [STAThread]
    private static int Main()
    {
        int? helper = RespringSession.ReplyToPasswordPrompt();
        if (helper.HasValue)
            return helper.Value;

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainWindow());
        return 0;
    }
}

internal sealed class MainWindow : Form
{
    private const int BaseHeight = 461;
    private const int SettingsHeight = 142;
    private const int SettingChange = 0x001A;
    private const int ThemeChanged = 0x031A;

    private readonly ComboBox devices;
    private readonly Button refresh;
    private readonly Button respring;
    private readonly Button settingsToggle;
    private readonly RadioButton palera1n;
    private readonly RadioButton openSsh;
    private readonly Panel settings;
    private readonly TextBox username;
    private readonly TextBox password;
    private readonly NumericUpDown port;
    private readonly Label deviceStatus;
    private readonly Label activity;
    private readonly System.Windows.Forms.Timer polling;
    private IList<UsbDevice> current = new UsbDevice[0];
    private CancellationTokenSource operation;
    private AppTheme theme;
    private bool scanning;
    private bool closing;

    internal MainWindow()
    {
        Text = Program.AppName;
        Font = new Font("Segoe UI", 10);
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(480, BaseHeight);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;

        AddLogo();
        var header = new FlowLayoutPanel
        {
            Location = new Point(106, 24), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.TopDown, WrapContents = false
        };
        Controls.Add(header);
        HeaderText(header, Program.AppName, TextTone.Normal, 25, FontStyle.Bold);
        HeaderText(header, "Restart SpringBoard over USB", TextTone.Muted, 10, FontStyle.Regular);

        var deviceCard = new Surface { Bounds = new Rectangle(32, 115, 416, 108) };
        Controls.Add(deviceCard);
        Caption(deviceCard, "Connected device", 16, 13, 240, 23, TextTone.Normal, 11, FontStyle.Bold);
        refresh = Action(deviceCard, "Refresh", 319, 10, 81, 28);
        devices = new DevicePicker
        {
            Bounds = new Rectangle(16, 41, 384, 30), DropDownStyle = ComboBoxStyle.DropDownList,
            DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 22, FlatStyle = FlatStyle.Flat, AccessibleName = "USB device"
        };
        devices.DrawItem += DrawDevice;
        devices.DropDown += (sender, args) => devices.Invalidate();
        devices.DropDownClosed += (sender, args) => devices.Invalidate();
        deviceCard.Controls.Add(devices);
        deviceStatus = Caption(deviceCard, "Checking USB…", 16, 76, 384, 26, TextTone.Muted, 9);

        Caption(this, "SSH server", 32, 236, 416, 20, TextTone.Muted, 9, FontStyle.Bold);
        var profiles = new Panel { Bounds = new Rectangle(32, 260, 416, 33), AccessibleName = "SSH server" };
        Controls.Add(profiles);
        palera1n = ServerOption(profiles, "palera1n  ·  44", 0);
        openSsh = ServerOption(profiles, "OpenSSH  ·  22", 212);

        respring = Action(this, "Respring device", 32, 306, 416, 51);
        respring.Font = new Font("Segoe UI", 12, FontStyle.Bold);
        activity = Caption(this, "", 32, 368, 416, 47, TextTone.Muted, 10);
        settingsToggle = Action(this, "SSH settings  +", 32, 416, 132, 31);
        settings = new Surface { Bounds = new Rectangle(32, 455, 416, 134), Visible = false };
        Controls.Add(settings);

        Caption(settings, "Username", 16, 12, 144, 22, TextTone.Muted, 9);
        Caption(settings, "Device port", 237, 12, 158, 22, TextTone.Muted, 9);
        username = new TextBox
        {
            BorderStyle = BorderStyle.None, MaxLength = 64, Text = "root", AccessibleName = "SSH username"
        };
        port = new NumericUpDown
        {
            BorderStyle = BorderStyle.None, Minimum = 1, Maximum = 65535, Value = 44,
            AccessibleName = "SSH device port"
        };
        Caption(settings, "Password", 16, 67, 210, 22, TextTone.Muted, 9);
        password = new TextBox
        {
            BorderStyle = BorderStyle.None, UseSystemPasswordChar = true,
            MaxLength = 1024, AccessibleName = "SSH password"
        };
        settings.Controls.Add(new RoundedField(username) { Bounds = new Rectangle(16, 34, 208, 30) });
        settings.Controls.Add(new RoundedField(port) { Bounds = new Rectangle(237, 34, 163, 30) });
        settings.Controls.Add(new RoundedField(password) { Bounds = new Rectangle(16, 89, 384, 30) });
        foreach (Control field in new Control[] { devices, username, port, password })
            field.HandleCreated += (sender, args) => ApplyFieldTheme((Control)sender);
        foreach (Control child in port.Controls)
            if (!(child is TextBox))
                child.Paint += PaintPortArrows;
        port.AccessibleDescription = "Port 44 for built-in palera1n SSH. Port 22 for most OpenSSH installations.";
        password.AccessibleDescription = "Leave blank to sign in with your OpenSSH key.";
        palera1n.CheckedChanged += (sender, args) => SelectPort(palera1n, 44);
        openSsh.CheckedChanged += (sender, args) => SelectPort(openSsh, 22);
        port.ValueChanged += (sender, args) => UpdateServerOptions();
        ApplyTheme(AppTheme.WindowsUsesDarkApps());
        UpdateServerOptions();

        refresh.Click += async (sender, args) => await RefreshDevices(true);
        respring.Click += async (sender, args) =>
        {
            if (operation == null)
                await RestartSpringBoard();
            else
                operation.Cancel();
        };
        settingsToggle.Click += (sender, args) => ToggleSettings();
        username.TextChanged += (sender, args) => UpdateActions();
        devices.SelectedIndexChanged += (sender, args) => { UpdateDeviceStatus(); UpdateActions(); };
        polling = new System.Windows.Forms.Timer { Interval = 2500 };
        polling.Tick += async (sender, args) => { SyncWindowsTheme(); await RefreshDevices(); };
        Shown += async (sender, args) => { polling.Start(); await RefreshDevices(); };
        UpdateActions();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (theme != null)
            theme.ApplyWindowFrame(Handle);
    }

    protected override void WndProc(ref Message message)
    {
        base.WndProc(ref message);
        if (theme != null && !closing && (message.Msg == SettingChange || message.Msg == ThemeChanged))
            SyncWindowsTheme();
    }

    private void SyncWindowsTheme()
    {
        bool dark = AppTheme.WindowsUsesDarkApps();
        if (theme.IsDark != dark)
            ApplyTheme(dark);
    }

    private void ApplyTheme(bool dark)
    {
        theme = new AppTheme(dark);
        BackColor = theme.Background;
        ForeColor = theme.Text;
        StyleControls(this);
        PaintServerOption(palera1n);
        PaintServerOption(openSsh);
        if (IsHandleCreated)
            theme.ApplyWindowFrame(Handle);
        Invalidate(true);
    }

    private void StyleControls(Control parent)
    {
        foreach (Control control in parent.Controls)
        {
            var label = control as Label;
            var surface = control as Surface;
            var button = control as RoundedButton;
            var field = control as RoundedField;
            if (label != null && label.Tag is TextTone)
                label.ForeColor = theme.ColorFor((TextTone)label.Tag);
            else if (surface != null)
            {
                surface.BackColor = theme.Surface;
                surface.BorderColor = theme.Border;
            }
            else if (button != null)
            {
                bool primary = ReferenceEquals(button, respring);
                button.BackColor = primary ? theme.Primary : theme.Subtle;
                button.ForeColor = primary ? theme.OnPrimary : theme.Accent;
                button.DisabledFill = theme.Border;
                button.DisabledText = theme.Muted;
            }
            else if (field != null)
            {
                field.Theme = theme;
                field.BackColor = theme.Surface;
            }
            else if (control is ComboBox || control is TextBox || control is NumericUpDown)
            {
                control.BackColor = theme.Surface;
                control.ForeColor = theme.Text;
                var picker = control as DevicePicker;
                if (picker != null)
                    picker.Theme = theme;
                ApplyFieldTheme(control);
            }

            if (control.HasChildren)
                StyleControls(control);
        }
    }

    private void ApplyFieldTheme(Control field)
    {
        if (theme == null)
            return;
        theme.ApplyNativeField(field);
        if (field is NumericUpDown)
            foreach (Control child in field.Controls)
                theme.ApplyNativeField(child);
    }

    private void DrawDevice(object sender, DrawItemEventArgs e)
    {
        if (theme == null)
            return;
        bool selected = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
        using (var brush = new SolidBrush(selected ? theme.Subtle : theme.Surface))
            e.Graphics.FillRectangle(brush, e.Bounds);
        if (e.Index >= 0)
            TextRenderer.DrawText(e.Graphics, devices.GetItemText(devices.Items[e.Index]), e.Font,
                e.Bounds, devices.Enabled ? theme.Text : theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        e.DrawFocusRectangle();
    }

    private void PaintPortArrows(object sender, PaintEventArgs e)
    {
        if (theme == null)
            return;

        var field = (Control)sender;
        Rectangle bounds = field.ClientRectangle;
        int middle = bounds.Height / 2;
        using (var fill = new SolidBrush(theme.Subtle))
        using (var line = new Pen(theme.Border))
        {
            e.Graphics.FillRectangle(fill, bounds);
            e.Graphics.DrawLine(line, 0, middle, bounds.Right, middle);
        }
        Color ink = field.Enabled ? theme.Text : theme.Muted;
        DrawChevron(e.Graphics, new Point(bounds.Width / 2, middle / 2), ink, true);
        DrawChevron(e.Graphics, new Point(bounds.Width / 2, (middle + bounds.Height) / 2), ink, false);
    }

    private static void DrawChevron(Graphics graphics, Point center, Color color, bool up)
    {
        int y = up ? -2 : 2;
        using (var pen = new Pen(color, 1.2f))
            graphics.DrawLines(pen, new[] { new Point(center.X - 3, center.Y - y),
                new Point(center.X, center.Y + y), new Point(center.X + 3, center.Y - y) });
    }

    private void ToggleSettings()
    {
        bool open = !settings.Visible;
        int change = (int)Math.Round(SettingsHeight * (DeviceDpi / 96.0));
        ClientSize = new Size(ClientSize.Width, ClientSize.Height + (open ? change : -change));
        settings.Visible = open;
        settingsToggle.Text = open ? "SSH settings  −" : "SSH settings  +";
    }

    private void AddLogo()
    {
        Bitmap image;
        using (var stream = typeof(Program).Assembly.GetManifestResourceStream("Springra1n.Logo.png"))
        using (var artwork = Image.FromStream(stream))
            image = new Bitmap(artwork);

        Icon icon;
        using (var stream = typeof(Program).Assembly.GetManifestResourceStream("Springra1n.Windows.ico"))
            icon = new Icon(stream, SystemInformation.IconSize);
        Icon = icon;
        Controls.Add(new LogoPictureBox
        {
            Bounds = new Rectangle(29, 21, 68, 68), Image = image,
            AccessibleName = "springra1n logo", TabStop = false
        });
        Disposed += (sender, args) =>
        {
            image.Dispose();
            icon.Dispose();
        };
    }

    private void SelectPort(RadioButton option, int value)
    {
        if (option.Checked)
            port.Value = value;
        PaintServerOption(option);
    }

    private void PaintServerOption(RadioButton option)
    {
        ((RoundedRadio)option).Theme = theme;
        option.ForeColor = theme.Accent;
        option.BackColor = option.Checked ? theme.Subtle : theme.Surface;
        option.Invalidate();
    }

    private void UpdateServerOptions()
    {
        decimal selectedPort = port.Value;
        palera1n.Checked = selectedPort == 44;
        openSsh.Checked = selectedPort == 22;
    }

    private async Task RefreshDevices(bool forceInfo = false)
    {
        if (scanning || operation != null || closing)
            return;

        scanning = true;
        refresh.Enabled = false;
        try
        {
            IList<UsbDevice> found = await Task.Run(() => UsbMux.Devices());
            found = await Task.WhenAll(found.Select(device => ReadDeviceInfo(device, forceInfo)));
            if (IsDisposed || operation != null)
                return;

            bool recovering = Equals(deviceStatus.Tag, TextTone.Error);
            bool changed = SetDevices(found);
            UpdateDeviceStatus();
            if (changed || recovering || activity.Text.Length == 0)
                ShowActivity(found.Count == 0 ? "Connect and unlock your device. Tap Trust if prompted." : "", TextTone.Muted);
        }
        catch (Exception)
        {
            if (IsDisposed || operation != null)
                return;
            SetDevices(new UsbDevice[0]);
            deviceStatus.Text = "Apple USB service unavailable";
            SetTone(deviceStatus, TextTone.Error);
            ShowActivity("Open Apple Devices, then reconnect your iPhone or iPad.", TextTone.Error);
        }
        finally
        {
            scanning = false;
            if (!IsDisposed)
                UpdateActions();
        }
    }

    private Task<UsbDevice> ReadDeviceInfo(UsbDevice device, bool forceInfo)
    {
        UsbDevice previous = current.FirstOrDefault(item => item.Id == device.Id && item.Serial == device.Serial);
        if (!forceInfo && previous != null &&
            ((previous.Name != null && previous.ProductType != null) || DateTime.UtcNow - previous.InfoCheckedAt < TimeSpan.FromSeconds(15)))
            return Task.FromResult(previous);

        return Task.Run(() => { device.ReadInfo(previous); return device; });
    }

    private void UpdateDeviceStatus()
    {
        var selected = devices.SelectedItem as DeviceChoice;
        SetTone(deviceStatus, current.Count == 0 ? TextTone.Muted : TextTone.Accent);
        if (selected != null)
        {
            string model = DeviceModels.NameFor(selected.Device.ProductType);
            deviceStatus.Text = model == null ? "Connected over USB" : model + "  ·  USB";
        }
        else
            deviceStatus.Text = current.Count == 0 ? "Waiting for a USB device" : current.Count + " USB devices connected";
    }

    private bool SetDevices(IList<UsbDevice> found)
    {
        bool changed = !found.Select(device => Tuple.Create(device.Serial, device.Name, device.ProductType))
            .SequenceEqual(current.Select(device => Tuple.Create(device.Serial, device.Name, device.ProductType)));
        current = found;
        if (!changed)
            return false;

        var selected = devices.SelectedItem as DeviceChoice;
        devices.BeginUpdate();
        try
        {
            devices.Items.Clear();
            foreach (var device in current)
            {
                int index = devices.Items.Add(new DeviceChoice(device, found.Count > 1));
                if (selected != null && selected.Device.Serial == device.Serial)
                    devices.SelectedIndex = index;
            }
            if (current.Count == 1)
                devices.SelectedIndex = 0;
        }
        finally { devices.EndUpdate(); }
        return true;
    }

    private async Task RestartSpringBoard()
    {
        var selection = devices.SelectedItem as DeviceChoice;
        string user = username.Text.Trim();
        string secret = password.Text;
        if (selection == null || !ValidUser(user))
            return;

        operation = new CancellationTokenSource();
        UpdateActions();
        ShowActivity("Connecting to the device…", TextTone.Muted);
        try
        {
            await RespringSession.Run(selection.Device, (int)port.Value, user, secret, operation.Token);
            ShowActivity("SpringBoard restart requested. Check your device.", TextTone.Accent);
        }
        catch (OperationCanceledException)
        {
            ShowActivity("Cancelled. Check your device before retrying.", TextTone.Muted);
        }
        catch (Exception ex)
        {
            ShowActivity(ex.Message, TextTone.Error);
        }
        finally
        {
            operation.Dispose();
            operation = null;
            UpdateActions();
            if (closing)
                Close();
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        closing = true;
        if (operation != null)
        {
            operation.Cancel();
            e.Cancel = true;
        }
        else
            polling.Dispose();
        base.OnFormClosing(e);
    }

    private void UpdateActions()
    {
        bool busy = operation != null;
        respring.Text = busy ? "Cancel" : "Respring device";
        respring.Enabled = busy || (devices.SelectedItem is DeviceChoice && ValidUser(username.Text.Trim()));
        refresh.Enabled = !busy && !scanning;
        devices.Enabled = !busy && current.Count > 0;
        username.Enabled = !busy;
        password.Enabled = !busy;
        port.Enabled = !busy;
        palera1n.Enabled = !busy;
        openSsh.Enabled = !busy;
    }

    private static bool ValidUser(string value)
    {
        return Regex.IsMatch(value, @"\A[A-Za-z0-9_][A-Za-z0-9_.-]{0,63}\z");
    }

    private void ShowActivity(string description, TextTone tone)
    {
        activity.Text = description;
        SetTone(activity, tone);
    }

    private void SetTone(Label label, TextTone tone)
    {
        label.Tag = tone;
        label.ForeColor = theme.ColorFor(tone);
    }

    private static Label Caption(Control parent, string text, int x, int y, int width, int height,
        TextTone tone, float size, FontStyle style = FontStyle.Regular)
    {
        var label = new Label
        {
            Text = text, Bounds = new Rectangle(x, y, width, height), Tag = tone,
            BackColor = Color.Transparent, Font = new Font("Segoe UI", size, style), UseMnemonic = false
        };
        parent.Controls.Add(label);
        return label;
    }

    private static void HeaderText(FlowLayoutPanel header, string text, TextTone tone, float size, FontStyle style)
    {
        header.Controls.Add(new Label
        {
            Text = text, AutoSize = true, Margin = new Padding(0, 0, 0, 2), UseMnemonic = false,
            Tag = tone, Font = new Font("Segoe UI", size, style), BackColor = Color.Transparent
        });
    }

    private static Button Action(Control parent, string text, int x, int y, int width, int height)
    {
        var button = new RoundedButton
        {
            Text = text, Bounds = new Rectangle(x, y, width, height), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9, FontStyle.Bold), UseVisualStyleBackColor = false
        };
        parent.Controls.Add(button);
        return button;
    }

    private static RadioButton ServerOption(Control parent, string text, int x)
    {
        var option = new RoundedRadio
        {
            Appearance = Appearance.Button, Text = text, TextAlign = ContentAlignment.MiddleCenter,
            Bounds = new Rectangle(x, 0, 204, 33),
            FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false, Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9, FontStyle.Bold)
        };
        parent.Controls.Add(option);
        return option;
    }

    private static GraphicsPath Rounded(RectangleF rect, float radius)
    {
        float d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static void PaintBox(Control control, Graphics canvas, Color fill, Color border)
    {
        if (control.Width < 2 || control.Height < 2)
            return;

        canvas.Clear(control.Parent.BackColor);
        canvas.SmoothingMode = SmoothingMode.AntiAlias;
        var bounds = new RectangleF(0.5f, 0.5f, control.Width - 1, control.Height - 1);
        float radius = Math.Min(10 * control.DeviceDpi / 96f, Math.Min(bounds.Width, bounds.Height) / 2);
        using (var shape = Rounded(bounds, radius))
        using (var brush = new SolidBrush(fill))
        {
            canvas.FillPath(brush, shape);
            if (!border.IsEmpty)
                using (var pen = new Pen(border))
                    canvas.DrawPath(pen, shape);
        }
    }

    private sealed class DeviceChoice
    {
        internal readonly UsbDevice Device;
        private readonly bool showSuffix;

        internal DeviceChoice(UsbDevice device, bool showSuffix)
        {
            Device = device;
            this.showSuffix = showSuffix;
        }

        public override string ToString()
        {
            string name = Device.Name ?? DeviceModels.NameFor(Device.ProductType) ?? "iPhone or iPad";
            return showSuffix ? name + "  ·  " + Device.Serial.Substring(Math.Max(0, Device.Serial.Length - 8)) : name;
        }
    }

    private sealed class DevicePicker : ComboBox
    {
        internal AppTheme Theme { get; set; }

        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            const int paint = 0x000F;
            const int printClient = 0x0318;
            const int print = 0x0317;
            if (Theme == null || (message.Msg != paint && message.Msg != printClient && message.Msg != print))
                return;
            if (message.Msg != paint && message.WParam == IntPtr.Zero)
                return;

            using (var graphics = message.Msg == paint ? Graphics.FromHwnd(Handle) : Graphics.FromHdc(message.WParam))
            {
                int inset = Math.Max(8, 11 * DeviceDpi / 96);
                Color ink = Enabled ? Theme.Text : Theme.Muted;
                PaintBox(this, graphics, Theme.Surface, Enabled && (Focused || DroppedDown) ? Theme.Accent : Theme.Border);
                var textBounds = new Rectangle(inset, 0, Math.Max(0, Width - inset * 4), Height);
                TextRenderer.DrawText(graphics, Text, Font, textBounds, ink,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                DrawChevron(graphics, new Point(Width - inset * 2, Height / 2), ink, DroppedDown);
            }
        }

        protected override void OnDropDown(EventArgs e)
        {
            base.OnDropDown(e);
            BeginInvoke(new Action(RoundDropDown));
        }

        private void RoundDropDown()
        {
            if (IsDisposed || !DroppedDown)
                return;
            var info = new ComboInfo { Size = Marshal.SizeOf(typeof(ComboInfo)) };
            NativeRectangle bounds;
            if (!GetComboBoxInfo(Handle, ref info) || !GetWindowRect(info.ListWindow, out bounds))
                return;
            int diameter = 20 * DeviceDpi / 96;
            IntPtr region = CreateRoundRectRgn(0, 0, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top,
                diameter, diameter);
            if (region != IntPtr.Zero && SetWindowRgn(info.ListWindow, region, true) == 0)
                DeleteObject(region);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRectangle { internal int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct ComboInfo
        {
            internal int Size;
            internal NativeRectangle Item, Button;
            internal int ButtonState;
            internal IntPtr Combo, ItemWindow, ListWindow;
        }

        [DllImport("user32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetComboBoxInfo(IntPtr handle, ref ComboInfo info);

        [DllImport("user32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr handle, out NativeRectangle bounds);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern int SetWindowRgn(IntPtr handle, IntPtr region, [MarshalAs(UnmanagedType.Bool)] bool redraw);

        [DllImport("gdi32.dll", ExactSpelling = true)]
        private static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int width, int height);

        [DllImport("gdi32.dll", ExactSpelling = true)]
        private static extern bool DeleteObject(IntPtr region);
    }

    private sealed class RoundedField : Panel
    {
        private readonly Control input;
        internal AppTheme Theme { get; set; }

        internal RoundedField(Control input)
        {
            this.input = input;
            DoubleBuffered = true;
            Controls.Add(input);
            input.Enter += (sender, args) => Invalidate();
            input.Leave += (sender, args) => Invalidate();
            input.EnabledChanged += (sender, args) => Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (input == null)
                return;
            int inset = 10 * DeviceDpi / 96;
            input.SetBounds(inset, (Height - input.Height) / 2, Math.Max(0, Width - inset * 2), input.Height);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            input.Focus();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (Theme == null)
            {
                base.OnPaintBackground(e);
                return;
            }
            PaintBox(this, e.Graphics, Theme.Surface, input.ContainsFocus ? Theme.Accent : Theme.Border);
        }
    }

    private sealed class RoundedRadio : RadioButton
    {
        internal AppTheme Theme { get; set; }
        private bool hover;

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Theme == null)
            {
                base.OnPaint(e);
                return;
            }
            Color fill = Checked || (hover && Enabled) ? Theme.Subtle : Theme.Surface;
            Color ink = Enabled ? Theme.Accent : Theme.Muted;
            Color border = Enabled && (Checked || (Focused && ShowFocusCues)) ? Theme.Accent : Theme.Border;
            PaintBox(this, e.Graphics, fill, border);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    private sealed class Surface : Panel
    {
        internal Color BorderColor { get; set; }

        internal Surface()
        {
            DoubleBuffered = true;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent.BackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var shape = Rounded(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 14 * DeviceDpi / 96f))
            using (var line = new Pen(BorderColor))
            using (var fill = new SolidBrush(BackColor))
            {
                e.Graphics.FillPath(fill, shape);
                e.Graphics.DrawPath(line, shape);
            }
        }
    }

    private sealed class LogoPictureBox : PictureBox
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Image == null)
                return;
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            using (var attributes = new System.Drawing.Imaging.ImageAttributes())
            {
                attributes.SetWrapMode(WrapMode.TileFlipXY);
                e.Graphics.DrawImage(Image, ClientRectangle, 0, 0, Image.Width, Image.Height,
                    GraphicsUnit.Pixel, attributes);
            }
        }
    }

    private sealed class RoundedButton : Button
    {
        internal Color DisabledFill { get; set; }
        internal Color DisabledText { get; set; }
        private bool hover;

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Color fill = !Enabled ? DisabledFill : hover ? ControlPaint.Light(BackColor, 0.15f) : BackColor;
            PaintBox(this, e.Graphics, fill, Color.Empty);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Enabled ? ForeColor : DisabledText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -5, -5), ForeColor, fill);
        }
    }

}
