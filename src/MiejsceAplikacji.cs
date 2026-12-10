using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace MapaDyskow {
// Ile miejsca zajmują pliki pomocnicze aplikacji i ich bezpieczne czyszczenie.
// Dotyczy wyłącznie plików w katalogu aplikacji; nigdy indeksu (dane\indeks.sqlite) ani plików użytkownika.
public sealed class PozycjaMiejsca {
    public string Klucz,Nazwa,Opis;
    public long Bajty;
    public int Pliki;
}
public static class MiejsceAplikacji {
    static readonly Regex NazwaMiniatury=new Regex(@"^[0-9A-F]{64}\.png(\.json)?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly string[] PrzyrostkiBazy={"","-journal","-wal","-shm"};

    public static List<PozycjaMiejsca> Policz(string katalogAplikacji,string indeks){
        string katalog=Katalog(katalogAplikacji),dane=Path.Combine(katalog,"dane");
        var wynik=new List<PozycjaMiejsca>();
        wynik.Add(Pliki("indeks","Indeks","Wyniki skanów: rozmiary, typy i duplikaty. Nie jest tu czyszczony.",new[]{indeks}));
        wynik.Add(Pliki("dziennik","Dziennik indeksu","Robocze pliki bazy (-wal, -shm). Można je zwinąć bez utraty danych.",new[]{indeks+"-wal",indeks+"-shm"}));
        wynik.Add(Pliki("hashe","Pamięć hashy","Policzone skróty plików; przyspieszają kolejne skany.",PrzyrostkiBazy.Select(p=>Path.Combine(dane,"hashe.sqlite")+p)));
        var miniatury=new PozycjaMiejsca {Klucz="miniatury",Nazwa="Miniatury",Opis="Podglądy zdjęć; odtworzą się przy przeglądaniu."};
        foreach(var plik in PlikiMiniatur(katalog)){miniatury.Pliki++;miniatury.Bajty+=Dlugosc(plik);}
        wynik.Add(miniatury);
        wynik.Add(Pliki("pomiary","Pomiary skanów","Czasy faz skanów (pomiary-skanu.csv).",new[]{Path.Combine(dane,"pomiary-skanu.csv")}));
        var logi=new PozycjaMiejsca {Klucz="logi",Nazwa="Logi błędów",Opis="Pliki *.log w katalogu aplikacji."};
        if(Directory.Exists(katalog))foreach(string plik in Directory.EnumerateFiles(katalog,"*.log")){logi.Pliki++;logi.Bajty+=Dlugosc(plik);}
        wynik.Add(logi);
        string testy=Path.Combine(katalog,"testy");
        if(Directory.Exists(testy)){var pozycja=new PozycjaMiejsca {Klucz="testy",Nazwa="Pozostałości testów",Opis="Katalog testy z prób uruchomionych w tej instalacji."};Sumuj(testy,pozycja);wynik.Add(pozycja);}
        var razem=new PozycjaMiejsca {Klucz="razem",Nazwa="Cały katalog aplikacji",Opis="Program, ustawienia i wszystkie pozycje powyżej."};
        Sumuj(katalog,razem);wynik.Add(razem);
        return wynik;
    }

    // Usuwa wyłącznie pliki miniatur o nazwie <SHA-256>.png / .png.json bezpośrednio w dane\miniatury.
    public static PozycjaMiejsca WyczyscMiniatury(string katalogAplikacji){
        var usuniete=new PozycjaMiejsca {Klucz="miniatury",Nazwa="Miniatury"};
        foreach(string plik in PlikiMiniatur(Katalog(katalogAplikacji))){
            long bajty=Dlugosc(plik);
            try{File.Delete(plik);usuniete.Pliki++;usuniete.Bajty+=bajty;}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return usuniete;
    }

    // Usuwa dane\hashe.sqlite z plikami roboczymi. Kolejny skan policzy skróty od nowa.
    public static PozycjaMiejsca WyczyscPamiecHashy(string katalogAplikacji){
        string katalog=Katalog(katalogAplikacji),dane=Path.Combine(katalog,"dane"),baza=Path.Combine(dane,"hashe.sqlite");
        var usuniete=new PozycjaMiejsca {Klucz="hashe",Nazwa="Pamięć hashy"};
        if(!Directory.Exists(dane)||Dowiazanie(dane))return usuniete;
        foreach(string przyrostek in PrzyrostkiBazy){
            string plik=Path.GetFullPath(baza+przyrostek);
            if(!W(plik,katalog)||!File.Exists(plik)||Dowiazanie(plik))continue;
            long bajty=Dlugosc(plik);
            try{File.Delete(plik);usuniete.Pliki++;usuniete.Bajty+=bajty;}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return usuniete;
    }

    // Zwija dziennik WAL indeksu do zera. Zwraca false, gdy indeks był w tej chwili w użyciu.
    public static bool ZwinDziennikIndeksu(string indeks){
        if(!File.Exists(indeks))return true;
        using(var baza=new Baza(indeks,true))return Skaner.ZwinDziennik(baza,indeks);
    }

    public static string Opis(PozycjaMiejsca pozycja){
        string rozmiar=Program.Rozmiar(pozycja.Bajty);
        return pozycja.Pliki>1?rozmiar+" · "+pozycja.Pliki.ToString("N0")+" plików":rozmiar;
    }

    static string Katalog(string katalogAplikacji){return Path.GetFullPath(katalogAplikacji).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;}
    static bool W(string sciezka,string katalog){return Path.GetFullPath(sciezka).StartsWith(katalog,StringComparison.OrdinalIgnoreCase);}
    static bool Dowiazanie(string sciezka){try{return (File.GetAttributes(sciezka)&FileAttributes.ReparsePoint)!=0;}catch(IOException){return true;}catch(UnauthorizedAccessException){return true;}}
    static long Dlugosc(string plik){try{return new FileInfo(plik).Length;}catch(IOException){return 0;}catch(UnauthorizedAccessException){return 0;}}
    static IEnumerable<string> PlikiMiniatur(string katalog){
        string miniatury=Path.Combine(katalog,"dane","miniatury");
        if(!Directory.Exists(miniatury)||Dowiazanie(Path.Combine(katalog,"dane"))||Dowiazanie(miniatury))return new string[0];
        return Directory.EnumerateFiles(miniatury).Where(p=>NazwaMiniatury.IsMatch(Path.GetFileName(p))&&!Dowiazanie(p)).ToList();
    }
    static PozycjaMiejsca Pliki(string klucz,string nazwa,string opis,IEnumerable<string> pliki){
        var pozycja=new PozycjaMiejsca {Klucz=klucz,Nazwa=nazwa,Opis=opis};
        foreach(string plik in pliki)if(File.Exists(plik)){pozycja.Pliki++;pozycja.Bajty+=Dlugosc(plik);}
        return pozycja;
    }
    // Sumuje rozmiar katalogu bez wchodzenia w dowiązania; niedostępne miejsca są pomijane.
    static void Sumuj(string katalog,PozycjaMiejsca pozycja){
        var stos=new Stack<string>();if(Directory.Exists(katalog))stos.Push(katalog);
        while(stos.Count>0){
            string biezacy=stos.Pop();
            try{
                foreach(string plik in Directory.EnumerateFiles(biezacy)){pozycja.Pliki++;pozycja.Bajty+=Dlugosc(plik);}
                foreach(string podkatalog in Directory.EnumerateDirectories(biezacy))if(!Dowiazanie(podkatalog))stos.Push(podkatalog);
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}
}
