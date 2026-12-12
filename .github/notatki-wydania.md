## Mapa Dysków 1.3.1

**Pobierz** `MapaDyskow-1.3.1.zip` poniżej, rozpakuj i uruchom `MapaDyskow.exe` (Windows x64, .NET Framework 4.8).

### Nowości
- **1.3.1:** płytki kafelków i kolory kategorii w nowej palecie; zapisane niebieskie ustawienia domyślne są automatycznie przenoszone na bursztyn i turkus.
- **Nowy wygląd: bursztyn z ciemnym turkusem** — ciepłe tła w odcieniach palonej kawy, akcje w bursztynie, zaznaczenie i duplikaty w ciemnym turkusie; błędy w osobnym kolorze.
- **Szybszy skan** — SHA-256 liczony systemowo (CNG), ponowne użycie przygotowanych zapytań SQL, zapis jednym upsertem.
- **Stoper skanu** — czasy faz i prędkość hashowania w komunikacie po skanie oraz w `dane\pomiary-skanu.csv`.
- **Okno „Miejsce”** — ile zajmują pliki aplikacji; zwijanie dziennika bazy, czyszczenie miniatur i pamięci hashy (zawsze z potwierdzeniem).
- Dziennik bazy (`-wal`) zwijany po każdym skanie, limit 64 MB.
- **Wyszukiwanie zaawansowane** (Ctrl+Shift+F) i **podglądy multimediów** w trybie duplikatów.

### Dla rozwijających
- Testy sprzątają po sobie; `wyczysc-testy.ps1` usuwa zaległe próby po potwierdzeniu.

Pełna historia: [CHANGELOG.md](https://github.com/kapi1944/Mapa_Dysk-w/blob/main/CHANGELOG.md).
