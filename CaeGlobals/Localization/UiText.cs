using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace CaeGlobals
{
    // Only display text goes through this catalog. Culture and storage keys stay invariant.
    public static class UiText
    {
        public const string SystemLanguage = "System language";
        public const string English = "English";
        public const string Korean = "한국어";
        private static Dictionary<string, string> _messages;
        public static bool Enabled => _messages != null;

        public static void Initialize(string language, CultureInfo systemUICulture)
        {
            if (language == SystemLanguage)
                language = systemUICulture.TwoLetterISOLanguageName == "ko" ? Korean : English;
            _messages = language == Korean ? Load("ko") : null;
            MessageBoxManager.OK = Get("OK");
            MessageBoxManager.Cancel = Get("Cancel");
            MessageBoxManager.Abort = Get("Abort");
            MessageBoxManager.Retry = Get("Retry");
            MessageBoxManager.Ignore = Get("Ignore");
            MessageBoxManager.Yes = Get("Yes");
            MessageBoxManager.No = Get("No");
        }

        private static Dictionary<string, string> Load(string code)
        {
            using var stream = typeof(UiText).Assembly.GetManifestResourceStream("CaeGlobals.Localization." + code);
            if (stream == null) return null;
            using var reader = new StreamReader(stream);
            var messages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            while (reader.ReadLine() is string line)
            {
                int separator = line.IndexOf('=');
                while (separator > 0 && line[separator - 1] == '\\')
                    separator = line.IndexOf('=', separator + 1);
                if (separator > 0 && separator < line.Length - 1)
                    messages[line[..separator].Replace(@"\=", "=").Replace(@"\n", Environment.NewLine)] =
                        line[(separator + 1)..].Replace(@"\n", Environment.NewLine);
            }
            return messages;
        }

        // Confirmation prompts may be followed by a list of user-provided names.
        public static string Message(string text)
        {
            if (!Enabled || string.IsNullOrEmpty(text)) return text;
            int end = text.IndexOfAny(['\r', '\n']);
            return end < 0 ? Get(text) : Get(text[..end]) + text[end..];
        }

        public static string Get(string text)
        {
            if (!Enabled || string.IsNullOrEmpty(text)) return text;
            // PropertyGrid sorts by invisible prefixes. Keep them intact.
            int start = 0;
            while (start < text.Length && (text[start] == '\u200B' || text[start] == ' ')) start++;
            string key = text[start..].TrimEnd(' ');
            if (!_messages.TryGetValue(key, out string translated) &&
                (!key.Contains('\n') || !_messages.TryGetValue(key.ReplaceLineEndings(), out translated)))
                return text;
            return text[..start] + translated + text[(start + key.Length)..];
        }
    }
}
