using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DuelPCRustMapHide
{
    /// <summary>
    /// Gaming-PC side. Watches the map key (default G) and tells the Leonardo (on the stream PC)
    /// to press an output key, which OBS on the stream PC uses to cover the map.
    /// </summary>
    public partial class Form1 : Form
    {
        private const string ScrollText =
            "          *** DUELPC RUST MAPHIDE ***   CODED BY RACCOONFACTS   ...   HOLD YOUR MAP KEY IN RUST AND YOUR STREAM NEVER SEES WHERE YOU LIVE   " +
            "...   PICK THE COM PORT OF YOUR USB-TTL ADAPTER, HIT CONNECT, THEN VERIFY   " +
            "...   THE LEONARDO ANSWERS THE HANDSHAKE AND TYPES A TEST LINE ON THE STREAM PC   " +
            "...   OBS ON THE STREAM PC:  F13 = SHOW MAP COVER   F14 = HIDE MAP COVER   " +
            "...   GREETZ TO EVERY DUAL-PC STREAMER KEEPING THEIR BASE OFF STREAM   ...   " +
            "\"IM FRIENDLY DONT SHOOT\" - FAMOUS LAST WORDS   ...   WHO LEFT THE AIRLOCK OPEN   ...   " +
            "NAKED WITH A ROCK AND FULL OF CONFIDENCE   ...   NEVER TRUST A NAKED WITH A BEANCAN   ...   " +
            "YOUR SLEEPING BAG IS IN SOMEONE ELSES BASE NOW   ...   THE BEAR ALWAYS WINS   ...   " +
            "CHECK YOUR TC UPKEEP. NO, ACTUALLY CHECK IT   ...   SHOTGUN TRAP SAYS HI   ...   " +
            "OFFLINED AGAIN? SHOULD HAVE BUILT A HONEYCOMB   ...   ONE MORE MONUMENT RUN THEN BED. (IT IS 4 AM)   ...   " +
            "GO TO BED!!   ...   NO WIPE LASTS FOREVER   ...   ";

        private readonly AppSettings _s = AppSettings.Load();
        private readonly SerialLink _link = new SerialLink();
        private KeyboardHook _hook;

        private IntroPanel _intro;
        private ScrollerPanel _scroller;
        private RetroCombo _cbPort, _cbTrigger, _cbMode, _cbKeyA, _cbKeyB;
        private RetroButton _btnRefresh, _btnConnect, _btnVerify, _btnBind;
        private RetroToggle _tgRust, _tgBlock, _tgMusic;
        private Label _lblStatus, _lblKeyB, _lblHint;
        private TextBox _log;
        private readonly Timer _anim = new Timer { Interval = 30 };
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private double _lastT;

        private bool _verified, _verifying, _binding, _held, _forwarded;
        private bool _loading = true;

        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        public Form1()
        {
            InitializeComponent();
            BuildUi();
            LoadSettingsIntoUi();
            _loading = false;

            _link.Log += msg => UiLog(msg);
            _link.Faulted += () => BeginInvoke((Action)(() =>
            {
                UiLog("LINK LOST. ADAPTER UNPLUGGED?");
                _link.Close();
                SetVerified(false);
                UpdateConnectUi();
            }));

            _anim.Tick += (o, e) => Animate();
            _anim.Start();
        }

        // borderless but still minimizable from the taskbar
        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.Style |= 0x00020000; /* WS_MINIMIZEBOX */ return cp; }
        }

        // ------------------------------------------------------------------ UI build
        private void BuildUi()
        {
            SuspendLayout();
            BackColor = Neon.Bg;
            Padding = new Padding(1);
            DoubleBuffered = true;

            _intro = new IntroPanel { Dock = DockStyle.Top, Height = 140 };
            _intro.CloseClicked += Close;
            _intro.MinimizeClicked += () => WindowState = FormWindowState.Minimized;
            _intro.DragStarted += () => { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); };

            _scroller = new ScrollerPanel(ScrollText) { Dock = DockStyle.Bottom, Height = 44 };

            var body = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Neon.Bg };
            body.Paint += (o, e) =>
            {
                using (var p = new Pen(Color.FromArgb(60, Neon.Cyan)))
                {
                    e.Graphics.DrawLine(p, 12, 1, body.Width - 12, 1);
                    e.Graphics.DrawLine(p, 12, body.Height - 2, body.Width - 12, body.Height - 2);
                }
            };

            int y = 14;
            body.Controls.Add(MakeLabel("PORT", 16, y + 3));
            _cbPort = new RetroCombo { Location = new Point(100, y), Width = 370 };
            _cbPort.SelectedIndexChanged += (o, e) =>
            {
                if (_loading) return;
                var pi = _cbPort.SelectedItem as PortItem;
                if (pi != null) { _s.Port = pi.Port; _s.Save(); }
                if (_link.IsOpen && pi != null && pi.Port != _link.PortName) { _link.Close(); SetVerified(false); UpdateConnectUi(); }
            };
            body.Controls.Add(_cbPort);
            _btnRefresh = new RetroButton("REFRESH") { Location = new Point(480, y - 2), Size = new Size(122, 26) };
            _btnRefresh.Click += (o, e) => RefreshPorts();
            body.Controls.Add(_btnRefresh);

            y += 38;
            _btnConnect = new RetroButton("CONNECT") { Location = new Point(100, y), Size = new Size(180, 30) };
            _btnConnect.Click += (o, e) => ToggleConnect();
            body.Controls.Add(_btnConnect);
            _btnVerify = new RetroButton("VERIFY") { Location = new Point(290, y), Size = new Size(180, 30), Accent = Neon.Magenta };
            _btnVerify.Click += async (o, e) => await Verify();
            body.Controls.Add(_btnVerify);
            _lblStatus = new Label
            {
                Location = new Point(480, y), Size = new Size(122, 30), TextAlign = ContentAlignment.MiddleCenter,
                Font = Neon.Mono(13), BorderStyle = BorderStyle.FixedSingle, BackColor = Color.Black
            };
            body.Controls.Add(_lblStatus);

            y += 44;
            body.Controls.Add(MakeLabel("TRIGGER", 16, y + 3));
            _cbTrigger = new RetroCombo { Location = new Point(100, y), Width = 130 };
            foreach (var t in KeyTables.BuildTriggerKeys()) _cbTrigger.Items.Add(t);
            _cbTrigger.SelectedIndexChanged += (o, e) =>
            {
                if (_loading) return;
                var t = _cbTrigger.SelectedItem as TriggerKey;
                if (t == null) return;
                _s.TriggerVk = t.Vk; _s.Save();
                _lblHint.Text = "active: " + t.Name;
                UiLog("TRIGGER = " + t.Name);
            };
            body.Controls.Add(_cbTrigger);
            _btnBind = new RetroButton("PRESS TO BIND") { Location = new Point(240, y - 2), Size = new Size(170, 26), Accent = Neon.Amber };
            _btnBind.Click += (o, e) => { _binding = true; _btnBind.Text = "PRESS A KEY..."; UiLog("BIND: PRESS ANY KEY (ESC = CANCEL)"); };
            body.Controls.Add(_btnBind);
            _lblHint = MakeLabel("", 420, y + 4);
            _lblHint.ForeColor = Color.FromArgb(120, 140, 160);
            _lblHint.Font = Neon.Mono(11, false);
            body.Controls.Add(_lblHint);

            y += 36;
            body.Controls.Add(MakeLabel("MODE", 16, y + 3));
            _lblKeyB = MakeLabel("KEY B", 250, y + 39);
            _cbKeyB = new RetroCombo { Location = new Point(320, y + 36), Width = 130 };
            _cbMode = new RetroCombo { Location = new Point(100, y), Width = 502 };
            _cbMode.Items.Add("HOLD MAP  >> tap KEY A on press, KEY B on release");
            _cbMode.Items.Add("TOGGLE    >> tap KEY A on every press");
            _cbMode.Items.Add("MIRROR    >> hold KEY A while trigger is held");
            _cbMode.SelectedIndexChanged += (o, e) =>
            {
                _cbKeyB.Enabled = _cbMode.SelectedIndex == 0;
                _lblKeyB.ForeColor = _cbKeyB.Enabled ? Neon.Cyan : Color.FromArgb(60, 70, 80);
                if (_loading) return;
                _s.Mode = _cbMode.SelectedIndex; _s.Save();
            };
            body.Controls.Add(_cbMode);

            y += 36;
            body.Controls.Add(MakeLabel("KEY A", 16, y + 3));
            _cbKeyA = new RetroCombo { Location = new Point(100, y), Width = 130 };
            body.Controls.Add(_cbKeyA);
            body.Controls.Add(_lblKeyB);
            body.Controls.Add(_cbKeyB);
            foreach (var k in KeyTables.BuildOutputKeys()) { _cbKeyA.Items.Add(k); _cbKeyB.Items.Add(k); }
            _cbKeyA.SelectedIndexChanged += (o, e) => { if (_loading) return; var k = _cbKeyA.SelectedItem as OutKey; if (k != null) { _s.KeyA = k.Code; _s.Save(); } };
            _cbKeyB.SelectedIndexChanged += (o, e) => { if (_loading) return; var k = _cbKeyB.SelectedItem as OutKey; if (k != null) { _s.KeyB = k.Code; _s.Save(); } };
            var keyHint = MakeLabel("<- sent to stream PC", 460, y + 4);
            keyHint.ForeColor = Color.FromArgb(120, 140, 160);
            keyHint.Font = Neon.Mono(11, false);
            body.Controls.Add(keyHint);

            y += 38;
            _tgRust = new RetroToggle("ONLY WHEN RUST IS FOCUSED") { Location = new Point(16, y), Size = new Size(290, 20) };
            _tgRust.CheckedChanged += (o, e) => { if (!_loading) { _s.RustOnly = _tgRust.Checked; _s.Save(); } };
            body.Controls.Add(_tgRust);
            _tgBlock = new RetroToggle("BLOCK TRIGGER ON GAMING PC") { Location = new Point(316, y), Size = new Size(290, 20) };
            _tgBlock.CheckedChanged += (o, e) => { if (!_loading) { _s.BlockOnGamePc = _tgBlock.Checked; _s.Save(); } };
            body.Controls.Add(_tgBlock);

            y += 24;
            _tgMusic = new RetroToggle("CHIPTUNE") { Location = new Point(16, y), Size = new Size(290, 20) };
            _tgMusic.CheckedChanged += (o, e) =>
            {
                if (_tgMusic.Checked) Chiptune.Play(); else Chiptune.Stop();
                if (!_loading) { _s.Music = _tgMusic.Checked; _s.Save(); }
            };
            body.Controls.Add(_tgMusic);

            y += 28;
            _log = new TextBox
            {
                Location = new Point(16, y), Size = new Size(586, 74), Multiline = true, ReadOnly = true,
                BackColor = Color.Black, ForeColor = Neon.Lime, BorderStyle = BorderStyle.FixedSingle,
                Font = Neon.Mono(11, false), ScrollBars = ScrollBars.None, TabStop = false
            };
            body.Controls.Add(_log);

            Controls.Add(body);
            Controls.Add(_scroller);
            Controls.Add(_intro);
            ResumeLayout(true);
        }

        private static Label MakeLabel(string text, int x, int y)
        {
            return new Label { Text = text, Location = new Point(x, y), AutoSize = true, ForeColor = Neon.Cyan, BackColor = Color.Transparent, Font = Neon.Mono(13) };
        }

        private void LoadSettingsIntoUi()
        {
            RefreshPorts();
            SelectTrigger(_s.TriggerVk);
            _cbMode.SelectedIndex = _s.Mode;
            SelectOut(_cbKeyA, _s.KeyA);
            SelectOut(_cbKeyB, _s.KeyB);
            _tgRust.Checked = _s.RustOnly;
            _tgBlock.Checked = _s.BlockOnGamePc;
            _tgMusic.Checked = _s.Music;
            SetVerified(false);
            UpdateConnectUi();
            UiLog("READY. SELECT PORT > CONNECT > VERIFY");
        }

        private void SelectTrigger(int vk)
        {
            _cbTrigger.SelectedIndex = -1;
            for (int i = 0; i < _cbTrigger.Items.Count; i++)
                if (((TriggerKey)_cbTrigger.Items[i]).Vk == vk) { _cbTrigger.SelectedIndex = i; break; }
            _lblHint.Text = "active: " + KeyTables.VkName(vk);
        }

        private static void SelectOut(ComboBox cb, byte code)
        {
            for (int i = 0; i < cb.Items.Count; i++)
                if (((OutKey)cb.Items[i]).Code == code) { cb.SelectedIndex = i; return; }
            cb.SelectedIndex = 0;
        }

        // ------------------------------------------------------------------ lifecycle
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            try
            {
                _hook = new KeyboardHook { Handler = OnKey };
                UiLog("KEYBOARD HOOK ARMED");
            }
            catch (Exception ex) { UiLog("HOOK FAILED: " + ex.Message); }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _anim.Stop();
            if (_hook != null) _hook.Dispose();
            _link.Close();      // sends release-all first
            Chiptune.Stop();
            _s.Save();
            base.OnFormClosing(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var p = new Pen(Neon.Magenta)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }

        private void Animate()
        {
            double t = _clock.Elapsed.TotalSeconds;
            double dt = Math.Min(0.1, t - _lastT);
            _lastT = t;
            _intro.Tick(dt);
            _scroller.Tick(dt);

            if (_verifying)
                _lblStatus.ForeColor = ((int)(t * 8) % 2 == 0) ? Neon.Amber : Color.FromArgb(90, 60, 0);
            else if (_verified)
                _lblStatus.ForeColor = ((int)(t * 2) % 2 == 0) ? Neon.Lime : Color.FromArgb(30, 160, 20);
        }

        // ------------------------------------------------------------------ serial
        private void RefreshPorts()
        {
            bool wasLoading = _loading;
            _loading = true;
            var keep = _s.Port;
            _cbPort.Items.Clear();
            foreach (var p in SerialLink.EnumeratePorts()) _cbPort.Items.Add(p);
            for (int i = 0; i < _cbPort.Items.Count; i++)
                if (((PortItem)_cbPort.Items[i]).Port == keep) { _cbPort.SelectedIndex = i; break; }
            if (_cbPort.SelectedIndex < 0 && _cbPort.Items.Count > 0) _cbPort.SelectedIndex = 0;
            _loading = wasLoading;
            UiLog(_cbPort.Items.Count + " SERIAL PORT(S) FOUND");
        }

        private bool ToggleConnect()
        {
            if (_link.IsOpen)
            {
                _link.Close();
                SetVerified(false);
                UpdateConnectUi();
                return false;
            }
            var pi = _cbPort.SelectedItem as PortItem;
            if (pi == null) { UiLog("NO PORT SELECTED"); return false; }
            try
            {
                _link.Open(pi.Port);
                _s.Port = pi.Port;
                _s.Save();
            }
            catch (Exception ex)
            {
                UiLog("OPEN FAILED: " + ex.Message);
            }
            UpdateConnectUi();
            return _link.IsOpen;
        }

        private async System.Threading.Tasks.Task Verify()
        {
            if (_verifying) return;
            if (!_link.IsOpen && !ToggleConnect()) return;

            _verifying = true;
            _cbPort.Enabled = false;   // freeze port selection for the duration of the handshake
            _lblStatus.Text = "HANDSHAKE";
            UiLog(">> HANDSHAKE SENT TO LEONARDO...");
            bool ok = await _link.VerifyAsync(1500);
            _verifying = false;
            _cbPort.Enabled = true;

            SetVerified(ok);
            if (ok) UiLog("<< LEONARDO ANSWERED. TEST LINE TYPED ON STREAM PC. VERIFIED!");
            else UiLog("!! NO ANSWER. CHECK TX->D0, RX->D1, GND, PORT AND SKETCH.");
        }

        private void SetVerified(bool ok)
        {
            _verified = ok;
            _lblStatus.Text = ok ? "VERIFIED" : "NOT VERIFIED";
            _lblStatus.ForeColor = ok ? Neon.Lime : Neon.Red;
            if (ok) System.Media.SystemSounds.Asterisk.Play();
        }

        private void UpdateConnectUi()
        {
            _btnConnect.Text = _link.IsOpen ? "DISCONNECT" : "CONNECT";
            _btnConnect.Accent = _link.IsOpen ? Neon.Lime : Neon.Cyan;
            _btnConnect.Invalidate();
        }

        // ------------------------------------------------------------------ hook
        // Runs on the UI thread (LL hook is delivered through this thread's message loop). Keep it fast.
        private bool OnKey(int vk, bool down)
        {
            if (_binding)
            {
                if (!down) return false;
                _binding = false;
                _btnBind.Text = "PRESS TO BIND";
                if (vk != (int)Keys.Escape)
                {
                    _s.TriggerVk = vk;
                    _s.Save();
                    _loading = true; SelectTrigger(vk); _loading = false;
                    UiLog("TRIGGER BOUND = " + KeyTables.VkName(vk));
                }
                else UiLog("BIND CANCELLED");
                return true;   // eat the bind keypress
            }

            if (vk != _s.TriggerVk) return false;

            if (down)
            {
                if (_held) return _s.BlockOnGamePc && _forwarded;   // OS autorepeat
                _held = true;
                _forwarded = _link.IsOpen && (!_s.RustOnly || RustFocus.IsRustFocused());
                if (_forwarded)
                {
                    if (_s.Mode == 2) _link.Send('P', _s.KeyA);
                    else _link.Send('T', _s.KeyA);
                }
                return _s.BlockOnGamePc && _forwarded;
            }

            if (!_held) return false;
            _held = false;
            bool fwd = _forwarded;
            _forwarded = false;
            if (fwd)
            {
                if (_s.Mode == 0) _link.Send('T', _s.KeyB);
                else if (_s.Mode == 2) _link.Send('R', _s.KeyA);
            }
            return _s.BlockOnGamePc && fwd;
        }

        // ------------------------------------------------------------------ log
        private readonly List<string> _lines = new List<string>();

        private void UiLog(string msg)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke((Action)(() => UiLog(msg))); return; }
            _lines.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + msg);
            while (_lines.Count > 5) _lines.RemoveAt(0);
            _log.Text = string.Join(Environment.NewLine, _lines);
        }
    }
}
