// Starts a program without administrator rights, in the account and with the rights of the running Windows desktop.
// The install package contains exactly this file, only without comments. So it needs nothing from the rest of WUT.
// The output comes through a pipe: there is no file and no task that somebody could swap or that could be left behind.
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;

namespace WinUtilityTools
{
    public static class Unelevated
    {
        // Reason is set if nothing was started at all: "shell" = no desktop, "account" = it belongs to another account, "elevated" = it has admin rights too.
        public class LaunchResult { public string Reason; public int Code; public string Text = ""; }

        [StructLayout(LayoutKind.Sequential)] struct SecurityAttributes { public int Length; public IntPtr Descriptor; public int Inherit; }
        [StructLayout(LayoutKind.Sequential)] struct ProcessInfo { public IntPtr Handle, Thread; public int Id, ThreadId; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct StartupInfo { public int Length; public string R1, Desktop, TitleText; public int X, Y, B, H, ZB, ZH, FillColor, Flags; public short ShowWindow, R2; public IntPtr R3, Input, Off, Error; }

        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr window, out int id);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(int permissions, bool inherit, int id);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool CreatePipe(out IntPtr read, out IntPtr write, ref SecurityAttributes s, int size);
        [DllImport("kernel32.dll")] static extern bool PeekNamedPipe(IntPtr h, IntPtr buffer, int size, IntPtr bytesRead, out int present, IntPtr remainder);
        [DllImport("kernel32.dll")] static extern bool ReadFile(IntPtr h, byte[] buffer, int length, out int bytesRead, IntPtr o);
        [DllImport("kernel32.dll")] static extern int WaitForSingleObject(IntPtr h, int ms);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetExitCodeProcess(IntPtr h, out int code);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr process, int permissions, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool GetTokenInformation(IntPtr token, int className, out int value, int length, out int used2);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool DuplicateTokenEx(IntPtr token, int permissions, IntPtr s, int level, int kind, out IntPtr fresh);
        [DllImport("userenv.dll", SetLastError = true)] static extern bool CreateEnvironmentBlock(out IntPtr environment, IntPtr token, bool inherit);
        [DllImport("userenv.dll")] static extern bool DestroyEnvironmentBlock(IntPtr environment);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CreateProcessWithTokenW(IntPtr token, int logon, string program, StringBuilder command, int flags, IntPtr environment, string folder, ref StartupInfo start, out ProcessInfo process);

        static void Check(bool ok) { if (!ok) throw new Win32Exception(); }
        static void Closed(ref IntPtr h) { if (h != IntPtr.Zero) CloseHandle(h); h = IntPtr.Zero; }

        // After the first sign-in and after a restart of Explorer it takes a moment until the desktop is there.
        static IntPtr UserInterface(int seconds)
        {
            for (int i = 0; ; i++)
            {
                int id; var f = GetShellWindow(); if (f != IntPtr.Zero && GetWindowThreadProcessId(f, out id) != 0) { var h = OpenProcess(0x1000, false, id); if (h != IntPtr.Zero) return h; }
                if (i >= seconds * 4) return IntPtr.Zero;
                System.Threading.Thread.Sleep(250);
            }
        }

        // "winget.exe" is only a link to an app. Through the command prompt an ordinary process of the user resolves it, as always.
        // "/d" and "/v:off" switch off what may be set for cmd.exe in the user's registry.
        static string Cmd { get { return Environment.SystemDirectory + "\\cmd.exe"; } }
        internal static string Command(string exe, string arguments) { return "/d /v:off /s /c \"\"" + exe + "\" " + arguments + "\""; }

        public static LaunchResult Start(string exe, string arguments, Action<string> row, int wait)
        {
            IntPtr shell = IntPtr.Zero, old = IntPtr.Zero, token = IntPtr.Zero, environment = IntPtr.Zero, read = IntPtr.Zero, off = IntPtr.Zero, input = IntPtr.Zero, empty = IntPtr.Zero; var p = new ProcessInfo();
            try
            {
                shell = UserInterface(wait); if (shell == IntPtr.Zero) return new LaunchResult { Reason = "shell" };
                Check(OpenProcessToken(shell, 0xA, out old));
                using (var self = WindowsIdentity.GetCurrent()) using (var there = new WindowsIdentity(old)) if (!self.User.Equals(there.User)) return new LaunchResult { Reason = "account" };
                int high, n; Check(GetTokenInformation(old, 20, out high, 4, out n)); if (high != 0) return new LaunchResult { Reason = "elevated" };
                Check(DuplicateTokenEx(old, 0x18B, IntPtr.Zero, 2, 1, out token)); Check(CreateEnvironmentBlock(out environment, token, false));

                var s = new SecurityAttributes { Inherit = 1 }; s.Length = Marshal.SizeOf(s);
                Check(CreatePipe(out read, out off, ref s, 0)); Check(CreatePipe(out input, out empty, ref s, 0)); Closed(ref empty);
                var start = new StartupInfo { Flags = 0x100, Input = input, Off = off, Error = off }; start.Length = Marshal.SizeOf(start);
                Check(CreateProcessWithTokenW(token, 0, Cmd, new StringBuilder("\"" + Cmd + "\" " + Command(exe, arguments)), 0x08000400, environment, Environment.SystemDirectory, ref start, out p));
                Closed(ref off); Closed(ref input);
                var text = Read(read, p.Handle, row); int code; Check(GetExitCodeProcess(p.Handle, out code));
                return new LaunchResult { Code = code, Text = text };
            }
            finally
            {
                if (environment != IntPtr.Zero) DestroyEnvironmentBlock(environment);
                Closed(ref p.Thread); Closed(ref p.Handle); Closed(ref read); Closed(ref off); Closed(ref input); Closed(ref empty); Closed(ref token); Closed(ref old); Closed(ref shell);
            }
        }

        // What arrives here is written by a process without admin rights. It is only text: no control characters, limited per line and in total.
        // It waits for the process, not for the end of the pipe. So a program that the installer leaves open does not hold anything up.
        const int AtMost = 1 << 20, PerLine = 2000;
        internal static string Read(IntPtr pipe, IntPtr process, Action<string> row)
        {
            var everything = new StringBuilder(); var z = new StringBuilder(); var read = Encoding.UTF8.GetDecoder(); var buffer = new byte[8192]; var glyph = new char[8193];
            Action done = () =>
            {
                var t = z.ToString().TrimEnd(); z.Length = 0; if (t.Length == 0 || everything.Length + t.Length > AtMost) return;
                everything.AppendLine(t); foreach (var c in t) if (char.IsLetter(c)) { if (row != null) row(t.Trim()); break; }
            };
            while (true)
            {
                var end = WaitForSingleObject(process, 0) == 0; int present, n; if (!PeekNamedPipe(pipe, IntPtr.Zero, 0, IntPtr.Zero, out present, IntPtr.Zero)) present = 0;
                for (var remainder = present; remainder > 0 && ReadFile(pipe, buffer, Math.Min(remainder, buffer.Length), out n, IntPtr.Zero) && n > 0; remainder -= n)
                    for (int i = 0, m = read.GetChars(buffer, 0, n, glyph, 0); i < m; i++)
                        if (glyph[i] == '\n' || glyph[i] == '\r') done(); else if (!char.IsControl(glyph[i]) && z.Length < PerLine) z.Append(glyph[i]);
                if (end) { done(); return everything.ToString(); }
                if (present == 0) WaitForSingleObject(process, 50);
            }
        }
    }
}
