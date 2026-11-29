# Historia zmian

Historia obejmuje etap pracy z samodzielnego repo. Wersja aplikacji: **1.2.0.0**; poniższe etapy nie otrzymały osobnych numerów Assembly.

## 2026-11-29 — trwała pamięć hashy

- Skaner ponownie używa próbek i SHA-256 z `dane\hashe.sqlite` dla tej samej ścieżki, rozmiaru i czasu modyfikacji. Wyniki obliczeń zapisuje partiami na osobnym połączeniu SQLite.
- Po anulowaniu skanu poprzedni indeks zostaje przywrócony, a obliczone hashe są dostępne przy kolejnym skanie. Uszkodzony cache powoduje ponowne obliczenia.

## 2026-11-28 — szybsze duplikaty i odporny skan

- Skaner: szybka próbka pliku (`probka`: małe pliki w całości, większe jako trzy bloki po 1 MB) kwalifikuje kandydatów do pełnego SHA-256. Pliki o tym samym rozmiarze, ale innej próbce, nie są już czytane w całości; wynik duplikatów bez zmian.
- Skaner: niedostępny podfolder nie przerywa skanu. Zapisuje zdarzenie `blad_odczytu_folderu`, zachowuje poprzednie rekordy tego podfolderu i pokazuje uwagę przy zakresie. Niedostępny folder główny nadal przerywa skan.
- Widok plików: oznaczenie „?⧉” (kandydaci wg rozmiaru) uwzględnia próbkę, więc nie pokazuje się dla plików już odsianych.
- Nowe testy w `TestySkanera.cs` (próbka, unieważnianie po zmianie, niedostępny folder przez ACL).
- Bez zmian: skan nadal jest jedną transakcją; anulowanie wycofuje całość (zapis postępu hashy wymaga osobnej decyzji projektowej).

## 2026-10-02 — dokumentacja i jakość repo

- README, zasady rozwoju i mapa architektury; nowe repo jednoznacznie oznaczone jako źródło prawdy.
- Doprecyzowanie ignorowania artefaktów/runtime i reguł EOL bez masowej normalizacji.
- Usunięcie pustej linii na końcu Program.cs; bez zmiany zachowania aplikacji.

## Dotychczasowe etapy nowego repo

- `4cf8d3f`: launcher z fingerprintem źródeł, lokalnym Release, zachowaniem ostatniej działającej wersji i testami A–C.
- `82402d9`: dokończenie odczytu folderów z systemu plików i niezależnego Panelu informacji; async/cache oraz testy.
- `565a67a`: samodzielny pipeline Debug/Release, testy na fixture i istniejące testy WPF.
- `8befd67`: samowystarczalny build i smoke test świeżej instalacji.
- `f4d1c5c`: import źródeł ze starego workspace do nowego repo.

Starszy workspace pozostaje referencją do odczytu; ta historia nie próbuje odtwarzać prac sprzed importu.
