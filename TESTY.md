# Testy lokalne

Uruchom z katalogu repo, w Windows PowerShell 5.1 lub PowerShell 7:

```powershell
.\TEST-LOCAL.ps1
```

Skrypt nie wymaga parametrów ani interaktywnego wyboru ścieżek. Wymaga Windows
x64, .NET Framework 4.8 i sesji pulpitu dla istniejących testów WPF.

Kolejność: Debug build → testy Debug → Release build → testy Release.
Każda konfiguracja przechodzi trzy etapy: `--testy` (logika, operacje plikowe
i WPF), `--test` (integralność sztucznego indeksu), `--zrzuty` (renderowanie
istniejących ekranów). Łącznie: 2 buildy i 6 etapów testowych.

Kompilacje trafiają do `build\testy\Debug` i `build\testy\Release`.
Każde uruchomienie testów tworzy osobny katalog
`build\testy\uruchomienie-<czas>-<identyfikator>` z raportem `wyniki.json`,
kopią aplikacji, bazą, sztucznymi plikami, diagnostyką i zrzutami ekranów.
Katalogi są ignorowane przez Git.

## Sprzątanie po testach

- **Zaliczona próba** jest usuwana od razu po zakończeniu runnera. Zostaje
  jedna linia w `build\testy\historia.csv` (UTC, rodzaj, wynik, czas, opis).
- **Nieudana próba** zostaje do analizy i dostaje znacznik `NIEUDANY.txt`.
  Zachowywane są 3 najnowsze nieudane próby danego rodzaju; starsze usuwa
  kolejne uruchomienie testów.
- `-ZachowajArtefakty` (w `TEST-LOCAL.ps1`, `src\testuj.ps1`,
  `src\smoke-test.ps1`, `launcher\testuj-launcher.ps1`) zostawia także
  zaliczoną próbę, np. żeby obejrzeć zrzuty ekranów.
- Reguły dotyczą tylko bezpośrednich podkatalogów `build\testy`
  (`uruchomienie-*`, `smoke-*`) i `build\testy-launchera\<guid>`; wspólne
  funkcje są w `src\sprzatanie-testow.ps1`. Katalogi bez znacznika, np.
  sprzed wprowadzenia tych reguł, nie są usuwane automatycznie.
- `.\wyczysc-testy.ps1` pokazuje zaległe katalogi prób (także stare `build\smoke-*`
  ze starszej wersji smoke testu) i ich rozmiar, a usuwa je dopiero po wpisaniu `T`.
  `-TylkoPokaz` tylko wypisuje listę.

Można przetestować już zbudowany Release bez parametrów:

```powershell
.\src\testuj.ps1
```

Domyślny katalog wejściowy to `build\testy\Release`, wyliczony z położenia
repo. Opcjonalny `-KatalogDocelowy` wskazuje inną kompilację. Runner sprawdza
hash EXE i zgodność źródeł, po czym kopiuje tylko EXE i konfigurację runtime
do nowej próby. Nie kopiuje istniejącego indeksu, ustawień ani cache.
Konfiguracja testowa pochodzi z `src\konfiguracja.json`. Wszystkie skany,
hashe, hardlinki, zmiany nazw i tworzenie folderów dotyczą sztucznych danych.

Zestaw obejmuje 16 raportowanych grup: skaner, SHA-256 i duplikaty,
hardlinki, anulowanie i rollback, cache miniaturek, agregację folderów,
ochronę źródeł, sortowanie, operacje plikowe, historię Back/Forward oraz WPF.
WPF sprawdza m.in. F5, rename, ikony i Szczegóły, Ctrl+scroll, zaznaczenie,
kolumny oraz wirtualizację 100000 modeli. Runner sprawdza też obecność
33 zrzutów PNG i 2 raportów tekstowych na konfigurację.

## Skaner: próbki i niedostępne foldery

