using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;

namespace TS4Launcher
{
    public static class Localization
    {
        public static readonly string[] Codes = { "es", "en", "pt", "fr", "it" };
        public static readonly string[] Names = { "Español", "English", "Português", "Français", "Italiano" };
        private static readonly string[] Columns = { "es", "pt", "fr", "it" };
        private static readonly Dictionary<string, string[]> catalog = Load();

        private static Dictionary<string, string[]> Load()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("locales.json"))
            using (var reader = new StreamReader(stream))
                return new JavaScriptSerializer().Deserialize<Dictionary<string, string[]>>(reader.ReadToEnd());
        }

        public static string Normalize(string language)
        {
            var value = String.IsNullOrWhiteSpace(language) ? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName : language;
            value = value.Split('-', '_')[0].ToLowerInvariant();
            return Codes.Contains(value) ? value : "en";
        }

        public static string Text(string language, string source)
        {
            if (String.IsNullOrEmpty(source)) return source;
            var code = Normalize(language);
            int column = Array.IndexOf(Columns, code);
            if (column < 0) return source;
            string[] values;
            if (column >= 0 && catalog.TryGetValue(source, out values)) return values[column];
            int newline = source.IndexOf('\n');
            if (newline >= 0) return Text(code, source.Substring(0, newline)) + source.Substring(newline);
            foreach (var prefix in new[] { "Verifying ", "Installing ", "Installed  ", "Available  " })
                if (source.StartsWith(prefix, StringComparison.Ordinal))
                    return Text(code, prefix) + source.Substring(prefix.Length);
            return source;
        }

        public static string Notes(string language, Release release)
        {
            var code = Normalize(language);
            string notes;
            if (release == null) return Text(code, "Import or install a build first.");
            if (release.NotesLocalized != null && release.NotesLocalized.TryGetValue(code, out notes) && !String.IsNullOrWhiteSpace(notes))
                return notes;
            return Text(code, release.Notes);
        }

        public static void ValidateCatalog()
        {
            foreach (var row in catalog)
                if (row.Value == null || row.Value.Length != Columns.Length || row.Value.Any(String.IsNullOrWhiteSpace))
                    throw new InvalidDataException("Incomplete launcher translation: " + row.Key);
        }

        public static bool HasTranslation(string source) { return catalog.ContainsKey(source); }
    }
}
