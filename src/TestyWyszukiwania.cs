using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace MapaDyskow {
// Wyszukiwanie zaawansowane na sztucznych plikach: warunki I/LUB, zakresy dat i rozmiarów, rodzaje, wzorce, duplikaty z indeksu, sortowanie, limit, anulowanie.
public static class TestyWyszukiwania {
    static void Wymagaj(bool warunek,string opis){TestyOperacji.Wymagaj(warunek,"Wyszukiwanie: "+opis);}
    static void Zapisz(string sciezka,int bajty){File.WriteAllBytes(sciezka,Enumerable.Repeat((byte)7,bajty).ToArray());}
    static WarunekWyszukiwania W(string atrybut,string op,string wartosc="",string wartosc2="",string jednostka="B",params string[] wartosci){return new WarunekWyszukiwania {Atrybut=atrybut,Operator=op,Wartosc=wartosc,Wartosc2=wartosc2,Jednostka=jednostka,Wartosci=wartosci.ToList()};}
    static string Nazwy(List<WynikWyszukiwania> wyniki){return String.Join(",",wyniki.Select(w=>w.Nazwa).OrderBy(n=>n,StringComparer.Ordinal));}
    static List<WynikWyszukiwania> Szukaj(string zakres,bool wszystkie,params WarunekWyszukiwania[] warunki){var kryteria=new KryteriaWyszukiwania {Zakresy=new List<string>{zakres},WszystkieWarunki=wszystkie,Warunki=warunki.ToList()};StanWyszukiwania stan;return Wyszukiwarka.Szukaj(kryteria,CancellationToken.None,null,out stan,1000);}
    public static void Uruchom(string katalog,string zrodla,List<string> wyniki){
        string k=Path.Combine(katalog,"wyszukiwanie");Directory.CreateDirectory(Path.Combine(k,"raport roczny"));Directory.CreateDirectory(Path.Combine(k,"zdjęcia","stare"));Directory.CreateDirectory(Path.Combine(k,"$Recycle.Bin"));
        Zapisz(Path.Combine(k,"zdjęcia","duże.jpg"),3*1024*1024);Zapisz(Path.Combine(k,"zdjęcia","małe.png"),100);Zapisz(Path.Combine(k,"zdjęcia","stare","plik10.jpg"),2048);Zapisz(Path.Combine(k,"zdjęcia","stare","plik2.jpg"),2048);Zapisz(Path.Combine(k,"$Recycle.Bin","kosz.jpg"),5000);
        string wakacje=Path.Combine(k,"film-wakacje.mp4"),stary=Path.Combine(k,"film-stary.mp4");Zapisz(wakacje,5000);Zapisz(stary,5000);
        File.SetCreationTime(wakacje,new DateTime(2024,4,10,12,0,0));File.SetCreationTime(stary,new DateTime(2023,1,10));File.SetLastWriteTime(stary,new DateTime(2024,6,20,23,59,0));
        Zapisz(Path.Combine(k,"Raport-2024.txt"),10);Zapisz(Path.Combine(k,"raport-2024.pdf"),10);Zapisz(Path.Combine(k,"notatki.txt"),10);File.SetAttributes(Path.Combine(k,"notatki.txt"),FileAttributes.Hidden);

        Wymagaj(Nazwy(Szukaj(k,true,W("Rodzaj","jest jednym z","","","B","Zdjęcie"),W("Rozmiar","większy niż","1","","KB")))=="duże.jpg,plik10.jpg,plik2.jpg","zdjęcia większe niż 1 KB, bez folderu systemowego");
        Wymagaj(Nazwy(Szukaj(k,true,W("Rodzaj","jest jednym z","","","B","Film"),W("Data utworzenia","między","2024-03-01","2024-06-20")))=="film-wakacje.mp4","filmy utworzone w zakresie dat");
        Wymagaj(Nazwy(Szukaj(k,true,W("Data modyfikacji","między","2024-06-20","2024-06-20")))=="film-stary.mp4","koniec zakresu dat włącznie z całym dniem");
        Wymagaj(Nazwy(Szukaj(k,true,W("Nazwa","zawiera","RAPORT"),W("Rodzaj","jest jednym z","","","B","Folder","Tekst")))=="Raport-2024.txt,raport roczny","fraza w nazwie i (folder lub tekst)");
        Wymagaj(Nazwy(Szukaj(k,false,W("Rozszerzenie","jest jednym z","png; .mp4"),W("Nazwa","pasuje do wzorca (* ?)","plik?.jpg")))=="film-stary.mp4,film-wakacje.mp4,małe.png,plik2.jpg","tryb LUB, rozszerzenia i wzorzec");
        Wymagaj(Nazwy(Szukaj(k,true,W("Atrybut pliku","ma","Ukryty")))=="notatki.txt","atrybut ukryty");
        Wymagaj(Nazwy(Szukaj(k,true,W("Rozmiar","między","2","3","MB")))=="duże.jpg","rozmiar między w MB");
        var bezPodfolderow=new KryteriaWyszukiwania {Zakresy=new List<string>{k},Podfoldery=false};StanWyszukiwania stan;
        Wymagaj(!Wyszukiwarka.Szukaj(bezPodfolderow,CancellationToken.None,null,out stan,1000).Any(w=>w.Lokalizacja!=k),"bez podfolderów");
        var zSystemowymi=new KryteriaWyszukiwania {Zakresy=new List<string>{k},Systemowe=true};zSystemowymi.Warunki.Add(W("Nazwa","jest równa","kosz.jpg"));Wymagaj(Wyszukiwarka.Szukaj(zSystemowymi,CancellationToken.None,null,out stan,1000).Count==1,"foldery systemowe na żądanie");
        var podwojny=new KryteriaWyszukiwania {Zakresy=new List<string>{k,Path.Combine(k,"zdjęcia")}};podwojny.Warunki.Add(W("Nazwa","jest równa","duże.jpg"));Wymagaj(Wyszukiwarka.Szukaj(podwojny,CancellationToken.None,null,out stan,1000).Count==1,"zakres zagnieżdżony bez podwójnych wyników");

        string blad;Wymagaj(Wyszukiwarka.Kompiluj(new KryteriaWyszukiwania {Warunki=new List<WarunekWyszukiwania>{W("Nazwa","wyrażenie regularne","((")}},DateTime.Now,out blad)==null&&blad.Contains("Warunek 1"),"błędne wyrażenie");
        Wymagaj(Wyszukiwarka.Kompiluj(new KryteriaWyszukiwania {Warunki=new List<WarunekWyszukiwania>{W("Rozmiar","większy niż","abc")}},DateTime.Now,out blad)==null,"błędna liczba");
        Wymagaj(Wyszukiwarka.Kompiluj(new KryteriaWyszukiwania {Warunki=new List<WarunekWyszukiwania>{W("Data utworzenia","po","31-31-2024")}},DateTime.Now,out blad)==null,"błędna data");
        Wymagaj(Wyszukiwarka.Kompiluj(new KryteriaWyszukiwania {Warunki=new List<WarunekWyszukiwania>{W("Rodzaj","jest jednym z")}},DateTime.Now,out blad)==null,"pusty wybór rodzaju");
        Wymagaj(Wyszukiwarka.Bajty(10,"GB")==10L*1024*1024*1024&&Wyszukiwarka.Bajty(1.5,"KB")==1536,"jednostki rozmiaru");

        var wszystkie=Szukaj(k,true);
        wszystkie.Sort(Wyszukiwarka.Porownanie("Nazwa",false));var plik2=wszystkie.FindIndex(w=>w.Nazwa=="plik2.jpg");var plik10=wszystkie.FindIndex(w=>w.Nazwa=="plik10.jpg");Wymagaj(plik2>=0&&plik2<plik10,"sortowanie naturalne nazw");
        wszystkie.Sort(Wyszukiwarka.Porownanie("Rozmiar",true));Wymagaj(wszystkie[0].Nazwa=="duże.jpg","sortowanie rozmiaru malejąco");
        wszystkie.Sort(Wyszukiwarka.Porownanie("Utworzono",false));Wymagaj(wszystkie[0].Nazwa=="film-stary.mp4","sortowanie daty utworzenia");

        using(var anuluj=new CancellationTokenSource()){anuluj.Cancel();Wyszukiwarka.Szukaj(new KryteriaWyszukiwania {Zakresy=new List<string>{k}},anuluj.Token,null,out stan,1000);Wymagaj(stan.Przerwane,"anulowanie");}
        Wyszukiwarka.Szukaj(new KryteriaWyszukiwania {Zakresy=new List<string>{k}},CancellationToken.None,null,out stan,3);Wymagaj(stan.Limit&&stan.Znalezione==3,"limit wyników");
        var json=Program.Json.Deserialize<Wyglad>(Program.Json.Serialize(new Wyglad {OstatnieWyszukiwanie=new KryteriaWyszukiwania {Zakresy=new List<string>{k},Warunki=new List<WarunekWyszukiwania>{W("Rodzaj","jest jednym z","","","B","Film")}}}));
        Wymagaj(json.OstatnieWyszukiwanie!=null&&json.OstatnieWyszukiwanie.Warunki[0].Wartosci[0]=="Film","zapis ostatniego wyszukiwania w wyglad.json");
        Wymagaj(Wyszukiwarka.Csv(Szukaj(k,true,W("Nazwa","jest równa","duże.jpg"))).Split('\n')[1].Contains("\"duże.jpg\";\"Zdjęcie\""),"eksport CSV");

        // Duplikaty i rozmiar folderu z indeksu testowego (po skanie fixture).
        long lokalizacje;using(var baza=new Baza(Program.Indeks,false))lokalizacje=Convert.ToInt64(baza.Wartosc("SELECT count(*) FROM lokalizacje_duplikatow WHERE (sciezka>? COLLATE NOCASE AND sciezka<? COLLATE NOCASE)",Program.ZakresOd(zrodla),Program.ZakresDo(zrodla)));
        var duplikaty=Szukaj(zrodla,true,W("Duplikat","jest w grupie duplikatów"));Wymagaj(lokalizacje>0&&duplikaty.Count(w=>File.Exists(w.Sciezka))<=lokalizacje&&duplikaty.Count>0&&duplikaty.All(w=>w.Duplikat),"warunek duplikatu z indeksu");
        var foldery=Szukaj(Path.GetDirectoryName(zrodla),true,W("Nazwa","jest równa",Path.GetFileName(zrodla)),W("Rozmiar","większy niż","1","","B"));Wymagaj(foldery.Count==1&&foldery[0].RozmiarZIndeksu,"rozmiar folderu z ostatniego skanu");
        wyniki.Add("Wyszukiwanie zaawansowane: warunki I/LUB, daty, rozmiary, rodzaje, wzorce, duplikaty, sortowanie, limit, CSV: OK");
    }
}
}
