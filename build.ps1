# Builds WUT, the setup and the portable ZIP with the C# compiler that is part of Windows. With -Test only the tests.
param([string]$Version = '0.0.0', [switch]$Test)
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Version must look like 1.2.3: $Version" }
Set-Location $PSScriptRoot
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$out = Join-Path $PSScriptRoot 'output'
New-Item -ItemType Directory -Force $out | Out-Null
function New-VersionFile([string]$Title, [string]$File) {
    @"
using System.Reflection;
[assembly: AssemblyTitle("$Title")]
[assembly: AssemblyProduct("Win Utility Tools")]
[assembly: AssemblyCompany("nilszh")]
[assembly: AssemblyCopyright("All rights reserved")]
[assembly: AssemblyVersion("$Version.0")]
[assembly: AssemblyFileVersion("$Version.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]
"@ | Set-Content "output\$File" -Encoding UTF8
}
New-VersionFile 'Win Utility Tools' 'Version.cs'
New-VersionFile 'Win Utility Tools Setup' 'SetupVersion.cs'
$opt = @('/nologo', '/optimize+', '/warn:4', '/warnaserror+', '/utf8output', '/codepage:65001', "/lib:$fw,$fw\WPF")
$opt += 'System.Xaml', 'WindowsBase', 'PresentationCore', 'PresentationFramework', 'UIAutomationProvider', 'UIAutomationTypes', 'System.Web.Extensions', 'System.Management', 'System.Drawing', 'System.ServiceProcess', 'System.IO.Compression' | ForEach-Object { "/r:$_.dll" }
$opt += '/res:src\Style.xaml,Style.xaml', '/res:src\Package.ps1,Package.ps1', '/res:src\Unelevated.cs,Unelevated.cs'
$lists = Get-ChildItem data\*.json | ForEach-Object { "/res:$($_.FullName),$($_.Name)" }
$sources = @(Get-ChildItem src\*.cs | ForEach-Object FullName)
$setup = @(Get-ChildItem setup\*.cs | ForEach-Object FullName)
$tests = @(Get-ChildItem tests\*.cs | ForEach-Object FullName)
$window = '/target:winexe', '/win32manifest:src\app.manifest', '/win32icon:src\app.ico'
function Invoke-Csc { $all = $args | ForEach-Object { $_ }; & "$fw\csc.exe" $all; if ($LASTEXITCODE) { throw 'Compilation failed.' } }
if ($Test) {
    Invoke-Csc $opt $lists /r:System.Windows.Forms.dll /target:exe /main:WinUtilityTools.Tests '/out:output\Tests.exe' $sources $setup output\Version.cs $tests
    return
}
Invoke-Csc $opt $lists $window /main:WinUtilityTools.Program '/out:output\WinUtilityTools.exe' $sources output\Version.cs
# Of the lists, the setup only needs the names of the groups.
Invoke-Csc $opt /r:System.Windows.Forms.dll '/res:data\groups.json,groups.json' '/res:output\WinUtilityTools.exe,WinUtilityTools.exe' $window /main:WinUtilityTools.Installer '/out:output\WinUtilityTools-Setup.exe' $sources $setup output\SetupVersion.cs

Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$zip = Join-Path $out 'WinUtilityTools-Portable.zip'
if (Test-Path $zip) { Remove-Item $zip }
$z = [IO.Compression.ZipFile]::Open($zip, 'Create')
try { foreach ($d in @(Get-Item output\WinUtilityTools.exe) + @(Get-ChildItem portable -File)) { [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, $d.FullName, $d.Name, 'Optimal') } } finally { $z.Dispose() }

# Per line: checksum, two spaces, file name, line ending LF. This way "sha256sum -c" can read it too.
$lines = 'WinUtilityTools.exe', 'WinUtilityTools-Setup.exe', 'WinUtilityTools-Portable.zip' | ForEach-Object { (Get-FileHash "output\$_" -Algorithm SHA256).Hash.ToLower() + "  $_`n" }
[IO.File]::WriteAllText((Join-Path $out 'SHA256.txt'), -join $lines, [Text.Encoding]::ASCII)
