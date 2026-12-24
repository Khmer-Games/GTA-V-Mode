// KhmerVoice - Khmer-script subtitles (KhmerVoice.ini [General] KhmerText; menu: Voices > Khmer script subtitles).
// The game's fonts have no Khmer letters, so each line's Khmer text is a picture made from phrases.tsv by
// tools\make_khmer_text.ps1 (KhmerVoice\text\<category>_<n>.png, Koh Santepheap). While a line is spoken (or would be, when its voice
// clip is missing), its picture is drawn above the game's subtitle line, through Script Hook V's texture drawing.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using GTA;
using GTA.UI;

namespace KhmerVoice
{
    public partial class KhmerVoiceScript
    {
        private bool _khmerText = true;
        private CustomSprite _khSprite;
        private int _khUntil;
        private readonly Dictionary<string, Size> _khSizes = new Dictionary<string, Size>(StringComparer.OrdinalIgnoreCase);
        private const float KhmerUnitsPerPx = 32f / 118f;   // a one-line picture (118 px, Koh Santepheap 56 px) is 32 of the game's 720 screen units tall
        private const float KhmerTextBottom = 628f;          // pictures sit on this line, just above the game's subtitle line

        private void LoadKhmerTextSettings(ScriptSettings s)
        {
            _khmerText = s.GetValue("General", "KhmerText", _khmerText);
        }

        private void SetKhmerText(bool on)
        {
            _khmerText = on;
            if (!on) _khSprite = null;
            Notify("Khmer script subtitles: " + (on ? "~g~ON" : "~r~OFF"));
        }

        /// <summary>Shows the Khmer picture of a line for ms milliseconds (replaces the one showing).</summary>
        private void ShowKhmerText(Phrase ph, int ms)
        {
            if (!_khmerText || ph == null || string.IsNullOrEmpty(ph.Category)) return;
            try
            {
                string file = Path.Combine(Path.Combine(_root, "text"), ph.Category + "_" + ph.Index + ".png");
                Size px;
                if (!PngSize(file, out px) || px.Height <= 0) { _khSprite = null; return; }   // no picture: hide the previous line's
                float w = px.Width * KhmerUnitsPerPx, h = px.Height * KhmerUnitsPerPx;   // two-line pictures grow upwards
                float maxW = Screen.ScaledWidth - 60f;
                if (w > maxW) { h = h * maxW / w; w = maxW; }
                _khSprite = new CustomSprite(file, new SizeF(w, h), new PointF(Screen.ScaledWidth / 2f, KhmerTextBottom - h / 2f), Color.White, 0f, true);
                _khUntil = Game.GameTime + ms;
            }
            catch (Exception ex) { _khSprite = null; LogError("khmer-text", ex); }
        }

        /// <summary>Every frame: draws the Khmer picture while its line lasts.</summary>
        private void DrawKhmerText(int now)
        {
            if (_khSprite == null) return;
            if (now >= _khUntil || !_khmerText) { _khSprite = null; return; }
            _khSprite.ScaledDraw();
        }

        /// <summary>Width and height of a PNG from its header (cached).</summary>
        private bool PngSize(string file, out Size size)
        {
            if (_khSizes.TryGetValue(file, out size)) return true;
            size = Size.Empty;
            if (!File.Exists(file)) return false;
            var b = new byte[24];
            using (var fs = File.OpenRead(file)) { if (fs.Read(b, 0, 24) < 24) return false; }
            if (b[1] != 'P' || b[2] != 'N' || b[3] != 'G') return false;
            int w = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
            int h = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
            size = new Size(w, h);
            _khSizes[file] = size;
            return true;
        }
    }
}
