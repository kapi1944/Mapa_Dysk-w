<#
.SYNOPSIS
Buduje launcher i testuje go wyłącznie na kopii źródeł i sztucznych danych w build\testy-launchera.
#>
param([switch]$ZachowajArtefakty)
$ErrorActionPreference='Stop'
. (Join-Path (Split-Path -Parent $PSScriptRoot) 'src\sprzatanie-testow.ps1')
$zegarProby=[Diagnostics.Stopwatch]::StartNew()
$startProby=[DateTime]::UtcNow
& (Join-Path $PSScriptRoot 'buduj-launcher.ps1')
$proces=Start-Process -FilePath (Join-Path $PSScriptRoot 'MapaDyskow-Launcher.exe') -ArgumentList '--testy' -PassThru -WindowStyle Hidden
try {
    if(-not $proces.WaitForExit(300000)){$proces.Kill();throw 'Testy launchera przekroczyły 5 minut.'}
    $raport=Get-ChildItem -LiteralPath (Join-Path (Split-Path -Parent $PSScriptRoot) 'build\testy-launchera') -Filter 'wynik.json' -Recurse | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if($raport){Get-Content -LiteralPath $raport.FullName;Write-Output ('Raport: '+$raport.FullName)}
    $katalogProby=$(if($raport -and $raport.LastWriteTimeUtc -ge $startProby){$raport.DirectoryName}else{$null})
    if($proces.ExitCode -ne 0){
        if($katalogProby){Set-ZnacznikNieudanejProby $katalogProby ('ExitCode '+$proces.ExitCode)}
        Add-HistoriaTestow 'launcher' $false $zegarProby.Elapsed.TotalSeconds ('ExitCode '+$proces.ExitCode)
        Limit-NieudaneProbyTestowe 'launcher' $(if($ZachowajArtefakty){3}else{0})
        throw ('Testy launchera zakończyły się kodem '+$proces.ExitCode)
    }
    Add-HistoriaTestow 'launcher' $true $zegarProby.Elapsed.TotalSeconds 'A-C, uruchomiona aplikacja, odzyskiwanie, GUI'
    if($katalogProby -and -not $ZachowajArtefakty){$null=Remove-KatalogProbyTestowej $katalogProby 'launcher'}
} finally {$proces.Dispose()}
