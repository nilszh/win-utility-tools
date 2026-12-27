// Size, contrast and use without a mouse. The quick checks measure colors and stored values, the runs "access-…" go through the whole window.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;

namespace WinUtilityTools
{
    public static partial class Tests
    {
        // ---------- Quick checks ----------
        static void AccessibilityChecks()
        {
            Is(string.Join(" ", Accessibility.Levels) == "80 90 100 110 125 150 175 200", "steps from 80 to 200 %");
            foreach (var w in new[] { null, "", "x", "0", "-100", "99", "300", "1e2" }) Is(Accessibility.ReadSize(w) == 100, "unusable size counts as 100 %: " + w); foreach (var n in Accessibility.Levels) Is(Accessibility.ReadSize(n.ToString()) == n, "size read: " + n);
            var destination = new List<int> { 80 }; while (Accessibility.Next(destination.Last(), 1) != destination.Last() && destination.Count < 20) destination.Add(Accessibility.Next(destination.Last(), 1)); Is(destination.SequenceEqual(Accessibility.Levels), "plus goes through all steps: " + string.Join(" ", destination));
            var source = new List<int> { 200 }; while (Accessibility.Next(source.Last(), -1) != source.Last() && source.Count < 20) source.Add(Accessibility.Next(source.Last(), -1)); Is(source.SequenceEqual(Accessibility.Levels.Reverse()), "minus goes through all steps: " + string.Join(" ", source));
            Action<Key, ModifierKeys, int?> key = (k, m, expected) => Is(Accessibility.Direction(k, m) == expected, "shortcut " + m + " + " + k);
            foreach (var m in new[] { ModifierKeys.Control, ModifierKeys.Control | ModifierKeys.Shift }) { key(Key.OemPlus, m, 1); key(Key.Add, m, 1); key(Key.OemMinus, m, -1); key(Key.Subtract, m, -1); key(Key.D0, m, 0); key(Key.NumPad0, m, 0); key(Key.A, m, null); }
            foreach (var m in new[] { ModifierKeys.None, ModifierKeys.Shift, ModifierKeys.Alt, ModifierKeys.Control | ModifierKeys.Alt /* AltGr */, ModifierKeys.Control | ModifierKeys.Windows }) foreach (var k in new[] { Key.OemPlus, Key.OemMinus, Key.D0 }) key(k, m, null);
            // Known values so that the measurement itself is right.
            Is(Math.Abs(Accessibility.Contrast(Colors.White, Colors.Black) - 21) < .001 && Math.Abs(Accessibility.Contrast(Color.FromRgb(0x76, 0x76, 0x76), Colors.White) - 4.54) < .01 && Accessibility.Contrast(Colors.Red, Colors.Red) == 1, "contrast measured correctly");
            ColorValues();
        }

        // All colors with every accent color, normal and with high contrast, plus contrast themes of Windows.
        static void ColorValues()
        {
            var real = Accessibility.SystemPalette; var smallest = new Dictionary<string, double>();
            try
            {
                foreach (var high in new[] { false, true })
                {
                    Accessibility.SystemPalette = () => null;
                    foreach (var a in MainWindow.Accents.Keys)
                    { var k = high ? "high contrast" : "normal"; var r = new ResourceDictionary(); MainWindow.Paint(r, a, high); var w = Values(r, high, k + ", " + a); double old; smallest[k] = smallest.TryGetValue(k, out old) ? Math.Min(old, w) : w; }
                }
                // The four contrast themes of Windows 11 and one with an unreadable selection.
                foreach (var d in ContrastThemes)
                {
                    var c = d.Value.Split(' ').Select(x => (Color)ColorConverter.ConvertFromString(x)).ToArray(); Accessibility.SystemPalette = () => c;
                    foreach (var a in MainWindow.Accents.Keys)
                    {
                        var r = new ResourceDictionary(); MainWindow.Paint(r, a); Values(r, true, "Windows theme " + d.Key + ", " + a);
                        Is(Tint((Brush)r["Bg"]) == c[0] && Tint((Brush)r["Text"]) == c[1] && Tint((Brush)r["Muted"]) == c[1] && Tint((Brush)r["Border"]) == c[1], "colors taken over from Windows: " + d.Key + ", " + a);
                        Is(r.Values.OfType<SolidColorBrush>().Select(b => b.Color).Where(x => x.A > 0 && x != Colors.White && x != Colors.Black).All(c.Contains), "no colors of our own next to the contrast theme: " + d.Key + ", " + a);
                    }
                }
            }
            finally { Accessibility.SystemPalette = real; }
            if (!Localization.German) Console.WriteLine("smallest text contrast: " + string.Join(", ", smallest.Select(k => k.Key + " " + k.Value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))));
        }
        static readonly Dictionary<string, string> ContrastThemes = new Dictionary<string, string> { { "Wasser", "#202020 #ffffff #8ee3f0 #263b50" }, { "Dusk", "#2d3236 #ffffff #a1bfde #212d3b" }, { "Nachthimmel", "#000000 #ffffff #d6b4fd #2b2b2b" }, { "Desert", "#fffaef #3d3d3d #903909 #fff5e3" }, { "weak selection", "#000000 #ffff00 #202020 #303030" } };
        // Text 4.5:1, with high contrast 7:1. Borders and glyphs 3:1. Returns the smallest text value.
        static double Values(ResourceDictionary r, bool high, string wo)
        {
            var expected = high ? 7.0 : 4.5; if (wo.StartsWith("Windows")) expected = 4.5; /* Windows decides how strong a theme is. */ var min = 99.0;
            Action<string, double, string> check = (front, s, back) => { foreach (var h in back.Split(' ')) { var w = Accessibility.Contrast(Tint((Brush)r[front]), Tint((Brush)r[h])); if (s >= 4.5) min = Math.Min(min, w); Is(w >= s, "contrast " + wo + ": " + front + " on " + h + " " + w.ToString("0.00") + " instead of " + s); } };
            check("Text", expected, "Bg Surface Surface2 Raised Btn BtnHover BtnPressed Hover Soft NavHere NavHover RowSurface RedZone RedSoft"); check("Muted", expected, "Bg Surface Raised Btn BtnHover BtnPressed Hover Soft RowSurface RedSoft NavHover");
            check("Accent", expected, "Bg Surface Raised Hover Soft NavHere NavHover RowSurface"); check("OnAccent", expected, "Accent AccentHover"); check("OnRed", expected, "Red RedHover"); check("Yellow", expected, "YellowZone"); check("Red", expected, "RedZone RedSoft Raised Bg Hover NavHover RowSurface"); check("Red", expected, "BtnHover BtnPressed");
            check("Accent", 3, "Btn BtnHover BtnPressed RedSoft"); check("Muted", 3, "Surface Raised Surface2"); check("Fk", 3, "Bg Surface Raised Btn Soft NavHere RowSurface"); check("Glyph", 3, "Bg NavHere NavHover");
            if (high) { check("Border", 3, "Bg Surface Raised"); check("BtnBorder", 3, "Bg Surface Raised Btn RowSurface"); check("CardBorder", 3, "Bg Surface"); check("AccentBorder", 3, "Raised Bg"); check("RedBorder", 3, "Raised Bg Surface"); check("BorderHover", 3, "Surface"); check("Track", 3, "Raised Bg"); }
            return min;
        }