`TestySkanera.cs` uruchamia się na końcu etapu `--testy`. Pliki 3,5 MB: kopia identyczna, plik różniący się poza próbką (trafia do pełnego SHA-256, ale nie do grupy), plik różniący się w próbce (nie jest hashowany w całości). Sprawdza liczniki próbek i hashowania, brak powtórnej pracy przy ponownym skanie oraz unieważnienie po zmianie pliku. Drugi test blokuje listowanie podfolderu regułą ACL (Deny) dla bieżącego użytkownika, sprawdza zdarzenie, zachowane rekordy i komunikat, a po zdjęciu reguły powrót do normy. Gdy środowisko nie pozwala zablokować listowania, ten test jest pomijany i odnotowany w wynikach.

### Trwała pamięć hashy

Próba na 210 sztucznych plikach zaczyna się bez `dane\hashe.sqlite`. Anuluje skan w połowie obliczania SHA-256, po sprawdzeniu zapisu partii z osobnego połączenia. Weryfikuje rollback indeksu, zapis ostatniej niepełnej partii oraz liczniki próbek i SHA-256 przy kolejnym skanie. Zmiana treści przy tym samym rozmiarze i przesunięciu czasu modyfikacji o 0,5 ms wymusza odczyt zmienionego pliku. Osobna próba z uszkodzonym `hashe.sqlite` sprawdza przeliczenie hashy, integralność indeksu i poprawną grupę duplikatów. Dotychczasowy test rollbacku pozostaje w zestawie.

### Bez plików roboczych

`BezPlikowRoboczych` przełącza aplikację w tryb zwykłego uruchomienia na pustej instalacji: skan do indeksu w pamięci (pełny wynik, grupa duplikatów, `quick_check`), ponowny skan bez liczenia skrótów, miniatura PNG w pamięci, odczyt podczas otwartej transakcji zapisu i drugi zapis czekający na zatwierdzenie. Na końcu katalog instalacji musi być pusty. Osobna próba usuwa pliki starszej wersji i zostawia `wyglad.json` oraz cudzy plik w `dane`. Smoke test sprawdza dodatkowo, że po starcie i zamknięciu okna nie ma katalogu `dane` ani innych plików niż program, konfiguracja i `wyglad.json`.

### Lekki skan

`LekkiSkan` porównuje `Skaner.WpisyFolderu` z `DirectoryInfo` (nazwy, atrybuty, rozmiary, daty, ukryty plik, polskie znaki, pusty i nieistniejący folder). Skan na osobnym wątku musi pracować z priorytetem BelowNormal i po zakończeniu przywrócić poprzedni. Próbki i SHA-256 pary kopii muszą dostać niski priorytet odczytu. Ogranicznik postępu przepuszcza pierwszy komunikat i dławi kolejne. Test nie mierzy faktycznego obciążenia procesora ani dysku; to wymaga oceny ręcznej na prawdziwym dysku.

## Podglądy w trybie duplikatów

`TestyPodgladow.cs` (etap `--testy`): ograniczenia skali, Ctrl+kółko, progi dekodowania, zapis skali w `wyglad.json` (także stary plik bez pola), zdarzenie zmiany skali. Miniatura sztucznego PNG: zamrożenie, cache RAM, unieważnienie po zmianie pliku, anulowanie, brak pliku i 320 uszkodzonych plików (limit cache). Przebieg audio: sztuczny WAV 2 s (sekunda ciszy, sekunda tonu 440 Hz) dekodowany przez Media Foundation musi dać ciszę w pierwszej i wysoką amplitudę w drugiej połowie; uszkodzony MP3 zwraca brak podglądu bez wyjątku. Kadr filmu zależy od kodeków i obsługi miniatur Windows, więc nie jest wymagany w teście.

## Wyszukiwanie zaawansowane

`TestyWyszukiwania.cs` (etap `--testy`) buduje własne drzewo plików z ustawionymi datami utworzenia/modyfikacji i atrybutem ukrytym. Sprawdza: zdjęcia > 1 KB, filmy utworzone 2024-03-01–2024-06-20, włączny koniec zakresu dat, frazę w nazwie i rodzaj „Folder lub Tekst”, tryb LUB z rozszerzeniami i wzorcem, atrybut, rozmiar „między” w MB, brak podfolderów, pomijanie i opcjonalne włączenie folderów systemowych, zakresy zagnieżdżone bez podwójnych wyników, komunikaty błędnych warunków, sortowanie (naturalne nazwy, rozmiar, data), anulowanie, limit, zapis warunków w `wyglad.json`, CSV oraz warunek duplikatu i rozmiar folderu z indeksu testowego. `--zrzuty` zapisuje `04-wyszukiwanie.png`.

