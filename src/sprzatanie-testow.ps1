<#
.SYNOPSIS
Wspólne reguły sprzątania katalogów prób testowych (dot-source z runnerów testów).
.DESCRIPTION
Usuwa wyłącznie bezpośrednie podkatalogi build\testy i build\testy-launchera, których nazwa
pasuje do wzorca katalogu próby. Zaliczona próba jest usuwana od razu, nieudana dostaje znacznik
NIEUDANY.txt i zostaje do analizy; zachowywane są 3 najnowsze nieudane próby danego rodzaju.
Katalogi bez znacznika (np. sprzed wprowadzenia tych reguł) usuwa tylko wyczysc-testy.ps1
po potwierdzeniu użytkownika.
#>
$script:KatalogRepoTestow=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..')).TrimEnd('\')
$script:WzorceProbTestowych=[ordered]@{
    'testy'='^uruchomienie-\d{8}-\d{6}-[0-9a-f]{32}$'
    'smoke'='^smoke-[0-9a-f]{32}$'
    'launcher'='^[0-9a-f]{32}$'
    # Starsze wersje smoke testu tworzyły próby bezpośrednio w build\; sprząta je tylko wyczysc-testy.ps1.
    'smoke-stary'='^smoke-[0-9a-f]{32}$'
}
$script:ZnacznikNieudanejProby='NIEUDANY.txt'

function Get-KatalogBazowyTestow([string]$Rodzaj){
    if($Rodzaj -eq 'launcher'){return (Join-Path $script:KatalogRepoTestow 'build\testy-launchera')}
    if($Rodzaj -eq 'smoke-stary'){return (Join-Path $script:KatalogRepoTestow 'build')}
    return (Join-Path $script:KatalogRepoTestow 'build\testy')
}

function Test-KatalogProbyTestowej([string]$Sciezka,[string]$Rodzaj){
    # Twarda walidacja: tylko bezpośredni podkatalog właściwego katalogu bazowego, nazwa zgodna ze wzorcem, bez dowiązań.
    if(-not $script:WzorceProbTestowych.Contains($Rodzaj)){return $false}
    if([string]::IsNullOrWhiteSpace($Sciezka)){return $false}
    $pelna=[IO.Path]::GetFullPath($Sciezka).TrimEnd('\')
    $bazowy=[IO.Path]::GetFullPath((Get-KatalogBazowyTestow $Rodzaj)).TrimEnd('\')
    if(-not [string]::Equals([IO.Path]::GetDirectoryName($pelna),$bazowy,[StringComparison]::OrdinalIgnoreCase)){return $false}
    if([IO.Path]::GetFileName($pelna) -notmatch $script:WzorceProbTestowych[$Rodzaj]){return $false}
    if(-not [IO.Directory]::Exists($pelna)){return $false}
    if(([IO.File]::GetAttributes($pelna) -band [IO.FileAttributes]::ReparsePoint) -ne 0){return $false}
    return $true
}

function Remove-KatalogProbyTestowej([string]$Sciezka,[string]$Rodzaj){
    if(-not (Test-KatalogProbyTestowej $Sciezka $Rodzaj)){Write-Warning ('Pominięto usuwanie (katalog nie jest próbą testową): '+$Sciezka);return $false}
    try{
        # Directory.Delete nie wchodzi do wnętrza dowiązań; usuwa tylko sam link.
        [IO.Directory]::Delete([IO.Path]::GetFullPath($Sciezka),$true)
        return $true
    }catch{
        Write-Warning ('Nie udało się usunąć katalogu próby (zostaje do ręcznego sprzątania): '+$Sciezka+' — '+$_.Exception.Message)
        return $false
    }
}

function Set-ZnacznikNieudanejProby([string]$Sciezka,[string]$Opis){
    if(-not [IO.Directory]::Exists($Sciezka)){return}
    try{
        $tresc='Nieudana próba testowa'+[Environment]::NewLine+'UTC: '+[DateTime]::UtcNow.ToString('o')+[Environment]::NewLine+$Opis
        [IO.File]::WriteAllText((Join-Path $Sciezka $script:ZnacznikNieudanejProby),$tresc,[Text.UTF8Encoding]::new($true))
    }catch{Write-Warning ('Nie zapisano znacznika nieudanej próby: '+$_.Exception.Message)}
}

function Limit-NieudaneProbyTestowe([string]$Rodzaj,[int]$Zachowaj=3){
    # Usuwa najstarsze nieudane próby danego rodzaju; katalogi bez znacznika pozostają nietknięte.
    $bazowy=Get-KatalogBazowyTestow $Rodzaj
    if(-not [IO.Directory]::Exists($bazowy)){return}
    $nieudane=@(Get-ChildItem -LiteralPath $bazowy -Directory -Force | Where-Object {
        ($_.Name -match $script:WzorceProbTestowych[$Rodzaj]) -and (Test-Path -LiteralPath (Join-Path $_.FullName $script:ZnacznikNieudanejProby))
    } | Sort-Object {(Get-Item -LiteralPath (Join-Path $_.FullName $script:ZnacznikNieudanejProby)).LastWriteTimeUtc} -Descending)
    foreach($katalog in ($nieudane | Select-Object -Skip $Zachowaj)){
        if(Remove-KatalogProbyTestowej $katalog.FullName $Rodzaj){Write-Host ('Usunięto starą nieudaną próbę: '+$katalog.Name)}
    }
}

function Add-HistoriaTestow([string]$Rodzaj,[bool]$Sukces,[double]$Sekundy,[string]$Opis){
    try{
        $katalog=Join-Path $script:KatalogRepoTestow 'build\testy'
        [IO.Directory]::CreateDirectory($katalog) | Out-Null
        $plik=Join-Path $katalog 'historia.csv'
        $czysty=($Opis -replace '[\r\n;]+',' ').Trim()
        if($czysty.Length -gt 300){$czysty=$czysty.Substring(0,300)}
        $linia=[DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')+';'+$Rodzaj+';'+$(if($Sukces){'zaliczony'}else{'nieudany'})+';'+[Math]::Round($Sekundy,1).ToString([Globalization.CultureInfo]::InvariantCulture)+';'+$czysty
        if(-not (Test-Path -LiteralPath $plik)){[IO.File]::WriteAllText($plik,'utc;rodzaj;wynik;czas_s;opis'+[Environment]::NewLine,[Text.UTF8Encoding]::new($true))}
        [IO.File]::AppendAllText($plik,$linia+[Environment]::NewLine,[Text.UTF8Encoding]::new($false))
    }catch{Write-Warning ('Nie zapisano historii testów: '+$_.Exception.Message)}
}
