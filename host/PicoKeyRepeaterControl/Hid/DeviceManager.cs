using HidSharp;

namespace PicoKeyRepeaterControl.Hid;

internal sealed class DeviceManager : IDisposable
{
    private readonly DeviceList _devList = DeviceList.Local;
    private readonly Dictionary<string, ManagedDevice> _byPath = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private readonly CancellationTokenSource _cts = new();
    private bool _disposed;

    public event EventHandler<PicoDevice>? DeviceAdded;
    public event EventHandler<PicoDevice>? DeviceRemoved;
    public event EventHandler<(PicoDevice? device, Exception ex)>? DeviceError;

    public IReadOnlyCollection<PicoDevice> Devices
    {
        get { lock (_byPath) return _byPath.Values.Select(m => m.Device).ToList(); }
    }

    public DeviceManager()
    {
        _devList.Changed += OnDeviceListChanged;
    }

    public void Start()
    {
        _ = RefreshAsync();
    }

    private void OnDeviceListChanged(object? sender, DeviceListChangedEventArgs e)
    {
        _ = RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        if (!await _refreshLock.WaitAsync(0).ConfigureAwait(false)) return;
        try
        {
            var current = _devList.GetHidDevices(HidProtocol.VendorId, HidProtocol.ProductId)
                .Where(IsGenericInterface)
                .ToDictionary(d => d.DevicePath, StringComparer.OrdinalIgnoreCase);

            List<string> toRemove;
            List<HidDevice> toAdd;
            lock (_byPath)
            {
                toRemove = _byPath.Keys.Where(k => !current.ContainsKey(k)).ToList();
                toAdd = current.Where(kv => !_byPath.ContainsKey(kv.Key)).Select(kv => kv.Value).ToList();
            }

            foreach (var path in toRemove) RemoveDevice(path);
            foreach (var d in toAdd) await AddDeviceAsync(d).ConfigureAwait(false);
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private static bool IsGenericInterface(HidDevice d)
    {
        try
        {
            // Filter by usage page/usage (TUD_HID_REPORT_DESC_GENERIC_INOUT → FF00/01).
            var usages = d.GetReportDescriptor().DeviceItems
                .SelectMany(i => i.Usages.GetAllValues());
            foreach (var u in usages)
            {
                ushort usagePage = (ushort)((u >> 16) & 0xFFFF);
                ushort usageId = (ushort)(u & 0xFFFF);
                if (usagePage == HidProtocol.GenericUsagePage && usageId == HidProtocol.GenericUsage)
                    return true;
            }
            return false;
        }
        catch
        {
            // Some endpoints fail report descriptor parsing on Windows.
            // Fall back to report-length match (Generic IF has 64-byte IN/OUT, Keyboard IF has 8-byte IN only).
            try
            {
                return d.GetMaxInputReportLength() >= HidProtocol.FrameSize + 1
                    && d.GetMaxOutputReportLength() >= HidProtocol.FrameSize + 1;
            }
            catch { return false; }
        }
    }

    private async Task AddDeviceAsync(HidDevice hid)
    {
        PicoDevice? dev = null;
        try
        {
            dev = new PicoDevice(hid);
            dev.Disconnected += (_, _) => RemoveDevice(dev.DevicePath);

            await dev.GetDeviceInfoAsync(_cts.Token).ConfigureAwait(false);
            await dev.RefreshStatusAsync(_cts.Token).ConfigureAwait(false);

            var managed = new ManagedDevice(dev, _cts.Token);
            lock (_byPath) _byPath[hid.DevicePath] = managed;
            managed.Start(this);

            DeviceAdded?.Invoke(this, dev);
        }
        catch (Exception ex)
        {
            dev?.Dispose();
            DeviceError?.Invoke(this, (dev, ex));
        }
    }

    private void RemoveDevice(string path)
    {
        ManagedDevice? m;
        lock (_byPath)
        {
            if (!_byPath.TryGetValue(path, out m)) return;
            _byPath.Remove(path);
        }
        m.Stop();
        var dev = m.Device;
        dev.RaiseDisconnected();
        dev.Dispose();
        DeviceRemoved?.Invoke(this, dev);
    }

    internal void RaiseError(PicoDevice dev, Exception ex)
        => DeviceError?.Invoke(this, (dev, ex));

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _devList.Changed -= OnDeviceListChanged;
        _cts.Cancel();

        List<ManagedDevice> all;
        lock (_byPath) { all = _byPath.Values.ToList(); _byPath.Clear(); }
        foreach (var m in all) { m.Stop(); m.Device.Dispose(); }

        _refreshLock.Dispose();
        _cts.Dispose();
    }

    private sealed class ManagedDevice
    {
        public PicoDevice Device { get; }
        private readonly CancellationTokenSource _localCts;
        private Task? _pollTask;
        private Task? _heartbeatTask;

        public ManagedDevice(PicoDevice dev, CancellationToken outerCt)
        {
            Device = dev;
            _localCts = CancellationTokenSource.CreateLinkedTokenSource(outerCt);
        }

        public void Start(DeviceManager mgr)
        {
            _pollTask = Task.Run(() => PollLoopAsync(mgr, _localCts.Token));
            _heartbeatTask = Task.Run(() => HeartbeatLoopAsync(mgr, _localCts.Token));
        }

        public void Stop()
        {
            try { _localCts.Cancel(); } catch { }
        }

        private async Task PollLoopAsync(DeviceManager mgr, CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    try
                    {
                        await Device.RefreshStatusAsync(ct).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) { break; }
                    catch (Exception ex) when (ex is IOException or TimeoutException or HidCommandException)
                    {
                        mgr.RaiseError(Device, ex);
                        return;
                    }
                    catch (Exception ex)
                    {
                        mgr.RaiseError(Device, ex);
                    }
                    await Task.Delay(500, ct).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) { }
        }

        private async Task HeartbeatLoopAsync(DeviceManager mgr, CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    ushort wd = Device.State.WatchdogMs;
                    if (wd > 0)
                    {
                        try
                        {
                            await Device.HeartbeatAsync(ct).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException) { break; }
                        catch (Exception ex) when (ex is IOException or TimeoutException or HidCommandException)
                        {
                            mgr.RaiseError(Device, ex);
                            return;
                        }
                        catch (Exception ex)
                        {
                            mgr.RaiseError(Device, ex);
                        }
                        int delay = Math.Max(200, wd / 2);
                        await Task.Delay(delay, ct).ConfigureAwait(false);
                    }
                    else
                    {
                        await Task.Delay(500, ct).ConfigureAwait(false);
                    }
                }
            }
            catch (OperationCanceledException) { }
        }
    }
}
