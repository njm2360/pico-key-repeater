using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using PicoKeyRepeaterControl.Hid;

namespace PicoKeyRepeaterControl.Views;

public partial class MainWindow : Window
{
    private readonly DeviceManager _manager = new();
    private readonly DispatcherTimer _uiTimer;
    private readonly ObservableCollection<DeviceItem> _devices = [];

    public MainWindow()
    {
        InitializeComponent();

        _cmbDevice.ItemsSource = _devices;

        _uiTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(250),
        };
        _uiTimer.Tick += UiTimer_Tick;

        _manager.DeviceAdded += (_, dev) => InvokeUI(() => OnDeviceAdded(dev));
        _manager.DeviceRemoved += (_, dev) => InvokeUI(() => OnDeviceRemoved(dev));
        _manager.DeviceError += (_, _) => { };

        SetControlsEnabled(false);
    }

    private PicoDevice? Selected => (_cmbDevice.SelectedItem as DeviceItem)?.Device;

    private void InvokeUI(Action a)
    {
        var disp = Dispatcher;
        if (disp == null || disp.HasShutdownStarted || disp.HasShutdownFinished) return;
        if (disp.CheckAccess()) a();
        else disp.BeginInvoke(a);
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _uiTimer.Start();
        _manager.Start();
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        _uiTimer.Stop();
    }

    private void Window_Closed(object sender, EventArgs e)
    {
        _manager.Dispose();
    }

    private void OnDeviceAdded(PicoDevice dev)
    {
        _devices.Add(new DeviceItem(dev));
        if (_cmbDevice.SelectedIndex < 0)
            _cmbDevice.SelectedIndex = 0;
    }

    private void OnDeviceRemoved(PicoDevice dev)
    {
        for (int i = _devices.Count - 1; i >= 0; i--)
        {
            if (_devices[i].Device == dev)
            {
                _devices.RemoveAt(i);
                break;
            }
        }
        if (_devices.Count == 0)
        {
            _cmbDevice.SelectedIndex = -1;
            ClearDetails();
        }
        else if (_cmbDevice.SelectedIndex < 0)
        {
            _cmbDevice.SelectedIndex = 0;
        }
    }

    private void UiTimer_Tick(object? sender, EventArgs e)
    {
        foreach (var di in _devices) di.Refresh();

        var dev = Selected;
        if (dev == null) { ClearDetails(); return; }
        _btnSettings.IsEnabled = true;
        RefreshDisplay(dev);
    }

    private void RefreshDisplay(PicoDevice dev)
    {
        var s = dev.State;

        if (s.Enabled)
        {
            _lblStatusBig.Text = "⬤  動作中";
            _lblStatusBig.Foreground = Brushes.SeaGreen;
        }
        else
        {
            _lblStatusBig.Text = "○  停止中";
            _lblStatusBig.Foreground = Brushes.DimGray;
        }

        _lblStatusDetail.Text = s.ConfigDirty ? "未保存の変更があります" : "";

        _btnStart.IsEnabled = !s.Enabled;
        _btnStop.IsEnabled = s.Enabled;
    }

    private void ClearDetails()
    {
        _lblStatusBig.Text = "—";
        _lblStatusBig.Foreground = Brushes.DimGray;
        _lblStatusDetail.Text = "";
        SetControlsEnabled(false);
    }

    private void SetControlsEnabled(bool en)
    {
        _btnStart.IsEnabled = en;
        _btnStop.IsEnabled = en;
        _btnSettings.IsEnabled = en;
    }

    private void CmbDevice_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var dev = Selected;
        if (dev == null) { ClearDetails(); return; }
        _btnSettings.IsEnabled = true;
        RefreshDisplay(dev);
    }

    private async void BtnStart_Click(object sender, RoutedEventArgs e)
    {
        var dev = Selected;
        if (dev == null) return;
        _btnStart.IsEnabled = false;
        _btnStop.IsEnabled = true;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await dev.SetEnabledAsync(true, cts.Token);
            try { await dev.RefreshStatusAsync(cts.Token); } catch { }
            RefreshDisplay(dev);
        }
        catch { }
    }

    private async void BtnStop_Click(object sender, RoutedEventArgs e)
    {
        var dev = Selected;
        if (dev == null) return;
        _btnStop.IsEnabled = false;
        _btnStart.IsEnabled = true;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await dev.SetEnabledAsync(false, cts.Token);
            try { await dev.RefreshStatusAsync(cts.Token); } catch { }
            RefreshDisplay(dev);
        }
        catch { }
    }

    private void BtnSettings_Click(object sender, RoutedEventArgs e)
    {
        var dev = Selected; if (dev == null) return;
        var dlg = new SettingsWindow(dev) { Owner = this };
        dlg.ShowDialog();
    }

    private sealed class DeviceItem : System.ComponentModel.INotifyPropertyChanged
    {
        public PicoDevice Device { get; }
        private string _display;

        public DeviceItem(PicoDevice device)
        {
            Device = device;
            _display = BuildDisplay();
        }

        public string Display => _display;

        public void Refresh()
        {
            var s = BuildDisplay();
            if (s == _display) return;
            _display = s;
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Display)));
        }

        private string BuildDisplay()
        {
            string serial = Device.Info?.SerialHex ?? Device.SerialNumber;
            string? label = Device.Info?.Label;
            return string.IsNullOrEmpty(label) ? serial : $"{label}  ({serial})";
        }

        public override string ToString() => _display;

        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }
}
