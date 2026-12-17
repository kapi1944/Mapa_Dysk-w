# Historia zmian

Historia obejmuje etap pracy z samodzielnego repo. Wersja aplikacji: **1.3.1.0** (wydanie `v1.3.1` na GitHubie). Wcześniejsze etapy nie otrzymały osobnych numerów Assembly.

## 2026-12-17 — bez plików roboczych

- Zwykłe uruchomienie trzyma indeks wyników skanu i pamięć skrótów w pamięci RAM. Na dysku zostaje tylko `wyglad.json`; nie powstają `dane\indeks.sqlite`, dziennik WAL, `hashe.sqlite`, miniatury ani `pomiary-skanu.csv`.
- Wyniki znikają po zamknięciu programu. W tej samej sesji ponowny skan nie czyta plików od nowa.
- Okno „Miejsce” pokazuje zajętość pamięci i ma przycisk „Usuń pliki poprzedniej wersji” (po potwierdzeniu, tylko pliki pomocnicze w katalogu aplikacji).
- Builder i launcher nie tworzą już pustego `dane\miniatury`. Smoke test sprawdza, że zwykły start nie zostawia plików.
- Tryby testowe (`--test…`, `--zrzuty`) nadal pracują na pliku indeksu.
- Test `BezPlikowRoboczych` w `TestySkanera.cs`.

## 2026-12-12 — wersja 1.3.1: płytki kafelków w nowej palecie

- Płytki kafelków nie są już niebieskie: filmy w bursztynie, zdjęcia w turkusie, neutralne w ciepłej szarości; kolory kategorii Film i Zdjęcie oraz tryb „Według zawartości” według palety.
- Zapisane w `wyglad.json` dawne wartości domyślne (płytka `#8999AC`, obramowanie `#D1DFED`, Film `#4D95BB`, Zdjęcie `#69A99D`) są przy wczytaniu zamieniane na nowe; kolory ustawione ręcznie zostają.

## 2026-12-12 — lekki skan

- Wątek skanu pracuje z obniżonym priorytetem (BelowNormal): okno aplikacji i inne programy pozostają płynne, a gdy procesor jest wolny, skan dostaje go w całości. Po skanie wątek wraca do poprzedniego priorytetu.
- Próbki i SHA-256 czytają pliki z niskim priorytetem wejścia/wyjścia (`IoPriorityHintLow`): inne programy dostają dysk pierwsze, bez konkurencji odczyt ma pełną prędkość.
- Odczyt folderu w skanie przez `FindFirstFileEx` (bez krótkich nazw 8.3, większe porcje danych z dysku) zamiast obiektów `DirectoryInfo`. Na rozgrzanej pamięci podręcznej czas jest taki sam (ok. 70 ms na 60 000 plików); zysk może wystąpić przy zimnym dysku, czego test nie mierzy.
- Postęp skanu trafia do okna najwyżej co 100 ms, zamiast przy każdym pliku.
- Test `LekkiSkan` w `TestySkanera.cs`.

## 2026-12-11 — wersja 1.3.0: wydanie na GitHubie

- Workflow `.github/workflows/wydanie.yml` buduje `MapaDyskow.exe` na Windows: po pushu do main plik do pobrania w zakładce Actions, po tagu `v*` wydanie z archiwum ZIP.

## 2026-12-11 — bursztynowy interfejs z ciemnym turkusem

- Granatowe tła i obramowania zamienione na odcienie palonej kawy, niebieskawe teksty na krem i ciepłe beże.
- Akcja w bursztynie: główne przyciski („Odśwież skan”, „Szukaj”), udział filmów, przebieg audio.
- Kontrast w ciemnym turkusie: zaznaczenie na listach i kafelkach, znacznik duplikatów, udział zdjęć.
- Ostrzeżenia i błędy w osobnym czerwonoróżowym kolorze, żeby nie myliły się z bursztynem.
- Kolory kategorii i tagów kafelków (ustawienia w oknie Wygląd) oraz ikon plików bez zmian.

## 2026-12-10 — etap 1: szybszy skan i porządek z miejscem

