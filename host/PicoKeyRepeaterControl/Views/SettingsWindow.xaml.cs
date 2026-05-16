using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using PicoKeyRepeaterControl.Hid;
using PicoKeyRepeaterControl.Util;

namespace PicoKeyRepeaterControl.Views;

internal partial class SettingsWindow : Window
{
    private readonly PicoDevice _device;
    private readonly DispatcherTimer _uiTimer;
    private bool _suppressEditEvents;

    public SettingsWindow(PicoDevice device)
    {
        _device = device;
        _suppressEditEvents = true;
        InitializeComponent();

        _cmbKey.DisplayMemberPath = nameof(HidKeycodes.Entry.Name);
        _cmbKey.SelectedValuePath = nameof(HidKeycodes.Entry.Code);
        _cmbKey.ItemsSource = HidKeycodes.All;
        _suppressEditEvents = false;

        _uiTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(300),
        };
        _uiTimer.Tick += (_, _) => RefreshFromState();

        _device.Disconnected += OnDeviceDisconnected;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        RefreshFromState();
        _uiTimer.Start();
    }

    private void Window_Closed(object sender, EventArgs e)
    {
        _uiTimer.Stop();
        _device.Disconnected -= OnDeviceDisconnected;
    }

    private void OnDeviceDisconnected(object? sender, EventArgs e)
    {
        var disp = Dispatcher;
        if (disp == null || disp.HasShutdownStarted || disp.HasShutdownFinished) return;
        disp.BeginInvoke(new Action(() =>
        {
            MessageBox.Show(this, "デバイスが切断されました。", "",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
            Close();
        }));
    }

    private void RefreshFromState()
    {
        var info = _device.Info;
        var s = _device.State;

        _lblHeader.Text = info != null
            ? (string.IsNullOrEmpty(info.Label)
                ? $"{info.SerialHex}  Ver. {info.FirmwareVersion}"
                : $"{info.Label} — {info.SerialHex}  Ver. {info.FirmwareVersion}")
            : _device.SerialNumber;

        _lblDirty.Text = s.ConfigDirty ? "未保存の変更があります" : "";

        _suppressEditEvents = true;
        try
        {
            if (!_cmbKey.IsKeyboardFocusWithin && (_cmbKey.SelectedValue is not byte cur || cur != s.Keycode))
                _cmbKey.SelectedValue = s.Keycode;

            if (!_numInterval.IsKeyboardFocusWithin && _numInterval.Value != s.IntervalMs && s.IntervalMs >= _numInterval.Minimum && s.IntervalMs <= _numInterval.Maximum)
                _numInterval.Value = s.IntervalMs;
            if (!_numPress.IsKeyboardFocusWithin && _numPress.Value != s.PressMs && s.PressMs >= _numPress.Minimum && s.PressMs <= _numPress.Maximum)
                _numPress.Value = s.PressMs;
            if (!_numWatchdog.IsKeyboardFocusWithin && _numWatchdog.Value != s.WatchdogMs && s.WatchdogMs >= _numWatchdog.Minimum && s.WatchdogMs <= _numWatchdog.Maximum)
                _numWatchdog.Value = s.WatchdogMs;

            if (info != null && !_txtLabel.IsKeyboardFocused && _txtLabel.Text != info.Label)
                _txtLabel.Text = info.Label;
        }
        finally { _suppressEditEvents = false; }
    }

    // ── Edit events ───────────────────────────────────────────────────

    private async void CmbKey_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEditEvents) return;
        if (_cmbKey.SelectedValue is not byte code) return;
        await RunAsync($"SET_KEY({HidKeycodes.NameOf(code)})", ct => _device.SetKeyAsync(code, ct));
    }

    private async void NumInterval_Changed(object sender, RoutedPropertyChangedEventArgs<decimal> e)
    {
        if (_suppressEditEvents) return;
        ushort v = (ushort)_numInterval.Value;
        await RunAsync($"SET_INTERVAL({v})", ct => _device.SetIntervalAsync(v, ct));
    }

    private async void NumPress_Changed(object sender, RoutedPropertyChangedEventArgs<decimal> e)
    {
        if (_suppressEditEvents) return;
        ushort v = (ushort)_numPress.Value;
        await RunAsync($"SET_PRESS({v})", ct => _device.SetPressAsync(v, ct));
    }

    private async void NumWatchdog_Changed(object sender, RoutedPropertyChangedEventArgs<decimal> e)
    {
        if (_suppressEditEvents) return;
        ushort v = (ushort)_numWatchdog.Value;
        await RunAsync($"SET_WATCHDOG({v})", ct => _device.SetWatchdogAsync(v, ct));
    }

    private async void TxtLabel_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_suppressEditEvents) return;
        string newLabel = _txtLabel.Text ?? "";
        if (_device.Info != null && newLabel == _device.Info.Label) return;
        await RunAsync("SET_LABEL", ct => _device.SetLabelAsync(newLabel, ct));
    }

    // ── Buttons ───────────────────────────────────────────────────────

    private async void BtnSave_Click(object sender, RoutedEventArgs e)
        => await RunAsync("SAVE_CONFIG", _device.SaveConfigAsync);

    private async void BtnLoadDefaults_Click(object sender, RoutedEventArgs e)
    {
        var r = MessageBox.Show(this, "設定を既定値に戻しますか？", "確認",
                                MessageBoxButton.OKCancel, MessageBoxImage.Question);
        if (r != MessageBoxResult.OK) return;
        await RunAsync("LOAD_DEFAULTS", _device.LoadDefaultsAsync);
    }

    private async void BtnIdentify_Click(object sender, RoutedEventArgs e)
        => await RunAsync("IDENTIFY(3s)", ct => _device.IdentifyAsync(3, ct));

    private async void BtnReboot_Click(object sender, RoutedEventArgs e)
    {
        var r = MessageBox.Show(this, "このデバイスを再起動しますか？", "確認",
                                MessageBoxButton.OKCancel, MessageBoxImage.Question);
        if (r != MessageBoxResult.OK) return;
        await RunAsync("REBOOT", ct => _device.ResetAsync(ct));
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();

    private async Task RunAsync(string label, Func<CancellationToken, Task> action)
    {
        try
        {
            SetStatus($"{label}…", false);
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await action(cts.Token).ConfigureAwait(true);
            try { await _device.RefreshStatusAsync(cts.Token).ConfigureAwait(true); } catch { }
            SetStatus($"{label} OK", false);
        }
        catch (HidCommandException ex)
        {
            SetStatus($"{label}: {HidProtocol.StatusString(ex.Status)}", true);
        }
        catch (OperationCanceledException)
        {
            SetStatus($"{label}: タイムアウト", true);
        }
        catch (Exception ex)
        {
            SetStatus($"{label}: {ex.Message}", true);
        }
    }

    private void SetStatus(string msg, bool error)
    {
        _lblStatusBar.Text = msg;
        _lblStatusBar.Foreground = error ? Brushes.Firebrick : SystemColors.ControlTextBrush;
    }
}
