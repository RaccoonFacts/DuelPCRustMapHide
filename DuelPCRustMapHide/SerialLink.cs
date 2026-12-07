using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DuelPCRustMapHide
{
    internal sealed class PortItem
    {
        public readonly string Port;
        public readonly string Description;
        public PortItem(string port, string desc) { Port = port; Description = desc; }
        public override string ToString()
        {
            return string.IsNullOrEmpty(Description) ? Port : Port + "  ::  " + Description;
        }
    }

    /// <summary>
    /// Serial link to the Leonardo (through the USB-TTL adapter on its D0/D1).
    /// Frame: 0xA5, CMD, ARG. Heartbeat 'N' every 200 ms while open.
    /// </summary>
    internal sealed class SerialLink : IDisposable
    {
        private const byte Sync = 0xA5;
        private const int HeartbeatMs = 200;

        public event Action<string> Log;
        public event Action Faulted;

        private SerialPort _port;
        private BlockingCollection<byte[]> _queue;
        private Thread _txThread;
        private System.Threading.Timer _heartbeat;
        private readonly byte[] _rx = new byte[3];
        private int _rxIdx;
        private TaskCompletionSource<bool> _verify;
        private byte _nonce;
        private readonly Random _rng = new Random();
        private int _faulted;

        public bool IsOpen { get { var p = _port; return p != null && p.IsOpen; } }
        public string PortName { get { var p = _port; return p == null ? null : p.PortName; } }

        public static List<PortItem> EnumeratePorts()
        {
            var desc = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var n in SerialPort.GetPortNames().Distinct()) desc[n] = "";
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_PnPEntity WHERE Name LIKE '%(COM%'"))
                    foreach (ManagementObject o in s.Get())
                    {
                        var name = o["Name"] as string;
                        if (name == null) continue;
                        var m = Regex.Match(name, @"\((COM\d+)\)");
                        if (!m.Success) continue;
                        string com = m.Groups[1].Value;
                        desc[com] = name.Replace("(" + com + ")", "").Trim();
                    }
            }
            catch { /* WMI unavailable -> bare names */ }

            return desc
                .OrderBy(kv => { int n; return int.TryParse(kv.Key.Substring(3), out n) ? n : 999; })
                .Select(kv => new PortItem(kv.Key, kv.Value))
                .ToList();
        }

        public void Open(string portName)
        {
            Close();
            var p = new SerialPort(portName, 115200, Parity.None, 8, StopBits.One)
            {
                Handshake = Handshake.None,
                DtrEnable = false,
                RtsEnable = false,
                WriteTimeout = 250,
                ReadTimeout = 250
            };
            p.DataReceived += OnData;
            p.Open();
            p.DiscardInBuffer();

            var q = new BlockingCollection<byte[]>(256);
            _faulted = 0;
            _rxIdx = 0;
            _port = p;
            _queue = q;
            _txThread = new Thread(() => TxLoop(p, q)) { IsBackground = true, Name = "LeonardoTx" };
            _txThread.Start();
            _heartbeat = new System.Threading.Timer(_ => Send('N', 0), null, HeartbeatMs, HeartbeatMs);
            Raise("PORT " + portName + " OPEN @ 115200 8N1");
        }

        public void Close()
        {
            var p = _port;
            if (p == null) return;

            if (_heartbeat != null) { _heartbeat.Dispose(); _heartbeat = null; }
            var q = _queue;
            _queue = null;
            if (q != null)
            {
                try { q.Add(Frame('X', 0)); } catch { }   // release everything on the stream PC
                q.CompleteAdding();
            }
            if (_txThread != null) { _txThread.Join(400); _txThread = null; }

            var v = _verify;
            if (v != null) v.TrySetResult(false);

            try { p.DataReceived -= OnData; p.Close(); } catch { }
            p.Dispose();
            _port = null;
            Raise("PORT CLOSED");
        }

        public void Send(char cmd, byte arg)
        {
            var q = _queue;
            if (q == null) return;
            try { q.TryAdd(Frame(cmd, arg)); } catch (InvalidOperationException) { /* closing */ }
        }

        /// <summary>Handshake: send V+nonce, Leonardo echoes 0xA5 'v' nonce, then types the test line on PC2.</summary>
        public async Task<bool> VerifyAsync(int timeoutMs)
        {
            if (!IsOpen) return false;
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _nonce = (byte)_rng.Next(1, 255);
            _verify = tcs;
            Send('V', _nonce);
            var done = await Task.WhenAny(tcs.Task, Task.Delay(timeoutMs)).ConfigureAwait(false);
            _verify = null;
            return done == tcs.Task && tcs.Task.Result;
        }

        private static byte[] Frame(char cmd, byte arg) { return new[] { Sync, (byte)cmd, arg }; }

        private void TxLoop(SerialPort p, BlockingCollection<byte[]> q)
        {
            foreach (var f in q.GetConsumingEnumerable())
            {
                try { p.Write(f, 0, f.Length); }
                catch (Exception ex)
                {
                    if (Interlocked.Exchange(ref _faulted, 1) == 0)
                    {
                        Raise("TX ERROR: " + ex.Message);
                        var h = Faulted;
                        if (h != null) h();
                    }
                    return;
                }
            }
        }

        private void OnData(object sender, SerialDataReceivedEventArgs e)
        {
            var p = (SerialPort)sender;
            try
            {
                while (p.IsOpen && p.BytesToRead > 0)
                {
                    byte b = (byte)p.ReadByte();
                    if (_rxIdx == 0) { if (b == Sync) _rx[_rxIdx++] = b; continue; }
                    _rx[_rxIdx++] = b;
                    if (_rxIdx < 3) continue;
                    _rxIdx = 0;
                    if (_rx[1] == (byte)'v')
                    {
                        var v = _verify;
                        if (v != null && _rx[2] == _nonce) v.TrySetResult(true);
                    }
                }
            }
            catch { /* port closing */ }
        }

        private void Raise(string msg) { var h = Log; if (h != null) h(msg); }

        public void Dispose() { Close(); }
    }
}
