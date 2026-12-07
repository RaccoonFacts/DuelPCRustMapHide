using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Media;
using System.Windows.Forms;

namespace DuelPCRustMapHide
{
    internal static class Neon
    {
        public static readonly Color Bg = Color.FromArgb(6, 6, 16);
        public static readonly Color Panel = Color.FromArgb(10, 10, 24);
        public static readonly Color Cyan = Color.FromArgb(0, 255, 255);
        public static readonly Color Magenta = Color.FromArgb(255, 0, 200);
        public static readonly Color Lime = Color.FromArgb(57, 255, 20);
        public static readonly Color DimLime = Color.FromArgb(20, 90, 10);
        public static readonly Color Red = Color.FromArgb(255, 40, 60);
        public static readonly Color Amber = Color.FromArgb(255, 190, 0);

        public static Font Mono(float px, bool bold = true)
        {
            return new Font("Consolas", px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        }

        public static Color Hsv(double h, double s, double v)
        {
            h = ((h % 360) + 360) % 360;
            double c = v * s, x = c * (1 - Math.Abs((h / 60) % 2 - 1)), m = v - c;
            double r, g, b;
            if (h < 60) { r = c; g = x; b = 0; }
            else if (h < 120) { r = x; g = c; b = 0; }
            else if (h < 180) { r = 0; g = c; b = x; }
            else if (h < 240) { r = 0; g = x; b = c; }
            else if (h < 300) { r = x; g = 0; b = c; }
            else { r = c; g = 0; b = x; }
            return Color.FromArgb((int)((r + m) * 255), (int)((g + m) * 255), (int)((b + m) * 255));
        }

        /// <summary>Render text 1-bit (no AA) and return a pixel mask, trimmed vertically.</summary>
        public static bool[,] PixelMask(string text, Font font)
        {
            SizeF sz;
            using (var tmp = new Bitmap(1, 1))
            using (var g = Graphics.FromImage(tmp))
                sz = g.MeasureString(text, font);

            int w = (int)Math.Ceiling(sz.Width) + 2, h = (int)Math.Ceiling(sz.Height) + 2;
            using (var bmp = new Bitmap(w, h))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Black);
                    g.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
                    g.DrawString(text, font, Brushes.White, 0, 0);
                }
                int top = h, bottom = -1;
                var raw = new bool[w, h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        if (bmp.GetPixel(x, y).R > 128) { raw[x, y] = true; top = Math.Min(top, y); bottom = Math.Max(bottom, y); }
                if (bottom < 0) return new bool[1, 1];
                var mask = new bool[w, bottom - top + 1];
                for (int y = top; y <= bottom; y++)
                    for (int x = 0; x < w; x++)
                        mask[x, y - top] = raw[x, y];
                return mask;
            }
        }
    }

    internal class BufferedPanel : Panel
    {
        public BufferedPanel()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }
    }

    /// <summary>Header: starfield, copper bars, color-cycling dot-matrix logo, title bar buttons.</summary>
    internal sealed class IntroPanel : BufferedPanel
    {
        private const int StarCount = 140;
        private readonly float[] _sx = new float[StarCount], _sy = new float[StarCount], _sz = new float[StarCount];
        private readonly Random _rng = new Random(1337);
        private readonly bool[,] _logo;
        private readonly Font _small = Neon.Mono(11), _sub = Neon.Mono(12);
        private readonly SolidBrush _brush = new SolidBrush(Color.White);
        private readonly Pen _pen = new Pen(Color.White);
        private double _t;
        private int _hover; // 0 none, 1 min, 2 close

        public event Action CloseClicked, MinimizeClicked, DragStarted;

        public IntroPanel()
        {
            BackColor = Color.Black;
            for (int i = 0; i < StarCount; i++) ResetStar(i, true);
            using (var f = new Font("Consolas", 11f, FontStyle.Bold, GraphicsUnit.Pixel))
                _logo = Neon.PixelMask("DUELPC//MAPHIDE", f);
        }

        private void ResetStar(int i, bool anyDepth)
        {
            _sx[i] = (float)(_rng.NextDouble() * 2 - 1);
            _sy[i] = (float)(_rng.NextDouble() * 2 - 1);
            _sz[i] = anyDepth ? (float)(_rng.NextDouble() * 0.99 + 0.01) : 1f;
        }

        private Rectangle CloseRect { get { return new Rectangle(Width - 28, 4, 22, 16); } }
        private Rectangle MinRect { get { return new Rectangle(Width - 54, 4, 22, 16); } }

        public void Tick(double dt)
        {
            _t += dt;
            for (int i = 0; i < StarCount; i++)
            {
                _sz[i] -= (float)(dt * 0.35);
                if (_sz[i] <= 0.01f) ResetStar(i, false);
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Color.Black);
            int w = Width, h = Height;
            float cx = w / 2f, cy = h / 2f;

            // starfield
            for (int i = 0; i < StarCount; i++)
            {
                float px = cx + _sx[i] / _sz[i] * cx * 0.6f;
                float py = cy + _sy[i] / _sz[i] * cy * 0.6f;
                if (px < 0 || py < 0 || px >= w || py >= h) continue;
                int c = (int)(255 * (1 - _sz[i]));
                _brush.Color = Color.FromArgb(c, c, Math.Min(255, c + 40));
                float s = _sz[i] < 0.3f ? 2f : 1f;
                g.FillRectangle(_brush, px, py, s, s);
            }

            // copper bars
            for (int b = 0; b < 3; b++)
            {
                int by = (int)(cy + Math.Sin(_t * 1.6 + b * 2.1) * (h * 0.32));
                double hue = (_t * 40 + b * 120) % 360;
                for (int dy = -7; dy <= 7; dy++)
                {
                    double v = 1 - Math.Abs(dy) / 8.0;
                    _pen.Color = Color.FromArgb(110, Neon.Hsv(hue, 1, v));
                    g.DrawLine(_pen, 0, by + dy, w, by + dy);
                }
            }

            // dot-matrix logo
            const int px2 = 4;
            int lw = _logo.GetLength(0), lh = _logo.GetLength(1);
            int ox = (w - lw * px2) / 2;
            int oy = 30 + (int)(Math.Sin(_t * 2.2) * 4);
            for (int x = 0; x < lw; x++)
            {
                _brush.Color = Neon.Hsv(x * 6 + _t * 140, 0.9, 1);
                int wob = (int)(Math.Sin(_t * 4 + x * 0.25) * 2);
                for (int y = 0; y < lh; y++)
                    if (_logo[x, y]) g.FillRectangle(_brush, ox + x * px2, oy + y * px2 + wob, px2 - 1, px2 - 1);
            }

            // subtitle + title bar
            g.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
            const string sub = "-=[ DUAL-PC STREAM SHIELD :: RUST EDITION ]=-";
            var ss = g.MeasureString(sub, _sub);
            _brush.Color = Neon.Hsv(180 + Math.Sin(_t * 3) * 30, 1, 1);
            g.DrawString(sub, _sub, _brush, (w - ss.Width) / 2, oy + lh * px2 + 12);

            _brush.Color = Neon.Magenta;
            g.DrawString("DuelPCRustMapHide v1.0  ::  [ gaming pc side ]", _small, _brush, 6, 5);

            // credit, color-cycling, bottom right of the header
            const string credit = "made by RaccoonFacts";
            var cs = g.MeasureString(credit, _small);
            _brush.Color = Neon.Hsv(_t * 200, 0.8, 1);
            g.DrawString(credit, _small, _brush, w - cs.Width - 8, h - cs.Height - 4);

            DrawTitleButton(g, MinRect, "_", _hover == 1);
            DrawTitleButton(g, CloseRect, "X", _hover == 2);
        }

        private void DrawTitleButton(Graphics g, Rectangle r, string text, bool hot)
        {
            _brush.Color = hot ? Neon.Magenta : Color.Black;
            g.FillRectangle(_brush, r);
            _pen.Color = Neon.Magenta;
            g.DrawRectangle(_pen, r);
            _brush.Color = hot ? Color.Black : Neon.Magenta;
            var s = g.MeasureString(text, _small);
            g.DrawString(text, _small, _brush, r.X + (r.Width - s.Width) / 2, r.Y + (r.Height - s.Height) / 2);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            _hover = CloseRect.Contains(e.Location) ? 2 : MinRect.Contains(e.Location) ? 1 : 0;
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = 0; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (CloseRect.Contains(e.Location)) { if (CloseClicked != null) CloseClicked(); }
            else if (MinRect.Contains(e.Location)) { if (MinimizeClicked != null) MinimizeClicked(); }
            else if (DragStarted != null) DragStarted();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _small.Dispose(); _sub.Dispose(); _brush.Dispose(); _pen.Dispose(); }
            base.Dispose(disposing);
        }
    }

    /// <summary>Classic sine scroller with rainbow columns.</summary>
    internal sealed class ScrollerPanel : BufferedPanel
    {
        private readonly bool[,] _mask;
        private readonly SolidBrush _brush = new SolidBrush(Color.White);
        private double _t, _offset;
        private const int Px = 2;

        public ScrollerPanel(string text)
        {
            BackColor = Color.Black;
            using (var f = new Font("Consolas", 12f, FontStyle.Bold, GraphicsUnit.Pixel))
                _mask = Neon.PixelMask(text, f);
        }

        public void Tick(double dt)
        {
            _t += dt;
            _offset += dt * 55;   // source columns per second
            int len = _mask.GetLength(0);
            if (_offset >= len) _offset -= len;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Color.Black);
            int len = _mask.GetLength(0), mh = _mask.GetLength(1);
            int cols = Width / Px + 1;
            int baseY = (Height - mh * Px) / 2;
            for (int c = 0; c < cols; c++)
            {
                int sx = ((int)_offset + c) % len;
                int dy = (int)(Math.Sin(_t * 3 + c * 0.06) * 6);
                _brush.Color = Neon.Hsv(c * 2.5 + _t * 90, 1, 1);
                for (int y = 0; y < mh; y++)
                    if (_mask[sx, y]) g.FillRectangle(_brush, c * Px, baseY + y * Px + dy, Px, Px);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _brush.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>Flat neon button with hover invert.</summary>
    internal sealed class RetroButton : Control
    {
        private bool _hot, _down;
        public Color Accent = Neon.Cyan;

        public RetroButton(string text)
        {
            Text = text;
            Font = Neon.Mono(13);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { _hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hot = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var accent = Enabled ? Accent : Color.FromArgb(60, 60, 70);
            bool fill = Enabled && (_hot || _down);
            using (var bg = new SolidBrush(fill ? accent : Neon.Panel)) g.FillRectangle(bg, ClientRectangle);
            using (var pen = new Pen(accent)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            using (var pen = new Pen(Color.FromArgb(90, accent))) g.DrawRectangle(pen, 2, 2, Width - 5, Height - 5);
            var rect = ClientRectangle;
            if (_down) rect.Offset(1, 1);
            TextRenderer.DrawText(g, "[ " + Text + " ]", Font, rect, fill ? Color.Black : accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    /// <summary>"[X] LABEL" toggle.</summary>
    internal sealed class RetroToggle : Control
    {
        private bool _checked;
        public event EventHandler CheckedChanged;
        public bool Checked
        {
            get { return _checked; }
            set { if (_checked == value) return; _checked = value; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); }
        }

        public RetroToggle(string text)
        {
            Text = text;
            Font = Neon.Mono(12);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        }

        protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Neon.Bg);
            TextRenderer.DrawText(e.Graphics, (_checked ? "[X] " : "[ ] ") + Text, Font, ClientRectangle,
                _checked ? Neon.Lime : Color.FromArgb(120, 140, 120),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    /// <summary>Owner-drawn dark dropdown.</summary>
    internal sealed class RetroCombo : ComboBox
    {
        private const int WM_MOUSEWHEEL = 0x020A;

        public RetroCombo()
        {
            DropDownStyle = ComboBoxStyle.DropDownList;
            FlatStyle = FlatStyle.Flat;
            DrawMode = DrawMode.OwnerDrawFixed;
            BackColor = Neon.Panel;
            ForeColor = Neon.Lime;
            Font = Neon.Mono(13);
            ItemHeight = 18;
            MaxDropDownItems = 14;
        }

        // Swallow scroll wheel unless the user explicitly opened the dropdown —
        // prevents accidental port changes when the mouse drifts over the combo.
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_MOUSEWHEEL && !DroppedDown) return;
            base.WndProc(ref m);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            bool sel = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            var back = sel ? Neon.Magenta : Neon.Panel;
            var fore = !Enabled ? Color.FromArgb(70, 90, 70) : sel ? Color.Black : Neon.Lime;
            using (var b = new SolidBrush(back)) e.Graphics.FillRectangle(b, e.Bounds);
            if (e.Index >= 0)
                TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font, e.Bounds, fore,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>
    /// Built-in music: an original slow 8-bit tune (70 BPM, E minor, electric-piano style lead,
    /// soft chord arps, round bass, brushed hats and a sea-wave swell), generated at runtime.
    /// </summary>
    internal static class Chiptune
    {
        private static SoundPlayer _player;
        private static MemoryStream _wav;

        public static void Play()
        {
            if (_player != null) return;
            _wav = new MemoryStream(Build());
            _player = new SoundPlayer(_wav);
            _player.PlayLooping();
        }

        public static void Stop()
        {
            if (_player != null) { _player.Stop(); _player.Dispose(); _player = null; }
            if (_wav != null) { _wav.Dispose(); _wav = null; }
        }

        private static double Freq(int midi) { return 440.0 * Math.Pow(2, (midi - 69) / 12.0); }

        // soft "e-piano" voice: triangle + a little 12.5% pulse for bite
        private static double EPiano(double ph)
        {
            double tri = 4 * Math.Abs((ph % 1) - 0.5) - 1;
            double pul = (ph * 2 % 1) < 0.125 ? 1 : -1;
            return tri * 0.8 + pul * 0.2;
        }

        private static byte[] Build()
        {
            const int sampleRate = 22050;
            const int releaseSamples = sampleRate / 12;
            const double samplesPerTick = sampleRate * 857142.0 / (1000000.0 * 384);
            int songSamples = (int)System.Math.Round(6144 * samplesPerTick);
            var mix = new double[songSamples + releaseSamples];

            // MIDI start tick, duration in ticks, and note number. All notes have velocity 50.
            (int Start, int Duration, int Pitch)[] notes =
            {
        (   0, 384, 71),
        ( 384,  96, 71),
        ( 480,  96, 67),
        ( 576,  96, 64),
        ( 960,  96, 62),
        (1056,  96, 64),
        (1152,  96, 67),
        (1248,  96, 69),
        (1344,  96, 72),
        (1440,  96, 71),
        (1536, 192, 71),
        (1728,  96, 69),
        (1824,  96, 72),
        (1920,  48, 71),
        (1968,  48, 72),
        (2016,  96, 67),
        (2112,  96, 64),
        (2496,  96, 62),
        (2592,  96, 64),
        (2688,  96, 67),
        (2784,  96, 69),
        (2880,  96, 67),
        (2976,  96, 64),
        (3072, 384, 71),
        (3456,  96, 71),
        (3552,  96, 67),
        (3648,  96, 64),
        (4032,  96, 62),
        (4128,  96, 64),
        (4224,  96, 67),
        (4320,  96, 69),
        (4416,  96, 72),
        (4512,  96, 71),
        (4608, 192, 71),
        (4800,  96, 69),
        (4896,  96, 72),
        (4992,  48, 71),
        (5040,  48, 72),
        (5088,  96, 67),
        (5184,  96, 64),
        (5568,  96, 62),
        (5664,  96, 64),
        (5760,  96, 67),
        (5856,  96, 69),
        (5952,  96, 67),
        (6048,  96, 64),
    };

            foreach (var note in notes)
            {
                int start = (int)System.Math.Round(note.Start * samplesPerTick);
                int end = (int)System.Math.Round((note.Start + note.Duration) * samplesPerTick);
                int heldSamples = end - start;
                double frequency = 440.0 * System.Math.Pow(2.0, (note.Pitch - 69) / 12.0);
                double phaseStep = 2.0 * System.Math.PI * frequency / sampleRate;

                for (int i = 0; i < heldSamples + releaseSamples; i++)
                {
                    double seconds = i / (double)sampleRate;
                    double attack = System.Math.Min(1.0, seconds / 0.004);
                    double decay = System.Math.Exp(-2.4 * seconds);
                    double release = i < heldSamples ? 1.0 : 1.0 - (i - heldSamples) / (double)releaseSamples;
                    double phase = i * phaseStep;
                    double modulation = 0.9 * System.Math.Exp(-9.0 * seconds) * System.Math.Sin(2.0 * phase);
                    mix[start + i] += 0.48 * attack * decay * release * System.Math.Sin(phase + modulation);
                }
            }

            using (var stream = new System.IO.MemoryStream())
            using (var writer = new System.IO.BinaryWriter(stream))
            {
                int padding = mix.Length & 1;
                writer.Write(new byte[] { 82, 73, 70, 70 }); // RIFF
                writer.Write(36 + mix.Length + padding);
                writer.Write(new byte[] { 87, 65, 86, 69, 102, 109, 116, 32 }); // WAVEfmt
                writer.Write(16);
                writer.Write((short)1); // PCM
                writer.Write((short)1); // Mono
                writer.Write(sampleRate);
                writer.Write(sampleRate);
                writer.Write((short)1);
                writer.Write((short)8);
                writer.Write(new byte[] { 100, 97, 116, 97 }); // data
                writer.Write(mix.Length);

                foreach (double sample in mix)
                {
                    double clamped = System.Math.Max(-1.0, System.Math.Min(1.0, sample));
                    writer.Write((byte)(128 + (int)(127 * clamped)));
                }

                if (padding != 0)
                    writer.Write((byte)0);

                writer.Flush();
                return stream.ToArray();
            }
        }

    }
}
