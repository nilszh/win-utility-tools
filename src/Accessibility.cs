// Size, contrast, animations, focus and what screen readers need.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace WinUtilityTools
{
    // A part of the window that screen readers know by name: menu, job, dialog.
    public class Region : Grid
    {
        readonly AutomationControlType kind;
        public Region(AutomationControlType kind) { this.kind = kind; }
        protected override AutomationPeer OnCreateAutomationPeer() { return new RegionPeer(this); }
        class RegionPeer : FrameworkElementAutomationPeer
        {
            public RegionPeer(Region b) : base(b) { }
            protected override string GetClassNameCore() { return "Region"; }
            protected override AutomationControlType GetAutomationControlTypeCore() { return ((Region)Owner).kind; }
            protected override bool IsControlElementCore() { return true; }
            protected override bool IsContentElementCore() { return true; }
        }
    }
    // Decoration: the name stands next to it, screen readers should not say it twice.
    public class SilentImage : Image { protected override AutomationPeer OnCreateAutomationPeer() { return null; } }
    public class SilentText : TextBlock { protected override AutomationPeer OnCreateAutomationPeer() { return null; } }

    public static class Accessibility
    {
        internal static readonly int[] Levels = { 80, 90, 100, 110, 125, 150, 175, 200 };
        internal static bool Calm; // animations always off
        internal static Func<ModifierKeys> Keys = () => Keyboard.Modifiers; // Tests press Ctrl here.
        // Colors of the Windows contrast theme: background, text, selection, text on the selection. null if none is active. Tests put something else in here.
        internal static Func<Color[]> SystemPalette = () => SystemParameters.HighContrast ? new[] { SystemColors.WindowColor, SystemColors.WindowTextColor, SystemColors.HighlightColor, SystemColors.HighlightTextColor } : null;

        internal static int ReadSize(string s) { int n; return int.TryParse(s, out n) && Levels.Contains(n) ? n : 100; }
        internal static int Next(int now, int direction) { return direction > 0 ? Levels.Where(s => s > now).DefaultIfEmpty(Levels.Last()).First() : Levels.Where(s => s < now).DefaultIfEmpty(Levels[0]).Last(); }
        // Ctrl + plus and minus: 1 and -1, Ctrl + 0: 0, otherwise null. Never with Alt, that is AltGr.
        internal static int? Direction(Key k, ModifierKeys m)
        {
            if ((m & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) != ModifierKeys.Control) return null;
            return k == Key.OemPlus || k == Key.Add ? 1 : k == Key.OemMinus || k == Key.Subtract ? -1 : k == Key.D0 || k == Key.NumPad0 ? 0 : (int?)null;
        }

        static double Light(byte b) { var x = b / 255.0; return x <= .04045 ? x / 12.92 : Math.Pow((x + .055) / 1.055, 2.4); }
        internal static double Brightness(Color c) { return .2126 * Light(c.R) + .7152 * Light(c.G) + .0722 * Light(c.B); }
        internal static double Contrast(Color a, Color b) { var x = Brightness(a); var y = Brightness(b); return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05); }

        // ---------- Messages for screen readers ----------
        internal static Action<string> Spoken = s => { }; // Tests listen in here.
        // Sets the text of a live region and reports it if it has changed. WPF does not report that by itself.
        internal static void Say(TextBlock t, string s) { if (t.Text == s) return; t.Text = s; Notify(t); }
        internal static void Notify(TextBlock t)
        {
            // The screen reader only finds the text once it is in the window.
            t.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!t.IsVisible || t.Text.Trim() == "") return;
                Spoken(t.Text); if (!AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged)) return;
                var p = UIElementAutomationPeer.CreatePeerForElement(t); if (p != null) p.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
            }), DispatcherPriority.Loaded);
        }
        // For results that do not appear as text of their own.
        internal static void Announcement(Window f, string s)
        {
            Spoken(s); var p = UIElementAutomationPeer.CreatePeerForElement(f);
            if (p != null) p.RaiseNotificationEvent(AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent, s, "WUT");
        }

        // ---------- Windows ----------
        [StructLayout(LayoutKind.Sequential)] struct Rect32 { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct MonitorInfo { public int Length; public Rect32 FullArea, Work; public int Kind; }
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr f, int kind);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfoW(IntPtr m, ref MonitorInfo s);

        // The free space on the screen the window is on, without the taskbar.
        internal static Rect WorkArea(Window f)
        {
            var q = PresentationSource.FromVisual(f) as HwndSource; var s = new MonitorInfo { Length = Marshal.SizeOf(typeof(MonitorInfo)) };
            if (q == null || q.CompositionTarget == null || !GetMonitorInfoW(MonitorFromWindow(q.Handle, 2), ref s)) return SystemParameters.WorkArea;
            var m = q.CompositionTarget.TransformFromDevice; return new Rect(m.Transform(new Point(s.Work.Left, s.Work.Top)), m.Transform(new Point(s.Work.Right, s.Work.Bottom)));
        }

        // "colors" after a change of theme or contrast, "space" after a change of the screen.
        internal static void Listen(Window f, Action colors, Action space)
        {
            f.SourceInitialized += (o, e) => HwndSource.FromHwnd(new WindowInteropHelper(f).Handle).AddHook((IntPtr h, int m, IntPtr w, IntPtr l, ref bool done) =>
            {
                // WM_SYSCOLORCHANGE, WM_SETTINGCHANGE, WM_THEMECHANGED. WPF renews its own values on the same messages, so only afterwards.
                if (m == 0x15 || m == 0x1A || m == 0x31A) f.Dispatcher.BeginInvoke(colors, DispatcherPriority.Background);
                // WM_SETTINGCHANGE (taskbar), WM_DISPLAYCHANGE, WM_EXITSIZEMOVE, WM_DPICHANGED
                if (m == 0x1A || m == 0x7E || m == 0x232 || m == 0x2E0) f.Dispatcher.BeginInvoke(space, DispatcherPriority.Background);
                return IntPtr.Zero;
            });
        }
    }

    public partial class MainWindow
    {
        const double Wide = 1240, High = 800, MinWidthPx = 820, MinHeightPx = 520;
        int size = 100; bool contrast, focusStrong; string systemColors; int wheelRest;
        internal int Level { get { return size; } }
        internal Func<Rect> workArea = null; // Tests put small screens in here.
        // There is hardly any space next to the menu. That only happens if the size would go beyond the screen.
        bool Narrow { get { return everything.ActualWidth > 0 && everything.ActualWidth < 790; } }

        internal static string Percent(int n) { return Localization.T(n + "%", n + " %"); }

        void ReadAccessibility()
        {
            size = Accessibility.ReadSize(ValueStore.Read(Settings, "Groesse")); contrast = ValueStore.Read(Settings, "Kontrast") == "an";
            Accessibility.Calm = ValueStore.Read(Settings, "Animationen") == "aus"; focusStrong = ValueStore.Read(Settings, "Fokusrahmen") == "stark";
        }

        internal void SetSize(int n, bool remember)
        {
            size = n; if (remember) ValueStore.Write(Settings, "Groesse", n.ToString());
            Enlarge(); FitWindow(false);
            if (page == "Einstellungen") Draw();
            if (remember) Notify(Localization.T("Size: " + Percent(n), "Größe: " + Percent(n)) + (n == 100 ? "" : Localization.T(". Ctrl + 0 goes back to 100%.", ". Strg + 0 stellt 100 % ein.")));
        }
        void Enlarge()
        {
            var z = new ScaleTransform(size / 100.0, size / 100.0); z.Freeze(); Resources["Zoom"] = z; // Tooltips and the context menu are windows of their own and get it from here.
            everything.LayoutTransform = size == 100 ? Transform.Identity : z;
            // Between the pixels, lines and text would be blurry.
            everything.SnapsToDevicePixels = size != 100; TextOptions.SetTextFormattingMode(this, size == 100 ? TextFormattingMode.Display : TextFormattingMode.Ideal);
        }

        // Smallest size and position follow the screen. A window outside of it stays where it is.
        internal void FitWindow(bool start, bool cap = false)
        {
            var a = workArea != null ? workArea() : Accessibility.WorkArea(this); var s = size / 100.0;
            MinWidth = Math.Min(MinWidthPx * s, a.Width); MinHeight = Math.Min(MinHeightPx * s, a.Height);
            if (start) { Width = Math.Min(Wide * Math.Max(1, s), a.Width); Height = Math.Min(High * Math.Max(1, s), a.Height); return; }
            if (WindowState != WindowState.Normal || !IsLoaded) return;
            var present = a.IntersectsWith(new Rect(Left, Top, ActualWidth, ActualHeight)); double b = Math.Max(Width, MinWidth), h = Math.Max(Height, MinHeight); if (cap && present) { b = Math.Min(b, a.Width); h = Math.Min(h, a.Height); }
            if (b == Width && h == Height) return;
            // It only moves fully onto the screen if the size changes. Whoever pushed it over the edge means it that way.
            Width = b; Height = h; if (present) { Left = Math.Max(a.Left, Math.Min(Left, a.Right - b)); Top = Math.Max(a.Top, Math.Min(Top, a.Bottom - h)); }
        }

        // When Windows switches a contrast theme on or off, the window redraws itself.
        void SystemChanged() { var s = SystemState(); if (s != systemColors) ApplyStyle(); }
        static string SystemState() { var s = Accessibility.SystemPalette(); return s == null ? "" : string.Join(" ", s); }

        internal void SetAccessibility(bool? newContrast, bool? calm, bool? strong, bool remember)
        {
            contrast = newContrast ?? contrast; Accessibility.Calm = calm ?? Accessibility.Calm; focusStrong = strong ?? focusStrong;
            if (remember) { ValueStore.Write(Settings, "Kontrast", contrast ? "an" : "aus"); ValueStore.Write(Settings, "Animationen", Accessibility.Calm ? "aus" : "windows"); ValueStore.Write(Settings, "Fokusrahmen", focusStrong ? "stark" : "normal"); }
            Rotate(searchGlyph, false); ApplyStyle();
        }

        void Wheel(MouseWheelEventArgs e)
        {
            if (Accessibility.Keys() != ModifierKeys.Control) return;
            e.Handled = true; WheelTurn(e.Delta);
        }
        // Fine wheels and touchpads report many small steps.
        internal void WheelTurn(int d) { wheelRest += d; for (; Math.Abs(wheelRest) >= 120; wheelRest -= Math.Sign(wheelRest) * 120) Step(Math.Sign(wheelRest)); }
        internal void Step(int direction) { SetSize(direction == 0 ? 100 : Accessibility.Next(size, direction), true); }

        // ---------- Focus ----------
        // The same control after redrawing: same kind and identifier or same name.
        static Control Find(DependencyObject wo, Control old)
        {
            if (old == null) return null;
            return Controls(wo).FirstOrDefault(x => x.GetType() == old.GetType() && x.IsEnabled && x.IsVisible && x.Focusable && (old.Uid != "" ? x.Uid == old.Uid : Named(x) == Named(old)));
        }
        Control FocusIn(Visual wo) { var c = FocusManager.GetFocusedElement(this) as Control; return c != null && wo.IsAncestorOf(c) ? c : null; }

        // F6 switches between menu, page and job, as in many Windows programs.
        internal bool NextRegion(bool back)
        {
            if (overlay.Visibility == Visibility.Visible || menu.Visibility == Visibility.Visible) return false;
            var locations = new List<FrameworkElement> { left, scroller }; if (floating.IsVisible && popup.IsEnabled) locations.Add(floating);
            var c = FocusManager.GetFocusedElement(this) as Visual; var here = c == null ? -1 : locations.FindIndex(x => x == c || x.IsAncestorOf(c)); if (here < 0 && back) here = 0;
            for (int i = 1; i <= locations.Count; i++)
            {
                var target = locations[((here + (back ? -i : i)) % locations.Count + locations.Count) % locations.Count];
                if (target == left ? navCurrent.Focus() || Has(left) : target == floating ? popupHeader.Focus() || Has(floating) : content.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)) || scroller.Focus() || Has(scroller)) return true;
            }
            return true;
        }
        bool Has(FrameworkElement x) { var c = FocusManager.GetFocusedElement(this) as Visual; return c != null && (x == c || x.IsAncestorOf(c)); }

        // Text box with its own context menu. The one from Windows follows neither the size nor the colors.
        internal static TextBox Field(string text, string name)
        {
            var t = new TextBox { Text = text }; AutomationProperties.SetName(t, name); var m = new ContextMenu();
            foreach (var x in new[] { Tuple.Create(ApplicationCommands.Cut, Localization.T("Cut", "Ausschneiden")), Tuple.Create(ApplicationCommands.Copy, Localization.T("Copy", "Kopieren")), Tuple.Create(ApplicationCommands.Paste, Localization.T("Paste", "Einfügen")), Tuple.Create(ApplicationCommands.SelectAll, Localization.T("Select all", "Alles auswählen")) })
                m.Items.Add(new MenuItem { Command = x.Item1, Header = x.Item2, CommandTarget = t });
            t.ContextMenu = m; return t;
        }

        // ---------- Settings ----------
        void SizeChoice(Func<string, string, string, bool, FrameworkElement, Action, RadioButton> choice, Func<string, UIElement> add)
        {
            var i = Section(content, Localization.T("Size", "Größe"));
            i.Children.Add(add(Localization.T("Comes on top of the scaling in Windows. Also with Ctrl + plus, Ctrl + minus, or Ctrl + mouse wheel. Ctrl + 0 always goes back to 100%.", "Kommt zur Skalierung von Windows dazu. Geht auch mit Strg + Plus, Strg + Minus oder Strg + Mausrad. Strg + 0 stellt immer 100 % ein.")));
            i.Children.Add(MakeGrid(Accessibility.Levels.Select(n => (UIElement)choice("size", Percent(n), null, size == n, null, () => SetSize(n, true))), 125));
        }
        void AccessibilityChoice()
        {
            var i = Section(content, Localization.T("Accessibility", "Barrierefreiheit")); var system = Accessibility.SystemPalette() != null;
            Action<string, string, bool, bool, Action<bool>> add = (name, text, on, works, perform) =>
            {
                var s = new CheckBox { Style = (Style)FindResource("Switch"), IsChecked = on, IsEnabled = works, Margin = new Thickness(10, 0, 0, 0) }; AutomationProperties.SetName(s, name); AutomationProperties.SetHelpText(s, text);
                s.Click += (o, e) => perform(s.IsChecked == true); i.Children.Add(Card(Row(null, name, text, 0, s)));
            };
            add(Localization.T("High contrast", "Hoher Kontrast"), system ? Localization.T("A contrast theme is on in Windows. WUT uses its colors.", "In Windows ist ein Kontrastdesign an. WUT benutzt dessen Farben.") : Localization.T("Stronger colors for text, borders, and icons", "Kräftigere Farben für Schrift, Rahmen und Symbole"), contrast || system, !system, w => SetAccessibility(w, null, null, true));
            add(Localization.T("Always turn off animations", "Animationen immer ausschalten"), Localization.T("Otherwise WUT follows the setting in Windows.", "Sonst richtet sich WUT nach der Einstellung in Windows."), Accessibility.Calm, true, w => SetAccessibility(null, w, null, true));
            add(Localization.T("Strong focus frame", "Deutlicher Fokusrahmen"), Localization.T("Shows more clearly where you are when you use the keyboard. F6 moves between menu, page, and queued changes.", "Zeigt beim Bedienen mit der Tastatur klarer, wo du bist. F6 wechselt zwischen Menü, Seite und vorgemerkten Änderungen."), focusStrong, true, w => SetAccessibility(null, null, w, true));
        }
    }
}
