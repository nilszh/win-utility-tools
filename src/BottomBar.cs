// The popup with the queued changes floats at the bottom right, the version with its menu is at the bottom left.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace WinUtilityTools
{
    // A button that expands and collapses something. Screen readers learn the state as "expanded" or "collapsed".
    public class Disclosure : ToggleButton
    {
        public Disclosure() { KeyboardNavigation.SetAcceptsReturn(this, true); } // Not only the space bar, the Enter key expands too.
        protected override AutomationPeer OnCreateAutomationPeer() { return new DisclosurePeer(this); }
        void Say(bool up)
        {
            var v = UIElementAutomationPeer.FromElement(this); if (v != null) v.RaisePropertyChangedEvent(ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty, State(!up), State(up));
        }
        protected override void OnChecked(RoutedEventArgs e) { base.OnChecked(e); Say(true); }
        protected override void OnUnchecked(RoutedEventArgs e) { base.OnUnchecked(e); Say(false); }
        static ExpandCollapseState State(bool up) { return up ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed; }

        class DisclosurePeer : ButtonBaseAutomationPeer, IExpandCollapseProvider
        {
            public DisclosurePeer(Disclosure a) : base(a) { }
            protected override string GetClassNameCore() { return "Button"; }
            protected override AutomationControlType GetAutomationControlTypeCore() { return AutomationControlType.Button; }
            public override object GetPattern(PatternInterface p) { return p == PatternInterface.ExpandCollapse ? this : base.GetPattern(p); }
            public ExpandCollapseState ExpandCollapseState { get { return State(((Disclosure)Owner).IsChecked == true); } }
            public void Expand() { Place(true); }
            public void Collapse() { Place(false); }
            // Like a click, so that the same path runs.
            void Place(bool up) { if (!IsEnabled()) throw new ElementNotEnabledException(); var a = (Disclosure)Owner; if ((a.IsChecked == true) != up) a.OnClick(); }
        }
    }

    // A button that chooses a page or order and shows whether it is current. Screen readers learn that as "selected".
    public class NavButton : Button
    {
        bool isOpen;
        public bool IsOpen
        {
            get { return isOpen; }
            set
            {
                if (isOpen == value) return;
                isOpen = value; Tag = value ? "here" : null; // tag "here": the same marking as in the menu
                var v = UIElementAutomationPeer.FromElement(this); if (v != null) v.RaisePropertyChangedEvent(SelectionItemPatternIdentifiers.IsSelectedProperty, !value, value);
            }
        }
        protected override AutomationPeer OnCreateAutomationPeer() { return new NavButtonPeer(this); }

        class NavButtonPeer : ButtonAutomationPeer, ISelectionItemProvider
        {
            public NavButtonPeer(NavButton k) : base(k) { }
            protected override string GetClassNameCore() { return "Button"; }
            public override object GetPattern(PatternInterface p) { return p == PatternInterface.SelectionItem ? this : base.GetPattern(p); }
            public bool IsSelected { get { return ((NavButton)Owner).IsOpen; } }
            public IRawElementProviderSimple SelectionContainer { get { return null; } }
            // Like a click, so that the same path runs.
            public void Select() { if (!IsEnabled()) throw new ElementNotEnabledException(); if (!IsSelected) ((NavButton)Owner).OnClick(); }
            public void AddToSelection() { Select(); }
            public void RemoveFromSelection() { if (IsSelected) throw new InvalidOperationException(); } // One choice always applies.
        }
    }

    public partial class MainWindow
    {
        const double Column = 232;
        Border popup;
        // The scroll bar on the right stays free.
        readonly Region floating = new Region(AutomationControlType.Group) { Margin = new Thickness(0, 0, 26, 20), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Visibility = Visibility.Collapsed };
        readonly ScrollViewer popupScroller = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        readonly HashSet<string> popupOpen = new HashSet<string>(); // entries with expanded details
        double spaceRight; // width next to the menu
        readonly StackPanel popupList = new StackPanel { Margin = new Thickness(0, 0, 8, 0) }, popupMore = new StackPanel { Visibility = Visibility.Collapsed };
        readonly Grid menu = new Grid { Background = Brushes.Transparent, Visibility = Visibility.Collapsed };
        TextBlock popupCount, versionName, versionState; ToggleButton popupHeader; Button popupOn, popupClear, popupPackage, version, searchFor, navCurrent; Path searchGlyph, gearGlyph; NavButton gear;
        readonly StackPanel footer = new StackPanel(); // version and links, always visible below the menu on the left
        readonly Grid icons = new Grid { Margin = new Thickness(12, 2, 12, 8) }; // the links on the left, the gear on the far right
        internal Action<string> openPage = Runner.Open; // Swapped in the tests so that no browser opens.
        IInputElement before; // had the focus before the menu or dialog opened

        void BuildBottom()
        {
            KeyboardNavigation.SetTabNavigation(icons, KeyboardNavigationMode.Local); popupCount = Text("", "Text", true, "FsPopup"); AutomationProperties.SetLiveSetting(popupCount, AutomationLiveSetting.Polite);
            popupHeader = new Disclosure { Style = (Style)FindResource("Group"), Content = popupCount };
            popupHeader.Click += (o, e) => DrawBottom();
            // Long details can be scrolled with the arrow keys too.
            popupScroller.FocusVisualStyle = (Style)FindResource("FocusInner"); popupScroller.ScrollChanged += (o, e) => popupScroller.Focusable = popupScroller.ScrollableHeight > 0;
            popupScroller.Content = popupList; popupMore.Children.Add(popupScroller);
            popupClear = Button("", () => { job.Clear(); Draw(); FocusOn(navCurrent); }, "Link"); popupClear.HorizontalAlignment = HorizontalAlignment.Left; popupClear.Margin = new Thickness(-9, 6, 0, 10);
            popupMore.Children.Add(popupClear);
            popupOn = Button("", () => { var x = Apply(); }, "Primary"); popupOn.SetResourceReference(Control.FontSizeProperty, "FsPopup"); DockPanel.SetDock(popupOn, Dock.Right);
            // The list expands upwards, count and "Apply" stay in their place.
            var row = new DockPanel(); row.Children.Add(popupOn); row.Children.Add(popupHeader);
            popupPackage = Button("", () => { if (busy || overlay.Visibility == Visibility.Visible) return; Go("Installationspaket"); Adopt(forPackage); }, "Link"); popupPackage.HorizontalAlignment = HorizontalAlignment.Left; popupPackage.Margin = new Thickness(-9, 6, 0, -6);
            var s = new StackPanel(); s.Children.Add(popupMore); s.Children.Add(row); s.Children.Add(popupPackage);
            // With Tab in the order in which it is read: count, list, "Discard all", "Apply", "Add to install package".
            KeyboardNavigation.SetTabNavigation(s, KeyboardNavigationMode.Local); KeyboardNavigation.SetTabNavigation(popupScroller, KeyboardNavigationMode.Local); popupHeader.TabIndex = 0; popupScroller.TabIndex = 1; popupClear.TabIndex = 2; popupOn.TabIndex = 3; popupPackage.TabIndex = 4;
            popup = FloatingPanel(s, new Thickness(), "AccentBorder"); popup.SetResourceReference(Border.PaddingProperty, "Pp"); floating.Children.Add(Shadow()); floating.Children.Add(popup);

            versionState = Text("", "Muted", false, "FsSmall"); AutomationProperties.SetLiveSetting(versionState, AutomationLiveSetting.Polite);
            var t = new StackPanel(); t.Children.Add(versionName = Text("", "Text", true)); t.Children.Add(versionState); t.Margin = new Thickness(0, 0, 38, 0); // space for the search button
            var arrow = Picture("M6 15 L12 9 L18 15", 12); ColorOf(arrow, Shape.StrokeProperty, "Muted"); DockPanel.SetDock(arrow, Dock.Right);
            var d = new DockPanel(); d.Children.Add(arrow); d.Children.Add(t);
            version = new Button { Content = d, Style = (Style)FindResource("Nav"), HorizontalContentAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(8, 0, 8, 0) };
            version.Click += (o, e) => OpenMenu();
            // The search button lies next to the menu arrow above the version, not inside it. So a click on it does not open the menu.
            searchFor = new Button { Content = searchGlyph = Picture(Info["Programm-Updates"].Icon, 14), Style = (Style)FindResource("Round"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 40, 0) };
            searchFor.Click += (o, e) => { var x = SearchUpdate(true); };
            var top = new Grid(); top.Children.Add(version); top.Children.Add(searchFor);
            gearGlyph = Picture(Info["Einstellungen"].Icon, 18); gear = new NavButton { HorizontalAlignment = HorizontalAlignment.Right }; IconButton(gear, gearGlyph); gear.Click += (o, e) => Go("Einstellungen");
            icons.Children.Add(Shortcuts()); icons.Children.Add(gear);
            footer.Children.Add(top); footer.Children.Add(icons);
            menu.MouseLeftButtonDown += (o, e) => CloseMenu();
            KeyboardNavigation.SetTabNavigation(menu, KeyboardNavigationMode.Cycle); KeyboardNavigation.SetDirectionalNavigation(menu, KeyboardNavigationMode.Cycle);
        }

        // ---------- Links and gear below the version ----------
        void IconButton(Button b, Path glyph) { b.Content = glyph; b.Style = (Style)FindResource("Nav"); b.Width = 34; b.Height = 30; b.Padding = new Thickness(0); }

        // GitHub's mark, unchanged from github.com/primer/octicons (mark-github-24). Globe and cup are drawn by ourselves.
        const string GitHubGlyph = "F1 M10.226 17.284c-2.965-.36-5.054-2.493-5.054-5.256 0-1.123.404-2.336 1.078-3.144-.292-.741-.247-2.314.09-2.965.898-.112 2.111.36 2.83 1.01.853-.269 1.752-.404 2.853-.404 1.1 0 1.999.135 2.807.382.696-.629 1.932-1.1 2.83-.988.315.606.36 2.179.067 2.942.72.854 1.101 2 1.101 3.167 0 2.763-2.089 4.852-5.098 5.234.763.494 1.28 1.572 1.28 2.807v2.336c0 .674.561 1.056 1.235.786 4.066-1.55 7.255-5.615 7.255-10.646C23.5 6.188 18.334 1 11.978 1 5.62 1 .5 6.188.5 12.545c0 4.986 3.167 9.12 7.435 10.669.606.225 1.19-.18 1.19-.786V20.63a2.9 2.9 0 0 1-1.078.224c-1.483 0-2.359-.808-2.987-2.313-.247-.607-.517-.966-1.034-1.033-.27-.023-.359-.135-.359-.27 0-.27.45-.471.898-.471.652 0 1.213.404 1.797 1.235.45.651.921.943 1.483.943.561 0 .92-.202 1.437-.719.382-.381.674-.718.944-.943";
        const string Globe = "M12 3 A9 9 0 1 0 12 21 A9 9 0 1 0 12 3 M3 12 H21 M12 3 C7.5 7.5 7.5 16.5 12 21 C16.5 16.5 16.5 7.5 12 3";
        const string CupWithHeart = "M3 5 H17 V15 A4 4 0 0 1 13 19 H7 A4 4 0 0 1 3 15 Z M17 7.5 H18.5 A3 3 0 0 1 18.5 13.5 H17 M10 15 L6.9 11.7 A1.9 1.9 0 0 1 10 9.5 A1.9 1.9 0 0 1 13.1 11.7 Z";

        UIElement Shortcuts()
        {
            var s = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
            Action<string, string, string, bool> add = (name, target, glyph, filled) =>
            {
                var i = Picture(glyph, 18); if (filled) i.StrokeThickness = 0; ColorOf(i, filled ? Shape.FillProperty : Shape.StrokeProperty, "Glyph");
                var b = new Button { Margin = new Thickness(0, 0, 6, 0), ToolTip = name }; IconButton(b, i);
                AutomationProperties.SetName(b, name); b.Click += (o, e) => openPage(target); s.Children.Add(b);
            };
            add(Localization.T("Open GitHub project", "GitHub-Projekt öffnen"), SelfUpdate.Page, GitHubGlyph, true);
            add(Localization.T("Open website", "Webseite öffnen"), "https://wut.nilszh.de", Globe, false);
            add(Localization.T("Donate on Ko-fi", "Auf Ko-Fi spenden"), "https://ko-fi.com/nilszh", CupWithHeart, false);
            return s;
        }

        string VersionState { get { return searching ? Localization.T("Checking …", "Wird gesucht …") : newVersion != null ? Localization.T("Update available", "Update verfügbar") : verified ? Localization.T("Up to date", "Aktuell") : Localization.T("Not checked", "Nicht geprüft"); } }

        internal void DrawBottom()
        {
            versionName.Text = "WUT " + current; Accessibility.Say(versionState, VersionState); ColorOf(versionState, TextBlock.ForegroundProperty, newVersion != null && !searching ? "Accent" : "Muted");
            versionState.FontWeight = newVersion != null && !searching ? FontWeights.SemiBold : FontWeights.Normal;
            version.ToolTip = updateState == null ? null : updateState(); version.IsEnabled = !busy; AutomationProperties.SetName(version, "WUT " + current + ", " + VersionState + Localization.T(", open menu", ", Menü öffnen"));
            var name = Localization.T("Check for updates", "Nach Updates suchen"); searchFor.ToolTip = name; AutomationProperties.SetName(searchFor, name); searchFor.IsEnabled = !busy && !searching;
            // During the search the button is disabled, but the rotating glyph stays clearly visible.
            if (searching && !busy) searchFor.Opacity = 1; else searchFor.ClearValue(OpacityProperty);
            ColorOf(searchGlyph, Shape.StrokeProperty, searching ? "Accent" : "Text"); Rotate(searchGlyph, searching);

            gear.IsOpen = page == "Einstellungen"; if (gear.IsOpen) navCurrent = gear; gear.ToolTip = Page("Einstellungen"); AutomationProperties.SetName(gear, Page("Einstellungen"));
            // As in the menu: bolder and in the accent color.
            gearGlyph.StrokeThickness = gear.IsOpen ? 2 : 1.5; ColorOf(gearGlyph, Shape.StrokeProperty, gear.IsOpen ? "Accent" : "Glyph");

            var onlyRemove = job.Count > 0 && job.All(p => p.Gone); popupOn.Content = ApplyText(job); popupOn.Style = (Style)FindResource(onlyRemove ? "PrimaryRemove" : "Primary"); ColorOf(popup, Border.BorderBrushProperty, onlyRemove ? "RedBorder" : "AccentBorder"); popupClear.Content = Localization.T("Discard all", "Alle verwerfen"); popupPackage.Content = Localization.T("Add to installation package", "Ins Installationspaket übernehmen");
            if (job.Count == 0) popupHeader.IsChecked = false;
            var up = popupHeader.IsChecked == true;
            if (job.Count > 0 && floating.Visibility != Visibility.Visible) Fade(floating);
            floating.Visibility = job.Count > 0 ? Visibility.Visible : Visibility.Collapsed; popup.IsEnabled = !busy;
            popupMore.Visibility = up ? Visibility.Visible : Visibility.Collapsed;
            Accessibility.Say(popupCount, Number(job.Count)); AutomationProperties.SetName(floating, Localization.T("Queue", "Auftrag")); AutomationProperties.SetName(popupHeader, Number(job.Count) + Localization.T(" queued", " vorgemerkt")); popupHeader.ToolTip = up ? Localization.T("Collapse", "Zuklappen") : Localization.T("Show all changes", "Alle Änderungen zeigen");
            Position(); popupOpen.IntersectWith(job.Select(p => p.K)); AutomationProperties.SetName(popupScroller, Localization.T("Queued changes", "Vorgemerkte Änderungen"));
            // On redrawing the focus stays on the same button.
            var here = FocusManager.GetFocusedElement(this) as Control; var focus = here != null && popupList.IsAncestorOf(here) ? here.Tag as string : null;
            popupList.Children.Clear(); if (!up) return;
            foreach (var p in job) popupList.Children.Add(PopupRow(p));
            var fresh = focus == null ? null : PopupButton(focus); if (fresh != null) fresh.Focus(); else if (focus != null) popupHeader.Focus();
        }

        // Slightly wider than needed is easy to read. In a narrow window a part of the page still stays free.
        void Position()
        {
            const double b = 430; floating.Width = spaceRight > 0 ? Math.Min(b, Math.Max(Math.Min(336, spaceRight - 40), spaceRight * .68)) : b;
            // Short messages appear next to the popup. If there is too little space, above it.
            var present = job.Count > 0; var besideIt = spaceRight - floating.Width > 330;
            message.Margin = !present ? new Thickness(Column + 16, 0, 16, 24) : besideIt ? new Thickness(Column + 16, 0, floating.Width + 42, 24) : new Thickness(Column + 16, 0, 16, floating.ActualHeight + 32);
        }

        Control PopupButton(string day) { return Controls(popupList).FirstOrDefault(x => x.Tag as string == day); }

        // An entry in the popup: name and kind, "Details" and the cross on the right, the expanded explanation below.
        UIElement PopupRow(QueueItem p)
        {
            var k = p.K; var cross = Picture("M6 6 L18 18 M18 6 L6 18", 11); ColorOf(cross, Shape.StrokeProperty, "Text");
            var x = Button("", () => Discard(k), "Link"); x.Tag = "x:" + k; x.Content = cross; x.Padding = new Thickness(7); x.Margin = new Thickness(4, 0, 0, 0); x.ToolTip = Localization.T("Discard", "Verwerfen"); x.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(x, Dock.Right);
            AutomationProperties.SetName(x, Localization.T("Discard: " + p.Name(), p.Name() + " verwerfen"));
            var t = new StackPanel(); t.Children.Add(Text(p.Name(), "Text", true)); t.Children.Add(Text(p.Kind(), p.Gone ? "Red" : "Muted", p.Gone, "FsSmall"));
            var space = new StackPanel(); var z = new StackPanel(); var b = new Disclosure { Content = "Details", Style = (Style)FindResource("Collapse"), Tag = "?:" + k, IsChecked = popupOpen.Contains(k), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
            AutomationProperties.SetName(b, Localization.T("Details about ", "Details zu ") + p.Name()); DockPanel.SetDock(b, Dock.Right);
            Action show = () =>
            {
                space.Children.Clear(); if (b.IsChecked != true) return;
                var e = Explanation(p); e.Margin = new Thickness(0, 8, 0, 0);
                if (p.Risk > 0) { var m = Marker(RiskText(p.Risk), p.Risk); m.HorizontalAlignment = HorizontalAlignment.Left; m.Margin = new Thickness(0, 0, 0, 4); e.Children.Insert(0, m); }
                space.Children.Add(e);
            };
            b.Click += (o, e) =>
            {
                if (b.IsChecked == true) popupOpen.Add(k); else popupOpen.Remove(k); show(); if (b.IsChecked != true) return;
                // What has just opened moves into view as far as possible, the name stays visible.
                UpdateLayout(); var top = z.TranslatePoint(new Point(), popupList).Y; var bottom = top + z.ActualHeight;
                if (bottom > popupScroller.VerticalOffset + popupScroller.ViewportHeight) popupScroller.ScrollToVerticalOffset(Math.Min(top, bottom - popupScroller.ViewportHeight));
            };
            var d = new DockPanel(); KeyboardNavigation.SetTabNavigation(d, KeyboardNavigationMode.Local); b.TabIndex = 0; x.TabIndex = 1; d.Children.Add(x); d.Children.Add(b); d.Children.Add(t); z.Children.Add(d); z.Children.Add(space); show();
            var r = new Border { Child = z, Padding = new Thickness(0, 10, 0, 10), BorderThickness = new Thickness(0, 0, 0, 1) }; ColorOf(r, Border.BorderBrushProperty, "Border"); return r;
        }

        // If something is only removed or deleted, the button itself says so.
        internal static string ApplyText(ICollection<QueueItem> l)
        {
            if (l.Count == 0 || !l.All(p => p.Gone)) return Localization.T("Apply", "Anwenden");
            if (l.All(p => p.Deletes)) { var n = Localization.Total(l.Count, "entry", "entries", "Eintrag", "Einträge"); return Localization.T("Delete " + n, n + " löschen"); }
            var what = l.All(p => p.K.StartsWith("a:")) ? Localization.Total(l.Count, "app", "apps", "App", "Apps") : l.All(p => p.K.StartsWith("d:")) ? Localization.Total(l.Count, "program", "programs", "Programm", "Programme") : Localization.Total(l.Count, "entry", "entries", "Eintrag", "Einträge");
            return Localization.T("Remove " + what, what + " entfernen");
        }

        // Removes an entry. The focus goes to the next one so that the keyboard can carry on.
        void Discard(string k)
        {
            var i = job.FindIndex(p => p.K == k); job.RemoveAll(p => p.K == k); Draw();
            FocusOn(job.Count == 0 ? navCurrent : (UIElement)PopupButton("x:" + job[Math.Min(i, job.Count - 1)].K) ?? popupHeader);
        }

        // ---------- Version menu ----------
        void OpenMenu()
        {
            if (busy) return;
            RememberFocus();
            var s = new StackPanel();
            Action<string, Action, bool, bool> add = (name, perform, on, important) =>
            {
                var b = new Button { Content = Text(name, important ? "Accent" : "Text", important), Style = (Style)FindResource("Nav"), IsEnabled = on }; AutomationProperties.SetName(b, name);
                b.Click += (o, e) => { CloseMenu(); perform(); }; s.Children.Add(b);
            };
            if (newVersion != null) add(Localization.T("Install update to " + SelfUpdate.ReadVersion(newVersion.tag_name), "Update auf " + SelfUpdate.ReadVersion(newVersion.tag_name) + " installieren"), () => { var x = SwitchTo(newVersion); }, !searching, true);
            add(Localization.T("Check for updates", "Nach Updates suchen"), () => { var x = SearchUpdate(true); }, !searching, false);
            add(Localization.T("Older version …", "Ältere Version …"), () => { var x = OlderVersion(); }, true, false);
            var r = new Region(AutomationControlType.Menu) { MinWidth = Column - 16, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(8, 8, 8, footer.ActualHeight + 4) };
            r.Children.Add(Shadow()); r.Children.Add(FloatingPanel(s, new Thickness(5), "BtnBorder")); Fade(r);
            AutomationProperties.SetName(r, "WUT " + current);
            r.MouseLeftButtonDown += (o, e) => e.Handled = true;
            menu.Children.Clear(); menu.Children.Add(r); menu.Visibility = Visibility.Visible;
            KeyboardNavigation.SetTabNavigation(surface, KeyboardNavigationMode.None); cancel = CloseMenu;
            FocusOn(s.Children.OfType<Button>().First(b => b.IsEnabled));
        }
        void CloseMenu()
        {
            if (menu.Visibility != Visibility.Visible) return;
            menu.Visibility = Visibility.Collapsed; menu.Children.Clear(); cancel = null; KeyboardNavigation.SetTabNavigation(surface, KeyboardNavigationMode.Continue); RestoreFocus();
        }

        // ---------- Keyboard ----------
        // true: the key is handled.
        internal bool OnKey(Key k, bool held)
        {
            // A held Enter key must not confirm the dialog it has opened right away.
            if (k == Key.Enter && held) return true;
            if (k != Key.Escape) return false;
            if (cancel != null) { cancel(); return true; }
            if (busy || popupHeader.IsChecked != true) return false;
            popupHeader.IsChecked = false; var f = popup.IsKeyboardFocusWithin; DrawBottom(); if (f) FocusOn(popupHeader);
            return true;
        }
        void FocusOn(UIElement e) { Dispatcher.BeginInvoke(new Action(() => e.Focus()), DispatcherPriority.Input); }
        void RememberFocus() { if (before == null) before = FocusManager.GetFocusedElement(this) ?? navCurrent; }
        // Waits a moment because the next dialog often follows at once.
        void RestoreFocus()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (before == null || overlay.Visibility == Visibility.Visible || menu.Visibility == Visibility.Visible) return;
                var e = before as UIElement; before = null;
                if (e == null || !e.IsVisible || !e.IsEnabled) e = Find(surface, e as Control) ?? navCurrent; // drawn anew: the same button
                e.Focus();
            }), DispatcherPriority.Input);
        }
    }
}
