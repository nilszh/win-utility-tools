// Window: frame, look, job and dialogs. The single pages are in Pages.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace WinUtilityTools
{
    // A queued change.
    public class QueueItem
    {
        public string K, Restart, HistoryKey;
        public Func<string> Name, Kind, HistoryKind; // follow the language, even if already queued
        // What happens on applying: "What" in whole, simple sentences, "Details" the technical part. Popup and confirmation show both through MainWindow.Explanation.
        public Func<string> What, Details;
        public int Risk;
        public bool Gone { get { return Deletes || K.StartsWith("a:") || K.StartsWith("d:"); } } // removes an app, a program or a startup entry
        public bool Deletes; // deletes a startup entry
        public StartupEntry Start; // this is how the entry looked when it was queued
        public Patience Wait; // for changes that wait for something at the end
        public Trace Trace; // remembered on uninstalling, for the search for leftovers
        public bool Export; // belongs in an exported selection
        public Func<string> Page; // official website of the program, in case WUT cannot download it
        public Action<Action<string>> Action;
        public Func<string> Note; // set by the action if it worked but something about the result has to be said
    }

    public partial class MainWindow : Window
    {
        // Names and values of the settings (Akzent, Eingeklappt, "an", "aus" …) are stored on users' PCs, so they stay German everywhere.
        internal static string Settings = @"HKCU\Software\" + Project.Name;
        // Raised: surface of popup, menu, dialog and hint. Btn…: buttons. Hover: row under the mouse.
        static readonly string[] ThemeColors = { "Bg", "Surface", "Surface2", "Border", "Text", "Muted", "Yellow", "YellowZone", "Red", "RedZone", "Raised", "Btn", "BtnBorder", "BtnHover", "BtnPressed", "Hover" };
        const string Palette = "#0d0f12 #161a20 #242a33 #2a313a #edf0f3 #9da8b4 #ffd35c #382e13 #ff8d86 #411f20 #1a1f26 #232932 #2f3742 #2d3540 #1d222a #1e242c";
        // High contrast: text at least 7:1, borders and icons at least 3:1. The tests measure this.
        const string ContrastPalette = "#000000 #000000 #1c1c1c #9a9a9a #ffffff #e6e6e6 #ffe27a #2b2200 #ffb8b2 #330d0b #000000 #0d0d0d #c8c8c8 #2a2a2a #333333 #1a1a1a";
        // The same accent colors, brighter for high contrast.
        static readonly Dictionary<string, string> ContrastAccents = new Dictionary<string, string>
        {
            { "Türkis", "#5eead4" }, { "Blau", "#a3d0ff" }, { "Grün", "#8cf0a4" }, { "Violett", "#d9caff" }, { "Rot", "#ffbcc3" }
        };
        // Stored key: color, name in English and German
        public static readonly Dictionary<string, string[]> Accents = new Dictionary<string, string[]>
        {
            { "Türkis", new[] { "#2dd4bf", "Teal", "Türkis" } }, { "Blau", new[] { "#5aa9ff", "Blue", "Blau" } }, { "Grün", new[] { "#5fd47a", "Green", "Grün" } },
            { "Violett", new[] { "#b79cff", "Violet", "Violett" } }, { "Rot", new[] { "#ff7381", "Red", "Rot" } }
        };

        string accent, page = "Übersicht", search = "";
        // WUT is always dark, unless a contrast theme of Windows demands something else.
        static bool Dark { get { var s = Accessibility.SystemPalette(); return s == null || Accessibility.Brightness(s[0]) < .18; } }
        const double Spacing = 6; // space between two boxes

        readonly Grid everything = new Grid(); // the whole content, the chosen size takes effect here
        readonly Region left = new Region(AutomationControlType.Group) { Width = Column };
        readonly StackPanel nav = new StackPanel { Margin = new Thickness(8, 10, 8, 12) };
        readonly StackPanel content = new StackPanel { MaxWidth = 1120, HorizontalAlignment = HorizontalAlignment.Stretch };
        readonly ScrollViewer scroller = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
        readonly DockPanel surface = new DockPanel();
        readonly Grid overlay = new Grid { Visibility = Visibility.Collapsed };
        readonly Grid message = new Grid { Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(Column + 16, 0, 16, 24), MaxWidth = 700 };
        readonly TextBlock messageText = new TextBlock { TextWrapping = TextWrapping.Wrap };
        readonly DispatcherTimer messageTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        readonly List<QueueItem> job = new List<QueueItem>();
        bool running;
        // While something is running, version menu and job are locked.
        bool busy { get { return running; } set { running = value; DrawBottom(); } }
        Action cancel; // Escape in the open dialog

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr f, int a, ref int w, int n);

        public MainWindow()
        {
            Localization.Read(); Arrange();
            Title = "WUT – " + Project.Name;
            ReadAccessibility(); FitWindow(true);
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            UseLayoutRounding = true;
            Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(Json.Resource("Style.xaml")));

            BuildBottom();
            // With Tab the menu comes first, then the version below it.
            left.RowDefinitions.Add(new RowDefinition()); left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); DockPanel.SetDock(left, Dock.Left);
            left.Children.Add(new ScrollViewer { Content = nav, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }); Grid.SetRow(footer, 1); left.Children.Add(footer);
            var frame = new Border { Padding = new Thickness(26, 18, 26, 36), Child = content };
            scroller.Content = frame;
            // The popup floats above the page. The page gets so much extra space at the bottom that everything below can be scrolled into view.
            var right = new Grid(); right.Children.Add(scroller); right.Children.Add(floating);
            right.SizeChanged += (o, e) => { popupScroller.MaxHeight = e.NewSize.Height * .45; spaceRight = e.NewSize.Width; Position(); };
            // Pages without buttons can be scrolled with the arrow keys too.
            scroller.FocusVisualStyle = (Style)FindResource("FocusInner"); scroller.ScrollChanged += (o, e) => scroller.Focusable = scroller.ScrollableHeight > 0;
            Action space = () => { frame.Padding = new Thickness(Narrow ? 14 : 26, 18, Narrow ? 14 : 26, 36 + (floating.IsVisible ? floating.ActualHeight : 0)); Position(); };
            floating.SizeChanged += (o, e) => space(); floating.IsVisibleChanged += (o, e) => space();
            surface.Children.Add(left); surface.Children.Add(right);
            message.Children.Add(Shadow()); message.Children.Add(FloatingPanel(messageText, new Thickness(16, 10, 16, 10), "AccentBorder"));
            AutomationProperties.SetLiveSetting(messageText, AutomationLiveSetting.Polite);
            messageTimer.Tick += (o, e) => { messageTimer.Stop(); message.Visibility = Visibility.Collapsed; };
            overlay.Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0));
            // Arrow keys and Ctrl + Tab do not lead out of the dialog either.
            KeyboardNavigation.SetTabNavigation(overlay, KeyboardNavigationMode.Cycle); KeyboardNavigation.SetDirectionalNavigation(overlay, KeyboardNavigationMode.Cycle); KeyboardNavigation.SetControlTabNavigation(overlay, KeyboardNavigationMode.Cycle);
            everything.SizeChanged += (o, e) => { space(); FitDialog(); };
            everything.Children.Add(surface); everything.Children.Add(menu); everything.Children.Add(overlay); everything.Children.Add(message);
            Content = everything; Enlarge();
            ColorOf(this, BackgroundProperty, "Bg"); ColorOf(this, ForegroundProperty, "Text");
            SetResourceReference(FontFamilyProperty, "Font"); SetResourceReference(FontSizeProperty, "Fs");
            ColorOf(messageText, TextBlock.ForegroundProperty, "Text");

            hitTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(700), DispatcherPriority.Background, (o, e) => AnnounceHits(), Dispatcher); hitTimer.Stop();
            // Nobody reads "Stil" and "Helligkeit" from versions before 0.8.0 any more.
            var a = ValueStore.Read(Settings, "Akzent"); accent = a != null && Accents.ContainsKey(a) ? a : "Türkis";
            SourceInitialized += (o, e) => TitleBar();
            Closing += (o, e) => { if (busy) { e.Cancel = true; Notify(Localization.T("Please wait until the current change is finished.", "Bitte warte, bis die laufende Änderung fertig ist.")); } else if (isoStop != null) { e.Cancel = true; var y = IsoClose(); } };
            PreviewKeyDown += (o, e) =>
            {
                var r = Accessibility.Direction(e.Key, Accessibility.Keys()); if (r != null) { Step(r.Value); e.Handled = true; return; }
                e.Handled = (e.Key == Key.F6 && (Accessibility.Keys() & ~ModifierKeys.Shift) == 0 && NextRegion(Accessibility.Keys() == ModifierKeys.Shift)) || OnKey(e.Key, e.IsRepeat);
            };
            PreviewMouseWheel += (o, e) => Wheel(e);
            Accessibility.Listen(this, SystemChanged, () => FitWindow(false));
            Loaded += (o, e) => { FitWindow(false, true); LoadAll(); };
            ApplyStyle();
        }

        public void Place(string newAccent, bool remember)
        {
            accent = newAccent; if (remember) ValueStore.Write(Settings, "Akzent", accent);
            ApplyStyle();
        }

        // Switches the language in the running window. Page, selection and job stay.
        public void Speak(bool german, bool remember)
        {
            if (busy) return;
            Localization.German = german; if (remember) Localization.Remember();
            Arrange(); icons.Children.RemoveAt(0); icons.Children.Insert(0, Shortcuts()); messageTimer.Stop(); message.Visibility = Visibility.Collapsed;
            Draw();
        }

        static Color C(string s) { return (Color)ColorConverter.ConvertFromString(s); }
        static Color Mix(Color a, Color b, double t) { return Color.FromRgb((byte)(a.R * t + b.R * (1 - t)), (byte)(a.G * t + b.G * (1 - t)), (byte)(a.B * t + b.B * (1 - t))); }

        void ApplyStyle()
        {
            // Windows shows tooltip and context menu with an animation unless something else is set here.
            foreach (var k in new[] { SystemParameters.ToolTipPopupAnimationKey, SystemParameters.MenuPopupAnimationKey }) if (Accessibility.Calm) Resources[k] = System.Windows.Controls.Primitives.PopupAnimation.None; else Resources.Remove(k);
            systemColors = SystemState(); Paint(Resources, accent, contrast, focusStrong); TitleBar(); Draw();
        }

        // Colors and sizes for Style.xaml. The setup looks like this too.
        internal static void Paint(ResourceDictionary r, string accent, bool contrast = false, bool focusStrong = false)
        {
            // If a contrast theme is on in Windows, its colors apply, always as a pair: text on background and text on selection.
            var s = Accessibility.SystemPalette(); if (s != null) contrast = true;
            Action<string, Color> f = (k, c) => { var b = new SolidColorBrush(c); b.Freeze(); r[k] = b; };
            var p = s != null ? ThemeColors.Select(k => new[] { "Border", "Text", "Muted", "Yellow", "Red", "BtnBorder" }.Contains(k) ? s[1] : s[0]).ToArray() : (contrast ? ContrastPalette : Palette).Split(' ').Select(C).ToArray();
            for (int i = 0; i < ThemeColors.Length; i++) f(ThemeColors[i], p[i]);
            var ak = C(contrast ? ContrastAccents[accent] : Accents[accent][0]); var onAccent = contrast ? p[0] : C("#0a1214");
            // If the selection color stands out too little from the background, the text color applies.
            if (s != null) { var good = Accessibility.Contrast(s[2], s[0]) >= 4.5 && Accessibility.Contrast(s[2], s[3]) >= 4.5; ak = good ? s[2] : s[1]; onAccent = good ? s[3] : s[0]; }
            // GitHub allows its mark only in pure black or white, the two next to it adapt.
            f("Glyph", Dark ? Colors.White : Colors.Black);
            f("Accent", ak); f("OnAccent", onAccent); f("OnRed", contrast ? p[0] : onAccent); f("Soft", Mix(ak, p[1], s != null ? 0 : .16));
            f("AccentHover", s != null ? ak : Mix(ak, Colors.White, .84)); f("AccentBorder", contrast ? ak : Mix(ak, p[10], .55));
            f("RedSoft", Mix(p[8], p[1], s != null ? 0 : .15)); f("RedBorder", contrast ? p[8] : Mix(p[8], p[10], .5)); f("RedHover", s != null ? p[8] : Mix(p[8], Colors.White, .84)); f("BorderHover", contrast ? ak : Mix(p[5], p[3], .3)); f("BtnBorderHover", contrast ? ak : p[12]);
            // With high contrast, disabled items stay readable too. Clear focus: twice as thick and in the text color.
            r["Dim"] = contrast ? .75 : .45; r["Bar"] = contrast ? 1.0 : .4; f("Track", contrast ? p[4] : Colors.Transparent);
            f("Fk", focusStrong ? p[4] : ak); r["FkD"] = focusStrong ? 4.0 : 2.0; r["FkT"] = new Thickness(focusStrong ? 4 : 2); r["FkM"] = new Thickness(focusStrong ? -7 : -4);
            // Every row is a box with a fine border, the boxes lie together on a round surface.
            f("RowSurface", contrast ? p[1] : C("#191e25")); f("CardBorder", contrast ? p[3] : Colors.Transparent);
            f("NavHere", s != null ? p[2] : Mix(ak, p[1], .16)); f("NavHover", p[15]); f("NavMark", contrast ? ak : Colors.Transparent); f("NavMarkGone", contrast ? p[8] : Colors.Transparent);
            // The three steps for round corners: small, medium, large.
            double r1 = 5, r2 = 8, r3 = 13;
            r["R1"] = new CornerRadius(r1); r["R2"] = new CornerRadius(r2); r["R3"] = new CornerRadius(r3);
            r["Rf"] = r2 + 4; r["D2"] = r2; r["D3"] = r3; r["Dz"] = r2 - 2;
            r["Fs"] = 14.0; r["FsSmall"] = 13.0;
            r["FsPopup"] = 15.0; r["FsFine"] = 12.0; // count and button in the popup, technical text in the details
            r["Pp"] = new Thickness(20, 15, 18, 15); r["Pk"] = new Thickness(7, 3, 11, 4);
            r["Kp"] = new Thickness(14, 6, 14, 7); r["KpH"] = new Thickness(15, 7, 15, 8);
            r["Np"] = new Thickness(12, 7, 12, 7);
            r["Zp"] = new Thickness(12, 10, 12, 10); r["Zm"] = new Thickness(0, 0, 0, Spacing);
            r["Font"] = new FontFamily("Bahnschrift, Segoe UI");
        }

        void TitleBar()
        {
            var h = new WindowInteropHelper(this).Handle; int on = Dark ? 1 : 0;
            if (h != IntPtr.Zero) DwmSetWindowAttribute(h, 20, ref on, 4);
        }

        internal static void ColorOf(FrameworkElement e, DependencyProperty p, string key) { e.SetResourceReference(p, key); }

        // ---------- Building blocks ----------
        internal static TextBlock Text(string s, string color = "Text", bool bold = false, string size = "Fs")
        {
            var t = new TextBlock { Text = s, TextWrapping = TextWrapping.Wrap, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center };
            ColorOf(t, TextBlock.ForegroundProperty, color); t.SetResourceReference(TextBlock.FontSizeProperty, size);
            return t;
        }

        Button Button(string s, Action a, string kind = null)
        {
            var b = new Button { Content = s, Margin = new Thickness(8, 0, 0, 0) };
            if (kind != null) b.Style = (Style)FindResource(kind);
            b.Click += (o, e) => a();
            return b;
        }

        Path ReloadGlyph() { return Picture(Info["Programm-Updates"].Icon, 14); }
        // For buttons that only load or search again: the round arrow instead of the text. The text stays as hint and as name for the screen reader.
        Button ReloadButton(string name, Action a)
        {
            var i = ReloadGlyph(); ColorOf(i, Shape.StrokeProperty, "Text"); i.HorizontalAlignment = HorizontalAlignment.Center;
            // The invisible line of text makes the button exactly as high as the text buttons next to it.
            var line = Text(" "); line.Visibility = Visibility.Hidden; var g = new Grid(); g.Children.Add(line); g.Children.Add(i);
            var b = Button(null, a); b.Content = g; b.ToolTip = name; AutomationProperties.SetName(b, name); return b;
        }

        static Border Marker(string s, int risk)
        {
            var t = Text(s, risk == 2 ? "Red" : "Yellow", true); t.FontSize = 12;
            var b = new Border { Child = t, Padding = new Thickness(7, 0, 7, 1), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            ColorOf(b, Border.BackgroundProperty, risk == 2 ? "RedZone" : "YellowZone"); b.SetResourceReference(Border.CornerRadiusProperty, "R1");
            return b;
        }
        internal static string RiskText(int r) { return r == 2 ? Localization.T("Risky", "Riskant") : Localization.T("Has side effects", "Mit Nebenwirkung"); }

        // What floats above the page: popup, version menu, dialog and hint. The shadow lies on its own surface behind it, otherwise the text would be blurry.
        static Border FloatingPanel(UIElement x, Thickness inside, string border)
        {
            var b = new Border { Child = x, Padding = inside, BorderThickness = new Thickness(1) };
            ColorOf(b, Border.BackgroundProperty, "Raised"); ColorOf(b, Border.BorderBrushProperty, border); b.SetResourceReference(Border.CornerRadiusProperty, "R3");
            return b;
        }
        static Border Shadow()
        {
            var b = new Border { Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 24, ShadowDepth = 4, Direction = 270, Opacity = .35 } };
            ColorOf(b, Border.BackgroundProperty, "Raised"); b.SetResourceReference(Border.CornerRadiusProperty, "R3"); return b;
        }

        // Short fade-in. Whoever has switched animations off in Windows or in WUT gets none. Tests put something else in here.
        internal static bool MotionDefault() { return !Accessibility.Calm && SystemParameters.ClientAreaAnimation; }
        internal static Func<bool> Motion = MotionDefault;
        internal static void Fade(UIElement e) { if (Motion()) e.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120)) { FillBehavior = FillBehavior.Stop }); }
        // Bar without a known end: calm up and down, without animations a half bright bar.
        internal static void Endless(ProgressBar b, bool on)
        {
            b.IsIndeterminate = on; b.BeginAnimation(OpacityProperty, null); b.Opacity = on ? .5 : 1;
            if (on && Motion()) b.BeginAnimation(OpacityProperty, new DoubleAnimation(1, .35, TimeSpan.FromMilliseconds(900)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
        }

        // Rotates a glyph while something is running. Without animations it stands still.
        internal static void Rotate(UIElement e, bool on)
        {
            var d = e.RenderTransform as RotateTransform; if (on == (d != null)) return;
            e.RenderTransform = on ? d = new RotateTransform() : null; e.RenderTransformOrigin = new Point(.5, .5);
            if (on && Motion()) d.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1)) { RepeatBehavior = RepeatBehavior.Forever });
        }

        static Path Picture(string data, double size)
        {
            var p = new Path { Data = Geometry.Parse(data), Width = size, Height = size, Stretch = Stretch.Uniform, StrokeThickness = 1.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Center };
            return p;
        }

        // ---------- Drawing ----------
        void Go(string s) { page = s; search = ""; waitingFor = null; Draw(); scroller.ScrollToTop(); navCurrent.BringIntoView(); } // in a low window too, the menu shows where you are

        void Draw()
        {
            Language = XmlLanguage.GetLanguage(Localization.Culture.Name); // for screen readers
            DrawNav(); DrawBottom();
            var state = scroller.VerticalOffset; var old = FocusIn(content); AutomationProperties.SetName(scroller, Page(page));
            content.Children.Clear();
            Pages[page]();
            // The focus stays on the same button. If it no longer exists, it goes to the menu instead of nowhere.
            if (old != null) { content.UpdateLayout(); (Find(content, old) ?? navCurrent).Focus(); }
            scroller.ScrollToVerticalOffset(state);
        }

        void DrawNav()
        {
            var old = FocusIn(nav); AutomationProperties.SetName(left, Localization.T("Menu", "Menü"));
            nav.Children.Clear();
            nav.Children.Add(Header());
            nav.Children.Add(NavButton("Übersicht"));
            foreach (var g in Groups)
            {
                var t = Text(g.Item1(), "Muted", true); t.FontSize = 12; t.Margin = new Thickness(12, 14, 0, 4); AutomationProperties.SetHeadingLevel(t, AutomationHeadingLevel.Level2);
                nav.Children.Add(t);
                foreach (var s in g.Item2) nav.Children.Add(NavButton(s));
            }
            if (old != null) (Find(nav, old) ?? navCurrent).Focus();
        }

        // Mark and short name above the menu. The paths are the same as in brand/wut.svg.
        UIElement Header()
        {
            const double g = 32; // Border in the mark: 2 of 16 parts
            var t = Text("WUT", "Text", true); t.FontSize = 21; t.Margin = new Thickness(7, 0, 0, 0);
            var s = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12 - g / 8, 0, 0, 10), ToolTip = Project.Name };
            s.Children.Add(Glyph(g)); s.Children.Add(t);
            return s;
        }
        internal static UIElement Glyph(double size)
        {
            var c = new Canvas { Width = 16, Height = 16 };
            foreach (var x in new[] { new[] { "M5 4H11M8 4V11", "Accent" }, new[] { "M3 3V10.5L4.5 12H6.5L8 10.5L9.5 12H11.5L13 10.5V3", "Text" } })
            {
                var p = new Path { Data = Geometry.Parse(x[0]), StrokeThickness = 2 };
                ColorOf(p, Shape.StrokeProperty, x[1]); c.Children.Add(p);
            }
            return new Viewbox { Width = size, Height = size, Child = c };
        }

        Button NavButton(string s)
        {
            var here = s == page; var d = new DockPanel(); var gone = Removed(s);
            var color = !here ? "Text" : gone ? "Red" : "Accent";
            var i = Picture(Info[s].Icon, 17); i.Margin = new Thickness(0, 0, 11, 0); ColorOf(i, Shape.StrokeProperty, color); d.Children.Add(i);
            var n = job.Count(p => Info[s].Ident != null && p.K.StartsWith(Info[s].Ident));
            if (n > 0) { var onlyRemove = job.Where(p => p.K.StartsWith(Info[s].Ident)).All(p => p.Gone); var z = Text((onlyRemove ? "−" : "") + n, onlyRemove ? "Red" : "Accent", true); /* not recognizable by color alone */ DockPanel.SetDock(z, Dock.Right); d.Children.Add(z); }
            d.Children.Add(Text(Page(s), color, here));
            var b = new NavButton { Content = d, Style = (Style)FindResource("Nav"), HorizontalContentAlignment = HorizontalAlignment.Stretch, IsOpen = here, Uid = s };
            if (here) navCurrent = b;
            if (here) b.Tag = gone ? "heregone" : "here";
            AutomationProperties.SetName(b, Page(s) + (n > 0 ? ", " + n + Localization.T(" queued", " vorgemerkt") : ""));
            b.Click += (o, e) => Go(s);
            return b;
        }

        // On these pages a check mark means remove.
        static bool Removed(string s) { return s == "Deinstallieren" || s == "Windows-Apps"; }

        static string Number(int n) { return Localization.Total(n, "change", "changes", "Änderung", "Änderungen"); }

        void Notify(string s)
        {
            if (message.Visibility != Visibility.Visible) Fade(message);
            messageText.Text = s; message.Visibility = Visibility.Visible; messageTimer.Stop(); messageTimer.Start(); Accessibility.Notify(messageText);
        }

        // ---------- Job ----------
        bool Queued(string k) { return job.Any(p => p.K == k); }
        internal void Remember(QueueItem p) { if (!Queued(p.K)) job.Add(p); DrawNav(); DrawBottom(); }
        internal void Unqueue(string k) { job.RemoveAll(p => p.K == k); DrawNav(); DrawBottom(); }

        // ---------- Dialogs ----------
        void Overlay(string title, UIElement center, params UIElement[] buttons) { Overlay(title, center, null, buttons); }
        // "bottom" stays fixed above the buttons and does not scroll along.
        void Overlay(string title, UIElement center, FrameworkElement bottom, UIElement[] buttons)
        {
            CloseMenu(); RememberFocus();
            var s = new DockPanel();
            var t = Text(title, "Text", true); t.FontSize = 19; t.Margin = new Thickness(0, 0, 0, 12); AutomationProperties.SetHeadingLevel(t, AutomationHeadingLevel.Level1);
            DockPanel.SetDock(t, Dock.Top); s.Children.Add(t);
            var k = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) }; // If not all buttons fit next to each other, they wrap.
            foreach (var x in buttons) k.Children.Add(x);
            DockPanel.SetDock(k, Dock.Bottom); s.Children.Add(k);
            if (bottom != null) { DockPanel.SetDock(bottom, Dock.Bottom); s.Children.Add(bottom); }
            // What does not fit completely can be reached with Tab and scrolled with the arrow keys.
            var r = new ScrollViewer { Content = center, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, FocusVisualStyle = (Style)FindResource("Focus") };
            KeyboardNavigation.SetTabIndex(r, 0); KeyboardNavigation.SetTabNavigation(r, KeyboardNavigationMode.Local); AutomationProperties.SetName(r, title); r.ScrollChanged += (o, e) => r.Focusable = r.ScrollableHeight > 0; s.Children.Add(r);
            var b = new Region(AutomationControlType.Window) { MaxWidth = 680, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FocusVisualStyle = null }; AutomationProperties.SetName(b, title); AutomationProperties.SetIsDialog(b, true);
            var m = center as FrameworkElement; dialogWidth = m != null && m.Tag is double ? (double)m.Tag + 50 : 460; dialog = b;
            b.Children.Add(Shadow()); b.Children.Add(FloatingPanel(s, new Thickness(24, 20, 24, 20), "BtnBorder")); if (overlay.Visibility != Visibility.Visible) Fade(overlay);
            overlay.Children.Clear(); overlay.Children.Add(b); overlay.Visibility = Visibility.Visible; FitDialog();
            KeyboardNavigation.SetTabNavigation(surface, KeyboardNavigationMode.None);
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (dialog != b || b.IsAncestorOf(FocusManager.GetFocusedElement(this) as Visual ?? this)) return;
                // Without a button the dialog itself gets the focus, otherwise it would stay on the page behind it.
                overlay.MoveFocus(new TraversalRequest(FocusNavigationDirection.Last)); if (!Has(overlay)) { b.Focusable = true; b.Focus(); }
            }), DispatcherPriority.Input);
        }
        Region dialog; double dialogWidth;
        void FitDialog()
        {
            if (dialog == null) return; double b = everything.ActualWidth, h = everything.ActualHeight; if (b <= 0) return;
            dialog.Margin = new Thickness(h < 440 || b < 560 ? 8 : 24); dialog.MinWidth = Math.Max(0, Math.Min(dialogWidth, b - 2 * dialog.Margin.Left));
        }
        void Gone() { overlay.Visibility = Visibility.Collapsed; overlay.Children.Clear(); dialog = null; cancel = null; KeyboardNavigation.SetTabNavigation(surface, KeyboardNavigationMode.Continue); RestoreFocus(); }

        Task<bool> Ask(string title, UIElement center, string yes) { return Ask(title, center, yes, Localization.T("Cancel", "Abbrechen")); }
        Task<bool> Ask(string title, UIElement center, string yes, string no)
        {
            var t = new TaskCompletionSource<bool>();
            Action<bool> done = w => { Gone(); t.TrySetResult(w); };
            var l = new List<UIElement>();
            if (no != null) l.Add(Button(no, () => done(false)));
            if (yes != null) l.Add(Button(yes, () => done(true), "Primary"));
            Overlay(title, center, l.ToArray());
            cancel = () => done(false);
            return t.Task;
        }

        internal static UIElement Box(string s, string size = "FsSmall")
        {
            var t = Text(s, "Text", false, size); t.FontFamily = new FontFamily("Cascadia Mono, Consolas");
            var b = new Border { Child = t, Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 5, 0, 5) };
            ColorOf(b, Border.BackgroundProperty, "Surface2"); b.SetResourceReference(Border.CornerRadiusProperty, "R2");
            return b;
        }

        async Task Apply()
        {
            if (job.Count > 0 && overlay.Visibility != Visibility.Visible) await Run(job.ToList(), true);
        }
        internal static UIElement Hint(string s) { var t = Text(s, "Muted", false, "FsSmall"); t.Margin = new Thickness(0, 8, 0, 0); return t; }

        Button PageButton(QueueItem p)
        {
            var b = Button(Localization.T("Official website", "Offizielle Webseite"), () => openPage(p.Page())); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 3, 0, 12);
            AutomationProperties.SetName(b, p.Name() + Localization.T(": open website", ": Webseite öffnen")); return b;
        }

        // In simple words what happens on applying. Empty only for items without an explanation of their own.
        internal static string Consequences(QueueItem p)
        {
            var fresh = p.Restart == "pc" ? Localization.T("Only takes effect after you restart your PC.", "Gilt erst nach einem Neustart des PCs.") : p.Restart == "explorer" ? Localization.T("May only show after File Explorer restarts. WUT offers that at the end.", "Zeigt sich eventuell erst, wenn der Explorer neu gestartet ist. Das bietet WUT am Ende an.") : null;
            return string.Join(" ", new[] { p.What == null ? null : p.What(), fresh }.Where(s => !string.IsNullOrEmpty(s)));
        }
        // The same explanation in the popup and in the confirmation, so that the two never say different things.
        StackPanel Explanation(QueueItem p)
        {
            var s = new StackPanel(); var f = Consequences(p); if (f != "") s.Children.Add(Text(f, "Text", false, "FsSmall"));
            var d = p.Details == null ? null : p.Details(); if (!string.IsNullOrEmpty(d)) s.Children.Add(Box(d, "FsFine"));
            if (p.Page != null) s.Children.Add(PageButton(p));
            return s;
        }

        // The only question before every change: 1 = with point, 0 = without, -1 = cancel. The check mark is set anew every time.
        Task<int> Confirm(List<QueueItem> l)
        {
            var t = new TaskCompletionSource<int>(); Action<int> done = w => { Gone(); t.TrySetResult(w); };
            var s = new StackPanel(); var tool = l.All(p => p.K.StartsWith("w:"));
            foreach (var p in l)
            {
                var k = new StackPanel { Orientation = Orientation.Horizontal }; k.Children.Add(Text(p.Name(), "Text", true));
                if (p.Risk > 0) k.Children.Add(Marker(RiskText(p.Risk), p.Risk));
                s.Children.Add(k); if (!tool) s.Children.Add(Text(p.Kind(), "Muted", false, "FsSmall")); // For tools the button already says so.
                var e = Explanation(p); e.Margin = new Thickness(0, 2, 0, 12); s.Children.Add(e);
            }
            if (l.Any(p => p.K.StartsWith("p:") || p.K.StartsWith("v:"))) s.Children.Add(Hint(Localization.T("By installing, you accept the license terms of the programs.", "Beim Installieren stimmst du den Lizenzbedingungen der Programme zu.")));
            var point = new CheckBox { IsChecked = true, Content = Text(Localization.T("Create a restore point", "Wiederherstellungspunkt erstellen"), "Text", true), HorizontalAlignment = HorizontalAlignment.Left };
            AutomationProperties.SetName(point, Localization.T("Create a restore point", "Wiederherstellungspunkt erstellen")); KeyboardNavigation.SetTabIndex(point, 1);
            var u = new StackPanel { Margin = new Thickness(0, 14, 0, 0) }; withLeftovers = false;
            if (l.Any(p => p.K.StartsWith("d:ARP")))
            {
                withLeftovers = true; var remainder = new CheckBox { IsChecked = true, Content = Text(Localization.T("Look for leftovers afterwards", "Danach nach Resten suchen"), "Text", true), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 10) };
                AutomationProperties.SetName(remainder, Localization.T("Look for leftovers afterwards", "Danach nach Resten suchen")); AutomationProperties.SetHelpText(remainder, Localization.T("You then choose what to delete.", "Was davon gelöscht wird, wählst du danach aus.")); KeyboardNavigation.SetTabIndex(remainder, 1); remainder.Click += (o, e) => withLeftovers = remainder.IsChecked == true; u.Children.Add(remainder);
            }
            u.Children.Add(point);
            u.Children.Add(Hint(Localization.T("It lets you return Windows to its current state. This usually takes less than a minute.", "Damit kannst du Windows auf den jetzigen Stand zurücksetzen. Das dauert meist unter einer Minute.")
                + (RestorePoints.ProtectionOn ? "" : Localization.T(" System protection is turned off. It is turned on for the restore point and stays on.", " Der Systemschutz ist ausgeschaltet. Für den Punkt wird er eingeschaltet und bleibt an."))
                + (l.Any(p => p.K.StartsWith("c:")) ? Localization.T(" Even the restore point can't bring back deleted files.", " Gelöschte Dateien holt auch der Punkt nicht zurück.") : "")));
            Overlay(tool ? Localization.T("This will be run", "Das wird ausgeführt") : Localization.T("This will be changed", "Das wird geändert"), s, u, new UIElement[] { Button(Localization.T("Cancel", "Abbrechen"), () => done(-1)), Button(tool ? l[0].Kind() : Localization.T("Apply now", "Jetzt anwenden"), () => done(point.IsChecked == true ? 1 : 0), "Primary") });
            cancel = () => done(-1);
            return t.Task;
        }

        // Calls the action every second until the returned one is called. Tests put something else in here so that they do not have to wait.
        internal Func<Action, Action> everySecond = tick => { var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; t.Tick += (o, e) => tick(); t.Start(); return t.Stop; };

        // The second question before startup entries are deleted, once per run. Deleting is locked for five seconds, cancelling works at once.
        Task<bool> ConfirmDelete(List<StartupEntry> l)
        {
            var t = new TaskCompletionSource<bool>(); int left = 5; Action stop = () => { }; EventHandler closed = (o, e) => stop();
            Action<bool> done = w => { stop(); Closed -= closed; Gone(); t.TrySetResult(w); };
            var s = new StackPanel { Tag = 560.0 }; s.Children.Add(Text(Localization.T("Deleting is only meant for broken or wrong entries that should no longer be there.", "Löschen ist nur für defekte oder falsche Einträge gedacht, die eigentlich nicht mehr da sein sollten."), "Text", true));
            var off = Text(Localization.T("If a program should just stop starting with Windows, turning it off is enough.", "Soll ein Programm nur nicht mehr mit Windows starten, reicht Ausschalten.")); off.Margin = new Thickness(0, 6, 0, 14); s.Children.Add(off);
            Func<string, string, IEnumerable<StartupEntry>, StackPanel> part = (title, color, g) =>
            {
                var i = new StackPanel(); var u = Text(title + " (" + g.Count() + ")", color, true); AutomationProperties.SetHeadingLevel(u, AutomationHeadingLevel.Level2); i.Children.Add(u);
                foreach (var e in g)
                {
                    var n = Text(e.Display, "Text", true); n.Margin = new Thickness(0, 8, 0, 0); i.Children.Add(n);
                    i.Children.Add(Text(e.Reason == null ? StartCommand(e.Command) : (e.Broken ? "" : Localization.T("Can't be checked: ", "Nicht prüfbar: ")) + e.Reason(), "Muted", false, "FsSmall"));
                }
                return i;
            };
            // What probably still works comes first and in red.
            var intact = l.Where(e => !e.Broken).ToList(); var broken = l.Where(e => e.Broken).ToList();
            if (intact.Count > 0) s.Children.Add(RedBox(part(Localization.T("Looks fine", "Sieht in Ordnung aus"), "Red", intact)));
            if (broken.Count > 0) { var i = part(Localization.T("Broken", "Defekt"), "Text", broken); i.Margin = new Thickness(17, 0, 17, 0); s.Children.Add(i); }

            var state = Text("", "Text", false, "FsSmall"); state.Margin = new Thickness(0, 6, 0, 0); AutomationProperties.SetLiveSetting(state, AutomationLiveSetting.Polite);
            var bottom = new StackPanel { Margin = new Thickness(0, 8, 0, 0) }; bottom.Children.Add(Hint(Localization.T("You can bring deleted entries back from the history.", "Gelöschte Einträge holst du über den Verlauf zurück."))); bottom.Children.Add(state);
            var name = Localization.T("Delete", "Löschen"); var no = Button(Localization.T("Cancel", "Abbrechen"), () => done(false));
            var go = Button(name + " (" + left + ")", () => { if (left <= 0) done(true); }, "PrimaryRemove"); go.IsEnabled = false; AutomationProperties.SetName(go, Localization.T("Delete startup entries", "Autostart-Einträge löschen")); // without the number, otherwise the screen reader could read every second
            Overlay(Localization.T("Really delete startup entries?", "Autostart-Einträge wirklich löschen?"), s, bottom, new UIElement[] { no, go }); FocusOn(no); cancel = () => done(false);
            Accessibility.Say(state, Localization.T("You can delete after 5 seconds.", "Löschen geht erst nach 5 Sekunden."));
            Closed += closed; stop = everySecond(() =>
            {
                if (left <= 0) return; if (--left > 0) { go.Content = name + " (" + left + ")"; return; }
                // The width stays, so "Cancel" does not move away under the mouse. The focus stays too, so a hasty Enter deletes nothing.
                stop(); go.MinWidth = go.ActualWidth; go.Content = name; go.IsEnabled = true; Accessibility.Say(state, Localization.T("You can delete now.", "Du kannst jetzt löschen."));
            });
            return t.Task;
        }

        // Shows an operation with a running bar. Returns false and a message if it fails.
        Task<bool> Wait(string title, string text, Action<Action<string>> perform) { return Wait(title, text, (z, a) => perform(z), null); }
        // With "stopper" there is a button to cancel. "perform" reports text and share from 0 to 1 and stops with OperationCanceledException.
        async Task<bool> Wait(string title, string text, Action<Action<string>, Action<double>> perform, Action stopper)
        {
            if (busy) return false;
            busy = true; string error = null; var stopped = false;
            try
            {
                var t = Text(text); AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite);
                var s = new StackPanel { Tag = 480.0 }; var bar = new ProgressBar { Margin = new Thickness(0, 4, 0, 12) }; AutomationProperties.SetName(bar, title); Endless(bar, true); s.Children.Add(bar); s.Children.Add(t);
                Button halted = null; if (stopper != null) halted = Button(Localization.T("Cancel", "Abbrechen"), () => { halted.IsEnabled = false; Accessibility.Say(t, Localization.T("Cancelling …", "Wird abgebrochen …")); stopper(); });
                Overlay(title, s, halted == null ? new UIElement[0] : new UIElement[] { halted }); if (halted != null) cancel = () => { if (halted.IsEnabled) halted.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); };
                Action<Action> here = a => Dispatcher.BeginInvoke(new Action(() => { if (halted == null || halted.IsEnabled) a(); }));
                await Task.Run(() => perform(z => here(() => { Accessibility.Say(t, z); Endless(bar, true); }), w => here(() => { if (bar.IsIndeterminate) Endless(bar, false); bar.Maximum = 1; bar.Value = w; })));
            }
            catch (OperationCanceledException) { stopped = true; }
            catch (Exception x) { Log.Write(title + ": " + x); error = x.Message; }
            finally { busy = false; Gone(); Draw(); } // Only now does the page show what has been loaded in the meantime.
            if (error != null) await Ask(Localization.T("That didn't work", "Das hat nicht geklappt"), Box(error), Localization.T("Close", "Schließen"), null);
            return error == null && !stopped;
        }

        // Tests put something else in here so that they never create a real point.
        internal Action<string> createPoint = name => { if (!RestorePoints.ProtectionOn) RestorePoints.EnableProtection(); RestorePoints.Create(name); };

        Task<bool> WithoutPoint(string reason)
        {
            return Ask(Localization.T("No restore point", "Kein Wiederherstellungspunkt"), Text(Localization.T("Windows could not create a restore point:\n", "Windows konnte keinen Wiederherstellungspunkt erstellen:\n") + reason + Localization.T("\n\nYou can still undo tweaks from the history.", "\n\nTweaks lassen sich trotzdem über den Verlauf rückgängig machen.")), Localization.T("Continue anyway", "Trotzdem fortfahren"));
        }

        internal async Task Run(List<QueueItem> l, bool ask)
        {
            if (busy) return;
            // WinGet itself comes last: for a moment after its update it cannot be started.
            l = l.OrderBy(p => p.K.Equals("v:Microsoft.AppInstaller", StringComparison.OrdinalIgnoreCase)).ToList();
            var withPoint = false;
            if (ask) { var w = await Confirm(l); if (w < 0 || busy) return; withPoint = w == 1; }
            var deletes = l.Where(p => p.Deletes).Select(p => p.Start).ToList(); if (ask && deletes.Count > 0 && (!await ConfirmDelete(deletes) || busy)) return;
            busy = true;
            var error = new List<KeyValuePair<QueueItem, string>>(); int done = 0; bool halted = false; var succeeded = new List<QueueItem>();
            try
            {
                var bar = new ProgressBar { Maximum = l.Count, Margin = new Thickness(0, 4, 0, 12) };
                var step = Text("", "Text"); var output = Text(" ", "Muted", false, "FsSmall"); output.TextWrapping = TextWrapping.NoWrap; output.TextTrimming = TextTrimming.CharacterEllipsis;
                AutomationProperties.SetLiveSetting(step, AutomationLiveSetting.Polite);
                AutomationProperties.SetName(bar, Localization.T("Applying changes", "Wird angewendet")); var center = new StackPanel { Tag = 560.0 }; center.Children.Add(bar); center.Children.Add(step); center.Children.Add(output);
                var rest = Text("", "Muted", false, "FsSmall"); rest.Margin = new Thickness(0, 6, 0, 0); rest.Visibility = Visibility.Collapsed; AutomationProperties.SetLiveSetting(rest, AutomationLiveSetting.Polite); AutomationProperties.SetLiveSetting(output, AutomationLiveSetting.Polite); center.Children.Add(rest);
                Button stopper = null; stopper = Button(Localization.T("Stop after this step", "Nach diesem Schritt anhalten"), () => { halted = true; stopper.IsEnabled = false; });
                stopper.Visibility = l.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
                // While waiting for a program to disappear there is always a way out, even with a single step.
                Patience waiting = null; Button enough = null;
                Action waited = () =>
                {
                    if (rest.Visibility != Visibility.Visible) return; var had = enough.IsKeyboardFocused; waiting = null; cancel = null; rest.Visibility = enough.Visibility = Visibility.Collapsed; Endless(bar, false);
                    if (had && stopper.IsVisible && stopper.IsEnabled) stopper.Focus(); else if (had && dialog != null) { dialog.Focusable = true; dialog.Focus(); }
                };
                enough = Button(Localization.T("Stop waiting", "Nicht weiter warten"), () => { if (waiting == null) return; waiting.Stop(); waited(); }); enough.Visibility = Visibility.Collapsed;
                Action<Patience, int> remaining = (w, seconds) =>
                {
                    if (w.Stopped) return; rest.Text = Localization.T("WUT is waiting until the program is gone: ", "WUT wartet, bis das Programm weg ist: noch höchstens ") + Localization.Total(seconds, "second", "seconds", "Sekunde", "Sekunden") + Localization.T(" left at most.", ".");
                    if (waiting != null) return; // The screen reader says it only once, not every second.
                    waiting = w; rest.Visibility = enough.Visibility = Visibility.Visible; Endless(bar, true); cancel = () => { if (waiting != null) enough.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); };
                    Accessibility.Notify(output); Accessibility.Notify(rest);
                };
                Action<string> row = z => Dispatcher.BeginInvoke(new Action(() => output.Text = z));
                if (withPoint)
                {
                    Accessibility.Say(step, Localization.T("Creating a restore point …", "Wiederherstellungspunkt wird erstellt …")); Endless(bar, true);
                    Overlay(Localization.T("Applying changes", "Wird angewendet"), center);
                    string reason = null;
                    try { await Task.Run(() => createPoint(Project.Name + Localization.T(": before ", ": vor ") + (l.Count == 1 ? l[0].Name() : Number(l.Count)))); }
                    catch (Exception x) { reason = x.Message; Log.Write(Localization.T("Restore point: ", "Wiederherstellungspunkt: ") + reason); }
                    Endless(bar, false);
                    if (reason != null && !await WithoutPoint(reason)) return;
                    var parents = center.Parent as ScrollViewer; if (parents != null) parents.Content = null;
                }
                Overlay(Localization.T("Applying changes", "Wird angewendet"), center, stopper, enough);
                foreach (var p in l)
                {
                    if (halted) break;
                    var q = p; Accessibility.Say(step, Localization.T("Step ", "Schritt ") + (done + 1) + Localization.T(" of ", " von ") + l.Count + ": " + q.Name()); output.Text = " ";
                    if (q.Wait != null) { var w = q.Wait; w.Begin(s => Dispatcher.BeginInvoke(new Action(() => remaining(w, s)))); }
                    try
                    {
                        await Task.Run(() => { q.Action(row); if (q.HistoryKind != null) BackupStore.Note(q.Name(), q.HistoryKind(), q.HistoryKey); });
                        succeeded.Add(q); job.RemoveAll(x => x.K == q.K);
                        Log.Write(Localization.T("Done: ", "Fertig: ") + q.Name() + ", " + q.Kind() + (q.Note == null ? "" : ". " + q.Note()));
                    }
                    catch (Exception x) { Log.Write(Localization.T("Error: ", "Fehler: ") + q.Name() + ": " + x); if (x is OutdatedException || x is NoUpdateException) job.RemoveAll(y => y.K == q.K); error.Add(new KeyValuePair<QueueItem, string>(q, q.Name() + "\n" + x.Message)); }
                    waited(); done++; bar.Value = done;
                }
            }
            finally { busy = false; Gone(); Reload(); }

            var traces = succeeded.Where(p => p.Trace != null).Select(p => p.Trace).ToList(); var leftovers = ask && withLeftovers && traces.Count > 0 ? await FindLeftovers(traces) : new List<UIElement>(); if (leftoversGone) { leftoversGone = false; Reload(); }
            var e = new StackPanel();
            e.Children.Add(Text(l.Count == 1 && error.Count == 0 ? l[0].Name() + Localization.T(": done.", ": erledigt.") : Localization.T("Applied " + succeeded.Count + " of " + Number(l.Count) + ".", succeeded.Count + " von " + Number(l.Count) + " angewendet.")));
            foreach (var p in succeeded.Where(p => p.Note != null)) e.Children.Add(Box(p.Name() + "\n" + p.Note()));
            foreach (var x in error) { e.Children.Add(Box(x.Value)); if (x.Key.Page != null) e.Children.Add(PageButton(x.Key)); }
            if (error.Any(x => job.Contains(x.Key))) e.Children.Add(Hint(Localization.T("What didn't work stays queued. See the log for more details.", "Was nicht geklappt hat, bleibt vorgemerkt. Mehr Details stehen im Protokoll.")));
            if (succeeded.Any(p => p.Restart == "pc")) e.Children.Add(Hint(Localization.T("Some changes only take effect after you restart your PC.", "Einiges gilt erst nach einem Neustart des PCs.")));
            foreach (var x in leftovers) e.Children.Add(x);
            var explorer = succeeded.Any(p => p.Restart == "explorer");
            if (explorer) e.Children.Add(Hint(Localization.T("You will only see some tweaks after File Explorer restarts. Open folder windows will close.", "Einige Tweaks siehst du erst, wenn der Explorer neu gestartet ist. Offene Ordnerfenster schließen sich dabei.")));
            var title = error.Count > 0 ? Localization.T("Not everything worked", "Nicht alles hat geklappt") : done < l.Count ? Localization.T("Stopped", "Angehalten") : Localization.T("Done", "Fertig");
            if (await Ask(title, e, explorer ? Localization.T("Restart File Explorer", "Explorer neu starten") : Localization.T("Close", "Schließen"), explorer ? Localization.T("Close", "Schließen") : null) && explorer) await Task.Run(() => Runner.RestartExplorer());
        }
    }
}
