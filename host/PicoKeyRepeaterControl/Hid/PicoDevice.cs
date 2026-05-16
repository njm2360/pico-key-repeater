using HidSharp;
using PicoKeyRepeaterControl.Models;

namespace PicoKeyRepeaterControl.Hid;

internal sealed class PicoDevice : IDisposable
{
    private readonly HidDevice _device;
    private readonly HidStream _stream;
    private readonly SemaphoreSlim _io = new(1, 1);
    private readonly byte[] _readBuf;
    private int _seq;
    private bool _disposed;

    public string DevicePath { get; }
    public string SerialNumber { get; }
    public DeviceState State { get; } = new();
    public DeviceInfo? Info { get; private set; }

    public event EventHandler? Disconnected;

    public PicoDevice(HidDevice device)
    {
        _device = device;
        DevicePath = device.DevicePath;
        SerialNumber = SafeGetSerial(device);

        if (!device.TryOpen(out _stream!))
            throw new IOException($"Failed to open HID device: {DevicePath}");

        _stream.ReadTimeout = 1000;
        _stream.WriteTimeout = 1000;
        _readBuf = new byte[device.GetMaxInputReportLength()];
    }

    private static string SafeGetSerial(HidDevice d)
    {
        try { return d.GetSerialNumber() ?? "?"; } catch { return "?"; }
    }

    private async Task<HidFrame.Response> SendCoreAsync(byte cmd, byte[] outBuf, CancellationToken ct)
    {
        byte sentSeq = outBuf[2];
        await _io.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await Task.Run(() => _stream.Write(outBuf), ct).ConfigureAwait(false);

            for (int attempt = 0; attempt < 4; attempt++)
            {
                int n = await Task.Run(() => _stream.Read(_readBuf), ct).ConfigureAwait(false);
                if (n < 1 + HidProtocol.FrameHeaderSize) continue;
                var resp = HidFrame.Parse(_readBuf.AsSpan(0, n));
                if (resp.Seq != sentSeq || resp.Cmd != cmd) continue;
                return resp;
            }
            throw new IOException("response seq/cmd mismatch after retries");
        }
        finally
        {
            _io.Release();
        }
    }

    private async Task<byte[]> SendAsync(byte cmd, byte[] outBuf, CancellationToken ct)
    {
        try
        {
            var resp = await SendCoreAsync(cmd, outBuf, ct).ConfigureAwait(false);
            if (resp.Status != HidProtocol.STATUS_OK)
                throw new HidCommandException(cmd, resp.Status);
            return resp.Payload;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or OperationCanceledException)
        {
            if (ex is OperationCanceledException) throw;
            OnDisconnected();
            throw;
        }
    }

    private byte NextSeq() => (byte)Interlocked.Increment(ref _seq);

    public Task<byte[]> GetStatusRawAsync(CancellationToken ct = default)
        => SendAsync(HidProtocol.CMD_GET_STATUS, HidFrame.BuildEmpty(HidProtocol.CMD_GET_STATUS, NextSeq()), ct);

    public async Task RefreshStatusAsync(CancellationToken ct = default)
    {
        var payload = await GetStatusRawAsync(ct).ConfigureAwait(false);
        State.UpdateFromPayload(payload);
    }

    public async Task<DeviceInfo> GetDeviceInfoAsync(CancellationToken ct = default)
    {
        var payload = await SendAsync(HidProtocol.CMD_GET_DEVINFO, HidFrame.BuildEmpty(HidProtocol.CMD_GET_DEVINFO, NextSeq()), ct).ConfigureAwait(false);
        var info = DeviceInfo.Parse(payload);
        Info = info;
        return info;
    }

    public Task SetKeyAsync(byte keycode, CancellationToken ct = default)
        => SendAsync(HidProtocol.CMD_SET_KEY, HidFrame.BuildByte(HidProtocol.CMD_SET_KEY, NextSeq(), keycode), ct);

    public Task SetIntervalAsync(ushort ms, CancellationToken ct = default)
        => SendAsync(HidProtocol.CMD_SET_INTERVAL, HidFrame.BuildUInt16(HidProtocol.CMD_SET_INTERVAL, NextSeq(), ms), ct);

    public Task SetPressAsync(ushort ms, CancellationToken ct = default)
        => SendAsync(HidProtocol.CMD_SET_PRESS, HidFrame.BuildUInt16(HidProtocol.CMD_SET_PRESS, NextSeq(), ms), ct);

    public Task SetEnabledAsync(bool on, CancellationToken ct = default)
        => SendAsync(HidProtocol.CMD_SET_ENABLED, HidFrame.BuildByte(HidProtocol.CMD_SET_ENABLED, NextSeq(), on ? (byte)1 : (byte)0), ct);

    public async Task SetLabelAsync(string label, CancellationToken ct = default)
    {
        await SendAsync(HidProtocol.CMD_SET_LABEL, HidFrame.BuildLabel(HidProtocol.CMD_SET_LABEL, NextSeq(), label), ct).ConfigureAwait(false);
        if (Info != null) Info.Label = label;
    }

    public Task SetWatchdogAsync(ushort ms, CancellationToken ct = default)
        => SendAsync(HidProtocol.CMD_SET_WATCHDOG, HidFrame.BuildUInt16(HidProtocol.CMD_SET_WATCHDOG, NextSeq(), ms), ct);

    public async Task SaveConfigAsync(CancellationToken ct = default)
    {
        // Flash write takes ~30ms; bump read timeout for this call only.
        int prev = _stream.ReadTimeout;
        _stream.ReadTimeout = 3000;
        try
        {
            await SendAsync(HidProtocol.CMD_SAVE_CONFIG, HidFrame.BuildEmpty(HidProtocol.CMD_SAVE_CONFIG, NextSeq()), ct).ConfigureAwait(false);
        }
        finally
        {
            _stream.ReadTimeout = prev;
        }
    }

    public Task LoadDefaultsAsync(CancellationToken ct = default)
        => SendAsync(HidProtocol.CMD_LOAD_DEFAULTS, HidFrame.BuildEmpty(HidProtocol.CMD_LOAD_DEFAULTS, NextSeq()), ct);

    public Task IdentifyAsync(byte seconds, CancellationToken ct = default)
        => SendAsync(HidProtocol.CMD_IDENTIFY, HidFrame.BuildByte(HidProtocol.CMD_IDENTIFY, NextSeq(), seconds), ct);

    public Task ResetAsync(CancellationToken ct = default)
        => SendAsync(HidProtocol.CMD_RESET, HidFrame.BuildEmpty(HidProtocol.CMD_RESET, NextSeq()), ct);

    public Task HeartbeatAsync(CancellationToken ct = default)
        => SendAsync(HidProtocol.CMD_HEARTBEAT, HidFrame.BuildEmpty(HidProtocol.CMD_HEARTBEAT, NextSeq()), ct);

    private void OnDisconnected() => Disconnected?.Invoke(this, EventArgs.Empty);

    internal void RaiseDisconnected() => OnDisconnected();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _stream.Dispose(); } catch { }
        _io.Dispose();
    }
}
