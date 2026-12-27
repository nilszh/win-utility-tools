# Downloads the latest version of Win Utility Tools, checks it and starts it. The name ".neu" stays: WUT itself uses it too.
& {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    try {
        $release = Invoke-RestMethod 'https://api.github.com/repos/nilszh/win-utility-tools/releases/latest' -Headers @{ 'User-Agent' = 'WinUtilityTools' }
        $asset = $release.assets | Where-Object name -eq 'WinUtilityTools.exe' | Select-Object -First 1
        if (-not $asset) { throw 'The latest version contains no .exe.' }
        if ($asset.digest -notmatch '^sha256:([0-9a-f]{64})$') { throw 'GitHub provides no checksum.' }
        $expected = $Matches[1]
        $folder = Join-Path $env:LOCALAPPDATA 'Programs\Win Utility Tools'
        $exe = Join-Path $folder 'WinUtilityTools.exe'
        New-Item -ItemType Directory -Force $folder | Out-Null
        if (-not (Test-Path $exe) -or (Get-FileHash $exe -Algorithm SHA256).Hash -ne $expected) {
            Write-Host "Downloading Win Utility Tools $($release.tag_name) ..."
            Invoke-WebRequest $asset.browser_download_url -OutFile "$exe.neu" -UseBasicParsing
            if ((Get-FileHash "$exe.neu" -Algorithm SHA256).Hash -ne $expected) { Remove-Item "$exe.neu"; throw 'The checksum doesn''t match. Nothing was started.' }
            Move-Item "$exe.neu" $exe -Force
        }
        Start-Process $exe -Verb RunAs
    } catch { Write-Host "Error: $($_.Exception.Message)" -ForegroundColor Red }
}