        // ---------- Space bar ----------
        // For the space bar WPF asks for the real mouse and for Alt. If somebody holds a mouse button right now, the click is rightly missing, that says nothing about the button.
        // So only an attempt counts with nothing pressed before and after it. If the click is missing then, it is a real error.
        static void SpaceKey(Window f, ButtonBase b)
        {
            Func<bool> free = () => Mouse.PrimaryDevice.LeftButton == MouseButtonState.Released && (Keyboard.Modifiers & ModifierKeys.Alt) == 0;
            for (var v = 0; v < 100; v++)
            {
                if (!free()) { Pump(100); continue; }
                b.Focus(); var clicks = 0; RoutedEventHandler countUp = (o, e) => clicks++; b.Click += countUp; KeyPress(f, b, Key.Space, true); var bottom = b.IsPressed; KeyPress(f, b, Key.Space, false); b.Click -= countUp;
                if (bottom && clicks == 1) return; if (!free() && clicks == 0) { Pump(100); continue; }
                Is(false, "space bar triggers exactly one click: " + AutomationProperties.GetName(b) + ", pressed " + bottom + ", Klicks " + clicks); return;
            }
            Is(false, "mouse button or Alt held for ten seconds, the space bar could not be checked");
        }
        static void KeyPress(Window f, UIElement e, Key k, bool ab) { e.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(f), 0, k) { RoutedEvent = ab ? Keyboard.KeyDownEvent : Keyboard.KeyUpEvent }); }
        // The way of a real key through the window, with any modifier keys.
        static bool ShortcutKeys(Window f, Key k, ModifierKeys m)
        {
            var real = Accessibility.Keys; Accessibility.Keys = () => m;
            try { var target = FocusManager.GetFocusedElement(f) as UIElement ?? f; var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(f), 0, k) { RoutedEvent = Keyboard.PreviewKeyDownEvent }; target.RaiseEvent(e); Pump(60); return e.Handled; } finally { Accessibility.Keys = real; }
        }

        // ---------- Runs through the window ----------
        static readonly string[] TileImages = { "Übersicht", "Programme", "Tweaks", "Einstellungen" };
        static void AccessibilityRun(MainWindow f, string folder)
        {
            Func<string, string> file = n => Path.Combine(folder, n + ".png"); f.newVersion = Rel("v9.0.0"); f.fetchVersion = v => Rel(v); f.fetchReleases = Invented; f.current = new Version(0, 11, 0);
            f.points = new List<RestorePoint> { new RestorePoint { Number = 2, Name = "Probe", CreatedAt = new DateTime(2026, 12, 25, 1, 2, 3) } }; f.WithoutLoadError();
            f.iso = new IsoInfo { FullPath = @"C:\ISO\Win11_25H2.iso", Size = 7730941133, Architecture = "amd64", Editions = new[] { "Windows 11 Home", "Windows 11 Pro" } };
            Samples(f); f.ExpandAll();
            // On the pages for package and ISO, groups of every kind are open, with blocked and risky items too, and something is chosen.
            foreach (var z in new[] { f.forPackage, f.forIso }) { z.IsOpen.UnionWith(new[] { "p:Browser", "p:Runtimes & Treiber", "a:", "t:Datenschutz", "t:Windows Update" }); z.K.UnionWith(new[] { "p:Brave.Brave", "t:standort", "u:update-aus" }); }

            Remember(f); ShortcutSample(f); ColorChange(f); Tour(f);
            // From here on with all options of the Windows setup so that the name box is checked everywhere too. Plus the tour once more and the message for a wrong name.
            // A stopped download is on the page too.
            f.Open("Windows-ISO"); f.isoState = SampleState(2L << 30); f.Open("Windows-ISO"); Pump(50); Is(Present(f, T("Continue the Windows download", "Windows-Download fortsetzen")), "stopped download visible"); foreach (var x in SetupOptions) Click(f, x); Pump(50); AccountErrors(f, file); AccountBox(f).Text = "Max Muster"; Pump(50); Names(f, "Windows ISO with setup options"); Circle(f, "Windows ISO with setup options", false);
            Is(All<TextBlock>(f).Count(x => x.IsVisible && AutomationProperties.GetHeadingLevel(x) == AutomationHeadingLevel.Level3) == 1, "Windows setup is a heading"); foreach (var x in SetupOptions) Is(AutomationProperties.GetHelpText(CheckBox(f, x)).Length > 30, "consequence for screen readers: " + x);
            // Every page in every size, in the usual and in the smallest window on a small notebook.
            foreach (var g in new[] { 80, 100, 150, 200 }) foreach (var small in new[] { false, true })
            {
                Screen(f, small ? new Size(1366, 728) : new Size(2560, 1400)); f.SetSize(g, false); var s = g / 100.0; if (small) { f.Width = f.MinWidth; f.Height = f.MinHeight; } else { f.Width = 1240 * Math.Max(1, s); f.Height = Math.Min(1400, 800 * Math.Max(1, s)); } Pump(80);
                var wo = g + (small ? "-small" : ""); var c = (FrameworkElement)f.Content; Is(f.Width <= (small ? 1366 : 2560) && f.Height <= (small ? 728 : 1400) && f.MinWidth <= f.Width && f.MinHeight <= f.Height, "window fits on the screen, " + wo + ": " + f.Width + " x " + f.Height);
                Is(Math.Abs(c.ActualWidth * s - f.ActualWidth) < 40, "content fills the window, " + wo + ": " + c.ActualWidth);
                foreach (var n in f.PageNames) { f.Open(n); Pump(30); Readable(f, wo + "-" + n); Inside(f, wo + "-" + n); if (TileImages.Contains(n) || small && g == 200) CaptureLarge(f, file(wo + "-" + n)); }
            }
            // Confirmations, menu and popup with the largest text on small screens too.
            foreach (var g in new[] { 100, 150, 200 }) foreach (var b in new[] { new Size(1366, 728), new Size(1280, 680) })
            {
                if (g == 100 && b.Width > 1300) continue; Screen(f, b); f.SetSize(g, false); f.Width = f.MinWidth; f.Height = f.MinHeight; Pump(80);
                Dialogs(f, n => { var wo = g + "-" + b.Width + "-" + n; Readable(f, "dialog-" + wo); Inside(f, "dialog-" + wo); ButtonRow(f, wo); if (b.Width < 1300) { CaptureLarge(f, file("dialog-" + wo)); } if (g == 150 && b.Width < 1300) { Names(f, "dialog-" + n); Circle(f, "dialog-" + n, true); } });
            }
            Own(f, file); Sharp(f);
            // High contrast and the colors of Windows, measured by what is really there.
            Screen(f, new Size(2560, 1400)); f.SetSize(100, false); f.Width = 1240; f.Height = 800;
            foreach (var n in f.PageNames) { f.Open(n); Pump(30); TextColors(f, 4.5, n); }
            f.SetAccessibility(true, null, null, false); foreach (var n in f.PageNames) { f.Open(n); Pump(30); TextColors(f, 7, "kontrast-" + n); if (TileImages.Contains(n)) CaptureLarge(f, file("kontrast-" + n)); }
            Dialogs(f, n => { TextColors(f, 7, "kontrast-dialog-" + n); if (n == "nachfrage" || n == "popup") CaptureLarge(f, file("kontrast-dialog-" + n)); }); f.SetAccessibility(false, null, null, false);
            foreach (var d in ContrastThemes.Where(x => x.Key == "Desert" || x.Key == "Nachthimmel")) { var real = Accessibility.SystemPalette; var c = d.Value.Split(' ').Select(x => (Color)ColorConverter.ConvertFromString(x)).ToArray(); Accessibility.SystemPalette = () => c; try { f.SetAccessibility(null, null, null, false); foreach (var n in f.PageNames) { f.Open(n); Pump(30); TextColors(f, 4.5, "windows-" + d.Key + "-" + n); if (TileImages.Contains(n)) CaptureLarge(f, file("windows-" + d.Key + "-" + n)); } } finally { Accessibility.SystemPalette = real; } f.SetAccessibility(null, null, null, false); }
        }

        // Sample instead of the programs of this PC. Needed again after every reload.
        static void Samples(MainWindow f) { f.installed = new HashSet<string>(new[] { "Mozilla.Firefox", "VideoLAN.VLC", "7zip.7zip" }, StringComparer.OrdinalIgnoreCase); }
        static void Screen(MainWindow f, Size s) { f.workArea = () => new Rect(-6000, 0, s.Width, s.Height); f.FitWindow(false, true); }

        // It is stored in the registry and in the file of the portable kind. A new window starts with it.
        static void Remember(MainWindow f)
        {
            var location = MainWindow.Settings; var de = Localization.German; var newFolder = NewFolder();
            try
            {
                foreach (var wo in new[] { location, ValueStore.Prepare + Path.Combine(newFolder, "Einstellungen") })
                {
                    MainWindow.Settings = wo; f.SetSize(150, true); f.SetAccessibility(true, true, true, true);
                    Is(ValueStore.Read(wo, "Groesse") == "150" && ValueStore.Read(wo, "Kontrast") == "an" && ValueStore.Read(wo, "Animationen") == "aus" && ValueStore.Read(wo, "Fokusrahmen") == "stark", "choice stored: " + (ValueStore.ToFile(wo) ? "Datei" : "Registry"));
                    Accessibility.Calm = false; var fresh = new MainWindow(); Is(fresh.Level == 150 && Accessibility.Calm && new[] { "#FFC8C8C8", "#FF4A4A4A" }.Contains(Tint((Brush)fresh.Resources["BtnBorder"]).ToString()) && (double)fresh.Resources["FkD"] == 4 && ((ScaleTransform)fresh.Resources["Zoom"]).ScaleX == 1.5, "new window starts with the stored choice"); Is(fresh.Width <= SystemParameters.WorkArea.Width && fresh.Height <= SystemParameters.WorkArea.Height, "new window fits on the screen"); fresh.Close(); Localization.German = de; // a new window reads the language too
                    f.SetSize(100, true); f.SetAccessibility(false, false, false, true); Is(ValueStore.Read(wo, "Groesse") == "100" && ValueStore.Read(wo, "Kontrast") == "aus" && ValueStore.Read(wo, "Animationen") == "windows" && ValueStore.Read(wo, "Fokusrahmen") == "normal", "resetting stored");
                }
            }
            finally { MainWindow.Settings = location; Directory.Delete(newFolder, true); }
            // Without animations tooltip and context menu also open without fading, otherwise Windows decides.
            var motion = MainWindow.Motion; f.SetAccessibility(null, true, null, false); Is(f.Resources[SystemParameters.ToolTipPopupAnimationKey] is PopupAnimation && (PopupAnimation)f.Resources[SystemParameters.ToolTipPopupAnimationKey] == PopupAnimation.None, "tooltip without fading in"); Is(!MainWindow.MotionDefault(), "switched off always means off"); f.SetAccessibility(null, false, null, false); Is(!f.Resources.Contains(SystemParameters.ToolTipPopupAnimationKey) && MainWindow.MotionDefault() == SystemParameters.ClientAreaAnimation, "otherwise like Windows"); MainWindow.Motion = motion;
        }

        static void ShortcutSample(MainWindow f)
        {
            Screen(f, new Size(2560, 1400)); f.Open("Tweaks"); f.SetSize(100, false); Pump(80); const ModifierKeys ctrl = ModifierKeys.Control;
            Is(ShortcutKeys(f, Key.OemPlus, ctrl) && f.Level == 110 && Stands(f, T("Size: 110%", "Größe: 110 %")), "Ctrl + plus enlarges and shows the step"); Is(ValueStore.Read(MainWindow.Settings, "Groesse") == "110", "shortcut stores");
            Is(ShortcutKeys(f, Key.Subtract, ctrl) && ShortcutKeys(f, Key.OemMinus, ctrl) && f.Level == 90, "Ctrl + minus makes smaller"); for (var i = 0; i < 12; i++) ShortcutKeys(f, Key.Add, ctrl); Is(f.Level == 200, "200 % is the end"); Is(Stands(f, T("Ctrl + 0 goes back to 100%", "Strg + 0 stellt 100 % ein")), "message states the way back");
            Is(!ShortcutKeys(f, Key.OemPlus, ModifierKeys.None) && !ShortcutKeys(f, Key.D0, ModifierKeys.Control | ModifierKeys.Alt) && f.Level == 200, "nothing happens without Ctrl and with AltGr");
            // The way back also works while a confirmation is open.
            f.Open("Programme"); Click(f, T("Load profile", "Profil laden")); Pump(80); Is(ShortcutKeys(f, Key.D0, ctrl) && f.Level == 100 && Room(f) != f.Content, "Ctrl + 0 sets 100 %, in a confirmation too"); f.OnKey(Key.Escape, false); Pump(100);
            Is(((FrameworkElement)f.Content).LayoutTransform.Value.IsIdentity && ValueStore.Read(MainWindow.Settings, "Groesse") == "100", "100 % without any conversion");
            f.WheelTurn(120); Is(f.Level == 110, "wheel forward enlarges"); f.WheelTurn(-60); Is(f.Level == 110, "half a step waits"); f.WheelTurn(-60); Is(f.Level == 100, "two half steps count"); f.WheelTurn(-240); Is(f.Level == 80, "fast turning: two steps"); f.SetSize(100, true);
            var real = Accessibility.Keys; Accessibility.Keys = () => ctrl; try { var e = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, 120) { RoutedEvent = Mouse.PreviewMouseWheelEvent }; ((UIElement)f.Content).RaiseEvent(e); Is(e.Handled && f.Level == 110, "Ctrl + mouse wheel"); Accessibility.Keys = () => ModifierKeys.None; e = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, 120) { RoutedEvent = Mouse.PreviewMouseWheelEvent }; ((UIElement)f.Content).RaiseEvent(e); Is(!e.Handled && f.Level == 110, "without Ctrl the wheel only scrolls"); } finally { Accessibility.Keys = real; }
            // With the choice in the settings. The focus stays on it.
            f.Open("Einstellungen"); Pump(50); foreach (var n in Accessibility.Levels.Reverse()) { var name = T(n + "%", n + " %"); Click(f, name); Is(f.Level == n && Focus(f) == name, "chosen in the settings: " + n + ", focus " + Focus(f)); }
            f.SetSize(100, true); foreach (var x in new[] { T("High contrast", "Hoher Kontrast"), T("Always turn off animations", "Animationen immer ausschalten"), T("Strong focus frame", "Deutlicher Fokusrahmen") }) foreach (var on in new[] { true, false }) { Click(f, x); Is(CheckBox(f, x).IsChecked == on && Focus(f) == x, "switch “" + x + "“ " + (on ? "on" : "off") + ", focus " + Focus(f)); if (on && x == T("Strong focus frame", "Deutlicher Fokusrahmen")) Is((double)f.Resources["FkD"] == 4 && Tint((Brush)f.Resources["Fk"]) == Tint((Brush)f.Resources["Text"]), "clear focus border"); }
            MainWindow.Motion = () => false;
            // F6 goes through menu, page and job and back again.
            f.Open("Tweaks"); Pump(80); Click(f, T("Block location", "Standort sperren")); Pump(80); Func<string> wo = () => { var e = FocusManager.GetFocusedElement(f) as Visual; foreach (var b in All<Region>(f).Where(x => x.IsVisible)) if (e != null && b.IsAncestorOf(e)) return AutomationProperties.GetName(b); return T("Page", "Seite"); };
            var gone = new List<string>(); for (var i = 0; i < 6; i++) { Is(ShortcutKeys(f, Key.F6, ModifierKeys.None), "F6"); gone.Add(wo()); } Is(string.Join("|", gone) == string.Join("|", Enumerable.Repeat(T("Queue|Menu|Page", "Auftrag|Menü|Seite"), 2)), "F6 goes around: " + string.Join("|", gone)); ShortcutKeys(f, Key.F6, ModifierKeys.Shift); Is(wo() == T("Menu", "Menü"), "Shift + F6 goes back: " + wo()); Clear(f); Pump(100);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessageW(IntPtr f, int m, IntPtr w, IntPtr l);
        // Windows changes the contrast theme while WUT is open. The message only goes to our own window, the colors are invented.
        static void ColorChange(Window f)
        {
            var real = Accessibility.SystemPalette; var h = new System.Windows.Interop.WindowInteropHelper(f).Handle; Func<string, Color> c = k => Tint((Brush)f.Resources[k]); var before = c("Bg"); var w = ContrastThemes["Desert"].Split(' ').Select(x => (Color)ColorConverter.ConvertFromString(x)).ToArray();
            try
            {
                foreach (var m in new[] { 0x15, 0x1A, 0x31A })
                {
                    Accessibility.SystemPalette = () => w; SendMessageW(h, m, IntPtr.Zero, IntPtr.Zero); Pump(150); Is(c("Bg") == w[0] && c("Text") == w[1] && c("Accent") == w[2] && c("OnAccent") == w[3], "contrast theme taken over while running, message " + m.ToString("x"));
                    var g = f as MainWindow; if (g != null && m == 0x15) { g.Open("Einstellungen"); Pump(50); var s = CheckBox(g, T("High contrast", "Hoher Kontrast")); Is(s.IsChecked == true && !s.IsEnabled && Stands(g, T("A contrast theme is on in Windows", "In Windows ist ein Kontrastdesign an")), "settings explain the theme of Windows"); }
                    Accessibility.SystemPalette = () => null; SendMessageW(h, m, IntPtr.Zero, IntPtr.Zero); Pump(150); Is(c("Bg") == before, "own colors back, message " + m.ToString("x"));
                }
            }
            finally { Accessibility.SystemPalette = real; }
        }

        // ---------- Names and keyboard ----------
        // Every page: names for screen readers and a whole tour with Tab, forward and backward.
        static void Tour(MainWindow f)
        {
            Screen(f, new Size(2560, 1400)); f.SetSize(100, false); f.Width = 1240; f.Height = 800;
            foreach (var n in f.PageNames)
            {
                f.Open(n); Pump(50); Names(f, n); Circle(f, n, false); var h = All<TextBlock>(f).Where(x => x.IsVisible && AutomationProperties.GetHeadingLevel(x) == AutomationHeadingLevel.Level1).ToList(); Is(h.Count == 1, "one main heading on " + n + ": " + h.Count);
            }
        }
        // The message about the account name: focus stays in the box, the space bar switches, everything readable in every size and with high contrast.
        static void AccountErrors(MainWindow f, Func<string, string> file)
        {
            var field = AccountBox(f); field.Focus(); field.Text = "Max%"; Pump(80); Is(FocusManager.GetFocusedElement(f) == field && field.IsVisible, "focus stays in the box while typing"); Is(AutomationProperties.GetIsRequiredForForm(field) && AutomationProperties.GetHelpText(field) != "", "box states the error"); Names(f, "account name wrong");
            foreach (var g in new[] { 80, 100, 150, 200 }) { Screen(f, new Size(1366, 728)); f.SetSize(g, false); f.Width = f.MinWidth; f.Height = f.MinHeight; Pump(80); Readable(f, "account-name-" + g); Inside(f, "kontoname-" + g); AccountBox(f).BringIntoView(); Pump(80); if (g == 200) CaptureLarge(f, file("kontoname-200")); }
            Screen(f, new Size(2560, 1400)); f.SetSize(100, false); f.Width = 1240; f.Height = 800;
            Pump(50); TextColors(f, 4.5, "kontoname"); f.SetAccessibility(true, null, null, false); Pump(50); TextColors(f, 7, "kontoname-kontrast"); AccountBox(f).BringIntoView(); Pump(80); CaptureLarge(f, file("kontrast-kontoname")); f.SetAccessibility(false, null, null, false); Pump(50);
        }
        // What can be used right now: confirmation, version menu or the whole window.
        static FrameworkElement Room(MainWindow f)
        {
            return All<Region>(f).FirstOrDefault(x => x.IsVisible && AutomationProperties.GetIsDialog(x)) ?? All<Region>(f).FirstOrDefault(x => x.IsVisible && UIElementAutomationPeer.CreatePeerForElement(x).GetAutomationControlType() == AutomationControlType.Menu) ?? (FrameworkElement)f.Content;
        }
        static string IsNamed(object o) { var e = o as FrameworkElement; if (e == null) return "nichts"; var p = UIElementAutomationPeer.CreatePeerForElement(e); return e.GetType().Name + " „" + (p == null ? "" : p.GetName()) + "“"; }
        static List<Control> Targets(DependencyObject wo) { return All<Control>(wo).Where(x => x.IsVisible && x.IsEnabled && x.Focusable && x.IsTabStop).ToList(); }
        static void Circle(Window f, string wo, bool onlyHere)
        {
            var g = f as MainWindow; var room = g == null ? (FrameworkElement)f.Content : Room(g); var targets = Targets(room); if (targets.Count == 0) { Is(room.IsKeyboardFocusWithin || room.IsAncestorOf(FocusManager.GetFocusedElement(f) as Visual ?? f), "focus without buttons, " + wo); return; }
            foreach (var direction in new[] { FocusNavigationDirection.Next, FocusNavigationDirection.Previous })
            {
                targets[0].Focus(); var seen = new List<IInputElement>(); var now = FocusManager.GetFocusedElement(f);
                while (now != null && !seen.Contains(now) && seen.Count < targets.Count + 20) { seen.Add(now); ((UIElement)now).MoveFocus(new TraversalRequest(direction)); now = FocusManager.GetFocusedElement(f); }
                var name = wo + (direction == FocusNavigationDirection.Next ? ", Tab" : ", Umschalt + Tab"); var missing = targets.Where(x => !seen.Contains(x)).ToList(); Is(missing.Count == 0, "everything reachable with the keyboard, " + name + ": " + missing.Count + " of " + targets.Count + " missing, e.g. " + string.Join(", ", missing.Take(3).Select(IsNamed)));
                Is(now == seen[0], "tour closes, no trap, " + name + ": " + IsNamed(now)); Is(seen.All(x => targets.Contains(x as Control)), "focus stays where it belongs, " + name + ": " + string.Join(", ", seen.Where(x => !targets.Contains(x as Control)).Take(3).Select(IsNamed)));
                foreach (Control x in seen.OfType<Control>()) Is(x.FocusVisualStyle != null || x is TextBox, "visible focus, " + wo + ": " + IsNamed(x));
                if (direction == FocusNavigationDirection.Next && seen.Count > 1 && !onlyHere && g != null)
                {
                    // First the menu, then the page from top to bottom, the job last.
                    Func<IInputElement, int> part = x => { var b = All<Region>(f).FirstOrDefault(y => y.IsVisible && y.IsAncestorOf((Visual)x)); return b == null ? 1 : AutomationProperties.GetName(b) == T("Menu", "Menü") ? 0 : 2; }; var t = seen.Select(part).ToList(); Is(t.SequenceEqual(t.OrderBy(x => x)), "order menu, page, job, " + wo);
                    var title = All<TextBlock>(f).First(y => y.IsVisible && AutomationProperties.GetHeadingLevel(y) == AutomationHeadingLevel.Level1); var page = All<ScrollViewer>(f).First(x => x.IsAncestorOf(title)); var inside = (Visual)((ScrollViewer)page).Content;
                    var top = seen.Where(x => x != page && inside.IsAncestorOf((Visual)x)).Cast<FrameworkElement>().Select(x => new { x, r = x.TransformToAncestor(inside).TransformBounds(new Rect(x.RenderSize)) }).ToList(); for (var i = 1; i < top.Count; i++) if (top[i].r.Bottom < top[i - 1].r.Top + 1) Is(false, "from top to bottom, " + wo + ": " + IsNamed(top[i].x) + " after " + IsNamed(top[i - 1].x));
                }
            }
        }

        // The tree that screen readers see: everything usable has name, role and state, and nothing has the same name.
        static void Names(Window f, string wo)
        {
            var p = UIElementAutomationPeer.CreatePeerForElement(f); var present = new Dictionary<string, int>(); var g = f as MainWindow; var room = g == null ? (FrameworkElement)f.Content : Room(g); var number = 0;
            Action<AutomationPeer> run = null; run = x =>
            {
                x.ResetChildrenCache(); foreach (var k in x.GetChildren() ?? new List<AutomationPeer>())
                {
                    var kind = k.GetAutomationControlType(); if (kind == AutomationControlType.ScrollBar || k.IsOffscreen() && !(k is ScrollViewerAutomationPeer) && !Inside(room, k)) continue; var e = k as UIElementAutomationPeer; var name = k.GetName();
                    if (e == null || room == f.Content || room == e.Owner || room.IsAncestorOf(e.Owner))
                    {
                        number++; var operable = new[] { AutomationControlType.Button, AutomationControlType.CheckBox, AutomationControlType.RadioButton, AutomationControlType.Edit, AutomationControlType.ProgressBar, AutomationControlType.Image, AutomationControlType.Window, AutomationControlType.Menu, AutomationControlType.MenuItem, AutomationControlType.Group, AutomationControlType.Hyperlink, AutomationControlType.ComboBox, AutomationControlType.ListItem }.Contains(kind);
                        if (operable) Is(!string.IsNullOrWhiteSpace(name) && !name.StartsWith("System.") && !name.StartsWith("WinUtilityTools."), "name for screen readers, " + wo + ": " + kind + " " + (e == null ? "" : e.Owner.GetType().Name) + " „" + name + "“");
                        Is(kind != AutomationControlType.Custom, "known role, " + wo + ": " + name); if (k.IsKeyboardFocusable() && !string.IsNullOrEmpty(name) && !(k is ScrollViewerAutomationPeer)) { var b = e == null ? null : All<Region>(f).FirstOrDefault(y => y.IsAncestorOf(e.Owner as Visual)); var s = kind + " „" + name + "“ in " + (b == null ? wo : AutomationProperties.GetName(b)); /* The screen reader adds menu and page, so "Tools" may occur once in each. */ int n; present[s] = present.TryGetValue(s, out n) ? n + 1 : 1; }
                        if (e != null && e.Owner is CheckBox) Is(k.GetPattern(PatternInterface.Toggle) != null, "state on or off, " + wo + ": " + name); if (e != null && (e.Owner is RadioButton || e.Owner is NavButton)) Is(k.GetPattern(PatternInterface.SelectionItem) != null, "state selected, " + wo + ": " + name); if (e != null && e.Owner is Disclosure) Is(k.GetPattern(PatternInterface.ExpandCollapse) != null, "state open or closed, " + wo + ": " + name);
                    }
                    run(k);
                }
            };
            run(p); Is(number > 1, "tree for screen readers found, " + wo); foreach (var d in present.Where(x => x.Value > 1)) Is(false, "duplicate name, " + wo + ": " + d.Key + " " + d.Value + "-mal");
            // What can be reached with Tab has to be in this tree too.
            foreach (var z in Targets(room).Where(x => !(x is ScrollViewer))) Is(UIElementAutomationPeer.CreatePeerForElement(z) != null, "in the tree: " + z.GetType().Name + ", " + wo);
        }
        static bool Inside(FrameworkElement room, AutomationPeer p) { var e = p as UIElementAutomationPeer; return e == null || room == e.Owner || room.IsAncestorOf(e.Owner) && ((UIElement)e.Owner).IsVisible; }

        // Opens every confirmation and closes it with Escape. Everything is invented, nothing is run.
        static void Dialogs(MainWindow f, Action<string> check)
        {
            Action<string, string, bool> up = (button, n, back) =>
            {
                Click(f, button); Pump(n == "aeltere" ? 400 : 120); var room = Room(f); var focus = FocusManager.GetFocusedElement(f) as Visual; Is(room != f.Content, "open: " + n); if (room == f.Content) return; Is(focus != null && (focus == room || room.IsAncestorOf(focus)), "focus goes in: " + n + ", " + IsNamed(focus)); check(n);
                if (!back) return; Is(f.OnKey(Key.Escape, false), "Escape closes: " + n); Pump(120); Is(Room(f) == f.Content, "closed: " + n); Is(Focus(f) == button || AutomationName(f) == button, "focus back: " + n + ", " + Focus(f) + " instead of " + button);
            };
            f.Open("Tweaks"); Pump(50); foreach (var t in new[] { T("Block location", "Standort sperren"), T("Turn off activity history", "Aktivitätsverlauf ausschalten") }) Click(f, t);
            up(T("Apply", "Anwenden"), "nachfrage", true); Click(f, PackageButton); Pump(80); up(T("Save package", "Paket speichern"), "paket", true); for (var i = 0; i < 100 && Stands(f, T("added to the selection.", "in die Auswahl übernommen.")); i++) Pump(100); /* the short message would otherwise still be there before the next one */ f.forPackage.K.Clear(); f.Open("Tweaks"); Pump(50); Click(f, T("2 changes queued", "2 Änderungen vorgemerkt")); Pump(80); ClickDetails(f, T("Block location", "Standort sperren")); Pump(80); Is(Details(f, T("Block location", "Standort sperren")).IsChecked == true, "details open in the popup"); check("popup"); f.OnKey(Key.Escape, false); Pump(80); Clear(f); Pump(80);
            f.Open("Programme"); Pump(50); up(T("Load profile", "Profil laden"), "profil", true); f.Open("Werkzeuge"); Pump(50); up(T("Check system files: Check", "Systemdateien prüfen: Prüfen"), "werkzeug", true);
            f.Open("Wiederherstellung"); Pump(50); if (Present(f, T("Create restore point", "Punkt erstellen"))) up(T("Create restore point", "Punkt erstellen"), "punkt", true); up(T("Restore Probe from 25-12-2026 01:02:03", "Probe vom 25-12-2026 01:02:03 laden"), "laden", true); up(T("Delete Probe from 25-12-2026 01:02:03", "Probe vom 25-12-2026 01:02:03 löschen"), "loeschen", true);
            f.Open("Übersicht"); Pump(50); up(T("Update now", "Jetzt aktualisieren"), "update", true); var version = All<Button>(f).Select(x => AutomationProperties.GetName(x)).First(x => x.StartsWith("WUT ")); up(version, "menue", true); Click(f, version); up(T("Older version …", "Ältere Version …"), "aeltere", false); f.OnKey(Key.Escape, false); Pump(150); Is(Focus(f) == version, "focus back on the version: " + Focus(f));
            f.isoTarget = () => @"C:\ISO\Win11_25H2_WUT.iso"; f.Open("Windows-ISO"); Pump(50); up(T("Create ISO", "ISO erstellen"), "iso", true); f.isoTarget = null;
            var state = f.isoState; f.isoState = null; f.fetchCatalog = t => SampleCatalog(); f.isoFolder = () => @"C:\Windows"; f.Open("Windows-ISO"); Pump(50); up(T("Download Windows 11", "Windows 11 herunterladen"), "iso-laden", true); f.isoState = state;
            f.Open("Windows-ISO"); Pump(50); up(T("Discard the Windows download", "Windows-Download verwerfen"), "iso-verwerfen", true);
            using (var halted = new System.Threading.CancellationTokenSource()) { f.isoStop = halted; f.Close(); Pump(150); Is(f.IsVisible && Room(f) != f.Content, "open: iso-close"); check("iso-schliessen"); Is(f.OnKey(Key.Escape, false) && !halted.IsCancellationRequested, "Escape continues the download"); Pump(120); Is(Room(f) == f.Content, "closed: iso-close"); f.isoStop = null; }
            using (var next = new System.Threading.ManualResetEvent(false))
            {
                var t = f.Run(new List<QueueItem> { new QueueItem { K = "x:1", Name = () => "Probe", Kind = () => "Probe", Action = z => { z("Probe"); next.WaitOne(20000); } }, new QueueItem { K = "x:2", Name = () => "Probe 2", Kind = () => "Probe", Action = z => { throw new InvalidOperationException("Probe 42."); } } }, false); Pump(150); Is(!f.OnKey(Key.Escape, false) && Room(f) != f.Content, "Escape does not cancel a running change"); check("laeuft"); next.Set(); for (var i = 0; i < 100 && !Stands(f, "Probe 42."); i++) Pump(50); Pump(100); check("ergebnis"); Click(f, T("Close", "Schließen")); Pump(100);
            }
            for (var i = 0; i < 100 && !f.Ready; i++) Pump(100); f.points = new List<RestorePoint> { new RestorePoint { Number = 2, Name = "Probe", CreatedAt = new DateTime(2026, 12, 25, 1, 2, 3) } }; f.WithoutLoadError(); Samples(f);
        }
        static string AutomationName(MainWindow f) { var e = FocusManager.GetFocusedElement(f) as UIElement; var p = e == null ? null : UIElementAutomationPeer.CreatePeerForElement(e); return p == null ? "" : p.GetName(); }

        // ---------- Space ----------
        // Nothing usable sticks out of the window or sideways out of a scroller. What sticks out at the bottom has to be reachable by scrolling.
        static void Inside(MainWindow f, string wo)
        {
            var c = (FrameworkElement)f.Content; var room = Room(f);
            foreach (var e in All<FrameworkElement>(room).Where(x => x.IsVisible && x.ActualWidth > 0 && (x is ButtonBase || x is TextBox || x is ComboBox || x is ProgressBar || x is TextBlock && ((TextBlock)x).Text.Trim() != "") && !(x is RepeatButton)))
            {
                FrameworkElement what = e; ScrollContentPresenter s = null; for (DependencyObject o = VisualTreeHelper.GetParent(e); o != null && o != c; o = VisualTreeHelper.GetParent(o)) if ((s = o as ScrollContentPresenter) != null) break;
                if (s != null) { var r = e.TransformToAncestor(s).TransformBounds(new Rect(e.RenderSize)); if (r.Left < -1 || r.Right > s.ActualWidth + 1 || r.Top + s.VerticalOffset < -1 || r.Bottom + s.VerticalOffset > s.ExtentHeight + 1) if (reported.Add("drin" + wo + IsNamed(e))) Is(false, "unreachable at the side or bottom, " + wo + ": " + IsNamed(e) + (e is TextBlock ? ((TextBlock)e).Text : "") + " " + r + " in " + s.ActualWidth); if (s.ActualHeight < 24 && s.ExtentHeight > s.ActualHeight + 1 && reported.Add("flach" + wo)) Is(false, "scroller too flat, " + wo + ": " + s.ActualHeight); what = s; }
                var k = Location(f, what); if ((k.Left < -1 || k.Top < -1 || k.Right > c.ActualWidth + 1 || k.Bottom > c.ActualHeight + 1) && reported.Add("raus" + wo + IsNamed(what))) Is(false, "outside of the window, " + wo + ": " + IsNamed(what) + " " + k);
            }
        }
        // The buttons of a confirmation are uncovered and can be clicked.
        static void ButtonRow(MainWindow f, string wo)
        {
            var room = Room(f); if (room == f.Content) return; var l = All<Button>(room).Where(x => x.IsVisible && x.IsEnabled && !HasRole(x, room)).ToList();
            foreach (var b in l) { var r = Location(f, b); Is(Top(f, new Point(r.Left + r.Width / 2, r.Top + r.Height / 2)) == b, "button of the confirmation visible and clickable, " + wo + ": " + IsNamed(b) + " " + r); }
            Is(l.Count > 0 || wo.EndsWith("menue"), "confirmation has a button, " + wo);
        }
        static bool HasRole(DependencyObject x, DependencyObject until) { for (; x != null && x != until; x = VisualTreeHelper.GetParent(x)) if (x is ScrollViewer) return true; return false; }

        // Tooltip and context menu are windows of their own and have to take over the size themselves.
        static void Own(MainWindow f, Func<string, string> file)
        {
            foreach (var g in new[] { 80, 100, 200 })
            {
                f.SetSize(g, false); f.Open("Programme"); Pump(80); var t = new ToolTip { Content = T("Check for updates", "Nach Updates suchen"), PlacementTarget = SearchButton(f), IsOpen = true }; Pump(120); var b = All<Border>(t).First(); Is(Math.Abs(b.LayoutTransform.Value.M11 - g / 100.0) < .001 && Tint(b.Background) == Tint((Brush)f.Resources["Raised"]), "tooltip in the size " + g + ": " + b.LayoutTransform.Value.M11); t.IsOpen = false;
                var field = All<TextBox>(f).First(x => x.IsVisible); var m = field.ContextMenu; Is(m != null, "search box with its own context menu"); if (m == null) continue; m.PlacementTarget = field; m.IsOpen = true; Pump(150); b = All<Border>(m).First(); Is(Math.Abs(b.LayoutTransform.Value.M11 - g / 100.0) < .001 && Tint(b.Background) == Tint((Brush)f.Resources["Raised"]), "context menu in the size " + g);
                Is(All<TextBlock>(m).Select(x => x.Text).SequenceEqual(new[] { T("Cut", "Ausschneiden"), T("Copy", "Kopieren"), T("Paste", "Einfügen"), T("Select all", "Alles auswählen") }), "context menu in the right language"); if (g == 200) { var r = new RenderTargetBitmap((int)m.ActualWidth, (int)m.ActualHeight, 96, 96, PixelFormats.Pbgra32); r.Render(m); BackUp(r, file("kontextmenue")); } m.IsOpen = false; Pump(50);
            }
            // The expanded choice is a window of its own too.
            var state = f.isoState; f.isoState = null; f.fetchCatalog = t => SampleCatalog(); f.isoFolder = () => @"C:\Windows";
            foreach (var g in new[] { 80, 100, 200 })
            {
                f.SetSize(g, false); f.Open("Windows-ISO"); Pump(80); Click(f, T("Download Windows 11", "Windows 11 herunterladen")); Pump(150); var l = All<ComboBox>(f).First(x => x.IsVisible); l.Focus(); l.IsDropDownOpen = true; Pump(200);
                var e = (ComboBoxItem)l.ItemContainerGenerator.ContainerFromIndex(l.SelectedIndex); Is(e != null && e.IsVisible, "choice expanded, " + g); if (e != null) { var high = e.PointToScreen(new Point(0, e.ActualHeight)).Y - e.PointToScreen(new Point()).Y; var expected = l.PointToScreen(new Point(0, e.ActualHeight)).Y - l.PointToScreen(new Point()).Y; Is(Math.Abs(high - expected) < 1.5, "choice in the size " + g + ": " + high + " instead of " + expected); DependencyObject w = e; while (VisualTreeHelper.GetParent(w) != null) w = VisualTreeHelper.GetParent(w); var list = (FrameworkElement)w; if (g != 80) { var r = new RenderTargetBitmap((int)list.ActualWidth, (int)list.ActualHeight, 96, 96, PixelFormats.Pbgra32); r.Render(list); BackUp(r, file("auswahl-" + g)); } }
                Is(f.OnKey(Key.Escape, false) && !l.IsDropDownOpen, "Escape closes the choice"); Pump(80); f.OnKey(Key.Escape, false); Pump(120);
            }
            f.isoState = state; f.SetSize(100, false);
        }
        // Borders stay sharp in every size.
        static void Sharp(MainWindow f)
        {
            Screen(f, new Size(2560, 1400)); f.Open("Wiederherstellung");
            foreach (var g in Accessibility.Levels)
            {
                f.SetSize(g, false); f.Width = 1240 * Math.Max(1, g / 100.0); f.Height = 800 * Math.Max(1, g / 100.0); Pump(120); var image = Render(f); var k = All<Button>(f).First(x => x.IsVisible && AutomationProperties.GetName(x) == T("Delete Probe from 25-12-2026 01:02:03", "Probe vom 25-12-2026 01:02:03 löschen"));
                var r = k.TransformToAncestor(f).TransformBounds(new Rect(k.RenderSize)); var o = ((Visual)f.Content).TransformToAncestor(f).Transform(new Point()); r.Offset(-o.X, -o.Y); var y = (int)(r.Top + r.Height / 2); var row = new List<string>(); for (var x = (int)Math.Round(r.Left) - 4; x < (int)Math.Round(r.Left) + 6; x++) { var p = new byte[4]; image.CopyPixels(new Int32Rect(x, y, 1, 1), p, 4, 0); row.Add(p[2].ToString("x2") + p[1].ToString("x2") + p[0].ToString("x2")); }
                var border = Tint((Brush)f.Resources["BtnBorder"]).ToString().Substring(3).ToLower(); var outside = row[0]; var inside = row.Last(); var i = row.FindIndex(x => x != outside); var mix = row.Count(x => x != outside && x != inside && x != border); var full = row.Count(x => x == border);
                // The line starts exactly on a pixel. Steps in between (125 %) fade out inwards within at most one pixel, below 100 % it is one pixel wide and slightly fainter.
                Is(i >= 3 && i <= 5 && (g < 100 ? full == 0 && mix == 1 : row[i] == border && full == g / 100 && mix <= (g % 100 == 0 ? 0 : 1)), "sharp border at " + g + " %: " + string.Join(" ", row) + ", border " + border);
            }
            f.SetSize(100, false); f.Width = 1240; f.Height = 800;
        }

        // ---------- Colors as they are really there ----------
        static void TextColors(MainWindow f, double expected, string wo) { TextColors((FrameworkElement)Room(f), f.Background, expected, wo); }
        static void TextColors(FrameworkElement room, Brush reasonWindow, double expected, string wo)
        {
            room.UpdateLayout();
            foreach (var e in All<FrameworkElement>(room).Where(x => x.IsVisible && x.IsEnabled && x.ActualWidth > 0))
            {
                var t = e as TextBlock; var path = e as System.Windows.Shapes.Path; if (t == null && path == null || t != null && t.Text.Trim() == "") continue; var color = (t != null ? t.Foreground : path.StrokeThickness > 0 && path.Stroke != null ? path.Stroke : path.Fill) as SolidColorBrush; if (color == null) continue;
                double covers = 1; Color? reason = null; for (DependencyObject o = e; o != null; o = VisualTreeHelper.GetParent(o)) { var u = o as UIElement; if (u != null && reason == null) covers *= u.Opacity; var b = (o is Border ? ((Border)o).Background : o is Panel ? ((Panel)o).Background : null) as SolidColorBrush; if (b != null && b.Color.A == 255 && b.Opacity == 1) { reason = b.Color; break; } }
                var g = reason ?? Tint(reasonWindow); var v = color.Color; if (covers < 1) v = Color.FromRgb((byte)(v.R * covers + g.R * (1 - covers)), (byte)(v.G * covers + g.G * (1 - covers)), (byte)(v.B * covers + g.B * (1 - covers)));
                var w = Accessibility.Contrast(v, g); var s = t == null ? 3 : t is SilentText ? 4.5 : expected; Is(w >= s, "contrast in the window, " + wo + ": " + (t == null ? "Zeichen" : "„" + t.Text + "“") + " " + v + " on " + g + " " + w.ToString("0.00"));
            }
        }

        static RenderTargetBitmap Render(Window f)
        {
            var c = (FrameworkElement)f.Content; var s = c.LayoutTransform.Value.M11; int b = (int)Math.Round(c.ActualWidth * s), h = (int)Math.Round(c.ActualHeight * s); var r = new RenderTargetBitmap(b, h, 96, 96, PixelFormats.Pbgra32); var d = new DrawingVisual(); using (var z = d.RenderOpen()) z.DrawRectangle(f.Background, null, new Rect(0, 0, b, h)); r.Render(d); r.Render(c); return r;
        }
        static void BackUp(BitmapSource b, string file) { var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using (var s = File.Create(file)) p.Save(s); }
        static void CaptureLarge(Window f, string file) { BackUp(Render(f), file); }

        // The setup: names, keyboard, colors and focus on the page that is open.
        static void SetupAccessibility(SetupWindow f, string wo)
        {
            Names(f, "setup-" + wo); Circle(f, "setup-" + wo, true); TextColors((FrameworkElement)f.Content, f.Background, 4.5, "setup-" + wo); var h = All<TextBlock>(f).Count(x => x.IsVisible && AutomationProperties.GetHeadingLevel(x) == AutomationHeadingLevel.Level1); Is(h == 1, "one heading in the setup, " + wo + ": " + h);
        }
    }
}
