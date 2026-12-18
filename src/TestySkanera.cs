using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Threading;

namespace MapaDyskow {
// Testy próbek, niedostępnych folderów i pamięci hashy na sztucznych danych w katalogu próby.
public static class TestySkanera {
    static void Wymagaj(bool warunek,string opis){if(!warunek)throw new InvalidOperationException("TEST: "+opis);}
    static long Liczba(Baza baza,string sql,params object[] argumenty){return Convert.ToInt64(baza.Wartosc(sql,argumenty));}
    public static void Uruchom(string katalog,List<string> wyniki){
        // Dotychczasowe próby sprawdzają pełną ścieżkę SHA-256 także na małych plikach, więc przejmowanie skrótu z próbki jest w nich wyłączone.
        Skaner.SkrotZProbki=false;
        try{
            Probki(katalog,wyniki);
            NiedostepnyFolder(katalog,wyniki);
            PamiecPoAnulowaniu(katalog,wyniki);
            UszkodzonaPamiec(katalog,wyniki);
            DziennikIPomiar(katalog,wyniki);
            SzybszySha(katalog,wyniki);
            PamiecPolecen(katalog,wyniki);
            UpsertIRezerwa(katalog,wyniki);
            MiejsceIPorzadki(katalog,wyniki);
            AnulowanieZablokowanegoOdczytu(wyniki);
            BezPlikowRoboczych(katalog,wyniki);
            LekkiSkan(katalog,wyniki);
        }finally{Skaner.SkrotZProbki=true;}
        ZdarzeniaDlugieSciezkiTypy(katalog,wyniki);
        SkrotZProbkiMalePliki(katalog,wyniki);
    }
    // Mały plik: SHA-256 pochodzi z próbki bez drugiego odczytu, zmieniony plik dostaje nowy skrót, duplikaty są wykrywane tak samo.
    static void SkrotZProbkiMalePliki(string katalog,List<string> wyniki){
        WProbiePamieci(katalog,"skrot-z-probki",(zrodla,sciezkaPamieci)=>{
            byte[] tresc=new byte[5000];new Random(21).NextBytes(tresc);
            string a=Path.Combine(zrodla,"a.bin"),b=Path.Combine(zrodla,"b.bin");File.WriteAllBytes(a,tresc);File.WriteAllBytes(b,tresc);
            long hashePrzed=Skaner.LiczbaHashowan,probkiPrzed=Skaner.LiczbaProbek;
            Skaner.Skanuj(zrodla,true,CancellationToken.None,s=>{});
            Wymagaj(Skaner.LiczbaProbek-probkiPrzed==2&&Skaner.LiczbaHashowan-hashePrzed==0,"Małe pliki nie są czytane drugi raz do SHA-256");
            string oczekiwany=BitConverter.ToString(SHA256.Create().ComputeHash(tresc)).Replace("-","").ToLowerInvariant();
            using(var indeks=new Baza(Program.Indeks,false)){
                Wymagaj((string)indeks.Wartosc("SELECT sha256 FROM pliki WHERE sciezka=?",a)==oczekiwany,"SHA-256 z próbki równa się pełnemu SHA-256 pliku");
                Wymagaj(Liczba(indeks,"SELECT count(*) FROM grupy_duplikatow WHERE lokalizacje=2")==1&&Liczba(indeks,"SELECT count(*) FROM pliki WHERE sciezka IN(?,?) AND urzadzenie<>'0' AND tozsamosc<>'0'",a,b)==2,"Grupa duplikatów i tożsamości plików");
            }
            tresc[10]^=1;File.WriteAllBytes(b,tresc);File.SetLastWriteTimeUtc(b,File.GetLastWriteTimeUtc(b).AddSeconds(3));
            Skaner.Skanuj(zrodla,true,CancellationToken.None,s=>{});
            using(var indeks=new Baza(Program.Indeks,false))Wymagaj(Liczba(indeks,"SELECT count(*) FROM grupy_duplikatow")==0&&(string)indeks.Wartosc("SELECT sha256 FROM pliki WHERE sciezka=?",b)!=oczekiwany,"Zmieniony plik dostaje nowy skrót i wychodzi z grupy");
        });
        wyniki.Add("Małe pliki: SHA-256 z próbki bez drugiego odczytu, duplikaty i unieważnienie po zmianie: OK");
    }
    // Poprawki: stare zdarzenia pominięć znikają, długie ścieżki bez \\?\, jedna klasyfikacja typów w skanie i po F5.
    static void ZdarzeniaDlugieSciezkiTypy(string katalog,List<string> wyniki){
        WProbiePamieci(katalog,"zdarzenia-dlugie",(zrodla,sciezkaPamieci)=>{
            // 1. Zdarzenie pominięcia nie przeżywa skanu, w którym już go nie ma, i nie zostaje zdublowane.
            string pomijany=Path.Combine(zrodla,"pomijany");Directory.CreateDirectory(pomijany);File.WriteAllBytes(Path.Combine(zrodla,"zwykly.bin"),new byte[3]);
            using(var baza=new Baza(Program.Indeks,true)){baza.Wykonaj("INSERT INTO zdarzenia VALUES(?,?,?)",pomijany,"pominiety_link_lub_chmura","stare");baza.Wykonaj("INSERT INTO zdarzenia VALUES(?,?,?)",Path.Combine(pomijany,"x.bin"),"blad_hash","stare");}
            Skaner.Skanuj(zrodla,true,CancellationToken.None,s=>{});Skaner.Skanuj(zrodla,true,CancellationToken.None,s=>{});
            using(var baza=new Baza(Program.Indeks,false))Wymagaj(Liczba(baza,"SELECT count(*) FROM zdarzenia WHERE rodzaj IN('pominiety_link_lub_chmura','blad_hash','niskopriorytetowy_pominiety','blad_odczytu_folderu')")==0,"Nieaktualne zdarzenia pominięć znikają po skanie zakresu");
            // 2. Ścieżka od 248 znaków: wpisy bez przedrostka \\?\ i hashowalne.
            string dlugi=zrodla;int numer=0;while(dlugi.Length<260){dlugi=Path.Combine(dlugi,"folder-o-dlugiej-nazwie-"+(numer++));}
            Directory.CreateDirectory(dlugi);byte[] tresc=new byte[2048];new Random(5).NextBytes(tresc);
            File.WriteAllBytes(Path.Combine(dlugi,"a.bin"),tresc);File.WriteAllBytes(Path.Combine(zrodla,"b.bin"),tresc);
            var wpisy=Skaner.WpisyFolderu(dlugi);
            Wymagaj(wpisy.Count==1&&!wpisy[0].Sciezka.StartsWith(@"\\?\")&&wpisy[0].Sciezka==Path.Combine(dlugi,"a.bin"),"Długa ścieżka nie dostaje przedrostka \\\\?\\");
            string komunikat=Skaner.Skanuj(zrodla,true,CancellationToken.None,s=>{});
            using(var baza=new Baza(Program.Indeks,false)){
                Wymagaj(Liczba(baza,"SELECT count(*) FROM pliki WHERE sciezka LIKE '\\\\?\\%' ESCAPE '^'")==0&&Liczba(baza,"SELECT count(*) FROM pliki WHERE sciezka=?",Path.Combine(dlugi,"a.bin"))==1,"Indeks nie zawiera ścieżek z przedrostkiem");
                Wymagaj(Liczba(baza,"SELECT count(*) FROM grupy_duplikatow WHERE lokalizacje=2")==1&&Liczba(baza,"SELECT count(*) FROM zdarzenia WHERE rodzaj='blad_hash'")==0,"Plik w długiej ścieżce trafia do grupy duplikatów: "+komunikat);
            }
            // 3. F5 klasyfikuje jak skan.
            string[] nazwy={"a.mp3","b.insv","c.md","d.arw","e.tgz","f.txt","g.xyz"};
            foreach(string nazwa in nazwy)File.WriteAllBytes(Path.Combine(zrodla,"typy-"+nazwa),new byte[1]);
            OperacjePlikowe.OdswiezFolder(zrodla);
            using(var baza=new Baza(Program.Indeks,false))foreach(string nazwa in nazwy)
                Wymagaj((string)baza.Wartosc("SELECT typ FROM pliki WHERE sciezka=?",Path.Combine(zrodla,"typy-"+nazwa))==Skaner.NazwaTypu(nazwa),"Typ po F5 zgodny ze skanem: "+nazwa);
            // 4/7. Zakres folderu: wielkość liter nie ma znaczenia, % i _ w nazwach nie są wieloznacznikami, zapytanie używa indeksu.
            string zPodkresleniem=Path.Combine(zrodla,"dane_a%"),obcy=Path.Combine(zrodla,"daneXa%");Directory.CreateDirectory(zPodkresleniem);Directory.CreateDirectory(obcy);
            File.WriteAllBytes(Path.Combine(zPodkresleniem,"w.bin"),new byte[7]);File.WriteAllBytes(Path.Combine(obcy,"n.bin"),new byte[9]);
            Skaner.Skanuj(zrodla,false,CancellationToken.None,s=>{});
            const string zakres="SELECT count(*) FROM pliki WHERE sciezka>? COLLATE NOCASE AND sciezka<? COLLATE NOCASE";
            using(var baza=new Baza(Program.Indeks,false)){
                string wielkie=Path.Combine(zrodla,"DANE_A%"); // NOCASE w SQLite zna wielkość liter tylko dla ASCII, jak dotychczasowe COLLATE NOCASE
                Wymagaj(Liczba(baza,zakres,Program.ZakresOd(wielkie),Program.ZakresDo(wielkie))==1,"Zakres folderu ignoruje wielkość liter i znaki % oraz _ w nazwie");
                string plan=String.Join(" ",baza.Zapytaj("EXPLAIN QUERY PLAN "+zakres,Program.ZakresOd(zPodkresleniem),Program.ZakresDo(zPodkresleniem)).Select(r=>Convert.ToString(r[3])));
                Wymagaj(plan.Contains("SEARCH"),"Zakres folderu używa indeksu: "+plan);
            }
            string szukany="%_^";Wymagaj(Program.Zawiera(szukany)=="%^%^_^^%","Filtr tekstowy escapuje % _ ^");
        });
        wyniki.Add("Skaner: zdarzenia pominięć czyszczone, długie ścieżki bez \\\\?\\, wspólna klasyfikacja typów po F5: OK");
    }
    // Wariant „bez plików roboczych”: indeks i pamięć skrótów w RAM, miniatury bez zapisu, katalog aplikacji pozostaje pusty.
    static void BezPlikowRoboczych(string katalog,List<string> wyniki){
        string poprzedniKatalog=Program.Katalog,poprzedniIndeks=Program.Indeks,poprzedniPlik=Program.PlikIndeksu;bool poprzedniTryb=Program.BezPlikowRoboczych;
        string instalacja=Path.Combine(katalog,"bez-plikow"),zrodla=Path.Combine(katalog,"bez-plikow-zrodla"),indeks=Baza.BazaWPamieci("test-bez-plikow-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(instalacja);Directory.CreateDirectory(Path.Combine(zrodla,"podfolder"));
        byte[] tresc=new byte[4096];new Random(5).NextBytes(tresc);
        File.WriteAllBytes(Path.Combine(zrodla,"a.bin"),tresc);File.WriteAllBytes(Path.Combine(zrodla,"podfolder","b.bin"),tresc);
        string zdjecie=Path.Combine(zrodla,"zdjecie.png");
        var obraz=System.Windows.Media.Imaging.BitmapSource.Create(40,30,96,96,System.Windows.Media.PixelFormats.Bgra32,null,Enumerable.Repeat((byte)90,40*30*4).ToArray(),40*4);
        var koder=new System.Windows.Media.Imaging.PngBitmapEncoder();koder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(obraz));using(var cel=new FileStream(zdjecie,FileMode.CreateNew))koder.Save(cel);
        try{
            PamiecHashy.ZwolnijPamiec();
            Program.Katalog=instalacja+Path.DirectorySeparatorChar;Program.BezPlikowRoboczych=true;Program.Indeks=indeks;Program.PlikIndeksu=Path.Combine(instalacja,"dane","indeks.sqlite");
            Baza.UtworzPustyIndeks(indeks);
            Skaner.Skanuj(zrodla,true,CancellationToken.None,s=>{});
            using(var baza=new Baza(indeks,false)){
                Wymagaj(Liczba(baza,"SELECT count(*) FROM pliki")==3&&Liczba(baza,"SELECT lokalizacje FROM grupy_duplikatow")==2,"Skan w pamięci daje pełny indeks i grupę duplikatów");
                Wymagaj((string)baza.Wartosc("PRAGMA quick_check")=="ok","Indeks w pamięci jest spójny");
            }
            long hashePrzed=Skaner.LiczbaHashowan,probkiPrzed=Skaner.LiczbaProbek;
            Skaner.Skanuj(zrodla,true,CancellationToken.None,s=>{});
            Wymagaj(Skaner.LiczbaHashowan==hashePrzed&&Skaner.LiczbaProbek==probkiPrzed,"Ponowny skan w tej samej sesji nie czyta plików od nowa");
            var wierszZdjecia=new Wiersz {Rodzaj="plik",Sciezka=zdjecie,Rozmiar=new FileInfo(zdjecie).Length,Zmiana=(File.GetLastWriteTimeUtc(zdjecie)-Program.Epoka).TotalSeconds};
            // Poza kontekstem okna WPF: czekanie wprost na zadanie z tym kontekstem zakleszczyłoby wątek testu.
            var meta=System.Threading.Tasks.Task.Run(()=>Kafelki.Metadane(wierszZdjecia,CancellationToken.None)).GetAwaiter().GetResult();
            Wymagaj(meta.Miniatura!=null&&meta.Szerokosc==40,"Miniatura powstaje w pamięci");
            // Zapis trzyma blokadę wspólnej bazy: odczyt nie czeka, drugi zapis czeka na zatwierdzenie zamiast zgłaszać błąd.
            using(var zapis=new Baza(indeks,true)){
                zapis.Wykonaj("BEGIN IMMEDIATE");zapis.Wykonaj("INSERT INTO zdarzenia VALUES('x','test','w toku')");
                using(var odczyt=new Baza(indeks,false))Wymagaj(Liczba(odczyt,"SELECT count(*) FROM pliki")==3,"Odczyt okna działa podczas zapisu skanu");
                Exception bladDrugiego=null;long czekal=0;
                var drugi=new Thread(()=>{var zegar=System.Diagnostics.Stopwatch.StartNew();try{using(var inny=new Baza(indeks,true))inny.Wykonaj("INSERT INTO zdarzenia VALUES('y','test','drugi')");}catch(Exception e){bladDrugiego=e;}czekal=zegar.ElapsedMilliseconds;});
                drugi.Start();Thread.Sleep(300);zapis.Wykonaj("COMMIT");drugi.Join();
                Wymagaj(bladDrugiego==null&&czekal>=200,"Drugi zapis czeka na zwolnienie blokady: "+(bladDrugiego==null?czekal+" ms":bladDrugiego.Message));
            }
            Wymagaj(!Directory.EnumerateFileSystemEntries(instalacja).Any(),"Skan, skróty i miniatury nie zapisują niczego w katalogu aplikacji");
            var pozycje=MiejsceAplikacji.Policz(Program.Katalog,indeks,Program.PlikIndeksu).ToDictionary(p=>p.Klucz);
            Wymagaj(pozycje["pamiec"].Bajty>0&&pozycje["indeks"].Bajty==0,"Okno Miejsce pokazuje wyniki w RAM i brak indeksu na dysku");
        }finally{
            Program.Katalog=poprzedniKatalog;Program.Indeks=poprzedniIndeks;Program.PlikIndeksu=poprzedniPlik;Program.BezPlikowRoboczych=poprzedniTryb;
            Baza.Zwolnij(indeks);PamiecHashy.ZwolnijPamiec();
        }
        // Pozostałości starszej wersji: usuwane są tylko jej pliki pomocnicze; cudzy plik w dane i ustawienia zostają.
        string stara=Path.Combine(katalog,"stara-wersja"),dane=Path.Combine(stara,"dane");Directory.CreateDirectory(Path.Combine(dane,"miniatury"));
        foreach(string nazwa in new[]{"indeks.sqlite","indeks.sqlite-wal","hashe.sqlite","pomiary-skanu.csv"})File.WriteAllBytes(Path.Combine(dane,nazwa),new byte[100]);
        File.WriteAllBytes(Path.Combine(dane,"miniatury",new string('A',64)+".png"),new byte[100]);File.WriteAllText(Path.Combine(dane,"moje.txt"),"nie ruszać");File.WriteAllText(Path.Combine(stara,"wyglad.json"),"{}");
        var usuniete=MiejsceAplikacji.UsunPozostalosci(stara,Path.Combine(dane,"indeks.sqlite"));
        Wymagaj(usuniete.Pliki==5&&usuniete.Bajty==500,"Usunięto 5 plików pomocniczych starszej wersji: "+usuniete.Pliki);
        Wymagaj(File.Exists(Path.Combine(dane,"moje.txt"))&&File.Exists(Path.Combine(stara,"wyglad.json"))&&!Directory.Exists(Path.Combine(dane,"miniatury")),"Cudzy plik i ustawienia zostają, pusty katalog miniatur znika");
        wyniki.Add("Bez plików roboczych: indeks i skróty w RAM, miniatura w pamięci, odczyt i zapis przy blokadzie, pusty katalog aplikacji, usuwanie pozostałości: OK");
    }
    // Odczyt z potoku bez danych blokuje wątek w Windows tak jak plik trzymany przez inny program.
    // Anulowanie musi przerwać to wywołanie, a nie czekać, aż system sam je zwolni.
    static void AnulowanieZablokowanegoOdczytu(List<string> wyniki){
        using(var serwer=new System.IO.Pipes.AnonymousPipeServerStream(System.IO.Pipes.PipeDirection.Out))
        using(var klient=new System.IO.Pipes.AnonymousPipeClientStream(System.IO.Pipes.PipeDirection.In,serwer.ClientSafePipeHandle)){
            var anuluj=new CancellationTokenSource();Exception wynik=null;var wystartowal=new ManualResetEventSlim();
            var watek=new Thread(()=>{try{using(new Skaner.PrzerwanieIo(anuluj.Token)){wystartowal.Set();Skaner.PrzerwanieIo.Pliki(true);klient.Read(new byte[1],0,1);}}catch(Exception blad){wynik=blad;}}){IsBackground=true};
            watek.Start();Wymagaj(wystartowal.Wait(5000),"Wątek testowy wystartował");Thread.Sleep(300);
            Wymagaj(watek.IsAlive,"Odczyt z pustego potoku blokuje wątek przed anulowaniem");
            anuluj.Cancel();
            Wymagaj(watek.Join(5000),"Anulowanie przerywa zablokowany odczyt w ciągu 5 s");
            Wymagaj(wynik is IOException||wynik is OperationCanceledException,"Przerwany odczyt kończy się wyjątkiem, nie danymi: "+(wynik==null?"brak":wynik.GetType().Name));
            using(new Skaner.PrzerwanieIo(CancellationToken.None)){}
        }
        wyniki.Add("Anulowanie przerywa odczyt zablokowany w Windows");
    }
    // Odczyt folderu przez FindFirstFileEx daje to samo co DirectoryInfo; skan obniża priorytet wątku i odczytu, a postęp w oknie jest dławiony.
    static void LekkiSkan(string katalog,List<string> wyniki){
        WProbiePamieci(katalog,"lekki-skan",(zrodla,sciezkaPamieci)=>{
            Directory.CreateDirectory(Path.Combine(zrodla,"podfolder zażółć"));Directory.CreateDirectory(Path.Combine(zrodla,"pusty"));
            byte[] tresc=new byte[4096];new Random(11).NextBytes(tresc);
            File.WriteAllBytes(Path.Combine(zrodla,"kopia-1.bin"),tresc);File.WriteAllBytes(Path.Combine(zrodla,"podfolder zażółć","kopia-2.bin"),tresc);
            File.WriteAllBytes(Path.Combine(zrodla,"bez rozszerzenia"),new byte[5]);
            string ukryty=Path.Combine(zrodla,"ukryty.txt");File.WriteAllBytes(ukryty,new byte[17]);File.SetAttributes(ukryty,FileAttributes.Hidden);
            var oczekiwane=new DirectoryInfo(zrodla).GetFileSystemInfos().ToDictionary(w=>w.FullName,StringComparer.OrdinalIgnoreCase);
            var wpisy=Skaner.WpisyFolderu(zrodla);
            Wymagaj(wpisy.Count==oczekiwane.Count&&wpisy.All(w=>oczekiwane.ContainsKey(w.Sciezka)),"FindFirstFileEx zwraca te same elementy co DirectoryInfo");
            foreach(var w in wpisy){var o=oczekiwane[w.Sciezka];
                Wymagaj(w.Nazwa==o.Name&&w.Atrybuty==(int)o.Attributes&&w.ZapisUtc==o.LastWriteTimeUtc&&w.JestFolderem==(o is DirectoryInfo),"Nazwa, atrybuty, data i rodzaj zgodne: "+w.Nazwa);
                if(o is FileInfo)Wymagaj(w.Rozmiar==((FileInfo)o).Length,"Rozmiar zgodny: "+w.Nazwa);}
            Wymagaj(Skaner.WpisyFolderu(Path.Combine(zrodla,"pusty")).Count==0,"Pusty folder nie ma elementów");
            bool brak=false;try{Skaner.WpisyFolderu(Path.Combine(zrodla,"nie-ma-takiego"));}catch(IOException){brak=true;}
            Wymagaj(brak,"Nieistniejący folder zgłasza błąd odczytu");
            ThreadPriority wTrakcie=ThreadPriority.Highest,przed=ThreadPriority.Normal,po=ThreadPriority.Highest;long niskie=Skaner.LiczbaNiskichOdczytow;Exception blad=null;
            var watek=new Thread(()=>{try{Thread.CurrentThread.Priority=ThreadPriority.Normal;przed=Thread.CurrentThread.Priority;
                Skaner.Skanuj(zrodla,true,CancellationToken.None,komunikat=>{wTrakcie=Thread.CurrentThread.Priority;});po=Thread.CurrentThread.Priority;}catch(Exception e){blad=e;}});
            watek.Start();watek.Join();if(blad!=null)throw blad;
            Wymagaj(wTrakcie==ThreadPriority.BelowNormal,"Skan pracuje z obniżonym priorytetem wątku");
            Wymagaj(po==przed,"Po skanie wątek wraca do poprzedniego priorytetu");
            Wymagaj(Skaner.LiczbaNiskichOdczytow-niskie>=4,"Próbki i SHA-256 czytają pliki z niskim priorytetem wejścia/wyjścia");
            using(var indeks=new Baza(Program.Indeks,false)){
                Wymagaj(Liczba(indeks,"SELECT count(*) FROM pliki")==4&&Liczba(indeks,"SELECT lokalizacje FROM grupy_duplikatow")==2,"Lekki skan daje pełny indeks i grupę duplikatów");
                Wymagaj(Liczba(indeks,"SELECT rozmiar FROM pliki WHERE sciezka=?",ukryty)==17&&Liczba(indeks,"SELECT count(*) FROM pliki WHERE sciezka=? AND typ='inne'",Path.Combine(zrodla,"bez rozszerzenia"))==1,"Ukryty plik i plik bez rozszerzenia trafiają do indeksu");
            }
            int pokazane=0;var ogranicznik=Program.OgranicznikPostepu(t=>pokazane++,10000);
            for(int i=0;i<5000;i++)ogranicznik("plik "+i);
            Wymagaj(pokazane==1,"Postęp skanu w oknie jest dławiony (pierwszy komunikat od razu, kolejne najwyżej co odstęp)");
        });
        wyniki.Add("Lekki skan: odczyt folderu FindFirstFileEx zgodny z DirectoryInfo, niski priorytet wątku i odczytu, dławiony postęp: OK");
    }
    static void Probki(string katalog,List<string> wyniki){
        string zakres=Path.Combine(katalog,"zakres-probek");Directory.CreateDirectory(zakres);
        const int rozmiar=3670016; // 3,5 MB: próbka obejmuje bloki 0–1 MB, 1,25–2,25 MB i 2,5–3,5 MB
        byte[] tresc=new byte[rozmiar];new Random(7).NextBytes(tresc);
        byte[] poza=(byte[])tresc.Clone();poza[1200000]^=0xFF;   // zmiana poza próbką
        byte[] wProbce=(byte[])tresc.Clone();wProbce[0]^=0xFF;   // zmiana w próbce
        string a=Path.Combine(zakres,"a-oryginal.bin"),b=Path.Combine(zakres,"b-kopia.bin"),c=Path.Combine(zakres,"c-roznica-poza-probka.bin"),d=Path.Combine(zakres,"d-roznica-w-probce.bin");
        File.WriteAllBytes(a,tresc);File.WriteAllBytes(b,tresc);File.WriteAllBytes(c,poza);File.WriteAllBytes(d,wProbce);
        long hashePrzed=Skaner.LiczbaHashowan,probkiPrzed=Skaner.LiczbaProbek;
        Skaner.Skanuj(zakres,true,CancellationToken.None,s=>{});
        using(var baza=new Baza(Program.Indeks,false)){
            var grupa=baza.Zapytaj("SELECT lokalizacje FROM grupy_duplikatow WHERE rozmiar=?",(long)rozmiar);
            Wymagaj(grupa.Count==1&&Convert.ToInt64(grupa[0][0])==2,"Do grupy trafiają tylko pliki o identycznej treści, także gdy różnica leży poza próbką");
            Wymagaj(Liczba(baza,"SELECT count(*) FROM pliki WHERE folder=? AND probka IS NOT NULL",zakres)==4,"Każdy kandydat ma próbkę");
            Wymagaj(baza.Wartosc("SELECT sha256 FROM pliki WHERE sciezka=?",d)==null,"Plik z inną próbką nie jest hashowany w całości");
        }
        Wymagaj(Skaner.LiczbaProbek-probkiPrzed==4,"Próbka dla każdego z czterech kandydatów");
        Wymagaj(Skaner.LiczbaHashowan-hashePrzed==3,"Pełny SHA-256 tylko dla trzech plików o zgodnej próbce");
        hashePrzed=Skaner.LiczbaHashowan;probkiPrzed=Skaner.LiczbaProbek;
        Skaner.Skanuj(zakres,true,CancellationToken.None,s=>{});
        Wymagaj(Skaner.LiczbaProbek==probkiPrzed&&Skaner.LiczbaHashowan==hashePrzed,"Ponowny skan bez zmian nie powtarza próbek ani hashowania");
        File.WriteAllBytes(d,tresc);File.SetLastWriteTimeUtc(d,File.GetLastWriteTimeUtc(d).AddSeconds(5));
        Skaner.Skanuj(zakres,true,CancellationToken.None,s=>{});
        using(var baza=new Baza(Program.Indeks,false)){
            var grupa=baza.Zapytaj("SELECT lokalizacje FROM grupy_duplikatow WHERE rozmiar=?",(long)rozmiar);
            Wymagaj(grupa.Count==1&&Convert.ToInt64(grupa[0][0])==3,"Zmieniony plik zyskuje nową próbkę i dołącza do grupy");
        }
        Wymagaj(Skaner.LiczbaProbek-probkiPrzed==1&&Skaner.LiczbaHashowan-hashePrzed==1,"Po zmianie przeliczany jest tylko zmieniony plik");
        wyniki.Add("Szybka próbka: różnica poza próbką, unieważnianie i brak powtórnej pracy: OK");
    }
    static void NiedostepnyFolder(string katalog,List<string> wyniki){
        string zakres=Path.Combine(katalog,"zakres-blokady"),zablokowany=Path.Combine(zakres,"zablokowany"),dostepny=Path.Combine(zakres,"dostepny");
        Directory.CreateDirectory(zablokowany);Directory.CreateDirectory(dostepny);
        string ukryty=Path.Combine(zablokowany,"ukryty.txt"),widoczny=Path.Combine(dostepny,"widoczny.txt");
        File.WriteAllBytes(ukryty,new byte[]{1,2,3});File.WriteAllBytes(widoczny,new byte[]{4,5});
        Skaner.Skanuj(zakres,true,CancellationToken.None,s=>{});
        var informacje=new DirectoryInfo(zablokowany);var zabezpieczenia=informacje.GetAccessControl();
        var regula=new FileSystemAccessRule(WindowsIdentity.GetCurrent().User,FileSystemRights.ListDirectory,AccessControlType.Deny);
        string komunikat=null;bool zablokowano=false;
        try{
            zabezpieczenia.AddAccessRule(regula);informacje.SetAccessControl(zabezpieczenia);
            try{Directory.GetFileSystemEntries(zablokowany);}catch(UnauthorizedAccessException){zablokowano=true;}
            if(zablokowano)komunikat=Skaner.Skanuj(zakres,true,CancellationToken.None,s=>{});
        }finally{zabezpieczenia.RemoveAccessRule(regula);informacje.SetAccessControl(zabezpieczenia);}
        if(!zablokowano){wyniki.Add("Niedostępny folder: pominięto, środowisko nie pozwala zablokować listowania");return;}
        using(var baza=new Baza(Program.Indeks,false)){
            Wymagaj(Liczba(baza,"SELECT count(*) FROM zdarzenia WHERE rodzaj='blad_odczytu_folderu' AND sciezka=?",zablokowany)==1,"Zdarzenie o niedostępnym folderze");
            Wymagaj(Liczba(baza,"SELECT count(*) FROM pliki WHERE sciezka=?",ukryty)==1,"Rekord pliku z niedostępnego folderu został zachowany");
            Wymagaj(Liczba(baza,"SELECT count(*) FROM pliki WHERE sciezka=?",widoczny)==1,"Pozostałe foldery są skanowane mimo błędu");
        }
        Wymagaj(komunikat.Contains("1 niedostępnych folderów"),"Komunikat podaje liczbę niedostępnych folderów");
        File.Delete(ukryty);
        Skaner.Skanuj(zakres,true,CancellationToken.None,s=>{});
        using(var baza=new Baza(Program.Indeks,false)){
            Wymagaj(Liczba(baza,"SELECT count(*) FROM zdarzenia WHERE rodzaj='blad_odczytu_folderu' AND sciezka=?",zablokowany)==0,"Po odzyskaniu dostępu stare zdarzenie błędu znika");
            Wymagaj(Liczba(baza,"SELECT count(*) FROM pliki WHERE sciezka=?",ukryty)==0,"Po odzyskaniu dostępu usunięty plik znika z indeksu");
        }
        wyniki.Add("Niedostępny folder: zdarzenie, zachowane rekordy i powrót po odblokowaniu: OK");
    }
    static void WProbiePamieci(string katalog,string nazwa,Action<string,string> proba){
        string poprzedniKatalog=Program.Katalog,poprzedniIndeks=Program.Indeks;
        string instalacja=Path.Combine(katalog,nazwa);
        string zrodla=Path.Combine(katalog,nazwa+"-zrodla");
        Directory.CreateDirectory(zrodla);
        try{
            Program.Katalog=instalacja+Path.DirectorySeparatorChar;
            Program.Indeks=Path.Combine(instalacja,"dane","indeks.sqlite");
            Baza.UtworzPustyIndeks(Program.Indeks);
            proba(zrodla,Path.Combine(instalacja,"dane","hashe.sqlite"));
        }finally{Program.Katalog=poprzedniKatalog;Program.Indeks=poprzedniIndeks;}
    }
    static void PamiecPoAnulowaniu(string katalog,List<string> wyniki){
        WProbiePamieci(katalog,"pamiec-po-anulowaniu",(zrodla,sciezkaPamieci)=>{
            const int liczbaPlikow=210;
            byte[] tresc=new byte[37];
            for(int numer=0;numer<liczbaPlikow;numer++)File.WriteAllBytes(Path.Combine(zrodla,numer.ToString("000")+".bin"),tresc);
            Wymagaj(!File.Exists(sciezkaPamieci),"Świeża instalacja rozpoczyna bez bazy hashy");
            long hashePrzed=Skaner.LiczbaHashowan,probkiPrzed=Skaner.LiczbaProbek;
            bool anulowano=false;
            using(var anulowanie=new CancellationTokenSource()){
                try{
                    Skaner.Skanuj(zrodla,true,anulowanie.Token,komunikat=>{
                        if(Skaner.LiczbaHashowan-hashePrzed!=liczbaPlikow/2)return;
                        using(var pamiec=new Baza(sciezkaPamieci,false))
                            Wymagaj(Liczba(pamiec,"SELECT count(*) FROM hashe WHERE sha256 IS NOT NULL")>0,"Partia SHA-256 została zatwierdzona w trakcie skanu");
                        anulowanie.Cancel();
                    });
                }catch(OperationCanceledException){anulowano=true;}
            }
            Wymagaj(anulowano&&Skaner.LiczbaProbek-probkiPrzed==liczbaPlikow&&Skaner.LiczbaHashowan-hashePrzed==liczbaPlikow/2,"Brak cache oznacza obliczenia od zera i anulowanie w połowie SHA-256");
            using(var indeks=new Baza(Program.Indeks,false)){
                Wymagaj(Liczba(indeks,"SELECT count(*) FROM pliki")==0&&Liczba(indeks,"SELECT count(*) FROM widok_folderow")==0,"Anulowanie wycofuje indeks po zapisaniu partii hashy");
            }
            string zmieniony;
            using(var pamiec=new Baza(sciezkaPamieci,false)){
                Wymagaj(Liczba(pamiec,"SELECT count(*) FROM hashe WHERE probka IS NOT NULL")==liczbaPlikow,"Wszystkie gotowe próbki przetrwały anulowanie");
                Wymagaj(Liczba(pamiec,"SELECT count(*) FROM hashe WHERE sha256 IS NOT NULL")==liczbaPlikow/2,"Anulowanie zapisało też niepełną partię SHA-256");
                zmieniony=(string)pamiec.Wartosc("SELECT sciezka FROM hashe WHERE sha256 IS NOT NULL ORDER BY sciezka LIMIT 1");
            }
            var data=File.GetLastWriteTimeUtc(zmieniony);
            tresc[0]=1;
            File.WriteAllBytes(zmieniony,tresc);
            File.SetLastWriteTimeUtc(zmieniony,data.AddTicks(5000));
            Wymagaj(File.GetLastWriteTimeUtc(zmieniony)!=data,"Fixture zachował nowy czas modyfikacji pliku o tym samym rozmiarze");
            hashePrzed=Skaner.LiczbaHashowan;probkiPrzed=Skaner.LiczbaProbek;
            Skaner.Skanuj(zrodla,true,CancellationToken.None,komunikat=>{});
            Wymagaj(Skaner.LiczbaProbek-probkiPrzed==1&&Skaner.LiczbaHashowan-hashePrzed==liczbaPlikow/2,"Kolejny skan liczy tylko brakujące SHA-256 i próbkę zmienionego pliku");
            using(var indeks=new Baza(Program.Indeks,false)){
                Wymagaj(Liczba(indeks,"SELECT count(*) FROM pliki")==liczbaPlikow&&Liczba(indeks,"SELECT lokalizacje FROM grupy_duplikatow")==liczbaPlikow-1,"Wznowiony skan zapisuje pełny indeks i poprawną grupę duplikatów");
                Wymagaj(indeks.Wartosc("SELECT sha256 FROM pliki WHERE sciezka=?",zmieniony)==null,"Zmieniony plik nie odzyskuje starego SHA-256");
            }
        });
        wyniki.Add("Pamięć hashy po anulowaniu: czysty start, partie, rollback indeksu, ponowne użycie i unieważnienie po zmianie: OK");
    }
    // Etap 1.2–1.3: czasy faz skanu (komunikat, zdarzenie, CSV) i zwinięcie dziennika WAL mimo otwartego połączenia czytającego.
    static void DziennikIPomiar(string katalog,List<string> wyniki){
        WProbiePamieci(katalog,"dziennik-i-pomiar",(zrodla,sciezkaPamieci)=>{
            for(int numer=0;numer<300;numer++)File.WriteAllBytes(Path.Combine(zrodla,numer.ToString("000")+".bin"),new byte[]{(byte)(numer%7),1,2});
            string csv=Path.Combine(Program.Katalog,"dane","pomiary-skanu.csv"),dziennik=Program.Indeks+"-wal";
            using(var czytelnik=new Baza(Program.Indeks,false)){
                Wymagaj(Liczba(czytelnik,"SELECT count(*) FROM pliki")==0,"Pusty indeks przed skanem");
                string komunikat=Skaner.Skanuj(zrodla,true,CancellationToken.None,s=>{});
                Wymagaj(!File.Exists(dziennik)||new FileInfo(dziennik).Length==0,"Dziennik -wal zwinięty po skanie, mimo otwartego połączenia czytającego");
                Wymagaj(Liczba(czytelnik,"SELECT count(*) FROM pliki")==300&&(string)czytelnik.Wartosc("PRAGMA quick_check")=="ok","Czytelnik widzi zatwierdzony, spójny indeks");
                Wymagaj(komunikat.Contains(" • czasy: spis ")&&komunikat.Contains("SHA-256 ")&&komunikat.Contains("; razem "),"Komunikat skanu podaje czasy faz: "+komunikat);
                Wymagaj(Liczba(czytelnik,"SELECT count(*) FROM zdarzenia WHERE rodzaj='czas_skanu' AND sciezka=?",zrodla)==1,"Zdarzenie z czasem skanu");
                Skaner.Skanuj(zrodla,true,CancellationToken.None,s=>{});
                Wymagaj(Liczba(czytelnik,"SELECT count(*) FROM zdarzenia WHERE rodzaj='czas_skanu' AND sciezka=?",zrodla)==1,"Kolejny skan zastępuje poprzednie zdarzenie czasu");
                Wymagaj(!File.Exists(dziennik)||new FileInfo(dziennik).Length==0,"Dziennik zwinięty także po ponownym skanie");
            }
            var linie=File.ReadAllLines(csv);
            Wymagaj(linie.Length==3&&linie[0].StartsWith("utc;zakres;pliki;nowe_hashe;spis_ms;zapis_ms;probki_ms;probki_bajty;sha256_ms;sha256_bajty;")&&linie[0].EndsWith(";razem_ms"),"Nagłówek pomiarów CSV");
            var pola=linie[1].Split(';');
            Wymagaj(pola.Length==linie[0].Split(';').Length&&pola[1]=="\""+zrodla+"\""&&pola[2]=="300"&&pola.Skip(4).All(p=>p.Length>0),"Linia pomiaru pierwszego skanu: "+linie[1]);
            Wymagaj(Convert.ToInt64(pola[7])>0&&Convert.ToInt64(pola[9])>0,"Pomiar liczy bajty próbek i pełnych SHA-256");
        });
        wyniki.Add("Czasy faz skanu (komunikat, zdarzenie, CSV) i zwinięty dziennik WAL: OK");
    }
    // Etap 1.4: SHA256Cng daje te same skróty co dotychczasowa implementacja (wektory wzorcowe i duży plik losowy).
    static void SzybszySha(string katalog,List<string> wyniki){
        string folder=Path.Combine(katalog,"wektory-sha256");Directory.CreateDirectory(folder);
        string pusty=Path.Combine(folder,"pusty.bin"),abc=Path.Combine(folder,"abc.txt"),duzy=Path.Combine(folder,"losowy.bin");
        File.WriteAllBytes(pusty,new byte[0]);File.WriteAllBytes(abc,new byte[]{97,98,99});
        byte[] tresc=new byte[5*1024*1024+123];new Random(11).NextBytes(tresc);File.WriteAllBytes(duzy,tresc);
        string wzorzec;using(var dotychczasowy=new SHA256Managed())wzorzec=BitConverter.ToString(dotychczasowy.ComputeHash(tresc)).Replace("-","").ToLowerInvariant();
        Wymagaj(Skaner.ObliczSkrot(pusty,CancellationToken.None)=="e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","SHA-256 pustego pliku");
        Wymagaj(Skaner.ObliczSkrot(abc,CancellationToken.None)=="ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad","SHA-256 wektora abc");
        Wymagaj(Skaner.ObliczSkrot(duzy,CancellationToken.None)==wzorzec,"SHA256Cng i SHA256Managed dają ten sam skrót dużego pliku");
        Wymagaj(Skaner.ObliczProbke(abc,3,CancellationToken.None)=="ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad","Próbka małego pliku to SHA-256 całej treści");
        wyniki.Add("SHA256Cng: wektory wzorcowe i zgodność z dotychczasowym skrótem: OK");
    }
    // Etap 1.5: ponowne użycie przygotowanych poleceń — poprawne wyniki, błędy, limit pamięci i brak zostawionych blokad.
    internal static void PamiecPolecen(string katalog,List<string> wyniki){
        string plik=Path.Combine(katalog,"pamiec-polecen.sqlite");
        var zegar=System.Diagnostics.Stopwatch.StartNew();
        using(var baza=new Baza(plik,true)){
            baza.Wykonaj("PRAGMA journal_mode=WAL");
            baza.Wykonaj("CREATE TABLE t(id INTEGER PRIMARY KEY,wartosc TEXT UNIQUE,liczba REAL)");
            baza.Wykonaj("BEGIN IMMEDIATE");
            for(int numer=0;numer<20000;numer++)baza.Wykonaj("INSERT INTO t(wartosc,liczba) VALUES(?,?)","w"+numer,numer/2.0);
            baza.Wykonaj("COMMIT");
            long czasWstawiania=zegar.ElapsedMilliseconds;
            Wymagaj(Liczba(baza,"SELECT count(*) FROM t")==20000&&Convert.ToDouble(baza.Wartosc("SELECT liczba FROM t WHERE wartosc=?","w7"))==3.5,"Ponownie użyte polecenie zapisuje każdy wiersz z własnymi parametrami");
            bool blad=false;try{baza.Wykonaj("INSERT INTO t(wartosc,liczba) VALUES(?,?)","w5",1.0);}catch(InvalidOperationException){blad=true;}
            Wymagaj(blad,"Naruszenie UNIQUE nadal zgłasza błąd");
            baza.Wykonaj("INSERT INTO t(wartosc,liczba) VALUES(?,?)",null,null);
            Wymagaj(Liczba(baza,"SELECT count(*) FROM t WHERE wartosc IS NULL AND liczba IS NULL")==1,"Po błędzie to samo polecenie działa, a parametry nie przechodzą z poprzedniego wywołania");
            bool bladSkladni=false;try{baza.Wykonaj("SELEKT 1");}catch(InvalidOperationException){bladSkladni=true;}
            Wymagaj(bladSkladni,"Błąd składni nadal zgłasza wyjątek");
            for(int numer=0;numer<200;numer++)baza.Wartosc("SELECT "+numer);
            Wymagaj(baza.LiczbaZapamietanychPolecen<=64,"Liczba zapamiętanych poleceń ma górny limit");
            Wymagaj(baza.Zapytaj("SELECT id FROM t ORDER BY id").Count==20001,"Odczyt wielu wierszy");
            using(var druga=new Baza(plik,true)){
                var punkt=druga.Zapytaj("PRAGMA wal_checkpoint(TRUNCATE)");
                Wymagaj(Convert.ToInt64(punkt[0][0])==0,"Zapamiętane polecenia nie trzymają otwartej transakcji odczytu");
                druga.Wykonaj("INSERT INTO t(wartosc) VALUES('z-drugiego-polaczenia')");
            }
            Wymagaj(Liczba(baza,"SELECT count(*) FROM t")==20002,"Pierwsze połączenie widzi zapis drugiego");
            wyniki.Add("Pamięć przygotowanych poleceń: 20 000 wstawień w "+czasWstawiania+" ms, błędy, limit i brak blokad: OK");
        }
        File.Delete(plik);File.Delete(plik+"-wal");File.Delete(plik+"-shm");
        Wymagaj(!File.Exists(plik),"Zamknięcie połączenia zwalnia plik bazy");
    }
    internal static void WersjeSqlite(string katalog,List<string> wyniki){
        Wymagaj(Skaner.WersjaCoNajmniej("3.24.0",3,24)&&Skaner.WersjaCoNajmniej("3.45.1",3,24)&&Skaner.WersjaCoNajmniej("4.0.0",3,24),"Wersje wspierające upsert");
        Wymagaj(!Skaner.WersjaCoNajmniej("3.23.1",3,24)&&!Skaner.WersjaCoNajmniej("2.99",3,24)&&!Skaner.WersjaCoNajmniej("",3,24)&&!Skaner.WersjaCoNajmniej(null,3,24)&&!Skaner.WersjaCoNajmniej("x.y",3,24),"Wersje bez upsertu i błędne napisy");
        wyniki.Add("Rozpoznanie wersji SQLite dla upsertu: OK");
    }
    // Etap 1.6: upsert i dotychczasowe zapytania (rezerwa dla starego SQLite) dają identyczny indeks po skanie i ponownym skanie ze zmianami.
    static void UpsertIRezerwa(string katalog,List<string> wyniki){
        WersjeSqlite(katalog,wyniki);
        var zrzuty=new List<string>();
        foreach(bool upsert in new[]{true,false}){
            WProbiePamieci(katalog,upsert?"indeks-upsert":"indeks-rezerwa",(zrodla,sciezkaPamieci)=>{
                var czas=new DateTime(2024,5,1,12,0,0,DateTimeKind.Utc);
                Action<string,byte[],int> zapisz=(nazwa,tresc,sekundy)=>{string sciezka=Path.Combine(zrodla,nazwa);Directory.CreateDirectory(Path.GetDirectoryName(sciezka));File.WriteAllBytes(sciezka,tresc);File.SetLastWriteTimeUtc(sciezka,czas.AddSeconds(sekundy));};
                zapisz("a.bin",new byte[]{1,2,3,4},0);zapisz("b.bin",new byte[]{1,2,3,4},0);zapisz("c.bin",new byte[]{9,9,9,9},0);zapisz(Path.Combine("pod","d.bin"),new byte[]{1,2,3,4},0);zapisz("film.mp4",new byte[]{5,5},0);
                Skaner.WymusUpsert=upsert;
                try{
                    Skaner.Skanuj(zrodla,true,CancellationToken.None,s=>{});
                    zapisz("c.bin",new byte[]{1,2,3,4,5},10);zapisz("film.mp4",new byte[]{5,6},30);zapisz(Path.Combine("pod","e.bin"),new byte[]{1,2,3,4,5},20);
                    File.Delete(Path.Combine(zrodla,"b.bin"));
                    Skaner.Skanuj(zrodla,true,CancellationToken.None,s=>{});
                }finally{Skaner.WymusUpsert=null;}
                using(var baza=new Baza(Program.Indeks,false)){
                    var pliki=baza.Zapytaj("SELECT replace(sciezka,?,''),replace(folder,?,''),rozmiar,zmiana,typ,probka,sha256 FROM pliki ORDER BY sciezka",zrodla,zrodla);
                    var grupy=baza.Zapytaj("SELECT sha256,rozmiar,lokalizacje,niezalezne,zajete,potencjal,niepewne FROM grupy_duplikatow ORDER BY sha256");
                    var foldery=baza.Zapytaj("SELECT replace(sciezka,?,''),rozmiar,pliki,podfoldery,duplikaty FROM widok_folderow WHERE sciezka=? OR (sciezka>? COLLATE NOCASE AND sciezka<? COLLATE NOCASE) ORDER BY sciezka",zrodla,zrodla,Program.ZakresOd(zrodla),Program.ZakresDo(zrodla));
                    Wymagaj(pliki.Count==5&&grupy.Count==2&&grupy.All(g=>Convert.ToInt64(g[2])==2),(upsert?"Upsert":"Rezerwa")+": pięć plików i dwie grupy po dwie kopie");
                    Wymagaj(pliki.Single(r=>(string)r[0]==@"\film.mp4")[6]==null,(upsert?"Upsert":"Rezerwa")+": zmieniona treść bez starego SHA-256");
                    zrzuty.Add(Program.Json.Serialize(new object[]{pliki,grupy,foldery}));
                }
            });
        }
        Wymagaj(zrzuty.Count==2&&zrzuty[0]==zrzuty[1],"Upsert i dotychczasowe zapytania dają identyczny indeks");
        wyniki.Add("Upsert i rezerwa dla starszego SQLite: identyczny indeks po skanie ze zmianami: OK");
    }
    // Etap 1.7: liczenie miejsca plików aplikacji i czyszczenie tylko własnych plików pomocniczych.
    internal static void MiejsceIPorzadki(string katalog,List<string> wyniki){
        string aplikacja=Path.Combine(katalog,"miejsce-aplikacji"),dane=Path.Combine(aplikacja,"dane"),miniatury=Path.Combine(dane,"miniatury"),indeks=Path.Combine(dane,"indeks.sqlite");
        Directory.CreateDirectory(miniatury);Baza.UtworzPustyIndeks(indeks);
        string obcy=Path.Combine(miniatury,"moje-zdjecie.png"),pomiary=Path.Combine(dane,"pomiary-skanu.csv"),hashe=Path.Combine(dane,"hashe.sqlite");
        for(int numer=0;numer<3;numer++){string nazwa=new string((char)('A'+numer),64)+".png";File.WriteAllBytes(Path.Combine(miniatury,nazwa),new byte[1000]);if(numer==0)File.WriteAllText(Path.Combine(miniatury,nazwa+".json"),"[1,2]");}
        File.WriteAllBytes(obcy,new byte[500]);File.WriteAllText(pomiary,"utc;zakres");File.WriteAllBytes(hashe,new byte[4096]);File.WriteAllBytes(hashe+"-journal",new byte[512]);
        File.WriteAllText(Path.Combine(aplikacja,"bledy.log"),"log");
        using(var otwarte=new Baza(indeks,true)){
            otwarte.Wykonaj("PRAGMA journal_mode=WAL");
            otwarte.Wykonaj("BEGIN IMMEDIATE");for(int numer=0;numer<2000;numer++)otwarte.Wykonaj("INSERT INTO zdarzenia VALUES(?,?,?)","sciezka-"+numer,"proba",new string('x',200));otwarte.Wykonaj("COMMIT");
            var pozycje=MiejsceAplikacji.Policz(aplikacja,indeks).ToDictionary(p=>p.Klucz);
            Wymagaj(pozycje["miniatury"].Pliki==4&&pozycje["miniatury"].Bajty==3000+5,"Miniatury: tylko pliki o nazwie skrótu, bez cudzego obrazu");
            Wymagaj(pozycje["hashe"].Pliki==2&&pozycje["hashe"].Bajty==4096+512,"Pamięć hashy z plikiem roboczym");
            Wymagaj(pozycje["dziennik"].Bajty>0&&pozycje["indeks"].Pliki==1&&pozycje["logi"].Pliki==1&&pozycje["pomiary"].Pliki==1,"Dziennik, indeks, logi i pomiary są liczone");
            Wymagaj(pozycje["razem"].Bajty>=pozycje.Values.Where(p=>p.Klucz!="razem").Sum(p=>p.Bajty),"Całość obejmuje wszystkie pozycje");
            Wymagaj(MiejsceAplikacji.ZwinDziennikIndeksu(indeks),"Zwinięcie dziennika przy otwartym, bezczynnym połączeniu");
            Wymagaj(!File.Exists(indeks+"-wal")||new FileInfo(indeks+"-wal").Length==0,"Plik -wal ma zero bajtów");
            Wymagaj(Liczba(otwarte,"SELECT count(*) FROM zdarzenia")==2000,"Zwinięcie nie traci danych");
        }
        var miniaturyUsuniete=MiejsceAplikacji.WyczyscMiniatury(aplikacja);
        Wymagaj(miniaturyUsuniete.Pliki==4&&File.Exists(obcy)&&Directory.GetFiles(miniatury).Length==1,"Czyszczenie miniatur nie dotyka innych plików");
        var hasheUsuniete=MiejsceAplikacji.WyczyscPamiecHashy(aplikacja);
        Wymagaj(hasheUsuniete.Pliki==2&&!File.Exists(hashe)&&!File.Exists(hashe+"-journal"),"Czyszczenie pamięci hashy");
        using(var baza=new Baza(indeks,false))Wymagaj((string)baza.Wartosc("PRAGMA quick_check")=="ok"&&Liczba(baza,"SELECT count(*) FROM zdarzenia")==2000,"Indeks nietknięty po czyszczeniu");
        Wymagaj(File.Exists(pomiary)&&File.Exists(Path.Combine(aplikacja,"bledy.log")),"Pomiary i logi nie są usuwane");
        wyniki.Add("Miejsce aplikacji: liczenie, zwinięcie dziennika, czyszczenie miniatur i pamięci hashy bez ruszania indeksu: OK");
    }
    static void UszkodzonaPamiec(string katalog,List<string> wyniki){
        WProbiePamieci(katalog,"uszkodzona-pamiec",(zrodla,sciezkaPamieci)=>{
            byte[] uszkodzenie={1,2,3,4};
            File.WriteAllBytes(sciezkaPamieci,uszkodzenie);
            File.WriteAllBytes(Path.Combine(zrodla,"pierwszy.bin"),new byte[37]);
            File.WriteAllBytes(Path.Combine(zrodla,"drugi.bin"),new byte[37]);
            long hashePrzed=Skaner.LiczbaHashowan,probkiPrzed=Skaner.LiczbaProbek;
            Skaner.Skanuj(zrodla,true,CancellationToken.None,komunikat=>{});
            Wymagaj(Skaner.LiczbaProbek-probkiPrzed==2&&Skaner.LiczbaHashowan-hashePrzed==2,"Uszkodzona pamięć nie blokuje liczenia hashy");
            Wymagaj(File.ReadAllBytes(sciezkaPamieci).SequenceEqual(uszkodzenie),"Uszkodzony plik pamięci pozostał w miejscu z pierwotną zawartością");
            using(var indeks=new Baza(Program.Indeks,false)){
                Wymagaj((string)indeks.Wartosc("PRAGMA quick_check")=="ok"&&Liczba(indeks,"SELECT lokalizacje FROM grupy_duplikatow")==2,"Uszkodzona pamięć nie wpływa na integralność ani wynik indeksu");
            }
        });
        wyniki.Add("Uszkodzona pamięć hashy: pełne obliczenia i poprawny indeks: OK");
    }
}
}