- Testy sprzątają po sobie: zaliczona próba jest od razu usuwana (linia w `build\testy\historia.csv`), nieudana zostaje ze znacznikiem `NIEUDANY.txt` (3 najnowsze). `-ZachowajArtefakty` zostawia wszystko. `wyczysc-testy.ps1` usuwa zaległe katalogi prób dopiero po potwierdzeniu.
- Skaner mierzy czas faz (spis, zapis, próbki i SHA-256 z prędkością odczytu, tożsamości, duplikaty, foldery, oznaczenia, zatwierdzenie, porządki): komunikat końcowy, zdarzenie `czas_skanu` i `dane\pomiary-skanu.csv`.
- Po skanie dziennik WAL indeksu jest zwijany do zera, a jego rozmiar ograniczony do 64 MB.
- SHA-256 liczony przez systemowy `SHA256Cng` zamiast wolnego `SHA256Managed`; skróty bez zmian.
- `Baza` używa ponownie przygotowanych poleceń SQL (do 64 na połączenie), zamiast kompilować SQL przy każdym pliku.
- Zapis plików skanu jednym upsertem (SQLite ≥ 3.24, z rezerwą dla starszego `winsqlite3.dll`); szybsze podzapytania unieważniania i kandydatów do hashowania.
- Okno „Miejsce”: rozmiar plików aplikacji oraz zwinięcie dziennika, czyszczenie miniatur i pamięci hashy — zawsze po potwierdzeniu, nigdy indeksu ani plików użytkownika.

## 2026-12-04 — wyszukiwanie zaawansowane

- Nowe okno **Wyszukiwanie zaawansowane** (przycisk „Wyszukaj…” lub Ctrl+Shift+F; zakres domyślnie = bieżący folder). Zakres: wiele dysków i folderów, z podfolderami lub bez, opcjonalnie z folderami systemowymi.
- Warunki łączone „wszystkie (I)” albo „dowolny (LUB)”: nazwa i ścieżka (zawiera / nie zawiera / zaczyna się / kończy się / równa / wzorzec `* ?` / wyrażenie regularne), rozszerzenie, rodzaj (wielokrotny wybór, m.in. Folder, Zdjęcie, Film, Audio, Dokument, Tekst), rozmiar (większy / mniejszy / między, B–TB), daty utworzenia, modyfikacji i dostępu (między włącznie / po / przed / w ostatnich N dniach), atrybuty pliku oraz „w grupie potwierdzonych duplikatów”.
- Wyniki: sortowanie kliknięciem nagłówka (ponowne kliknięcie odwraca kierunek; nazwy sortowane naturalnie jak w Eksploratorze), dwuklik otwiera folder w Mapie Dysków albo plik w domyślnym programie, menu kontekstowe, eksport CSV, podsumowanie liczby i rozmiaru.
- Przeszukiwany jest system plików (nie indeks), bez przechodzenia przez linki/junction, z anulowaniem (Zatrzymaj / Esc) i limitem 200 000 wyników. Rozmiar folderu i informacja o duplikacie pochodzą z indeksu ostatniego skanu. Ostatnie warunki zapisują się w `wyglad.json`.
- Testy: `TestyWyszukiwania.cs`; zrzut `04-wyszukiwanie.png` w etapie `--zrzuty`.

## 2026-12-04 — miniatury w trybie duplikatów

- Widoki „Potwierdzone duplikaty” i „Potencjalnie odzyskiwane miejsce” oraz okno porównania lokalizacji mają kolumnę **Podgląd**: miniatura zdjęcia, kadr filmu (obsługa miniatur Windows) albo przebieg (waveform) pliku audio. Pozostałe typy i foldery pokazują ikonę.
- Wielkość miniatur 40–320 px: suwak „Miniatury” z przyciskami S/M/L oraz Ctrl + kółko myszy nad listą. Ustawienie jest wspólne dla głównego okna i okien porównania i zapisuje się w `wyglad.json` (`SkalaMiniaturDuplikatow`, domyślnie 96 px).
- Panel szczegółów grupy duplikatów pokazuje większy podgląd zawartości.
- Przebieg audio dekoduje Media Foundation (bez nowych zależności): pliki do 8 min w całości, dłuższe przez próbkowanie 180 punktów. Podglądy powstają tylko dla widocznych wierszy, w tle, z anulowaniem; pamięć RAM do 300 wpisów, unieważnianie po zmianie rozmiaru lub daty pliku. Pliki offline/w chmurze nie są pobierane dla podglądu.
- Testy: `TestyPodgladow.cs` (skala, cache, miniatura PNG, sztuczny WAV: cisza + ton, uszkodzone pliki).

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
