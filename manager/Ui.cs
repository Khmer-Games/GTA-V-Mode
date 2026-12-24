// KhmerVoice Manager - look and feel: colours taken from the Cambodian flag (night blue, red, white as
// Angkor-sandstone ivory), dark or light, and a few owner-drawn controls, because stock WinForms controls can't go dark.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace KhmerVoiceManager
{
    internal static class Theme
    {
        // Set once per window (Apply), before it is built: switching dark/light builds a new window, as the language does.
        public static Color Night;    // window
        public static Color Panel;    // sidebar, sections
        public static Color Raised;   // inputs, banner, selected page
        public static Color Line;     // borders, dividers, switch off
        public static Color Red;      // the one action colour, and the current page
        public static Color Sand;     // text
        public static Color Muted;    // secondary text, Khmer second lines
        public static Color Good;     // status: fine
        public static Color Warn;     // status: needs attention

        /// <summary>True: the light look (manager.ini Theme=light).</summary>
        public static bool Light { get; private set; }

        static Theme() { Apply(false); }

        /// <summary>Dark: night blue with ivory text. Light: Angkor sandstone with night-blue text; the red and the
        /// status colours are deepened so they read on a light page.</summary>
        public static void Apply(bool light)
        {
            Light = light;
            if (light)
            {
                Night = Hex("F4EFE5"); Panel = Hex("FFFCF6"); Raised = Hex("E9E1D1"); Line = Hex("D3C7B1");
                Red = Hex("C8102E"); Sand = Hex("14224A"); Muted = Hex("596583"); Good = Hex("1D8552"); Warn = Hex("A2660A");
            }
            else
            {
                Night = Hex("0D1530"); Panel = Hex("162142"); Raised = Hex("1E2B55"); Line = Hex("2C3C70");
                Red = Hex("E0253A"); Sand = Hex("F1E6D2"); Muted = Hex("A9B3CF"); Good = Hex("46C38A"); Warn = Hex("F2B84B");
            }
        }

        public static Color Hex(string h) { return Color.FromArgb(Convert.ToInt32(h.Substring(0, 2), 16), Convert.ToInt32(h.Substring(2, 2), 16), Convert.ToInt32(h.Substring(4, 2), 16)); }

        public static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static bool HasKhmer(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s) if (c >= '\u1780' && c <= '\u17FF') return true;
            return false;
        }

        private const TextFormatFlags Line1 = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;

        private static readonly Dictionary<string, Size> MeasureCache = new Dictionary<string, Size>();

        /// <summary>TextRenderer.MeasureText, remembered: layout asks for the same words again and again, and
        /// measuring Khmer is slow.</summary>
        public static Size Measure(Font f, string text)
        {
            text = text ?? "";
            string key = f.Name + "\u0001" + f.SizeInPoints.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\u0001" + (int)f.Style + "\u0001" + text;
            Size s;
            if (MeasureCache.TryGetValue(key, out s)) return s;
            s = TextRenderer.MeasureText(text, f, Size.Empty, Line1);
            if (MeasureCache.Count > 20000) MeasureCache.Clear();
            MeasureCache[key] = s;
            return s;
        }

        // English words inside Khmer text ("Story Mode", "BattlEye") are drawn in this family (Google Sans), not in
        // the Khmer font's own serif Latin letters, and sit on the same baseline as the Khmer.
        public static FontFamily LatinFamily;
        private static readonly Dictionary<Font, Font> LatinCache = new Dictionary<Font, Font>();

        private static Font LatinFor(Font khmer)
        {
            Font f;
            if (!LatinCache.TryGetValue(khmer, out f)) { f = new Font(LatinFamily, khmer.SizeInPoints * 0.94f, FontStyle.Regular); LatinCache[khmer] = f; }
            return f;
        }

        private static bool IsKhmerChar(char c)
        {
            return (c >= '\u1780' && c <= '\u17FF') || (c >= '\u19E0' && c <= '\u19FF') || c == '\u200B' || c == '\u200C' || c == '\u200D';
        }

        /// <summary>Chinese, Japanese and Korean letters (car titles can have them): drawn in Windows' own font for them,
        /// at the size of the text around them - otherwise Windows swaps in a much bigger font and they spill over.</summary>
        private static bool IsCjkChar(char c)
        {
            return (c >= '\u2E80' && c <= '\u9FFF') || (c >= '\uAC00' && c <= '\uD7AF') || (c >= '\uF900' && c <= '\uFAFF')
                || (c >= '\uFF00' && c <= '\uFFEF') || (c >= '\u1100' && c <= '\u11FF') || (c >= '\u3130' && c <= '\u318F')
                || (c >= '\uFE10' && c <= '\uFE1F') || (c >= '\uFE30' && c <= '\uFE6F');   // vertical and small forms: ︵ ︶ ﹁
        }

        /// <summary>The text cut into runs: true for Chinese / Japanese / Korean letters (to be written in CjkFontFor),
        /// false for everything else. Used where a native control writes the text (the Activity log).</summary>
        public static List<KeyValuePair<string, bool>> SplitCjk(string text)
        {
            var runs = new List<KeyValuePair<string, bool>>();
            if (string.IsNullOrEmpty(text)) return runs;
            var sb = new StringBuilder();
            bool cur = IsCjkChar(text[0]);
            foreach (char c in text)
            {
                bool k = IsCjkChar(c);
                if (k != cur) { runs.Add(new KeyValuePair<string, bool>(sb.ToString(), cur)); sb.Clear(); cur = k; }
                sb.Append(c);
            }
            runs.Add(new KeyValuePair<string, bool>(sb.ToString(), cur));
            return runs;
        }

        /// <summary>Windows' font for Chinese / Japanese / Korean letters, at the size that fits next to f.</summary>
        public static Font CjkFontFor(Font f) { return CjkFor(f); }

        public static bool HasCjk(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s) if (IsCjkChar(c)) return true;
            return false;
        }

        private static readonly Dictionary<Font, Font> CjkCache = new Dictionary<Font, Font>();

        private static Font CjkFor(Font f)
        {
            Font c;
            if (CjkCache.TryGetValue(f, out c)) return c;
            c = f;
            foreach (string family in new[] { "Microsoft YaHei UI", "Microsoft JhengHei UI", "Yu Gothic UI", "Malgun Gothic" })
            {
                try
                {
                    var t = new Font(family, f.SizeInPoints * 0.92f, FontStyle.Regular);
                    if (t.Name.Equals(family, StringComparison.OrdinalIgnoreCase)) { c = t; break; }
                    t.Dispose();
                }
                catch { }
            }
            CjkCache[f] = c;
            return c;
        }

        private static bool Mixed(string text)
        {
            if (LatinFamily == null || string.IsNullOrEmpty(text)) return false;
            return (HasKhmer(text) && text.Any(c => c < 128 && char.IsLetterOrDigit(c))) || HasCjk(text);
        }

        private enum Script { Latin, Khmer, Cjk }

        private static Script ScriptOf(char c) { return IsKhmerChar(c) ? Script.Khmer : IsCjkChar(c) ? Script.Cjk : Script.Latin; }

        /// <summary>Runs of one script each; spaces stay with the run before them.</summary>
        private static List<KeyValuePair<string, Script>> Runs(string text)
        {
            var runs = new List<KeyValuePair<string, Script>>();
            var sb = new StringBuilder();
            Script? cur = null;
            foreach (char c in text)
            {
                if (c != ' ')
                {
                    Script k = ScriptOf(c);
                    if (cur == null) cur = k;
                    else if (k != cur.Value) { runs.Add(new KeyValuePair<string, Script>(sb.ToString(), cur.Value)); sb.Clear(); cur = k; }
                }
                sb.Append(c);
            }
            if (sb.Length > 0) runs.Add(new KeyValuePair<string, Script>(sb.ToString(), cur ?? Script.Khmer));
            return runs;
        }

        /// <summary>The font a Khmer or Chinese / Japanese / Korean run is drawn in (English runs: LatinOf).</summary>
        private static Font RunFont(Script s, Font f) { return s == Script.Cjk ? CjkFor(f) : f; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct TEXTMETRIC
        {
            public int tmHeight, tmAscent, tmDescent, tmInternalLeading, tmExternalLeading, tmAveCharWidth, tmMaxCharWidth, tmWeight, tmOverhang, tmDigitizedAspectX, tmDigitizedAspectY;
            public char tmFirstChar, tmLastChar, tmDefaultChar, tmBreakChar;
            public byte tmItalic, tmUnderlined, tmStruckOut, tmPitchAndFamily, tmCharSet;
        }
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] private static extern bool GetTextMetrics(IntPtr hdc, out TEXTMETRIC tm);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
        private static readonly Dictionary<Font, int> AscentCache = new Dictionary<Font, int>();

        /// <summary>The ascent GDI (TextRenderer) really draws with; .NET's own cell ascent differs for some fonts.</summary>
        private static int Ascent(Font f)
        {
            int a;
            if (AscentCache.TryGetValue(f, out a)) return a;
            a = (int)Math.Round(f.FontFamily.GetCellAscent(f.Style) * (f.SizeInPoints * 96f / 72f) / f.FontFamily.GetEmHeight(f.Style));
            try
            {
                using (var bmp = new Bitmap(1, 1))
                using (var g = Graphics.FromImage(bmp))
                {
                    IntPtr hdc = g.GetHdc(), hf = f.ToHfont();
                    IntPtr old = SelectObject(hdc, hf);
                    TEXTMETRIC tm;
                    if (GetTextMetrics(hdc, out tm)) a = tm.tmAscent;
                    SelectObject(hdc, old);
                    DeleteObject(hf);
                    g.ReleaseHdc(hdc);
                }
            }
            catch { }
            AscentCache[f] = a;
            return a;
        }

        /// <summary>A run's width; its trailing spaces use the (narrower) Latin space.</summary>
        private static int RunWidth(string run, Font f, Font lat)
        {
            string core = run.TrimEnd(' ');
            int spaces = run.Length - core.Length;
            // MeasureText adds 10-14 px of slack to every piece with these fonts; the true advance is twice minus once
            int w = core.Length > 0 ? Measure(f, core + core).Width - Measure(f, core).Width : 0;
            if (spaces > 0) w += spaces * (Measure(lat, "a a").Width - Measure(lat, "aa").Width);
            return w;
        }

        /// <summary>English words inside Khmer text use Google Sans; text with no Khmer keeps its own font.</summary>
        private static Font LatinOf(string text, Font f) { return HasKhmer(text) ? LatinFor(f) : f; }

        private static int MixedWidth(string text, Font f)
        {
            Font lat = LatinOf(text, f);
            return Runs(text).Sum(r => RunWidth(r.Key, r.Value == Script.Latin ? lat : RunFont(r.Value, f), lat));
        }

        private static void DrawMixed(Graphics g, string text, Font f, Rectangle slot, Color c, bool center)
        {
            Font lat = LatinOf(text, f);
            var runs = Runs(text);
            float baseline;
            if (!HasCjk(text))
            {
                int natural = Measure(f, text).Height;   // Khmer with English words: as it always was
                baseline = slot.Y + (slot.Height - natural) / 2f + Ascent(f);
            }
            else
            {
                // the line's height is the tallest font's: centre that, and put every run on one baseline. English runs count
                // as the text's own font here, as in the branch above: Google Sans' tall line box would lift Khmer lines.
                var fonts = runs.Select(r => RunFont(r.Value, f)).Distinct().ToList();
                int asc = fonts.Max(x => Ascent(x)), desc = fonts.Max(x => Measure(x, "Ag国").Height - Ascent(x));
                baseline = slot.Y + (slot.Height - (asc + desc)) / 2f + asc;
            }
            int x0 = center ? slot.X + (slot.Width - MixedWidth(text, f)) / 2 : slot.X;
            foreach (var r in runs)
            {
                Font rf = r.Value == Script.Latin ? lat : RunFont(r.Value, f);
                string core = r.Key.TrimEnd(' ');
                if (core.Length > 0) TextRenderer.DrawText(g, core, rf, new Point(x0, (int)Math.Round(baseline - Ascent(rf))), c, Line1);
                x0 += RunWidth(r.Key, rf, lat);
            }
        }

        /// <summary>Height one line of this text needs. Google Sans reports a very tall line box, so Latin text is
        /// sized from its point size; Khmer (vowels and subscripts stack) keeps its real height.</summary>
        public static int LineHeight(Font f, string text, float spacing = 1.32f)
        {
            if (HasCjk(text))
            {
                // the Chinese / Japanese / Korean font's own height, or the text's usual height if that is taller
                int latin = (int)Math.Round(f.SizeInPoints * 96f / 72f * spacing);
                int cjk = (int)Math.Round(Measure(CjkFor(f), "国Ag").Height * 1.12f);
                return HasKhmer(text) ? Math.Max(Measure(f, new string(text.Where(ch => !IsCjkChar(ch)).ToArray())).Height, cjk) : Math.Max(latin, cjk);
            }
            int natural = Measure(f, string.IsNullOrEmpty(text) ? "Ag" : text).Height;
            if (HasKhmer(text)) return natural;
            return Math.Min(natural, (int)Math.Round(f.SizeInPoints * 96f / 72f * spacing));
        }

        public static int TextWidth(Font f, string text)
        {
            if (Mixed(text)) return MixedWidth(text, f);
            return Measure(f, text).Width;
        }

        /// <summary>Draws one line of text centred vertically in a slot of LineHeight.</summary>
        public static void DrawLine(Graphics g, string text, Font f, Rectangle slot, Color c, TextFormatFlags align = TextFormatFlags.Left)
        {
            if (Mixed(text)) { DrawMixed(g, text, f, slot, c, (align & TextFormatFlags.HorizontalCenter) != 0); return; }
            int natural = Measure(f, string.IsNullOrEmpty(text) ? "Ag" : text).Height;
            TextRenderer.DrawText(g, text, f, new Rectangle(slot.X, slot.Y + (slot.Height - natural) / 2, slot.Width, natural), c, align | Line1);
        }

        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] private static extern int SetWindowTheme(IntPtr hwnd, string app, string idList);

        /// <summary>Title bar to match: dark or light (Windows 10 20H1+), in the window colour (Windows 11).</summary>
        public static void DarkTitleBar(Form f)
        {
            try
            {
                int on = Light ? 0 : 1;
                if (DwmSetWindowAttribute(f.Handle, 20, ref on, 4) != 0) DwmSetWindowAttribute(f.Handle, 19, ref on, 4);
                int caption = Night.R | (Night.G << 8) | (Night.B << 16);   // COLORREF
                DwmSetWindowAttribute(f.Handle, 35, ref caption, 4);
            }
            catch { }
        }

        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr LoadLibrary(string name);

        /// <summary>Stops a RichTextBox from choosing its own fonts (it would put Khmer or Chinese in other fonts and sizes
        /// than the ones the app sets per run).</summary>
        public static void NoAutoFont(RichTextBox box)
        {
            EventHandler apply = (s, e) =>
            {
                try
                {
                    IntPtr h = ((Control)s).Handle;
                    long opts = SendMessage(h, 0x0479 /* EM_GETLANGOPTIONS */, IntPtr.Zero, IntPtr.Zero).ToInt64();
                    opts &= ~(0x0002L /* IMF_AUTOFONT */ | 0x0010L /* IMF_AUTOFONTSIZEADJUST */);
                    SendMessage(h, 0x0478 /* EM_SETLANGOPTIONS */, IntPtr.Zero, new IntPtr(opts));
                }
                catch { }
            };
            if (box.IsHandleCreated) apply(box, EventArgs.Empty);
            box.HandleCreated += apply;
        }

        /// <summary>Shows the last line of a text box, focused or not.</summary>
        public static void ScrollToEnd(TextBoxBase box)
        {
            try { if (box.IsHandleCreated) SendMessage(box.Handle, 0x0115 /* WM_VSCROLL */, new IntPtr(7) /* SB_BOTTOM */, IntPtr.Zero); } catch { }
        }

        /// <summary>Scrollbars and dropdown lists of a native control in the app's look: dark ones in the dark look
        /// (no effect on older Windows), Windows' own light ones in the light look.</summary>
        public static void DarkNative(Control c, string theme = "DarkMode_Explorer")
        {
            if (Light) theme = theme == "DarkMode_CFD" ? "CFD" : "Explorer";
            EventHandler apply = (s, e) => { try { SetWindowTheme(((Control)s).Handle, theme, null); } catch { } };
            if (c.IsHandleCreated) apply(c, EventArgs.Empty);
            c.HandleCreated += apply;
        }

        public static void StyleCombo(ComboBox cb, Font font)
        {
            cb.FlatStyle = FlatStyle.Flat;
            cb.BackColor = Raised;
            cb.ForeColor = Sand;
            cb.Font = font;
            cb.DrawMode = DrawMode.OwnerDrawFixed;
            cb.ItemHeight = Math.Max(24, font.Height + 8);
            cb.DrawItem += (s, e) =>
            {
                if (e.Index < 0)
                {
                    using (var b = new SolidBrush(Raised)) e.Graphics.FillRectangle(b, e.Bounds);
                    return;
                }
                bool sel = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
                using (var b = new SolidBrush(sel ? Line : Raised)) e.Graphics.FillRectangle(b, e.Bounds);
                var r = new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, cb.GetItemText(cb.Items[e.Index]), e.Font, r, Sand,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };
            cb.GotFocus += (s, e) => cb.Invalidate();
            cb.LostFocus += (s, e) => cb.Invalidate();
            DarkNative(cb, "DarkMode_CFD");
        }
    }

    /// <summary>A dropdown whose border and arrow button are dark too: Windows draws those parts itself (white), so
    /// they are painted over after every paint. Keyboard focus shows as a light border.</summary>
    internal class DarkCombo : ComboBox
    {
        private const int WM_PAINT = 0x000F, WM_PRINTCLIENT = 0x0318;
        private bool _hover;

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnDropDownClosed(EventArgs e) { Invalidate(); base.OnDropDownClosed(e); }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WM_PAINT)
                using (var g = Graphics.FromHwnd(Handle)) PaintChrome(g);
            else if (m.Msg == WM_PRINTCLIENT && m.WParam != IntPtr.Zero)
                using (var g = Graphics.FromHdc(m.WParam)) PaintChrome(g);
        }

        private void PaintChrome(Graphics g)
        {
            Color back = Parent != null ? Parent.BackColor : Theme.Panel;
            int bw = SystemInformation.VerticalScrollBarWidth + 4;
            var button = new Rectangle(Width - bw - 2, 2, bw, Height - 4);
            using (var b = new SolidBrush(_hover || DroppedDown ? Theme.Mix(Theme.Raised, Theme.Line, 0.7f) : Theme.Raised)) g.FillRectangle(b, button);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cx = button.X + button.Width / 2f, cy = Height / 2f;
            using (var p = new Pen(Enabled ? Theme.Sand : Theme.Muted, 1.6f))
                g.DrawLines(p, new[] { new PointF(cx - 4.5f, cy - 2f), new PointF(cx, cy + 2.5f), new PointF(cx + 4.5f, cy - 2f) });
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Theme.Round(r, 6))
            {
                using (var outside = new Region(new Rectangle(0, 0, Width, Height)))
                using (var b = new SolidBrush(back))
                {
                    outside.Exclude(path);
                    g.FillRegion(b, outside);   // round corners on the window behind
                }
                using (var inner = Theme.Round(new RectangleF(1.5f, 1.5f, Width - 3.5f, Height - 3.5f), 5))
                using (var p = new Pen(Theme.Raised, 2f)) g.DrawPath(p, inner);   // covers Windows' own light inner edge
                using (var p = new Pen(Focused ? Theme.Sand : Theme.Line)) g.DrawPath(p, path);
            }
        }
    }

    /// <summary>A rounded panel: page sections, the status banner, list rows.</summary>
    internal class Card : Panel
    {
        public int Radius = 10;
        public Color Fill = Theme.Panel;
        public Color Border = Color.Empty;
        public Color Stripe = Color.Empty;   // a coloured edge on the left (the status banner)

        public Card()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Padding = new Padding(18, 14, 18, 14);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent != null ? Parent.BackColor : Theme.Night);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Theme.Round(r, Radius))
            {
                using (var b = new SolidBrush(Fill)) g.FillPath(b, path);
                if (Stripe != Color.Empty)
                {
                    g.SetClip(path);
                    using (var b = new SolidBrush(Stripe)) g.FillRectangle(b, 0, 0, 5, Height);
                    g.ResetClip();
                }
                if (Border != Color.Empty) using (var pen = new Pen(Border)) g.DrawPath(pen, path);
            }
        }

        public override Color BackColor { get { return Fill; } set { Fill = value; Invalidate(); } }
    }

    internal enum ButtonKind { Primary, Secondary, Quiet }

    /// <summary>A rounded button with an optional Khmer second line under the English text.</summary>
    internal class ModernButton : Button
    {
        private ButtonKind _kind = ButtonKind.Secondary;
        private bool _hover, _down;
        private string _subText = "";
        public Font SubFont;

        /// <summary>The Khmer second line; changing it re-sizes the button.</summary>
        public string SubText
        {
            get { return _subText; }
            set { _subText = value ?? ""; if (AutoSize && Parent != null) Parent.PerformLayout(this, "Text"); Invalidate(); }
        }

        public ModernButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            Margin = new Padding(0, 0, 10, 10);
        }

        public ButtonKind Kind { get { return _kind; } set { _kind = value; Invalidate(); } }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        private Padding Pad { get { return _kind == ButtonKind.Quiet ? new Padding(10, 6, 10, 6) : new Padding(18, 10, 18, 10); } }

        private bool Two { get { return !string.IsNullOrEmpty(SubText) && SubFont != null; } }

        public override Size GetPreferredSize(Size proposed)
        {
            int w = Theme.TextWidth(Font, Text), h = Theme.LineHeight(Font, Text, 1.4f);
            if (Two) { w = Math.Max(w, Theme.TextWidth(SubFont, SubText)); h += Theme.LineHeight(SubFont, SubText); }
            return new Size(w + Pad.Horizontal, h + Pad.Vertical);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Night);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color fill, border = Color.Empty, text = Theme.Sand, sub = Theme.Muted;
            switch (_kind)
            {
                case ButtonKind.Primary:
                    fill = _down ? Theme.Mix(Theme.Red, Color.Black, 0.24f) : _hover ? Theme.Mix(Theme.Red, Color.Black, 0.12f) : Theme.Red;
                    text = Color.White; sub = Color.White;
                    break;
                case ButtonKind.Quiet:
                    fill = _hover ? Theme.Raised : (Parent != null ? Parent.BackColor : Theme.Night);
                    text = _hover ? Theme.Sand : Theme.Muted;
                    break;
                default:
                    fill = _down ? Theme.Line : _hover ? Theme.Mix(Theme.Raised, Theme.Line, 0.6f) : Theme.Raised;
                    border = Theme.Line;
                    break;
            }
            if (!Enabled)
            {
                // on a light page a red button fades towards pink: keep its white words and fade the red less, so they stay readable
                bool keepWhite = _kind == ButtonKind.Primary && Theme.Light;
                fill = Theme.Mix(fill, Parent != null ? Parent.BackColor : Theme.Night, keepWhite ? 0.45f : 0.55f);
                if (!keepWhite) { text = Theme.Mix(text, fill, 0.5f); sub = Theme.Mix(sub, fill, 0.5f); }
            }
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Theme.Round(r, _kind == ButtonKind.Quiet ? 6 : 8))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                if (border != Color.Empty) using (var p = new Pen(border)) g.DrawPath(p, path);
                if (Focused && ShowFocusCues)
                    using (var p = new Pen(Theme.Sand, 2)) using (var fp = Theme.Round(new RectangleF(2, 2, Width - 5, Height - 5), 6)) g.DrawPath(p, fp);
            }
            int th = Theme.LineHeight(Font, Text, 1.4f), sh = Two ? Theme.LineHeight(SubFont, SubText) : 0;
            int top = (Height - th - sh) / 2;
            Theme.DrawLine(g, Text, Font, new Rectangle(0, top, Width, th), text, TextFormatFlags.HorizontalCenter);
            if (Two) Theme.DrawLine(g, SubText, SubFont, new Rectangle(0, top + th, Width, sh), sub, TextFormatFlags.HorizontalCenter);
        }
    }

    /// <summary>An on/off switch; still a CheckBox, so the settings code reads .Checked as before.</summary>
    internal class ToggleSwitch : CheckBox
    {
        public ToggleSwitch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoSize = false;
            Size = new Size(46, 26);
            Cursor = Cursors.Hand;
            Text = "";
        }

        protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Panel);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var track = new RectangleF(1, 3, Width - 3, Height - 7);
            using (var path = Theme.Round(track, track.Height / 2))
            using (var b = new SolidBrush(Checked ? Theme.Red : Theme.Line)) g.FillPath(b, path);
            float k = track.Height - 6;
            float x = Checked ? track.Right - k - 3 : track.X + 3;
            using (var b = new SolidBrush(Checked ? Color.White : Theme.Muted)) g.FillEllipse(b, x, track.Y + 3, k, k);
            if (Focused && ShowFocusCues)
                using (var p = new Pen(Theme.Sand, 1.5f)) using (var fp = Theme.Round(new RectangleF(0, 1, Width - 1, Height - 3), (Height - 3) / 2f)) g.DrawPath(p, fp);
        }
    }

    /// <summary>A sidebar entry: English name with the Khmer name under it; the current page gets a red bar.</summary>
    internal class NavItem : Control
    {
        private bool _selected, _hover;
        public string KhmerText = "";
        public Font KhmerFont;

        public NavItem()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
            Height = 58;
            TabStop = true;
        }

        public bool Selected { get { return _selected; } set { _selected = value; Invalidate(); } }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); base.OnKeyDown(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Panel);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (_selected || _hover)
                using (var path = Theme.Round(new RectangleF(8.5f, 3.5f, Width - 17, Height - 7), 8))
                using (var b = new SolidBrush(_selected ? Theme.Raised : Theme.Mix(Theme.Panel, Theme.Raised, 0.5f))) g.FillPath(b, path);
            if (_selected) using (var b = new SolidBrush(Theme.Red)) g.FillRectangle(b, 8, 14, 4, Height - 28);
            if (Focused) using (var p = new Pen(Theme.Muted)) using (var fp = Theme.Round(new RectangleF(8.5f, 3.5f, Width - 17, Height - 7), 8)) g.DrawPath(p, fp);
            int th = Theme.LineHeight(Font, Text, 1.4f), kh = KhmerFont == null ? 0 : Theme.LineHeight(KhmerFont, KhmerText);
            int top = (Height - th - kh) / 2;
            Theme.DrawLine(g, Text, Font, new Rectangle(26, top, Width - 30, th), _selected ? Theme.Sand : Theme.Mix(Theme.Sand, Theme.Muted, 0.45f));
            if (KhmerFont != null) Theme.DrawLine(g, KhmerText, KhmerFont, new Rectangle(26, top + th, Width - 30, kh), Theme.Muted);
        }
    }

    /// <summary>A thin bar showing how many voice lines a voice has.</summary>
    internal class Meter : Control
    {
        public int Value, Max = 1;
        public Color Bar = Theme.Good;

        public Meter()
        {
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 6;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Panel);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0, 0, Width - 1, Height - 1);
            using (var p = Theme.Round(r, r.Height / 2)) using (var b = new SolidBrush(Theme.Line)) g.FillPath(b, p);
            float w = Max <= 0 ? 0 : Math.Min(1f, Value / (float)Max) * (Width - 1);
            if (w >= Height)
                using (var p = Theme.Round(new RectangleF(0, 0, w, Height - 1), r.Height / 2)) using (var b = new SolidBrush(Bar)) g.FillPath(b, p);
        }
    }

    /// <summary>Text that wraps with even line spacing (Windows' own wrapping gives Google Sans very wide gaps).
    /// Wraps at MaximumSize.Width and sizes itself to the text.</summary>
    internal class Para : Control
    {
        public float LineSpacing = 1.42f;

        public Para()
        {
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        private int LineHeight { get { return Theme.LineHeight(Font, Text, LineSpacing); } }

        private const TextFormatFlags Flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;

        private System.Collections.Generic.List<string> _lines;
        private int _linesWidth = -1;
        private string _linesText;
        private Font _linesFont;

        private System.Collections.Generic.List<string> Lines(int width)
        {
            if (_lines != null && width == _linesWidth && ReferenceEquals(Text, _linesText) && ReferenceEquals(Font, _linesFont)) return _lines;
            var lines = new System.Collections.Generic.List<string>();
            foreach (string para in (Text ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                string line = "";
                foreach (string word in para.Split(' '))
                {
                    string next = line.Length == 0 ? word : line + " " + word;
                    if (line.Length > 0 && Theme.TextWidth(Font, next) > width) { lines.Add(line); line = word; }
                    else line = next;
                    // one word wider than the line (a long path, Khmer without spaces): break it between text elements
                    while (Theme.TextWidth(Font, line) > width)
                    {
                        var parts = new System.Collections.Generic.List<string>();
                        var en = System.Globalization.StringInfo.GetTextElementEnumerator(line);
                        while (en.MoveNext())
                        {
                            string el = (string)en.Current;
                            // a coeng (U+17D2) or ZWJ joins the next element: Khmer subscripts stay with their consonant
                            if (parts.Count > 0 && (parts[parts.Count - 1].EndsWith("\u17D2", StringComparison.Ordinal) || parts[parts.Count - 1].EndsWith("\u200D", StringComparison.Ordinal))) parts[parts.Count - 1] += el;
                            else parts.Add(el);
                        }
                        string head = "";
                        int n = 0;
                        while (n < parts.Count && (head.Length == 0 || Theme.TextWidth(Font, head + parts[n]) <= width)) head += parts[n++];
                        if (n >= parts.Count) break;
                        lines.Add(head);
                        line = line.Substring(head.Length).TrimStart(' ');
                    }
                }
                lines.Add(line);
            }
            _lines = lines; _linesWidth = width; _linesText = Text; _linesFont = Font;
            return lines;
        }

        private int WrapWidth { get { return MaximumSize.Width > 0 ? MaximumSize.Width : 4000; } }

        public override Size GetPreferredSize(Size proposed)
        {
            var lines = Lines(WrapWidth);
            int w = 1;
            foreach (string l in lines) w = Math.Max(w, Theme.TextWidth(Font, l) + 2);
            return new Size(Math.Min(w, WrapWidth), lines.Count * LineHeight);
        }

        private void Fit() { if (AutoSize) Size = GetPreferredSize(Size.Empty); Invalidate(); }

        public override bool AutoSize { get { return base.AutoSize; } set { base.AutoSize = value; Fit(); } }
        public override Size MaximumSize { get { return base.MaximumSize; } set { base.MaximumSize = value; Fit(); } }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Fit(); }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Fit(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Night);
            int lh = LineHeight;
            var lines = Lines(Math.Max(20, Width));
            for (int i = 0; i < lines.Count; i++)
                Theme.DrawLine(g, lines[i], Font, new Rectangle(0, i * lh, Width + 4, lh), ForeColor);
        }
    }

    /// <summary>A small filled circle (status rows).</summary>
    internal class Dot : Control
    {
        public Color Colour = Theme.Good;

        public Dot()
        {
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Size = new Size(10, 10);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent != null ? Parent.BackColor : Theme.Panel);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(Colour)) e.Graphics.FillEllipse(b, 0, 0, Width - 1, Height - 1);
        }
    }
}

namespace KhmerVoiceManager
{
    /// <summary>The Activity log: Windows' current rich edit control (msftedit, RICHEDIT50W), which shapes Khmer properly;
    /// .NET's default one (riched20) breaks Khmer words apart.</summary>
    internal sealed class LogTextBox : System.Windows.Forms.RichTextBox
    {
        private static readonly bool HasMsftedit = Theme.LoadLibrary("msftedit.dll") != System.IntPtr.Zero;
        protected override System.Windows.Forms.CreateParams CreateParams
        {
            get { var cp = base.CreateParams; if (HasMsftedit) cp.ClassName = "RICHEDIT50W"; return cp; }
        }
    }
}
