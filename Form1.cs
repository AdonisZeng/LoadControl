using LoadControl.Core.Device;
using LoadControl.Core.Modbus;
using LoadControl.Core.Settings;
using LoadControl.Core.Updates;

namespace LoadControl;

/// <summary>
/// 开启双缓冲的 ListView。报文面板会持续追加行，默认绘制方式在滚动时整块闪白。
/// </summary>
internal sealed class BufferedListView : ListView
{
    public BufferedListView()
    {
        DoubleBuffered = true;
    }
}

/// <summary>
/// CSM 智能电流源上位机主界面：键盘方向键代替旋钮调节输出电流。
/// </summary>
public partial class Form1 : Form
{
    private const int RampTickMs = 50;

    // 实时电流只用于界面显示，1s 一次的刷新已足够，过密会让报文面板持续滚动且毫无收益
    private const int PollTickMs = 1000;
    private const int HoldDelayMs = 500;
    private const int FastRepeatMs = 100;
    private const int TraceMaxLines = 400;
    private const string DefaultUpdateText = "检查更新";

    private readonly DeviceSession _session = new();
    private readonly CurrentSourceProfile _profile = new();
    private readonly SetpointController _ramp;
    private readonly AppSettings _settings;

    /// <summary>用户设定的目标电流（mA）。设备只能按刻度取整下发，界面保留原始 mA 目标。</summary>
    private int _targetMilliAmp;

    private readonly System.Windows.Forms.Timer _rampTimer = new() { Interval = RampTickMs };
    private readonly System.Windows.Forms.Timer _pollTimer = new() { Interval = PollTickMs };
    private readonly System.Windows.Forms.Timer _holdTimer = new() { Interval = HoldDelayMs };
    private readonly System.Windows.Forms.Timer _fastTimer = new() { Interval = FastRepeatMs };

    private Keys _heldKey = Keys.None;
    private bool _heldCtrl;
    private bool _suppressUiEvents;
    private bool _rampBusy;
    private bool _rampFaulted;
    private bool _pollBusy;
    private bool _pollErrorLogged;

    /// <summary>进行中的更新检查或下载，窗体关闭时用于取消后台请求。</summary>
    private CancellationTokenSource? _updateCancellation;
    private bool _updateBusy;

    /// <summary>
    /// 创建主窗体并加载本地配置。
    /// </summary>
    public Form1()
    {
        InitializeComponent();
        Icon = LoadAppIcon();

        _settings = AppSettings.Load(SettingsPath);
        _ramp = new SetpointController(_profile);

        AppLog.Info("加载配置：模式=" + (_settings.UseSimulator ? "模拟器" : "串口")
                    + "，端口=" + _settings.PortName
                    + "，波特率=" + _settings.BaudRate
                    + "，从站=" + _settings.SlaveAddress
                    + "，通道=" + _settings.Channel);

        ApplySettingsToUi();
        int portCount = RefreshPortList();

        _rampTimer.Tick += OnRampTick;
        _pollTimer.Tick += OnPollTick;
        _holdTimer.Tick += OnHoldTimerTick;
        _fastTimer.Tick += OnFastRepeatTick;

        this.KeyDown += OnFormKeyDown;
        this.KeyUp += OnFormKeyUp;

        this.nudTarget.ValueChanged += OnTargetValueChanged;
        this.nudCtrlStep.ValueChanged += OnCtrlStepChanged;
        this.nudKeyStep.ValueChanged += OnKeyStepChanged;
        this.nudRamp.ValueChanged += OnRampRateChanged;
        this.nudFullScale.ValueChanged += OnFullScaleChanged;
        this.cmbMode.SelectedIndexChanged += OnLinkModeChanged;
        this.cmbChannel.SelectedIndexChanged += OnChannelChanged;
        this.btnConnect.Click += OnConnectClicked;
        this.btnDisconnect.Click += OnDisconnectClicked;
        this.btnZero.Click += OnZeroClicked;
        this.btnFullScale.Click += OnFullScaleClicked;
        this.btnApplyNow.Click += OnApplyNowClicked;
        this.cmbPort.DropDown += OnPortDropDown;
        this.btnClearTrace.Click += OnClearTraceClicked;

        this.FormClosing += OnFormClosing;

        // 状态栏的更新入口：启动后静默检查一次，用户也可随时点击重新检查
        this.lblUpdate.Click += OnCheckUpdateClicked;
        this.lblUpdate.ToolTipText = "当前版本 v" + FormatVersion(GetCurrentVersion());
        this.Shown += OnFormShown;

        // 报文日志由后台通讯线程触发，处理函数内部负责编组回界面线程
        _session.Traced += OnModbusTraced;

        // 事件绑定完成后再同步一次链路可用状态，否则配置里存的是模拟器模式时串口控件仍可编辑
        OnLinkModeChanged(this, EventArgs.Empty);

        UpdateScaleInfo();
        UpdateTargetLabels();

        if (_settings.UseSimulator)
        {
            SetStatus("当前为模拟器模式。启动 LoadControl.Simulator 后点击连接。");
        }
        else if (portCount == 0)
        {
            SetStatus("未检测到可用串口。插好 USB-RS485 后展开“串口”下拉框重新扫描，或切换到模拟器联调。");
        }
        else
        {
            SetStatus("已检测到 " + portCount + " 个串口。选择后点击连接，或切换到模拟器联调。");
        }
    }

