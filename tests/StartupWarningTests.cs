// Tests for the second question before startup entries are deleted. Only sample keys and a sample folder are touched, and the window stays invisible.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace WinUtilityTools
{
    public static partial class Tests
    {
        // Five seconds that pass at once.
        static Action InstantSeconds(Action tick) { var on = true; for (int i = 0; i < 5; i++) System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(new Action(() => { if (on) tick(); }), System.Windows.Threading.DispatcherPriority.Background); return () => on = false; }

        static void StartupWarning()
        {
            string title = T("Really delete startup entries?", "Autostart-Einträge wirklich löschen?"), delete = T("Delete", "Löschen"), confirm = T("Delete startup entries", "Autostart-Einträge löschen"), halted = T("Cancel", "Abbrechen"), apply = T("Apply now", "Jetzt anwenden"), close = T("Close", "Schließen"), fine = T("Looks fine", "Sieht in Ordnung aus"), broken = T("Broken", "Defekt"), wait = T("You can delete after 5 seconds.", "Löschen geht erst nach 5 Sekunden."), free = T("You can delete now.", "Du kannst jetzt löschen.");
            System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
            var o = NewFolder(); var baseDir = B + @"\Warnung"; var run = baseDir + @"\Run"; var storage = Startup.Storage; var spoken = Accessibility.Spoken; var heard = new List<string>(); var program = Path.Combine(o, "Programm.exe"); File.WriteAllText(program, "x"); Directory.CreateDirectory(o + @"\Startup");
            Action<string, bool> entry = (n, good) => RegistryAccess.Write(run, n, good ? "\"" + program + "\"" : @"C:\wut-weg\" + n + ".exe", RegistryValueKind.String); Func<string, bool> there = n => RegistryAccess.Read(run, n) != null; Func<List<StartupEntry>> read = () => Startup.Read(SampleLocations(baseDir, o + @"\Startup"));
            int points = 0, starts = 0, stops = 0; Action second = null; Func<Action, Action> manual = x => { starts++; second = x; return () => stops++; };
            ValueStore.Write(MainWindow.Settings, "Sprache", Localization.German ? "de" : "en"); // The window reads it.
            var f = new MainWindow { saveGroups = false, createPoint = n => points++ }; var real = f.everySecond; f.everySecond = manual; var content = (FrameworkElement)f.Content; f.reload = () => { f.startup = read(); f.Open("Autostart"); };
            using (var host = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("Probe", 1240, 800) { WindowStyle = 0 })) try
            {
                Startup.Storage = o + @"\Ablage"; entry("Gut", true); entry("Weg", false); entry("Fort", false); f.Content = null; content.Resources = f.Resources; host.RootVisual = content; Accessibility.Spoken = heard.Add; f.startupReady = true; f.reload(); Pump(60);
                Func<string, bool> reads = s => All<TextBlock>(content).Any(x => x.IsVisible && x.Text.Contains(s)); Func<string, ButtonBase> button = s => All<ButtonBase>(content).FirstOrDefault(x => x.IsVisible && (AutomationProperties.GetName(x) == s || x.Content as string == s));
                Action<string> press = s => { var b = button(s); Is(b != null && b.IsEnabled, "usable: " + s); if (b == null) return; b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pump(60); }; Action<Func<bool>, string> until = (q, what) => { for (int i = 0; i < 500 && !q(); i++) Pump(20); Is(q(), what); };
                Action<string> open = s => { press(s); Is(!reads(title), "first the normal confirmation"); press(apply); }; Action<int> pass = n => { for (int i = 0; i < n; i++) second(); Pump(40); }; Func<bool> untouched = () => there("Gut") && there("Weg") && there("Fort") && points == 0;
                string one = T("Delete 1 entry", "1 Eintrag löschen"), two = T("Delete 2 entries", "2 Einträge löschen");

                // Locked: neither a click nor the screen reader gets through, the number counts down.
                press(DeleteButton("Gut")); heard.Clear(); open(one); Is(reads(title) && starts == 1 && points == 0, "second question before the restore point"); var go = button(confirm); var no = button(halted);
                Is(reads(T("only meant for broken or wrong entries that should no longer be there", "nur für defekte oder falsche Einträge gedacht, die eigentlich nicht mehr da sein sollten")) && reads(T("turning it off is enough", "reicht Ausschalten")) && reads(T("from the history", "über den Verlauf")), "says what deleting is for");
                Is(All<TextBlock>(content).Where(x => x.IsVisible && !x.Text.Contains("\\")).All(x => !Wrong(x.Text, Localization.German)), "everything in one language");
                Is(reads(fine + " (1)") && !reads(broken + " (") && Tint(All<TextBlock>(content).First(x => x.Text == fine + " (1)").Foreground) == Tint((Brush)f.Resources["Red"]), "an intact entry stands out in red");
                Is(!go.IsEnabled && go.Content as string == delete + " (5)" && no.IsEnabled && FocusManager.GetFocusedElement(FocusManager.GetFocusScope(no)) == no, "deleting locked, focus on Cancel");
                go.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); var invoke = (IInvokeProvider)new ButtonAutomationPeer((Button)go).GetPattern(PatternInterface.Invoke); var refused = false; try { invoke.Invoke(); } catch (ElementNotEnabledException) { refused = true; } Pump(60); Is(refused && reads(title) && untouched(), "neither click nor screen reader deletes too early"); Is(!go.Focus(), "not reachable by keyboard");
                pass(1); Is(go.Content as string == delete + " (4)" && !go.IsEnabled, "counts down"); pass(3); Is(go.Content as string == delete + " (1)" && !go.IsEnabled && AutomationProperties.GetName(go) == confirm, "locked until the last second"); var wide = go.ActualWidth; var place = no.TranslatePoint(new Point(), content);
                pass(1); Is(go.IsEnabled && go.Content as string == delete && stops == 1, "free after five seconds, the clock stands still"); Is(FocusManager.GetFocusedElement(FocusManager.GetFocusScope(no)) == no && go.ActualWidth >= wide && no.TranslatePoint(new Point(), content) == place, "focus and Cancel stay where they are");
                Is(heard.Count(x => x == wait) == 1 && heard.Count(x => x == free) == 1 && !heard.Any(x => x.Contains("(4)")), "the screen reader hears start and end once: " + string.Join("|", heard));

                // Cancel and Escape change nothing, everything stays queued, and the time starts anew.
                press(halted); Is(!reads(title) && untouched() && button(one) != null, "Cancel: nothing changed, still queued"); open(one); go = button(confirm); Is(starts == 2 && !go.IsEnabled && go.Content as string == delete + " (5)", "the time starts anew");
                pass(2); var before = stops; Is(f.OnKey(Key.Escape, false), "Escape cancels"); Pump(60); Is(stops > before && !reads(title) && untouched() && button(one) != null, "Escape: clock stopped, nothing changed, still queued"); pass(5); Is(!reads(title) && untouched(), "a late second does nothing");
                // Mixed: once for all.
                press(DeleteButton("Weg")); press(two); press(apply); Is(starts == 3 && reads(fine + " (1)") && reads(broken + " (1)") && reads(@"C:\wut-weg\Weg.exe") && reads(program), "mixed selection listed separately"); press(halted); press(KeepButton("Weg")); press(KeepButton("Gut"));

                // Only switching: no second question.
                var c = (ToggleButton)button("Gut"); c.IsChecked = false; press("Gut"); starts = 0; press(T("Apply", "Anwenden")); press(apply); until(() => button(close) != null, "switched off"); Is(starts == 0 && points == 1 && there("Gut") && !read().First(x => x.Name == "Gut").On, "only switching off asks once"); press(close); points = 0;
                // Clean up all broken ones: one question, then the restore point, then deleted.
                press(CleanupButton(2)); open(two); Is(starts == 1 && reads(broken + " (2)") && !reads(fine) && untouched(), "cleaning up asks once"); pass(5); press(confirm); until(() => button(close) != null, "deleted"); Is(starts == 1 && points == 1 && !there("Weg") && !there("Fort") && there("Gut"), "only now the restore point and the deletion"); press(close);

                // Many entries scroll, the buttons stay visible.
                for (int i = 0; i < 40; i++) entry("Viele " + i, false); f.reload(); Pump(60); press(CleanupButton(40)); press(T("Delete 40 entries", "40 Einträge löschen")); press(apply); var r = All<ScrollViewer>(content).First(x => x.IsVisible && AutomationProperties.GetName(x) == title); go = button(confirm);
                Is(r.ScrollableHeight > 0 && r.Focusable && go.TranslatePoint(new Point(0, go.ActualHeight), content).Y < content.ActualHeight, "many entries scroll");
                // Closing the window stops the clock.
                before = stops; f.Close(); Is(stops == before + 1, "closing the window stops the clock");
                if (!Localization.German) { var n = 0; var halt = real(() => n++); for (int i = 0; i < 100 && n == 0; i++) Pump(20); halt(); Is(n == 1, "the real clock runs"); Pump(1100); Is(n == 1, "and stops"); }
            }
            finally { Accessibility.Spoken = spoken; Startup.Storage = storage; f.Close(); Directory.Delete(o, true); }
        }
    }
}
