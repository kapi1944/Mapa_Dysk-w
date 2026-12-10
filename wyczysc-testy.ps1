<#
.SYNOPSIS
Jednorazowe sprzątanie zaległych katalogów prób testowych — tylko po potwierdzeniu.
.DESCRIPTION
Pokazuje katalogi prób w build\testy (uruchomienie-*, smoke-*), build\testy-launchera\<guid>
oraz stare build\smoke-* z wcześniejszej wersji smoke testu,
razem z ich rozmiarem, a usuwa je dopiero po wpisaniu T. Nie dotyka build\testy\Debug,
build\testy\Release, build\pending, release\ ani danych aplikacji.
-TylkoPokaz wypisuje listę i niczego nie usuwa.
#>
param([switch]$TylkoPokaz)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'src\sprzatanie-testow.ps1')
function Get-RozmiarKatalogu([string]$Sciezka){
    $suma=0L
    $stos=New-Object System.Collections.Generic.Stack[string]
    $stos.Push($Sciezka)
    while($stos.Count -gt 0){
        $katalog=$stos.Pop()
        try{
            foreach($plik in [IO.Directory]::EnumerateFiles($katalog)){try{$suma+=(New-Object IO.FileInfo $plik).Length}catch{}}
            foreach($podkatalog in [IO.Directory]::EnumerateDirectories($katalog)){
                # Nie wchodzimy w dowiązania, żeby nie liczyć cudzych danych.
                if(([IO.File]::GetAttributes($podkatalog) -band [IO.FileAttributes]::ReparsePoint) -eq 0){$stos.Push($podkatalog)}
            }
        }catch{}
    }
    return $suma
}
$kandydaci=New-Object System.Collections.Generic.List[object]
foreach($rodzaj in $script:WzorceProbTestowych.Keys){
    $bazowy=Get-KatalogBazowyTestow $rodzaj
    if(-not [IO.Directory]::Exists($bazowy)){continue}
    foreach($katalog in (Get-ChildItem -LiteralPath $bazowy -Directory -Force)){
        if(Test-KatalogProbyTestowej $katalog.FullName $rodzaj){
            $kandydaci.Add([pscustomobject]@{Rodzaj=$rodzaj;Nazwa=$katalog.Name;Data=$katalog.LastWriteTime;Nieudany=(Test-Path -LiteralPath (Join-Path $katalog.FullName $script:ZnacznikNieudanejProby));Bajty=(Get-RozmiarKatalogu $katalog.FullName);Sciezka=$katalog.FullName})
        }
    }
}
if($kandydaci.Count -eq 0){Write-Output 'Brak zaległych katalogów prób testowych.';return}
$kandydaci | Sort-Object Bajty -Descending | Format-Table Rodzaj,Nazwa,Data,Nieudany,@{Label='MB';Expression={[Math]::Round($_.Bajty/1MB,1)}} -AutoSize | Out-String | Write-Output
$suma=($kandydaci | Measure-Object Bajty -Sum).Sum
Write-Output ('Razem: '+$kandydaci.Count+' katalogów, '+[Math]::Round($suma/1GB,2)+' GB.')
if($TylkoPokaz){return}
$odpowiedz=Read-Host 'Usunąć wszystkie powyższe katalogi prób? Wpisz T, aby potwierdzić'
if($odpowiedz -notmatch '^[Tt]$'){Write-Output 'Anulowano. Nic nie zostało usunięte.';return}
$usuniete=0;$zwolnione=0L
foreach($kandydat in $kandydaci){
    if(Remove-KatalogProbyTestowej $kandydat.Sciezka $kandydat.Rodzaj){$usuniete++;$zwolnione+=$kandydat.Bajty}
}
Write-Output ('Usunięto '+$usuniete+' z '+$kandydaci.Count+' katalogów, zwolniono ok. '+[Math]::Round($zwolnione/1GB,2)+' GB.')