    /// <summary>
    /// 从程序集资源加载应用图标。
    /// </summary>
    /// <remarks>
    /// csproj 的 ApplicationIcon 只作用于 exe 的资源节，WinForms 窗体默认不会继承，
    /// 不显式赋值时标题栏与任务栏仍是系统默认图标。
    //
    /// 先把清单流转存到 MemoryStream 再交给 Icon，且该流不主动释放：
    /// Icon 绘制时可能仍按需读取底层数据，提前释放会得到空白图标，
    /// 交由 GC 随图标对象一起回收。
    /// </remarks>
    private static Icon LoadAppIcon()
    {
        Stream? resource = typeof(Form1).Assembly.GetManifestResourceStream("LoadControl.ico");
        if (resource is null)
        {
            // 资源缺失只影响观感，退回系统默认图标即可，不阻断启动
            return (Icon)SystemIcons.Application.Clone();
        }

        using (resource)
        {
            MemoryStream buffer = new();
            resource.CopyTo(buffer);
            buffer.Position = 0;
            return new Icon(buffer);
        }
    }

    /// <summary>
    /// 本地配置文件路径。
    /// </summary>
    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "LoadControl",
        "settings.json");

    /// <summary>
    /// 把本地配置回填到界面。
    /// </summary>
    private void ApplySettingsToUi()
    {
        _suppressUiEvents = true;

        cmbMode.SelectedIndex = _settings.UseSimulator ? 1 : 0;
        int baudIndex = cmbBaud.Items.IndexOf(_settings.BaudRate.ToString());
        cmbBaud.SelectedIndex = baudIndex >= 0 ? baudIndex : 1;
        nudAddress.Value = Math.Clamp(_settings.SlaveAddress, 1, 128);
        cmbChannel.SelectedIndex = _settings.Channel == 2 ? 1 : 0;
        nudCtrlStep.Value = Math.Clamp(_settings.CtrlStep, 1, 250);
        nudKeyStep.Value = Math.Clamp(_settings.KeyStepMilliAmp, 1, 1000);
        nudRamp.Value = Math.Clamp((int)Math.Round(_settings.RampMilliAmpPerSecond), 1, 5000);
        nudFullScale.Value = Math.Clamp((int)Math.Round(_settings.FullScaleMilliAmp), 10, 10000);
        chkVerify.Checked = _settings.VerifyAfterWrite;

        _profile.ModelName = _settings.ModelName;
        _profile.FullScaleMilliAmp = _settings.FullScaleMilliAmp;
        _ramp.RampMilliAmpPerSecond = _settings.RampMilliAmpPerSecond;

        nudTarget.Maximum = MaxTargetMilliAmp;
        nudTarget.Increment = Math.Max(1, _settings.KeyStepMilliAmp);

        _suppressUiEvents = false;
    }

    /// <summary>
    /// 保存当前界面上的配置。
    /// </summary>
    private void SaveSettings()
    {
        // 只在选中真实端口时覆盖，避免设备拔掉后把上次使用的端口号也清空
        string portName = ResolveSelectedPortName();
        if (portName.Length > 0)
        {
            _settings.PortName = portName;
        }

        _settings.BaudRate = int.TryParse(cmbBaud.Text, out int baud) ? baud : 19200;
        _settings.SlaveAddress = (int)nudAddress.Value;
        _settings.UseSimulator = cmbMode.SelectedIndex == 1;
        _settings.Channel = cmbChannel.SelectedIndex + 1;
        _settings.CtrlStep = (int)nudCtrlStep.Value;
        _settings.KeyStepMilliAmp = (int)nudKeyStep.Value;
        _settings.RampMilliAmpPerSecond = (double)nudRamp.Value;
        _settings.FullScaleMilliAmp = (double)nudFullScale.Value;
        _settings.VerifyAfterWrite = chkVerify.Checked;
        _settings.Save(SettingsPath);
    }

    /// <summary>
    /// 重新扫描系统串口并刷新下拉框，条目形如 "COM5 (CH340)"。
    /// 优先保持当前选择，其次回落到上次保存的端口。
    /// </summary>
    /// <returns>本次检测到的串口数量。</returns>
    private int RefreshPortList()
    {
        string preferred = ResolveSelectedPortName();
        if (preferred.Length == 0)
        {
            preferred = _settings.PortName;
        }

        IReadOnlyList<SerialPortEntry> entries = SerialPortEnumerator.Enumerate();

        _suppressUiEvents = true;
        cmbPort.BeginUpdate();
        cmbPort.Items.Clear();
        foreach (SerialPortEntry entry in entries)
        {
            cmbPort.Items.Add(entry);
        }

        // 历史端口不在本次结果中时保持空选：显示一个打不开的 COM 号比什么都不显示更误导人
        cmbPort.SelectedItem = entries.FirstOrDefault(
            e => string.Equals(e.PortName, preferred, StringComparison.OrdinalIgnoreCase));
        cmbPort.EndUpdate();
        _suppressUiEvents = false;

        AppLog.Info("检测到 " + entries.Count + " 个串口"
                    + (entries.Count > 0 ? "：" + string.Join("，", entries) : "。"));

        return entries.Count;
    }

    /// <summary>
    /// 展开下拉时重新扫描系统串口，插上 USB 转串口后无需重启程序。
    /// </summary>
    private void OnPortDropDown(object? sender, EventArgs e)
    {
        int count = RefreshPortList();
        if (count == 0 && !_session.IsConnected)
        {
            AppLog.Warn("展开串口下拉框时未检测到任何可用串口。");
            SetStatus("未检测到可用串口，请确认 USB-RS485 已插入后重新展开下拉框。", true);
        }
    }

    /// <summary>
    /// 取当前选中的端口名；下拉框为只读样式，未选中即视为无端口。
    /// </summary>
    private string ResolveSelectedPortName()
    {
        return cmbPort.SelectedItem is SerialPortEntry entry ? entry.PortName : string.Empty;
    }

    /// <summary>
    /// 方向键统一由窗体接管，实现 ±按键步进、Ctrl ±N 档以及长按连发。
    /// </summary>
    private void OnFormKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Up && e.KeyCode != Keys.Down)
        {
            return;
        }

        // 接管方向键，避免 NumericUpDown 自身再处理一遍造成双倍变化
        e.Handled = true;
        e.SuppressKeyPress = true;

        if (_heldKey == e.KeyCode)
        {
            // 系统自动重复产生的 KeyDown 一律忽略，节奏完全交给自管理定时器
            return;
        }

        _heldKey = e.KeyCode;
        _heldCtrl = e.Control;

        ApplyStep(e.KeyCode == Keys.Up ? 1 : -1, _heldCtrl);
        _holdTimer.Start();
    }

    /// <summary>
    /// 松开方向键时停止连发。
    /// </summary>
    private void OnFormKeyUp(object? sender, KeyEventArgs e)
    {
        if (_heldKey != e.KeyCode)
        {
            return;
        }

        _heldKey = Keys.None;
        _holdTimer.Stop();
        _fastTimer.Stop();
    }

    /// <summary>
    /// 长按达到延时后进入快速连发。
    /// </summary>
    private void OnHoldTimerTick(object? sender, EventArgs e)
    {
        _holdTimer.Stop();
        _fastTimer.Start();
    }

    /// <summary>
    /// 快速连发计数。
    /// </summary>
    private void OnFastRepeatTick(object? sender, EventArgs e)
    {
        if (_heldKey == Keys.None)
        {
            return;
        }

        ApplyStep(_heldKey == Keys.Up ? 1 : -1, _heldCtrl);
    }

    /// <summary>
    /// 按设定步进调整目标电流。
    /// </summary>
    /// <param name="direction">方向，正数为增大。</param>
    /// <param name="ctrl">是否按住 Ctrl 键。</param>
    private void ApplyStep(int direction, bool ctrl)
    {
        if (ctrl)
        {
            // Ctrl 仍按“档”步进：设备只有 0~250 个刻度，以刻度为单位跳转更符合原操作习惯
            int stepScale = Math.Max(1, _settings.CtrlStep);
            int currentScale = _profile.MilliAmpToScale(_targetMilliAmp);
            int nextScale = Math.Clamp(
                currentScale + direction * stepScale, 0, CurrentSourceProfile.ScaleMax);
            SetTargetMilliAmp((int)Math.Round(_profile.ScaleToMilliAmp(nextScale)));
            return;
        }

        SetTargetMilliAmp(_targetMilliAmp + direction * Math.Max(1, _settings.KeyStepMilliAmp));
    }

    /// <summary>
    /// 设置目标电流并同步界面。
    /// </summary>
    /// <param name="milliAmp">目标电流（mA）。</param>
    private void SetTargetMilliAmp(int milliAmp)
    {
        int clamped = Math.Clamp(milliAmp, 0, MaxTargetMilliAmp);
        _targetMilliAmp = clamped;

        // 设备只能按刻度接收设定值，这里先取整；界面仍保留用户输入的 mA 目标
        _ramp.TargetScale = _profile.MilliAmpToScale(clamped);

        // 用户重新调整目标值即视为重试，解除上一次写入失败造成的斜坡冻结
        _rampFaulted = false;

        _suppressUiEvents = true;
        nudTarget.Value = clamped;
        _suppressUiEvents = false;

        UpdateTargetLabels();
    }

    /// <summary>
    /// 目标电流上限，等于当前配置的满量程（mA）。
    /// </summary>
    private int MaxTargetMilliAmp => (int)Math.Round(_profile.FullScaleMilliAmp);

    /// <summary>
    /// 刷新已下发电流显示。目标值直接显示在数字框里，实际电流由轮询刷新。
    /// </summary>
    private void UpdateTargetLabels()
    {
        lblAppliedValue.Text = FormatMilliAmp(_profile.ScaleToMilliAmp(_ramp.AppliedScale)) + " mA";
    }

    /// <summary>
    /// 刷新设备分辨率与按键步进提示。
    /// </summary>
    private void UpdateScaleInfo()
    {
        lblStepInfo.Text = "设备 " + _profile.MilliAmpPerScale.ToString("0.##")
                           + " mA/档（按键 " + (int)nudKeyStep.Value + " mA）";
    }

    /// <summary>
    /// 目标电流输入框变更。
    /// </summary>
    private void OnTargetValueChanged(object? sender, EventArgs e)
    {
        if (_suppressUiEvents)
        {
            return;
        }

        SetTargetMilliAmp((int)nudTarget.Value);
    }

    /// <summary>
    /// 按键步进变更。
    /// </summary>
    private void OnKeyStepChanged(object? sender, EventArgs e)
    {
        if (_suppressUiEvents)
        {
            return;
        }

        _settings.KeyStepMilliAmp = (int)nudKeyStep.Value;
        nudTarget.Increment = Math.Max(1, _settings.KeyStepMilliAmp);
        UpdateScaleInfo();
    }

    /// <summary>
    /// Ctrl 步长变更。
    /// </summary>
    private void OnCtrlStepChanged(object? sender, EventArgs e)
    {
        if (_suppressUiEvents)
        {
            return;
        }

        _settings.CtrlStep = (int)nudCtrlStep.Value;
    }

    /// <summary>
    /// 斜坡速率变更。
    /// </summary>
    private void OnRampRateChanged(object? sender, EventArgs e)
    {
        if (_suppressUiEvents)
        {
            return;
        }

        _settings.RampMilliAmpPerSecond = (double)nudRamp.Value;
        _ramp.RampMilliAmpPerSecond = _settings.RampMilliAmpPerSecond;
    }

    /// <summary>
    /// 满量程变更，切换量程后所有刻度对应的毫安都要重新换算。
    /// </summary>
    private void OnFullScaleChanged(object? sender, EventArgs e)
    {
        if (_suppressUiEvents)
        {
            return;
        }

        _settings.FullScaleMilliAmp = (double)nudFullScale.Value;
        _profile.FullScaleMilliAmp = _settings.FullScaleMilliAmp;

        // 满量程只改变 mA 与设备刻度的换算关系，寄存器里的设定值并没有动；
        // 这里只把目标显示换算成新的 mA，避免一改量程就改写设备输出。
        int max = MaxTargetMilliAmp;
        _targetMilliAmp = Math.Clamp(
            (int)Math.Round(_profile.ScaleToMilliAmp(_ramp.TargetScale)), 0, max);

        _suppressUiEvents = true;
        nudTarget.Maximum = max;
        nudTarget.Value = _targetMilliAmp;
        _suppressUiEvents = false;

        UpdateScaleInfo();
        UpdateTargetLabels();
    }

    /// <summary>
    /// 通讯方式切换，模拟器模式下串口参数不可用。
    /// </summary>
    private void OnLinkModeChanged(object? sender, EventArgs e)
    {
        bool useSerial = cmbMode.SelectedIndex == 0;
        cmbPort.Enabled = useSerial;
        cmbBaud.Enabled = useSerial;
    }

    /// <summary>
    /// 通道切换。
    /// </summary>
    private void OnChannelChanged(object? sender, EventArgs e)
    {
        if (_suppressUiEvents)
        {
            return;
        }

        _settings.Channel = cmbChannel.SelectedIndex + 1;
        if (_session.IsConnected)
        {
            _session.Channel = _settings.Channel;
            AppLog.Info("切换输出通道：" + _settings.Channel);
        }
    }

    /// <summary>
    /// 连接设备。
    /// </summary>
    private async void OnConnectClicked(object? sender, EventArgs e)
    {
        btnConnect.Enabled = false;

        try
        {
            IModbusTransport transport = CreateTransport();
            byte address = (byte)nudAddress.Value;
            AppLog.Info("开始连接：" + transport.DisplayName + "，从站地址 " + address
                        + "，通道 " + (cmbChannel.SelectedIndex + 1));

            await Task.Run(() => _session.Connect(transport, address, _profile));
            _session.Channel = cmbChannel.SelectedIndex + 1;

            // 连接后回读设备当前设定值，避免上位机显示与设备实际输出不一致
            int scale = await _session.ReadSetpointScaleAsync();
            int milliAmp = (int)Math.Round(_profile.ScaleToMilliAmp(scale));
            _ramp.TargetScale = scale;
            _ramp.MarkApplied(scale);

            _suppressUiEvents = true;
            _targetMilliAmp = Math.Clamp(milliAmp, 0, MaxTargetMilliAmp);
            nudTarget.Value = _targetMilliAmp;
            _suppressUiEvents = false;

            btnDisconnect.Enabled = true;
            _pollTimer.Start();
            _rampTimer.Start();

            UpdateTargetLabels();
            AppLog.Info("连接成功：" + _session.DisplayName + "，设备当前设定 " + _targetMilliAmp + " mA。");
            SetStatus("已连接 " + _session.DisplayName + "，设备当前设定 " + _targetMilliAmp + " mA。");
        }
        catch (Exception ex)
        {
            _session.Disconnect();
            btnConnect.Enabled = true;
            AppLog.Error("连接失败", ex);
            SetStatus("连接失败：" + ex.Message, true);
        }
    }

    /// <summary>
    /// 断开设备。
    /// </summary>
    private void OnDisconnectClicked(object? sender, EventArgs e)
    {
        AppLog.Info("用户主动断开设备。");
        _session.Disconnect();
        _pollTimer.Stop();
        _rampTimer.Stop();

        btnConnect.Enabled = true;
        btnDisconnect.Enabled = false;
        SetStatus("已断开。");
    }

    /// <summary>
    /// 按当前通讯方式创建传输链路。
    /// </summary>
    private IModbusTransport CreateTransport()
    {
        if (cmbMode.SelectedIndex == 1)
        {
            return new NamedPipeTransport(_settings.SimulatorPipeName);
        }

        string portName = ResolveSelectedPortName();
        if (string.IsNullOrEmpty(portName))
        {
            throw new InvalidOperationException("请先选择串口。");
        }

        int baud = int.TryParse(cmbBaud.Text, out int parsed) ? parsed : 19200;
        return new SerialPortTransport(portName, baud);
    }

    /// <summary>
    /// 斜坡推进：按设定速率把实际下发值逼近目标值。
    /// </summary>
    private async void OnRampTick(object? sender, EventArgs e)
    {
        if (!_session.IsConnected || _rampFaulted || _rampBusy)
        {
            return;
        }

        int? next = _ramp.NextScaleToApply(TimeSpan.FromMilliseconds(RampTickMs));
        if (next is null)
        {
            return;
        }

        _rampBusy = true;
        try
        {
            await _session.WriteSetpointScaleAsync(next.Value, verify: false);
            _ramp.MarkApplied(next.Value);
            UpdateTargetLabels();
        }
        catch (Exception ex)
        {
            // 写失败后停在当前值，等待用户再次操作时重试，避免持续刷屏报错
            _rampFaulted = true;
            AppLog.Error("斜坡写入设定值失败（已暂停，等待用户重新操作）", ex);
            SetStatus("写入设定值失败：" + ex.Message + "（斜坡已暂停，再次按键即可重试）", true);
        }
        finally
        {
            _rampBusy = false;
        }
    }

    /// <summary>
    /// 周期回读实际输出电流。
    /// </summary>
    private async void OnPollTick(object? sender, EventArgs e)
    {
        // 轮询失败时一次读取最长要等 超时×重试，而定时器在 await 期间仍会继续触发；
        // 不加闸会让请求在信号量上越积越多，故障恢复后长时间读到过期应答。
        if (!_session.IsConnected || _pollBusy)
        {
            return;
        }

        _pollBusy = true;
        try
        {
            // 该寄存器直接返回毫安值，不能再乘“满量程/250”换算，否则显示会翻倍
            int milliAmp = await _session.ReadActualMilliAmpAsync();
            lblActualValue.Text = FormatMilliAmp(milliAmp) + " mA";
            _pollErrorLogged = false;
        }
        catch (Exception ex)
        {
            // 周期轮询下同一故障会持续复现，只在首次失败时落日志，避免日志被刷爆
            if (!_pollErrorLogged)
            {
                _pollErrorLogged = true;
                AppLog.Warn("读取实际电流失败：" + ex.Message);
            }

            SetStatus("读取实际电流失败：" + ex.Message, true);
        }
        finally
        {
            _pollBusy = false;
        }
    }

    /// <summary>
    /// 目标归零。
    /// </summary>
    private void OnZeroClicked(object? sender, EventArgs e)
    {
        SetTargetMilliAmp(0);
    }

    /// <summary>
    /// 目标置为满量程。
    /// </summary>
    private void OnFullScaleClicked(object? sender, EventArgs e)
    {
        SetTargetMilliAmp(MaxTargetMilliAmp);
    }

    /// <summary>
    /// 跳过斜坡，立即把目标值下发到设备。
    /// </summary>
    private async void OnApplyNowClicked(object? sender, EventArgs e)
    {
        if (!_session.IsConnected)
        {
            SetStatus("请先连接设备。", true);
            return;
        }

        try
        {
            SetpointWriteResult result = await _session.WriteSetpointScaleAsync(_ramp.TargetScale, chkVerify.Checked);
            _ramp.SyncToTarget();
            UpdateTargetLabels();

            int expectedMa = (int)Math.Round(_profile.ScaleToMilliAmp(result.ExpectedScale));
            int deviceMa = (int)Math.Round(_profile.ScaleToMilliAmp(result.DeviceScale));

            if (result.Verified)
            {
                AppLog.Info("立即下发 " + expectedMa + " mA，回读一致。");
                SetStatus("已立即下发 " + expectedMa + " mA。");
            }
            else
            {
                AppLog.Warn("立即下发 " + expectedMa + " mA，回读为 " + deviceMa + " mA，设备未确认。");
                SetStatus("设备未确认设定值（回读 " + deviceMa + " mA），请检查接线与拨码设置。", true);
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("立即下发失败", ex);
            SetStatus("下发失败：" + ex.Message, true);
        }
    }

    /// <summary>
    /// 把一条收发记录追加到报文面板。
    /// </summary>
    /// <remarks>
    /// 事件来自通讯线程，必须编组回界面线程才能触碰控件。
    /// </remarks>
    private void OnModbusTraced(ModbusTraceEntry entry)
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(new Action<ModbusTraceEntry>(OnModbusTraced), entry);
            return;
        }

        if (chkTracePause.Checked)
        {
            return;
        }

        var item = new ListViewItem(entry.Timestamp.ToString("HH:mm:ss.fff"));
        item.SubItems.Add(DescribeDirection(entry.Direction));
        item.SubItems.Add(entry.FrameHex);
        item.SubItems.Add(entry.Description);
        item.ForeColor = entry.Direction switch
        {
            ModbusTraceDirection.Send => Color.FromArgb(30, 80, 160),
            ModbusTraceDirection.Receive => Color.FromArgb(0, 110, 60),
            _ => Color.Firebrick,
        };

        lvTrace.BeginUpdate();
        try
        {
            // 轮询报文持续产生，必须设上限淘汰最旧记录，否则列表会无限膨胀
            if (lvTrace.Items.Count >= TraceMaxLines)
            {
                lvTrace.Items.RemoveAt(0);
            }

            lvTrace.Items.Add(item);
        }
        finally
        {
            lvTrace.EndUpdate();
        }

        item.EnsureVisible();
    }

    /// <summary>
    /// 清空报文面板。
    /// </summary>
    private void OnClearTraceClicked(object? sender, EventArgs e)
    {
        lvTrace.Items.Clear();
    }

    /// <summary>
    /// 报文方向的中文显示。
    /// </summary>
    private static string DescribeDirection(ModbusTraceDirection direction)
    {
        return direction switch
        {
            ModbusTraceDirection.Send => "发送",
            ModbusTraceDirection.Receive => "接收",
            _ => "错误",
        };
    }

    /// <summary>
    /// 程序当前版本，取自程序集信息。
    /// </summary>
    private static Version GetCurrentVersion()
    {
        return UpdateService.ParseVersion(Application.ProductVersion) ?? new Version(1, 0, 0, 0);
    }

    /// <summary>
    /// 把四段版本号还原成日常显示的 主.次.修订 形式。
    /// </summary>
    private static string FormatVersion(Version version)
    {
        return version.ToString(3);
    }

    /// <summary>
    /// 主界面显示后自动检查一次更新。
    /// </summary>
    /// <remarks>
    /// 放在 Shown 而不是构造函数里：构造函数阶段窗体句柄尚未创建，
    /// 弹框与状态栏更新都要等界面就绪后才能可靠执行。
    /// </remarks>
    private async void OnFormShown(object? sender, EventArgs e)
    {
        await CheckForUpdateAsync(userInitiated: false);
    }

    /// <summary>
    /// 状态栏“检查更新”入口。
    /// </summary>
    private async void OnCheckUpdateClicked(object? sender, EventArgs e)
    {
        await CheckForUpdateAsync(userInitiated: true);
    }

    /// <summary>
    /// 查询 GitHub 最新版本，并在用户确认后下载安装。
    /// </summary>
    /// <param name="userInitiated">是否由用户主动触发；自动检查失败时保持沉默。</param>
    private async Task CheckForUpdateAsync(bool userInitiated)
    {
        if (_updateBusy)
        {
            return;
        }

        _updateBusy = true;
        CancellationTokenSource cancellation = new();
        _updateCancellation = cancellation;
        SetUpdateLink("正在检查更新…", interactive: false);

        try
        {
            Version current = GetCurrentVersion();
            ReleaseInfo? release = await UpdateService.GetLatestReleaseAsync(cancellation.Token);
            AppLog.Info("检查更新：当前 v" + FormatVersion(current)
                        + (release is null
                            ? "，远端暂无发布版本。"
                            : "，远端最新 " + release.TagName + "。"));

            if (release is null)
            {
                SetUpdateLink(DefaultUpdateText, interactive: true);
                if (userInitiated)
                {
                    MessageBox.Show(
                        this,
                        "仓库暂无可用发布版本。",
                        "LoadControl 更新",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }

                return;
            }

            if (release.Version <= current)
            {
                SetUpdateLink(DefaultUpdateText, interactive: true);
                if (userInitiated)
                {
                    MessageBox.Show(
                        this,
                        "当前已是最新版本 v" + FormatVersion(current) + "。",
                        "LoadControl 更新",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }

                return;
            }

            SetUpdateLink(
                "发现新版本 v" + FormatVersion(release.Version) + "，点击更新",
                interactive: true);

            DialogResult choice = MessageBox.Show(
                this,
                "发现新版本 v" + FormatVersion(release.Version)
                + "（当前 v" + FormatVersion(current) + "）。\n\n"
                + SummarizeNotes(release.Notes)
                + "\n\n是否下载并安装？",
                "LoadControl 更新",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Information);

            if (choice != DialogResult.Yes)
            {
                return;
            }

            if (release.DownloadUri is null)
            {
                AppLog.Warn("新版本 " + release.TagName + " 没有附带 exe 资产。");
                MessageBox.Show(
                    this,
                    "该版本没有附带可下载的 exe 文件，请前往 GitHub Releases 页面手动下载。",
                    "LoadControl 更新",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            await DownloadAndInstallAsync(release, cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            // 窗体关闭引发的取消不再碰界面；仅超时才会走到用户可见的提示
            if (!cancellation.IsCancellationRequested)
            {
                SetUpdateLink(DefaultUpdateText, interactive: true);
                if (userInitiated && !IsDisposed)
                {
                    MessageBox.Show(
                        this,
                        "检查更新超时，请检查网络连接后重试。",
                        "LoadControl 更新",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("更新检查或下载失败", ex);
            SetUpdateLink(DefaultUpdateText, interactive: true);
            if (userInitiated && !IsDisposed)
            {
                MessageBox.Show(
                    this,
                    "更新失败：" + ex.Message,
                    "LoadControl 更新",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
        finally
        {
            if (ReferenceEquals(_updateCancellation, cancellation))
            {
                _updateCancellation = null;
            }

            cancellation.Dispose();
            _updateBusy = false;
        }
    }

    /// <summary>
    /// 下载更新包并交给更新器完成替换与重启。
    /// </summary>
    /// <param name="release">目标版本发布信息。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    private async Task DownloadAndInstallAsync(
        ReleaseInfo release,
        CancellationToken cancellationToken)
    {
        string filePath = UpdateInstaller.CreateDownloadPath(release.Version);
        AppLog.Info("开始下载 " + release.TagName + "："
                    + (release.AssetName ?? "未知文件") + " → " + filePath);

        // Progress 会把回调投递回界面线程，直接更新状态栏即可
        var progress = new Progress<UpdateDownloadProgress>(value =>
        {
            string text = value.TotalBytes is > 0
                ? "正在下载更新 "
                  + (int)(value.ReceivedBytes * 100 / value.TotalBytes.Value) + "%…"
                : "正在下载更新…";
            SetUpdateLink(text, interactive: false);
        });

        await UpdateService.DownloadAsync(
            release.DownloadUri!,
            filePath,
            progress,
            release.Sha256,
            cancellationToken);

        SetUpdateLink("更新下载完成", interactive: false);
        AppLog.Info("更新包下载完成：" + filePath);

        DialogResult choice = MessageBox.Show(
            this,
            "新版本 v" + FormatVersion(release.Version) + " 已下载完成。\n\n"
            + "现在重启程序并完成安装吗？",
            "LoadControl 更新",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button1);

        if (choice != DialogResult.Yes)
        {
            AppLog.Info("用户放弃安装已下载的更新。");
            TryDeleteFile(filePath);
            SetUpdateLink(DefaultUpdateText, interactive: true);
            return;
        }

        AppLog.Info("启动更新器并退出当前进程。");
        UpdateInstaller.Launch(filePath);
        Close();
    }

    /// <summary>
    /// 更新状态栏中的更新入口。
    /// </summary>
    /// <param name="text">显示文本。</param>
    /// <param name="interactive">是否显示为可点击链接。</param>
    private void SetUpdateLink(string text, bool interactive)
    {
        if (IsDisposed || lblUpdate.IsDisposed)
        {
            return;
        }

        lblUpdate.Text = text;
        lblUpdate.IsLink = interactive;
    }

    /// <summary>
    /// 截断发布说明，避免超长 Markdown 把消息框撑出屏幕。
    /// </summary>
    private static string SummarizeNotes(string notes)
    {
        const int maxLength = 500;
        string text = notes.Trim();
        if (text.Length == 0)
        {
            return "（该版本未填写发布说明）";
        }

        return text.Length <= maxLength ? text : text[..maxLength] + "…";
    }

    /// <summary>
    /// 尽力删除临时文件，失败只影响磁盘占用。
    /// </summary>
    private static void TryDeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("删除更新临时文件失败：" + ex.Message);
        }
    }

    /// <summary>
    /// 关闭窗体时保存配置并释放链路。
    /// </summary>
    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        _updateCancellation?.Cancel();
        AppLog.Info("关闭主窗体，停止定时器并释放链路。");
        _holdTimer.Stop();
        _fastTimer.Stop();
        _pollTimer.Stop();
        _rampTimer.Stop();

        try
        {
            SaveSettings();
        }
        catch (Exception ex)
        {
            // 配置保存失败不影响退出
            AppLog.Warn("保存配置失败：" + ex.Message);
        }

        _session.Traced -= OnModbusTraced;
        _session.Dispose();
    }

    /// <summary>
    /// 写入状态栏信息。
    /// </summary>
    /// <param name="text">提示文本。</param>
    /// <param name="isError">是否为错误提示。</param>
    private void SetStatus(string text, bool isError = false)
    {
        lblStatus.Text = text;
        lblStatus.ForeColor = isError ? Color.Firebrick : SystemColors.ControlText;
    }

    /// <summary>
    /// 格式化电流数值。
    /// </summary>
    private static string FormatMilliAmp(double milliAmp)
    {
        return milliAmp.ToString("0.##");
    }
}