## Eksplorator i Panel informacji

Audyt przed dokończeniem: odczyt folderu z systemu plików, F5 bez rekursji,
analityka SQLite, ON/OFF, X, separator, zapis szerokości i sekcji oraz
metadane Windows/EXIF były już zaimplementowane. Async/cache i synchronizacja
zaznaczenia wymagały dokończenia; brakowało testów panelu i danych spoza indeksu.

Normalny folder pokazuje bezpośrednie elementy systemu plików, z istniejącym
filtrem i stronicowaniem. F5 ponownie odczytuje bieżący folder, nie zmienia
historycznej bazy i nie uruchamia skanera ani hashowania. Rozmiary rekursywne,
tagi i duplikaty pozostają danymi analitycznymi z indeksu.

Panel działa w Szczegółach i Ikonach. Menu Wyświetl przełącza ON/OFF, X zamyka,
separator zmienia szerokość; szerokość i stan sekcji są zapisane w wyglad.json.
Przycisk Informacje o folderze pokazuje dane bieżącego folderu, a w katalogu
głównym dysku także pojemność, wolne/zajęte, system plików i etykietę.
Informacje o zawartości folderu są odczytywane bez rekursji; największe pliki
obejmują także elementy spoza indeksu.

Panel odczytuje droższe metadane tylko dla zaznaczonego pliku. Dwa zadania
mogą pracować równolegle. Zmiana zaznaczenia anuluje oczekiwanie i kolejkę;
spóźnione wyniki nie aktualizują panelu. Trwające wywołanie natywnego handlera
Windows może dokończyć się w tle. Cache uwzględnia ścieżkę, rozmiar i dokładną
datę modyfikacji. EXIF jest pobierany po zaznaczeniu, dokumenty używają lekkich
właściwości Windows, bez dodawania parserów Office. Dostępność FPS, bitrate,
kodeków, profili i tagów zależy od pliku i zainstalowanych handlerów Windows.

Testy używają własnych PNG/JPEG z EXIF, poprawnego AVI RGB24 i WAV PCM.
Sprawdzają F5 i pliki/foldery spoza indeksu, brak skanu i zmian bazy,
Szczegóły/Ikony, prawdziwe zdarzenia GridSplitter, pamięć szerokości/sekcji,
multi-select, metadane zdjęcia/filmu/audio, cache i jego unieważnianie,
anulowanie oraz brak dodatkowego hashowania. Zrzuty panelu mają numery 30–35.

Ręcznej oceny wymagają wygląd i czytelność zrzutów, układ przy różnych DPI,
płynność przewijania i skalowania na GPU oraz odczucia przy użyciu fizycznej
myszy i klawiatury. Sztuczne pliki multimedialne nie potwierdzają obsługi
wszystkich kodeków ani podglądów rzeczywistych filmów.

## Launcher i smoke test

`launcher\testuj-launcher.ps1` buduje launcher i wykonuje 7 scenariuszy na
kopii źródeł w `build\testy-launchera`: brak zmian/zero builda, poprawną
publikację, błąd kompilacji bez zmian Release, ustawienia, ochronę działającego
EXE, odzyskiwanie transakcji oraz GUI okna błędu. Szczegóły: [LAUNCHER.md](LAUNCHER.md).

`src\smoke-test.ps1` sprawdza świeży build, puste katalogi i indeks, otwarcie
okna, ponowny start, pierwszy skan sztucznego folderu i zachowanie danych po
rebuildzie. Wynik zapisuje w `build\testy\smoke-<id>\wynik.json`.

Testy GUI najlepiej uruchamiać kolejno w tej samej sesji pulpitu. Podczas audytu
2026-10-02 smoke uruchomiony równolegle z testami launchera raz przekroczył
5 sekund na zamknięcie własnego okna. Ponowne samodzielne uruchomienie przeszło;
przyczyna timeoutu nie została potwierdzona. Jeśli błąd wróci, zachowaj katalog
próby i sprawdź zamykanie okna ręcznie. Nie traktuj wymuszonego zakończenia jako
poprawnego zamknięcia aplikacji.
