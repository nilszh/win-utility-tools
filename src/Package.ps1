@echo off & goto :wut
:: «Installation package from Win Utility Tools (WUT), https://wut.nilszh.de|Installationspaket von Win Utility Tools (WUT), https://wut.nilszh.de»
::
:: «Double-click to start. The package shows what it does, asks once, and then asks Windows for administrator rights.|Mit einem Doppelklick starten. Das Paket zeigt, was es tut, fragt einmal nach und holt sich dann von Windows Adminrechte.»
:: «With /S it runs without any questions of its own.|Mit /S läuft es ohne eigene Rückfragen.»
:: «Exit code: 0 = everything worked, 1 = something failed, 2 = canceled, 3 = not Windows 11|Rückgabewert: 0 = alles geklappt, 1 = etwas ging schief, 2 = abgebrochen, 3 = kein Windows 11»
:: «Log and previous values|Log und bisherige Werte»: %ProgramFiles%\WUT Package
::
##HEAD##
:wut
setlocal DisableDelayedExpansion
set "WUT_FILE=%~f0"
set "WUT_KIND="
if /i "%~1"=="/S" set "WUT_KIND=S"
if /i "%~1"=="/ISO" set "WUT_KIND=ISO"
set "WUT_PS=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if defined PROCESSOR_ARCHITEW6432 set "WUT_PS=%SystemRoot%\Sysnative\WindowsPowerShell\v1.0\powershell.exe"
"%WUT_PS%" -NoLogo -NoProfile -ExecutionPolicy Bypass -Command "$t=[IO.File]::ReadAllText($env:WUT_FILE,[Text.Encoding]::UTF8); & ([scriptblock]::Create($t.Substring($t.IndexOf('#::'+': WUT'))))"
exit /b %errorlevel%

#::: WUT
# «From here on, this is PowerShell. The lines above only start it.|Ab hier ist es PowerShell. Die Zeilen darüber starten es nur.»

# ---------- «Contents|Inhalt» ----------
$Version = ##VERSION##
$FromIso = ##ISO##
$DoneCodes = ##DONE##   # «WinGet: installed or already up to date|WinGet: installiert oder schon aktuell»
$RestartPending = ##RESTART##   # «WinGet: installed, restart missing|WinGet: installiert, Neustart fehlt»
$UnelevatedOnly = ##UNELEVATED##   # «WinGet: does not work with administrator rights|WinGet: geht nicht mit Adminrechten»
$SetUpWinget = ##WINGET##
$Steps = @(
##CONTENT##
)

# ---------- «Settings|Einstellungen» ----------
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$Folder = Join-Path $env:ProgramFiles 'WUT Package'   # «Only administrators can write here.|Hier können nur Administratoren schreiben.»
$WingetExe = Join-Path $env:LOCALAPPDATA 'Microsoft\WindowsApps\winget.exe'
if (-not $WutFile) { $WutFile = $env:WUT_FILE; $WutKind = $env:WUT_KIND }
$Pause = 5
$WaitNetwork = $(if ($WutKind -eq 'ISO') { 600 } else { 30 })
$WaitWinget = $(if ($WutKind -eq 'ISO') { 600 } else { 120 })
$WaitDesktop = $(if ($WutKind -eq 'ISO') { 120 } else { 10 })
$State = @{ Code = 0; Log = $null; Backup = $null; Saved = @{}; Results = New-Object Collections.ArrayList; Restart = $false; Explorer = $false }

