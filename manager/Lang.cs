// KhmerVoice Manager - the app's language: Khmer or English, picked in the header (ខ្មែរ | English).
// Code holds the English text. Khmer comes from lang\km.tsv, which the build puts inside the exe
// ("English<TAB>Khmer" per line; \n \t \\ escapes; # starts a comment). Text missing from the table shows in English.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace KhmerVoiceManager
{
    internal static class L
    {
        /// <summary>True: the app shows Khmer. Set once at start from manager.ini (Language=km|en; Khmer when unset).</summary>
        public static bool Km = true;

        private static Dictionary<string, string> _table;

        /// <summary>The text in the app's language (the English key itself in English mode, or when it has no translation).</summary>
        public static string T(string en)
        {
            if (!Km || string.IsNullOrEmpty(en)) return en;
            string km;
            return Table.TryGetValue(en, out km) ? km : en;
        }

        /// <summary>string.Format with the translated pattern; a translation with broken {0} places falls back to English.</summary>
        public static string F(string en, params object[] args)
        {
            try { return string.Format(T(en), args); }
            catch (FormatException) { return string.Format(en, args); }
        }

        /// <summary>A pair written in the code: Khmer mode shows km (or the table's translation of en when km is empty).</summary>
        public static string Pick(string en, string km)
        {
            if (!Km) return en;
            return string.IsNullOrEmpty(km) ? T(en) : km;
        }

        public static IDictionary<string, string> Table
        {
            get
            {
                if (_table != null) return _table;
                var t = new Dictionary<string, string>(StringComparer.Ordinal);
                try
                {
                    using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("KhmerVoiceManager.km.tsv"))
                        if (s != null) Load(new StreamReader(s, Encoding.UTF8), t);
                }
                catch { }
                return _table = t;
            }
        }

        /// <summary>Reads "English&lt;TAB&gt;Khmer" lines (used for the built-in table, and by the tests for the source file).</summary>
        public static void Load(TextReader r, Dictionary<string, string> into)
        {
            string line;
            while ((line = r.ReadLine()) != null)
            {
                if (line.Length == 0 || line[0] == '#') continue;
                int tab = line.IndexOf('\t');
                if (tab <= 0 || tab == line.Length - 1) continue;
                into[Unescape(line.Substring(0, tab))] = Unescape(line.Substring(tab + 1));
            }
        }

        private static string Unescape(string s)
        {
            if (s.IndexOf('\\') < 0) return s;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    sb.Append(n == 'n' ? '\n' : n == 't' ? '\t' : n == 'r' ? '\r' : n);
                }
                else sb.Append(s[i]);
            }
            return sb.ToString();
        }
    }
}
