// Language: English is the default, German can be chosen in the settings. Both texts always stand together.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;

namespace WinUtilityTools
{
    public static class Localization
    {
        static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US"), De = CultureInfo.GetCultureInfo("de-DE");
        static readonly Dictionary<string, string[]> Names = Json.Load<Dictionary<string, string[]>>("groups.json");
        static volatile bool german;

        // Applies to the whole program, whatever language Windows runs in.
        public static bool German
        {
            get { return german; }
            set
            {
                german = value;
                CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = Culture;
                Thread.CurrentThread.CurrentCulture = Thread.CurrentThread.CurrentUICulture = Culture;
            }
        }
        public static CultureInfo Culture { get { return german ? De : En; } }

        // Every visible text passes through here. What stays in place after switching is remembered as Func<string>.
        public static string T(string en, string de) { return german ? de : en; }
        public static string T(string[] pair) { return pair[german ? 1 : 0]; }
        public static string Total(int n, string en1, string en, string de1, string de) { return n + " " + (n == 1 ? T(en1, de1) : T(en, de)); }
        // Display name of a group, category or profile. The key from the lists stays the same in both languages.
        public static string Name(string key) { return T(Names[key]); }
        // For commands and addresses in the lists: «englisch|deutsch» in the middle of the text.
        public static string Set(string s) { return s == null ? null : Regex.Replace(s, "«([^|«»]*)\\|([^|«»]*)»", m => m.Groups[german ? 2 : 1].Value); }

        // Without a stored choice English applies, after an update from an older version too. Only reads.
        public static void Read() { German = ValueStore.Read(MainWindow.Settings, "Sprache") == "de"; }
        public static void Remember() { ValueStore.Write(MainWindow.Settings, "Sprache", german ? "de" : "en"); }
    }

    // Error with text in both languages. The message follows the language even if it is only switched later.
    public class UserError : InvalidOperationException
    {
        readonly string en, de;
        public UserError(string en, string de) { this.en = en; this.de = de; }
        public override string Message { get { return Localization.T(en, de); } }
    }
}
