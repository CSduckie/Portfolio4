using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace MirrorOfLife
{
    /// <summary>Authored display phrases, reusable fragments and a bounded result cache.</summary>
    public static class EnglishTextCatalog
    {
        [Serializable] private sealed class Catalog { public Phrase[] entries; }
        [Serializable] private sealed class Phrase { public string source, english; }
        private static Dictionary<string, string> exact;
        private static Phrase[] phrases;
        private static readonly Dictionary<string, string> cache = new Dictionary<string, string>(StringComparer.Ordinal);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            exact = null;
            phrases = null;
            cache.Clear();
        }

        public static bool ContainsChinese(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            foreach (char character in value) if (character >= '\u3400' && character <= '\u9fff') return true;
            return false;
        }
        private static void Load()
        {
            if (exact != null) return;
            exact = new Dictionary<string, string>(StringComparer.Ordinal);
            var asset = Resources.Load<TextAsset>("Localization/EnglishText");
            var catalog = asset != null ? JsonUtility.FromJson<Catalog>(asset.text) : null;
            var authored = catalog != null && catalog.entries != null ? catalog.entries : new Phrase[0];
            foreach (var pair in authored)
                if (!string.IsNullOrEmpty(pair.source)) exact[pair.source] = pair.english ?? "";
            // The icon HUD separates a real key prefix before it draws the action.
            // Derive the corresponding whole action, rather than translating pieces
            // of a sentence and leaving its suffix in the other language.
            foreach (var pair in authored) AddActionVariants(pair);
            phrases = new Phrase[exact.Count];
            int index = 0;
            foreach (var pair in exact) phrases[index++] = new Phrase { source = pair.Key, english = pair.Value };
            Array.Sort(phrases, (a, b) => b.source.Length.CompareTo(a.source.Length));
        }
        private static void AddActionVariants(Phrase phrase)
        {
            if (string.IsNullOrEmpty(phrase.source) || string.IsNullOrEmpty(phrase.english)) return;
            var sourceLines = phrase.source.Split('\n');
            var englishLines = phrase.english.Split('\n');
            if (sourceLines.Length != englishLines.Length) return;
            for (int line = 0; line < sourceLines.Length; line++)
            {
                var sources = Regex.Split(sourceLines[line], @" {3,}");
                var english = Regex.Split(englishLines[line], @" {3,}");
                if (sources.Length != english.Length) continue;
                for (int section = 0; section < sources.Length; section++)
                {
                    string sourceKeys, sourceAction, englishKeys, englishAction;
                    if (!TryKeyAction(sources[section], out sourceKeys, out sourceAction) ||
                        !TryKeyAction(english[section], out englishKeys, out englishAction) ||
                        sourceKeys != englishKeys || !ContainsChinese(sourceAction) || exact.ContainsKey(sourceAction)) continue;
                    exact.Add(sourceAction, englishAction);
                }
            }
        }
        private static bool TryKeyAction(string section, out string keys, out string action)
        {
            keys = action = null;
            section = section.Trim();
            int split = section.IndexOf("  ", StringComparison.Ordinal);
            if (split < 0) split = section.IndexOf(" / ", StringComparison.Ordinal);
            if (split <= 0) return false;
            var prefix = section.Substring(0, split).Trim().TrimEnd('/', ':', '：');
            action = section.Substring(split).Trim().TrimStart('/', ':', '：').TrimStart();
            if (action.Length == 0) return false;
            var tokens = Regex.Split(prefix, @"\s*[/·+]\s*");
            for (int i = 0; i < tokens.Length; i++)
            {
                tokens[i] = CanonicalKey(tokens[i]);
                if (tokens[i] == null) return false;
            }
            keys = string.Join("/", tokens);
            return true;
        }
        private static string CanonicalKey(string value)
        {
            value = value.Trim().ToUpperInvariant();
            switch (value)
            {
                case "空格": case "SPACE": return "SPACE";
                case "鼠标": case "MOUSE": return "MOUSE";
                case "鼠标左键": case "左键": case "CLICK": case "LEFT CLICK": return "LEFTCLICK";
                case "鼠标右键": case "右键": case "RIGHT CLICK": return "RIGHTCLICK";
                case "鼠标中键": case "中键": case "MIDDLE CLICK": return "MIDDLECLICK";
                case "鼠标滚轮": case "滚轮": case "WHEEL": case "SCROLL": return "WHEEL";
                case "退格键": case "BACKSPACE": return "BACKSPACE";
                case "ESC": case "ESCAPE": return "ESC";
                case "ENTER": case "RETURN": return "ENTER";
                case "SHIFT": case "LEFTSHIFT": case "RIGHTSHIFT": return "SHIFT";
                case "CTRL": case "LEFTCTRL": case "RIGHTCTRL": return "CTRL";
                case "ALT": case "LEFTALT": case "RIGHTALT": return "ALT";
                case "WASD": case "TAB": case "UPARROW": case "DOWNARROW": case "LEFTARROW": case "RIGHTARROW": return value;
            }
            if (value.Length == 1 && ((value[0] >= 'A' && value[0] <= 'Z') || (value[0] >= '0' && value[0] <= '9'))) return value;
            int function;
            if (value.Length >= 2 && value[0] == 'F' && int.TryParse(value.Substring(1), out function) && function >= 1 && function <= 12) return value;
            // Do not derive actions from headings such as CHILD / ROUTE 01 or LEVEL / TITLE.
            return null;
        }
        public static string Translate(string source)
        {
            if (string.IsNullOrEmpty(source) || !ContainsChinese(source)) return source;
            Load();
            string result;
            if (exact.TryGetValue(source, out result) || cache.TryGetValue(source, out result)) return result;
            result = source;
            foreach (var pair in phrases)
                if (result.IndexOf(pair.source, StringComparison.Ordinal) >= 0) result = result.Replace(pair.source, pair.english);
            result = result.Replace('：', ':').Replace('（', '(').Replace('）', ')').Replace("，", ", ")
                .Replace("。", ".").Replace("；", "; ").Replace("、", ", ").Replace("…", "...");
            if (cache.Count >= 2048) cache.Clear();
            cache[source] = result;
            return result;
        }
    }
}