# ---------- «Tools|Hilfen» ----------
function Get-Stamp([string]$Format) { (Get-Date).ToString($Format, [Globalization.CultureInfo]::InvariantCulture) }
function Write-Log([string]$Text) {
    if (-not $State.Log) { return }
    try { [IO.File]::AppendAllText($State.Log, (Get-Stamp 'dd-MM-yyyy HH:mm:ss') + '  ' + $Text + "`r`n", (New-Object Text.UTF8Encoding $true)) } catch { }
}
function Say([string]$Text, [string]$Color = 'Gray') { Write-Host $Text -ForegroundColor $Color; if ($Text.Trim()) { Write-Log $Text.Trim() } }
function Test-Admin { ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator) }
function Get-UserSid { [Security.Principal.WindowsIdentity]::GetCurrent().User.Value }
function Test-Windows11 {
    $w = Get-CimInstance Win32_OperatingSystem
    $w.ProductType -eq 1 -and [int]$w.BuildNumber -ge 22000
}
function Test-Network {
    # «The same page Windows uses to check for internet access.|Dieselbe Seite, mit der auch Windows die Verbindung prüft.»
    try { (Invoke-WebRequest 'http://www.msftconnecttest.com/connecttest.txt' -UseBasicParsing -TimeoutSec 10).Content -like '*Microsoft Connect Test*' } catch { $false }
}
function Wait-For([scriptblock]$What, [int]$Seconds, [string]$Text) {
    $until = (Get-Date).AddSeconds($Seconds)
    if (& $What) { return $true }
    Say $Text
    while ((Get-Date) -lt $until) { Start-Sleep -Seconds $Pause; if (& $What) { return $true } }
    $false
}
function Start-Quiet([string]$Exe, [string]$Arguments) {
    $i = New-Object Diagnostics.ProcessStartInfo $Exe, $Arguments
    $i.UseShellExecute = $false; $i.RedirectStandardOutput = $true
    $p = [Diagnostics.Process]::Start($i); $null = $p.StandardOutput.ReadToEnd(); $p.WaitForExit(); $p.ExitCode
}
function Call-ServiceControl([string]$Arguments) { Start-Quiet (Join-Path $env:SystemRoot 'System32\sc.exe') $Arguments }
function Halt-Service([string]$Service) { Stop-Service -Name $Service -ErrorAction Stop -WarningAction SilentlyContinue }

