using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

namespace MapaDyskow {
// Testy szybkiej próbki i odporności skanu na niedostępne foldery. Wyłącznie sztuczne dane w katalogu próby.
public static class TestySkanera {
    static void Wymagaj(bool warunek,string opis){if(!warunek)throw new InvalidOperationException("TEST: "+opis);}
    static long Liczba(Baza baza,string sql,params object[] argumenty){return Convert.ToInt64(baza.Wartosc(sql,argumenty));}
    public static void Uruchom(string katalog,List<string> wyniki){
        Probki(katalog,wyniki);
        NiedostepnyFolder(katalog,wyniki);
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
}
}