# ---------- «Programs|Programme» ----------
function Call-Winget([string]$Arguments) {
    # «WinGet writes its progress straight to this window.|WinGet zeigt seinen Fortschritt direkt in diesem Fenster.»
    $p = Start-Process $WingetExe $Arguments -NoNewWindow -PassThru; $null = $p.Handle; $p.WaitForExit(); $p.ExitCode
}
# «C# code that starts a program without administrator rights, with the rights of the running desktop. Its output comes through a pipe as plain text, so nothing is left behind.|C#-Code, der ein Programm ohne Adminrechte startet, mit den Rechten der laufenden Oberfläche. Die Ausgabe kommt als reiner Text durch eine Pipe, deshalb bleibt nichts zurück.»
$UnelevatedCode = @'
##SOURCE##
'@
function Start-Unelevated([string]$Exe, [string]$Arguments) {
    if (-not ('WinUtilityTools.Unelevated' -as [type])) {
        # «Windows PowerShell compiles through a temporary folder. This one can only be changed by administrators.|Windows PowerShell übersetzt den Code über einen Ordner für Zwischendateien. In diesem können nur Administratoren etwas ändern.»
        $tmp = $env:TMP; $temp = $env:TEMP
        try { $env:TMP = $Folder; $env:TEMP = $Folder; Add-Type -TypeDefinition $UnelevatedCode } finally { $env:TMP = $tmp; $env:TEMP = $temp }
    }
    [WinUtilityTools.Unelevated]::Start($Exe, $Arguments, [Action[string]] { param($z) if ($z -notmatch '[\u2580-\u259F]') { Say "  $z" } }, $WaitDesktop)
}
# «The same command once more without administrator rights, in the account that is signed in.|Derselbe Befehl noch einmal ohne Adminrechte, im angemeldeten Konto.»
function Call-WingetUnelevated([string]$Arguments) {
    Say '  «This cannot be done with administrator rights for this program. WinGet starts again without them …|Bei diesem Programm geht das nicht mit Adminrechten. WinGet startet noch einmal ohne …»'
    if ($WutSid -and $WutSid -ne (Get-UserSid)) { $e = @{ Reason = 'account' } }
    else { try { $e = Start-Unelevated $WingetExe $Arguments } catch { throw ('«WinGet could not be started without administrator rights|WinGet ließ sich ohne Adminrechte nicht starten»: ' + $_.Exception.GetBaseException().Message) } }
    if ($e.Reason -eq 'account') { throw '«This cannot be done with administrator rights for this program. Without them it would end up in the wrong account, because you confirmed with a different one. It was not installed. Sign in with an administrator account and start the package there.|Bei diesem Programm geht das nicht mit Adminrechten. Ohne sie würde es im falschen Konto landen, weil du mit einem anderen bestätigt hast. Es wurde nicht installiert. Melde dich mit einem Administratorkonto an und starte das Paket dort.»' }
    if ($e.Reason -eq 'elevated') { throw '«This cannot be done with administrator rights for this program, but Windows gives them to every program here. Either User Account Control (UAC) is turned off, or this is the built-in Administrator account. Turn UAC on and restart the PC, or use a different account.|Bei diesem Programm geht das nicht mit Adminrechten, aber Windows gibt sie hier jedem Programm. Entweder ist die Benutzerkontensteuerung (UAC) ausgeschaltet, oder das ist das eingebaute Administratorkonto. Schalte UAC ein und starte den PC neu, oder nimm ein anderes Konto.»' }
    if ($e.Reason) { throw '«This cannot be done with administrator rights for this program. To start it without them, the package needs the Windows desktop, and that is not running. Sign in to Windows normally and try again.|Bei diesem Programm geht das nicht mit Adminrechten. Um es ohne sie zu starten, braucht das Paket den Windows-Desktop, und der läuft nicht. Melde dich normal bei Windows an und versuch es noch einmal.»' }
    $e.Code
}
function Test-Winget { Test-Path -LiteralPath $WingetExe }
function Prepare-Winget {
    # «Checked only once, and only if there are programs to install.|Nur einmal geprüft, und nur wenn es Programme gibt.»
    if ($State.ContainsKey('Reason')) { return }
    $State.Reason = $null
    if (-not (Wait-For { Test-Network } $WaitNetwork '«Waiting for an internet connection …|Es wird auf eine Internetverbindung gewartet …»')) { $State.Reason = '«There is no internet connection.|Es gibt keine Internetverbindung.»'; return }
    $available = Wait-For { if (Test-Winget) { return $true }; try { & ([scriptblock]::Create($SetUpWinget)) | Out-Null } catch { }; Test-Winget } $WaitWinget '«Waiting for WinGet, the package manager from Microsoft …|Es wird auf WinGet gewartet, die Paketverwaltung von Microsoft …»'
    if (-not $available) { $State.Reason = '«WinGet is missing. Install or update “App Installer” in the Microsoft Store, then start this again.|WinGet fehlt. Installiere oder aktualisiere im Microsoft Store den „App-Installer“ und starte dann noch einmal.»'; return }
    $null = Start-Quiet $WingetExe 'source update --disable-interactivity'
}
function Do-Program($s) {
    Prepare-Winget
    if ($State.Reason) { throw $State.Reason }
    if ((Start-Quiet $WingetExe $s.Search) -eq 0) { return 'already' }
    $code = Call-Winget $s.Command
    if ($UnelevatedOnly -contains $code) { $code = Call-WingetUnelevated $s.Command }
    if ($code -eq $RestartPending) { $State.Restart = $true }
    if ($DoneCodes -notcontains $code) { throw ('«WinGet reports an error|WinGet meldet einen Fehler» (0x{0:X8}).' -f $code) }
    'done'
}

# ---------- Windows apps ----------
function Test-App([string]$Id) { [bool](Get-AppxPackage -AllUsers -Name $Id) -or [bool](Get-AppxProvisionedPackage -Online | Where-Object DisplayName -eq $Id) }
function Do-App($s) {
    if (-not (Test-App $s.Id)) { return 'already' }
    & ([scriptblock]::Create($s.Command)) | Out-Null
    'done'
}

# ---------- Tweaks ----------
function Open-Branch([string]$Path) {
    $h = @{ HKCU = 'CurrentUser'; HKLM = 'LocalMachine'; HKU = 'Users' }[$Path.Split('\')[0]]
    [Microsoft.Win32.RegistryKey]::OpenBaseKey($h, 'Registry64')
}
# «Current value as text and as a line for a .reg file. “Da” is false if there is none.|Jetziger Wert als Text und als Zeile für eine .reg-Datei. „Da“ ist falsch, wenn es keinen gibt.»
function Read-Value([string]$Path, [string]$Name) {
    $e = @{ Key = $false; Present = $false; Text = $null; Line = '-' }
    $w = Open-Branch $Path; $k = $w.OpenSubKey($Path.Substring($Path.IndexOf('\') + 1))
    try {
        if (-not $k) { return $e }
        $e.Key = $true
        $v = $k.GetValue($Name, $null, 'DoNotExpandEnvironmentNames')
        if ($null -eq $v) { return $e }
        $e.Present = $true; $type = [int]$k.GetValueKind($Name); $e.Text = "$v"; $b = $null
        switch ($type) {
            4 { $b = [BitConverter]::GetBytes([int]$v); $e.Text = [BitConverter]::ToUInt32($b, 0).ToString(); $e.Line = 'dword:{0:x8}' -f [int]$v; return $e }
            11 { $b = [BitConverter]::GetBytes([long]$v) }
            7 { $b = [Text.Encoding]::Unicode.GetBytes(($v -join "`0") + "`0`0") }
            { $_ -in 1, 2 } { $b = [Text.Encoding]::Unicode.GetBytes("$v`0") }
            default { $b = [byte[]]$v; if ($type -lt 0) { $type = 0 } }
        }
        $e.Line = 'hex({0:x}):{1}' -f $type, (($b | ForEach-Object { $_.ToString('x2') }) -join ',')
        $e
    } finally { if ($k) { $k.Close() }; $w.Close() }
}
# «Notes the old value in a .reg file before anything changes. If that fails, nothing is changed.|Schreibt den alten Wert in eine .reg-Datei, bevor sich etwas ändert. Klappt das nicht, bleibt alles, wie es ist.»
function Save-Value([string]$Path, [string]$Name) {
    if ($State.Saved["$Path|$Name"]) { return }
    $old = Read-Value $Path $Name; $parts = $Path.Split('\', 2)
    $long = @{ HKCU = 'HKEY_CURRENT_USER'; HKLM = 'HKEY_LOCAL_MACHINE'; HKU = 'HKEY_USERS' }[$parts[0]] + '\' + $parts[1]
    $field = $(if ($Name) { '"' + $Name.Replace('\', '\\').Replace('"', '\"') + '"' } else { '@' })
    # «For shell extensions the key alone already has an effect. If it is new, it goes away completely.|Bei Erweiterungen der Oberfläche wirkt schon der Schlüssel allein. Ist er neu, verschwindet er ganz.»
    $text = $(if (-not $old.Key -and $Path -like '*\CLSID\*') { "[-$long]`r`n`r`n" } else { "[$long]`r`n$field=$($old.Line)`r`n`r`n" })
    if (-not $State.Backup) {
        $file = Join-Path $Folder ('Backup_' + (Get-Stamp 'dd-MM-yyyy_HH-mm-ss') + '.reg')
        [IO.File]::WriteAllText($file, "Windows Registry Editor Version 5.00`r`n`r`n; «Previous values. Double-click to restore them, then restart the PC.|Bisherige Werte. Ein Doppelklick stellt sie wieder her, danach den PC neu starten.»`r`n`r`n", [Text.Encoding]::Unicode)
        $State.Backup = $file
    }
    [IO.File]::AppendAllText($State.Backup, $text, [Text.Encoding]::Unicode)
    $State.Saved["$Path|$Name"] = $true
}
function Set-Value([string]$Path, [string]$Name, [string]$Value, [string]$Type) {
    Save-Value $Path $Name
    $w = Open-Branch $Path; $k = $null
    try {
        $k = $w.CreateSubKey($Path.Substring($Path.IndexOf('\') + 1))
        if ($Type -eq 'REG_SZ') { $k.SetValue($Name, $Value, 'String') } else { $k.SetValue($Name, [BitConverter]::ToInt32([BitConverter]::GetBytes([uint32]$Value), 0), 'DWord') }
    } finally { if ($k) { $k.Close() }; $w.Close() }
}
function Delete-Value([string]$Path, [string]$Name) {
    Save-Value $Path $Name
    $w = Open-Branch $Path; $k = $w.OpenSubKey($Path.Substring($Path.IndexOf('\') + 1), $true)
    try { if ($k) { $k.DeleteValue($Name, $false) } } finally { if ($k) { $k.Close() }; $w.Close() }
}
function Do-Tweak($s) {
    # «Entries: path, name, value, type. Services: name, start type as a number, arguments for sc.exe.|Werte: Pfad, Name, Wert, Typ. Dienste: Name, Startart als Zahl, Argumente für sc.exe.»
    $entries = @($s.Entries | Where-Object { $_ } | ForEach-Object { , $_.Split('|') })
    $before = @($s.Before | Where-Object { $_ } | ForEach-Object { , $_.Split('|') } | Where-Object { (Read-Value $_[0] $_[1]).Text -ceq $_[2] })
    $services = @($s.Services | Where-Object { $_ } | ForEach-Object { , $_.Split('|') } | Where-Object { (Read-Value "HKLM\SYSTEM\CurrentControlSet\Services\$($_[0])" 'Start').Present })
    $checks = @($s.Check | Where-Object { $_ } | ForEach-Object { , $_.Split('|') })
    $open = @(@($entries) + @($checks) | Where-Object { $_ -and (Read-Value $_[0] $_[1]).Text -cne $_[2] }).Count + $before.Count
    $open += @($services | Where-Object { (Read-Value "HKLM\SYSTEM\CurrentControlSet\Services\$($_[0])" 'Start').Text -ne $_[1] }).Count
    if ($open -eq 0) { return 'already' }
    foreach ($x in $before) { Delete-Value $x[0] $x[1] }
    foreach ($x in $entries) { Set-Value $x[0] $x[1] $x[2] $x[3] }
    foreach ($x in $services) {
        $place = "HKLM\SYSTEM\CurrentControlSet\Services\$($x[0])"; Save-Value $place 'Start'; Save-Value $place 'DelayedAutostart'
        $code = Call-ServiceControl $x[2]
        if ($code -ne 0) { throw "«The service could not be changed|Der Dienst ließ sich nicht umstellen»: $($x[0]) ($code)" }
        # «If it can't be stopped now, it no longer starts with the next restart.|Lässt er sich jetzt nicht anhalten, startet er ab dem nächsten Neustart nicht mehr.»
        if ($x[1] -eq '4') { try { Halt-Service $x[0] } catch { Write-Log $_.Exception.Message } }
    }
    if ($s.Command) {
        # «A command can't be saved as a value. How to undo it goes into the log.|Ein Befehl lässt sich nicht als Wert sichern. Wie man ihn zurücknimmt, steht im Log.»
        if ($s.Undo) { Write-Log ('«Undo with|Rückgängig mit»: ' + $s.Undo) }
        & ([scriptblock]::Create($s.Command)) | Out-Null
    }
    if ($s.Restart -eq 'pc') { $State.Restart = $true } elseif ($s.Restart) { $State.Explorer = $true }
    'done'
}

# ---------- «Procedure|Ablauf» ----------
function Show-Overview {
    Write-Host ''
    Write-Host "  «Installation package from Win Utility Tools|Installationspaket von Win Utility Tools» $Version" -ForegroundColor White
    foreach ($g in @('Program', '«Install programs|Programme installieren»'), @('App', '«Remove Windows apps for all users|Windows-Apps für alle Benutzer entfernen»'), @('Tweak', '«Turn on tweaks|Tweaks einschalten»')) {
        $names = @($Steps | Where-Object { $_.Kind -eq $g[0] } | ForEach-Object { $_.Name })
        if ($names.Count) { Write-Host ''; Write-Host "  $($g[1]) ($($names.Count))" -ForegroundColor White; foreach ($n in $names) { Write-Host "    - $n" } }
    }
    Write-Host ''
    if ($Steps | Where-Object { $_.Kind -eq 'Program' }) { Write-Host '  «Programs need the internet. By installing, you accept their license terms.|Programme brauchen Internet. Beim Installieren stimmst du ihren Lizenzbedingungen zu.»' }
    if ($Steps | Where-Object { $_.Kind -eq 'Tweak' }) { Write-Host '  «The previous values are saved in a file first.|Die bisherigen Werte werden vorher in einer Datei gesichert.»' }
    Write-Host '  «The PC does not restart by itself.|Der PC startet nicht von selbst neu.»'
    Write-Host ''
}
function Ask-User {
    try { $a = Read-Host '  «Continue? Type Y and press Enter|Fortfahren? Tippe J und drücke die Eingabetaste»' } catch { return $false }
    "$a".Trim() -match '^(y|yes|j|ja)$'
}
function Wait-ForEnd { if ($WutKind -ne 'S') { try { $null = Read-Host '  «Press Enter to close|Zum Schließen die Eingabetaste drücken»' } catch { } } }

# «Starts itself with administrator rights. The copy is needed because network drives are missing there. Its checksum prevents tampering in between.|Startet sich selbst mit Adminrechten. Die Kopie ist nötig, weil Netzlaufwerke dort fehlen. Ihre Prüfsumme verhindert, dass sie dazwischen jemand austauscht.»
function Request-Admin {
    $copy = Join-Path ([IO.Path]::GetTempPath()) ('wut-' + [Guid]::NewGuid().ToString('N') + '.txt')
    $code = 1   # «Kept in a variable, because Windows PowerShell can lose a “return” from “catch” here.|Steht in einer Variable, weil Windows PowerShell ein „return“ aus „catch“ hier verlieren kann.»
    try {
        $b = [IO.File]::ReadAllBytes($WutFile); [IO.File]::WriteAllBytes($copy, $b)
        $checksum = [BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($b))
        $path = "'" + ($copy -replace "(['\u2018\u2019\u201A\u201B])", '$1$1') + "'"
        $command = "`$WutFile=$path;`$WutKind='$WutKind';`$WutYes=1;`$WutSid='$(Get-UserSid)';`$b=[IO.File]::ReadAllBytes(`$WutFile);if([BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash(`$b)) -ne '$checksum'){exit 1};`$t=[Text.Encoding]::UTF8.GetString(`$b);& ([scriptblock]::Create(`$t.Substring(`$t.IndexOf('#::'+': WUT'))))"
        Write-Host '  «Windows now asks for permission. The rest runs in a new window.|Windows fragt jetzt nach der Erlaubnis. Der Rest läuft in einem neuen Fenster.»'
        try { $p = Start-Process (Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe') "-NoLogo -NoProfile -ExecutionPolicy Bypass -Command `"$command`"" -Verb RunAs -PassThru; $null = $p.Handle; $p.WaitForExit(); $code = $p.ExitCode }
        catch { Write-Host '  «Without administrator rights this does not work. Nothing was changed.|Ohne Adminrechte geht es nicht. Es wurde nichts geändert.»' -ForegroundColor Yellow; Wait-ForEnd; $code = 2 }
    } finally { Remove-Item -LiteralPath $copy -Force -ErrorAction SilentlyContinue }
    $code
}

# «Only for the package in an ISO: a shortcut for another try, as long as something is missing.|Nur beim Paket in einer ISO: eine Verknüpfung für einen weiteren Versuch, solange etwas fehlt.»
function Get-DesktopFolder { [Environment]::GetFolderPath('CommonDesktopDirectory') }
function Set-Shortcut([bool]$On) {
    if (-not $FromIso) { return }
    try {
        $place = Join-Path (Get-DesktopFolder) '«WUT finish setup|WUT Einrichtung fortsetzen».lnk'
        if (-not $On) { if (Test-Path -LiteralPath $place) { Remove-Item -LiteralPath $place -Force }; return }
        $l = (New-Object -ComObject WScript.Shell).CreateShortcut($place); $l.TargetPath = Join-Path $Folder 'WUT-Package.bat'; $l.Save()
    } catch { Write-Log $_.Exception.Message }
}
function Keep-Awake([bool]$On) {
    # «Keeps the PC from going to sleep in the middle of an installation.|Verhindert, dass der PC mitten in einer Installation in den Energiesparmodus geht.»
    try {
        if ($On) { Add-Type -Namespace Wut -Name Awake -MemberDefinition '[System.Runtime.InteropServices.DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint f);' }
        $null = [Wut.Awake]::SetThreadExecutionState($(if ($On) { [uint32]2147483649 } else { [uint32]2147483648 }))
    } catch { }
}

function Do-All {
    try { $null = New-Item -ItemType Directory -Force -Path $Folder; $State.Log = Join-Path $Folder ('Log_' + (Get-Stamp 'dd-MM-yyyy_HH-mm-ss') + '.log') } catch { Write-Host "  $($_.Exception.Message)" -ForegroundColor Yellow }
    Write-Log "Win Utility Tools $Version"
    Set-Shortcut $true
    if ($WutSid -and $WutSid -ne (Get-UserSid)) { Say '  «You confirmed with a different account. Personal settings and some programs now apply to that account.|Du hast mit einem anderen Konto bestätigt. Persönliche Einstellungen und manche Programme gelten jetzt für dieses Konto.»' 'Yellow' }
    Keep-Awake $true
    $n = 0
    foreach ($s in $Steps) {
        $n++; $title = "[$n/$($Steps.Count)] $($s.Name)"
        try { $Host.UI.RawUI.WindowTitle = $title } catch { }
        Write-Host ''; Say $title 'White'
        $e = @{ Name = $s.Name; Status = 'error'; Reason = '' }
        try { $e.Status = [string](@(& "Do-$($s.Kind)" $s)[-1]) } catch { $e.Reason = $_.Exception.Message }
        if ($e.Status -eq 'done') { Say '  «Done.|Fertig.»' 'Green' }
        elseif ($e.Status -eq 'already') { Say '  «Already in place, skipped.|Ist schon so, übersprungen.»' }
        else { $e.Status = 'error'; Say "  «Error|Fehler»: $($e.Reason)" 'Red' }
        $null = $State.Results.Add($e)
    }
    Keep-Awake $false
    $count = { param($x) @($State.Results | Where-Object { $_.Status -eq $x }).Count }
    $failed = @($State.Results | Where-Object { $_.Status -eq 'error' })
    Write-Host ''; Write-Host '  ----------------------------------------'
    Say "  «Done|Fertig»: $(& $count 'done'), «already in place|war schon so»: $(& $count 'already'), «failed|nicht geklappt»: $($failed.Count)" 'White'
    foreach ($e in $failed) { Say "    - $($e.Name): $($e.Reason)" 'Red' }
    if ($failed.Count) { Say $(if ($FromIso) { '  «You can try again with the shortcut “WUT finish setup” on the desktop. What is done is skipped.|Mit der Verknüpfung „WUT Einrichtung fortsetzen“ auf dem Desktop kannst du es noch einmal versuchen. Fertiges wird übersprungen.»' } else { '  «You can simply start the package again. What is done is skipped.|Du kannst das Paket einfach noch einmal starten. Fertiges wird übersprungen.»' }) }
    if ($State.Restart) { Say '  «Some of it only takes effect after you restart the PC.|Einiges gilt erst, wenn du den PC neu startest.»' }
    elseif ($State.Explorer) { Say '  «Some of it only shows after you sign in again.|Einiges siehst du erst, wenn du dich neu anmeldest.»' }
    if ($State.Backup) { Say "  «Previous values|Bisherige Werte»: $($State.Backup)" }
    if ($State.Log) { Write-Host "  Log: $($State.Log)" }
    Write-Host ''
    if ($failed.Count) { $State.Code = 1 } else { Set-Shortcut $false }
}

##PREAMBLE##
$oldEncoding = $null
try { $oldEncoding = [Console]::OutputEncoding; [Console]::OutputEncoding = New-Object Text.UTF8Encoding $false } catch { }
try {
    if (-not $WutYes) { Show-Overview }
    if (-not (Test-Windows11)) { Write-Host '  «This package needs Windows 11. Nothing was changed.|Dieses Paket braucht Windows 11. Es wurde nichts geändert.»' -ForegroundColor Yellow; $State.Code = 3; Wait-ForEnd }
    elseif (-not $WutYes -and -not $WutKind -and -not (Ask-User)) { Write-Host '  «Canceled. Nothing was changed.|Abgebrochen. Es wurde nichts geändert.»'; $State.Code = 2 }
    elseif (Test-Admin) { Do-All; Wait-ForEnd }
    elseif ($WutYes) { $State.Code = 2 }
    else { $c = @(Request-Admin)[-1]; $State.Code = $(if ($null -eq $c) { 1 } else { $c }) }
} catch { Write-Host "  «Error|Fehler»: $($_.Exception.Message)" -ForegroundColor Red; $State.Code = 1; Wait-ForEnd }
finally { try { if ($oldEncoding) { [Console]::OutputEncoding = $oldEncoding } } catch { } }
exit $State.Code
