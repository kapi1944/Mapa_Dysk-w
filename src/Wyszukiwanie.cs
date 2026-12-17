using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace MapaDyskow {
// Wyszukiwanie zaawansowane: przegląd systemu plików w jawnie wybranym zakresie, warunki na atrybutach i ich zakresach,
// sortowanie wyników kliknięciem nagłówka. Tylko odczyt: nic nie jest zmieniane ani zapisywane w indeksie.
public sealed class WarunekWyszukiwania {
    public string Atrybut {get;set;} public string Operator {get;set;} public string Wartosc {get;set;} public string Wartosc2 {get;set;} public string Jednostka {get;set;} public List<string> Wartosci {get;set;}
    public WarunekWyszukiwania(){Atrybut="Nazwa";Operator="zawiera";Wartosc="";Wartosc2="";Jednostka="GB";Wartosci=new List<string>();}
}
public sealed class KryteriaWyszukiwania {
    public List<string> Zakresy {get;set;} public bool Podfoldery {get;set;} public bool Systemowe {get;set;} public bool WszystkieWarunki {get;set;} public List<WarunekWyszukiwania> Warunki {get;set;}
    public KryteriaWyszukiwania(){Zakresy=new List<string>();Podfoldery=true;WszystkieWarunki=true;Warunki=new List<WarunekWyszukiwania>();}
}
public sealed class WynikWyszukiwania {
    public string Nazwa {get;set;} public string Sciezka {get;set;} public string Lokalizacja {get;set;} public string Rozszerzenie {get;set;} public string Rodzaj {get;set;}
    public bool Folder; public long Rozmiar=-1; public DateTime Utworzono,Zmodyfikowano,Dostep; public FileAttributes Atrybuty; public bool Duplikat; public bool RozmiarZIndeksu;
    Wiersz element;
    public Wiersz Element {get{if(element==null)element=new Wiersz {Rodzaj=Folder?"folder":"plik",Sciezka=Sciezka,Nazwa=Nazwa,Rozmiar=Rozmiar};return element;}}
    public string RozmiarTekst {get{return Rozmiar<0?(Folder?"—":""):Program.Rozmiar(Rozmiar)+(RozmiarZIndeksu?" ⓘ":"");}}
    public string UtworzonoTekst {get{return Data(Utworzono);}} public string ZmodyfikowanoTekst {get{return Data(Zmodyfikowano);}} public string DostepTekst {get{return Data(Dostep);}}
    public string AtrybutyTekst {get{return Wyszukiwarka.OpisAtrybutow(Atrybuty);}}
    public string DuplikatTekst {get{return Duplikat?"⧉ tak":"";}}
    static string Data(DateTime czas){return czas.Year<1981?"":czas.ToString("yyyy-MM-dd HH:mm");}
}
public sealed class StanWyszukiwania {public long Foldery,Elementy,Znalezione,Bledy;public bool Przerwane,Limit;public TimeSpan Czas;}

public static class Wyszukiwarka {
    public const int LimitWynikow=200000;
    public static readonly string[] Atrybuty={"Nazwa","Ścieżka","Rozszerzenie","Rodzaj","Rozmiar","Data utworzenia","Data modyfikacji","Data dostępu","Atrybut pliku","Duplikat"};
    public static readonly string[] Rodzaje={"Folder","Zdjęcie","Film","Audio","Dokument","Tekst","Arkusz","Archiwum","Program","Obraz dysku / backup","Kod / konfiguracja","Nierozpoznany"};
    public static readonly string[] AtrybutyPliku={"Ukryty","Tylko do odczytu","Systemowy","Archiwalny","Skompresowany","Zaszyfrowany","Offline / w chmurze","Dowiązanie (link)"};
    public static readonly string[] Jednostki={"B","KB","MB","GB","TB"};
    static readonly HashSet<string> RozszerzeniaTekstowe=new HashSet<string>(".txt .md .log .csv .tsv .json .xml .ini .cfg .conf .yaml .yml .nfo .srt .sub .vtt".Split(' '),StringComparer.OrdinalIgnoreCase);
    static readonly HashSet<string> FolderySystemowe=new HashSet<string>(new[]{"windows","program files","program files (x86)","programdata","appdata","recovery","system volume information","$recycle.bin","$windows.~ws","$windows.~bt","$getcurrent","esd","perflogs","msocache","config.msi"},StringComparer.OrdinalIgnoreCase);
    public static string[] Operatory(string atrybut){
        switch(atrybut){
            case "Nazwa":case "Ścieżka":return new[]{"zawiera","nie zawiera","zaczyna się od","kończy się na","jest równa","pasuje do wzorca (* ?)","wyrażenie regularne"};
            case "Rozszerzenie":case "Rodzaj":return new[]{"jest jednym z","nie jest żadnym z"};
            case "Rozmiar":return new[]{"większy niż","mniejszy niż","między"};
            case "Data utworzenia":case "Data modyfikacji":case "Data dostępu":return new[]{"między","po","przed","w ostatnich (dni)"};
            case "Atrybut pliku":return new[]{"ma","nie ma"};
            case "Duplikat":return new[]{"jest w grupie duplikatów","nie jest w grupie duplikatów"};
        }
        return new string[0];
    }
    public static string RodzajElementu(string sciezka,bool folder){if(folder)return "Folder";string kategoria=Kafelki.Kategoria(new Wiersz {Rodzaj="plik",Sciezka=sciezka});if(RozszerzeniaTekstowe.Contains(Path.GetExtension(sciezka))&&(kategoria=="Dokument"||kategoria=="Nierozpoznany"||kategoria=="Kod / konfiguracja"))return "Tekst";return kategoria;}
    // „Tekst” jest też Dokumentem/Arkuszem/Kodem — warunek „Rodzaj: Dokument” obejmuje .txt jak w pozostałych widokach.
    static bool PasujeRodzaj(WynikWyszukiwania w,string rodzaj){if(rodzaj==w.Rodzaj)return true;if(w.Folder)return false;if(rodzaj=="Tekst")return RozszerzeniaTekstowe.Contains(w.Rozszerzenie.Length>0?"."+w.Rozszerzenie:"");if(w.Rodzaj=="Tekst")return rodzaj==Kafelki.Kategoria(new Wiersz {Rodzaj="plik",Sciezka=w.Sciezka});return false;}
    public static string OpisAtrybutow(FileAttributes a){var opis=new List<string>();if((a&FileAttributes.Hidden)!=0)opis.Add("ukryty");if((a&FileAttributes.ReadOnly)!=0)opis.Add("tylko odczyt");if((a&FileAttributes.System)!=0)opis.Add("systemowy");if((a&FileAttributes.Compressed)!=0)opis.Add("skompresowany");if((a&FileAttributes.Encrypted)!=0)opis.Add("zaszyfrowany");if(Offline(a))opis.Add("w chmurze");if((a&FileAttributes.ReparsePoint)!=0)opis.Add("link");return String.Join(", ",opis);}
    static bool Offline(FileAttributes a){return (a&FileAttributes.Offline)!=0||(((int)a)&0x440000)!=0;}
    static FileAttributes Flaga(string nazwa){switch(nazwa){case "Ukryty":return FileAttributes.Hidden;case "Tylko do odczytu":return FileAttributes.ReadOnly;case "Systemowy":return FileAttributes.System;case "Archiwalny":return FileAttributes.Archive;case "Skompresowany":return FileAttributes.Compressed;case "Zaszyfrowany":return FileAttributes.Encrypted;case "Offline / w chmurze":return FileAttributes.Offline|(FileAttributes)0x440000;case "Dowiązanie (link)":return FileAttributes.ReparsePoint;}return 0;}

    public static bool Liczba(string tekst,out double wynik){return Double.TryParse((tekst??"").Trim().Replace(" ","").Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out wynik);}
    public static bool Data(string tekst,out DateTime wynik){return DateTime.TryParseExact((tekst??"").Trim(),new[]{"yyyy-MM-dd","yyyy.MM.dd","dd.MM.yyyy","d.M.yyyy","yyyy-M-d"},CultureInfo.InvariantCulture,DateTimeStyles.None,out wynik);}
    public static long Bajty(double wartosc,string jednostka){int i=Array.IndexOf(Jednostki,jednostka??"B");if(i<0)i=0;return (long)Math.Round(wartosc*Math.Pow(1024,i));}
    static string Wzorzec(string wzorzec){return "^"+Regex.Escape(wzorzec).Replace(@"\*",".*").Replace(@"\?",".")+"$";}

    // Buduje predykat. Błąd w warunku zwraca opis dla użytkownika zamiast wyjątku.
    public static Func<WynikWyszukiwania,ZrodloIndeksu,bool> Kompiluj(KryteriaWyszukiwania kryteria,DateTime teraz,out string blad){
        blad=null;var testy=new List<Func<WynikWyszukiwania,ZrodloIndeksu,bool>>();int numer=0;
        foreach(var w in kryteria.Warunki){numer++;string przed="Warunek "+numer+" ("+w.Atrybut+"): ";Func<WynikWyszukiwania,ZrodloIndeksu,bool> test=null;string op=w.Operator??"";string wartosc=w.Wartosc??"";
            switch(w.Atrybut){
                case "Nazwa":case "Ścieżka":{
                    bool nazwa=w.Atrybut=="Nazwa";Func<WynikWyszukiwania,string> pole=nazwa?(Func<WynikWyszukiwania,string>)(e=>e.Nazwa):(e=>e.Sciezka);
                    if(wartosc.Length==0){blad=przed+"wpisz frazę.";return null;}
                    if(op=="zawiera")test=(e,z)=>pole(e).IndexOf(wartosc,StringComparison.OrdinalIgnoreCase)>=0;
                    else if(op=="nie zawiera")test=(e,z)=>pole(e).IndexOf(wartosc,StringComparison.OrdinalIgnoreCase)<0;
                    else if(op=="zaczyna się od")test=(e,z)=>pole(e).StartsWith(wartosc,StringComparison.OrdinalIgnoreCase);
                    else if(op=="kończy się na")test=(e,z)=>pole(e).EndsWith(wartosc,StringComparison.OrdinalIgnoreCase);
                    else if(op=="jest równa")test=(e,z)=>pole(e).Equals(wartosc,StringComparison.OrdinalIgnoreCase);
                    else{Regex wyrazenie;try{wyrazenie=new Regex(op=="wyrażenie regularne"?wartosc:Wzorzec(wartosc),RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(200));}catch(ArgumentException){blad=przed+"niepoprawne wyrażenie.";return null;}test=(e,z)=>{try{return wyrazenie.IsMatch(pole(e));}catch(RegexMatchTimeoutException){return false;}};}
                    break;}
                case "Rozszerzenie":{
                    var lista=new HashSet<string>(wartosc.Split(new[]{',',';',' '},StringSplitOptions.RemoveEmptyEntries).Select(r=>r.Trim().TrimStart('*').TrimStart('.')),StringComparer.OrdinalIgnoreCase);
                    if(lista.Count==0){blad=przed+"podaj rozszerzenia, np. jpg, png.";return null;}
                    bool nie=op=="nie jest żadnym z";test=(e,z)=>!e.Folder&&(lista.Contains(e.Rozszerzenie)!=nie);break;}
                case "Rodzaj":{
                    var rodzaje=(w.Wartosci??new List<string>()).Where(r=>Rodzaje.Contains(r)).ToList();if(rodzaje.Count==0){blad=przed+"zaznacz co najmniej jeden rodzaj.";return null;}
                    bool nie=op=="nie jest żadnym z";test=(e,z)=>rodzaje.Any(r=>PasujeRodzaj(e,r))!=nie;break;}
                case "Rozmiar":{
                    double a,b=0;if(!Liczba(wartosc,out a)||a<0||(op=="między"&&(!Liczba(w.Wartosc2,out b)||b<0))){blad=przed+"wpisz liczbę.";return null;}
                    long od=Bajty(a,w.Jednostka),doo=Bajty(b,w.Jednostka);if(op=="między"&&doo<od){long t=od;od=doo;doo=t;}
                    Func<WynikWyszukiwania,ZrodloIndeksu,long> rozmiar=(e,z)=>{if(e.Folder&&e.Rozmiar<0&&z!=null)z.UzupelnijRozmiar(e);return e.Rozmiar;};
                    if(op=="większy niż")test=(e,z)=>{long r=rozmiar(e,z);return r>=0&&r>od;};else if(op=="mniejszy niż")test=(e,z)=>{long r=rozmiar(e,z);return r>=0&&r<od;};else test=(e,z)=>{long r=rozmiar(e,z);return r>=od&&r<=doo;};
                    break;}
                case "Data utworzenia":case "Data modyfikacji":case "Data dostępu":{
                    Func<WynikWyszukiwania,DateTime> pole=w.Atrybut=="Data utworzenia"?(Func<WynikWyszukiwania,DateTime>)(e=>e.Utworzono):w.Atrybut=="Data modyfikacji"?(Func<WynikWyszukiwania,DateTime>)(e=>e.Zmodyfikowano):(e=>e.Dostep);
                    DateTime od,doo;
                    if(op=="w ostatnich (dni)"){double dni;if(!Liczba(wartosc,out dni)||dni<0){blad=przed+"wpisz liczbę dni.";return null;}od=teraz.AddDays(-dni);test=(e,z)=>pole(e)>=od;}
                    else{if(!Data(wartosc,out od)||(op=="między"&&!Data(w.Wartosc2,out doo))){blad=przed+"podaj datę w formacie RRRR-MM-DD.";return null;}
                        if(op=="po")test=(e,z)=>pole(e)>=od;else if(op=="przed")test=(e,z)=>pole(e)<od;
                        else{Data(w.Wartosc2,out doo);if(doo<od){var t=od;od=doo;doo=t;}var koniec=doo.AddDays(1);var poczatek=od;test=(e,z)=>{var d=pole(e);return d>=poczatek&&d<koniec;};}}
                    break;}
                case "Atrybut pliku":{var flaga=Flaga(wartosc);if(flaga==0){blad=przed+"wybierz atrybut.";return null;}bool nie=op=="nie ma";test=(e,z)=>((e.Atrybuty&flaga)!=0)!=nie;break;}
                case "Duplikat":{bool nie=op=="nie jest w grupie duplikatów";test=(e,z)=>!e.Folder&&(z!=null&&z.JestDuplikatem(e.Sciezka))!=nie;break;}
                default:blad=przed+"nieznany atrybut.";return null;
            }
            if(test==null){blad=przed+"nieznany operator.";return null;}
            testy.Add(test);
        }
        if(testy.Count==0)return (e,z)=>true;
        var tablica=testy.ToArray();
        if(kryteria.WszystkieWarunki)return (e,z)=>{foreach(var t in tablica)if(!t(e,z))return false;return true;};
        return (e,z)=>{foreach(var t in tablica)if(t(e,z))return true;return false;};
    }
    public static WynikWyszukiwania Element(FileSystemInfo info){
        bool folder=(info.Attributes&FileAttributes.Directory)!=0;var w=new WynikWyszukiwania {Nazwa=info.Name,Sciezka=info.FullName,Folder=folder,Atrybuty=info.Attributes,Lokalizacja=Path.GetDirectoryName(info.FullName)??""};
        w.Rozszerzenie=folder?"":Path.GetExtension(info.Name).TrimStart('.');w.Rodzaj=RodzajElementu(info.FullName,folder);
        try{w.Utworzono=info.CreationTime;w.Zmodyfikowano=info.LastWriteTime;w.Dostep=info.LastAccessTime;}catch(IOException){}catch(UnauthorizedAccessException){}
        if(!folder){var plik=info as FileInfo;try{if(plik!=null)w.Rozmiar=plik.Length;}catch(IOException){}catch(UnauthorizedAccessException){}}
        return w;
    }
    // Zakresy zawarte w innych (przy podfolderach) są pomijane, żeby ten sam plik nie trafił do wyników dwa razy.
    public static List<string> Znormalizuj(IEnumerable<string> zakresy,bool podfoldery){
        var lista=zakresy.Where(z=>!String.IsNullOrWhiteSpace(z)).Select(z=>{string p=z.Trim();try{p=Path.GetFullPath(p);}catch(ArgumentException){}catch(NotSupportedException){}catch(PathTooLongException){}return p.Length>3?p.TrimEnd('\\'):p;}).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if(!podfoldery)return lista;
        return lista.Where(z=>!lista.Any(inny=>!inny.Equals(z,StringComparison.OrdinalIgnoreCase)&&z.StartsWith(inny.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))).ToList();
    }
    public static List<WynikWyszukiwania> Szukaj(KryteriaWyszukiwania kryteria,CancellationToken token,Action<StanWyszukiwania,List<WynikWyszukiwania>> postep,out StanWyszukiwania stan,int limit){
        string blad;var test=Kompiluj(kryteria,DateTime.Now,out blad);if(test==null)throw new ArgumentException(blad);
        var wyniki=new List<WynikWyszukiwania>();stan=new StanWyszukiwania();var zegar=System.Diagnostics.Stopwatch.StartNew();long ostatni=0;
        var zakresy=Znormalizuj(kryteria.Zakresy,kryteria.Podfoldery);
        using(var indeks=new ZrodloIndeksu(zakresy,true)){
            var stos=new Stack<DirectoryInfo>();
            foreach(string zakres in zakresy.AsEnumerable().Reverse()){try{var katalog=new DirectoryInfo(zakres);if(katalog.Exists)stos.Push(katalog);else stan.Bledy++;}catch(Exception blad2){if(blad2 is ArgumentException||blad2 is IOException||blad2 is UnauthorizedAccessException||blad2 is NotSupportedException||blad2 is System.Security.SecurityException)stan.Bledy++;else throw;}}
            while(stos.Count>0&&!stan.Limit){
                if(token.IsCancellationRequested){stan.Przerwane=true;break;}
                var katalog=stos.Pop();stan.Foldery++;var podfoldery=new List<DirectoryInfo>();
                IEnumerator<FileSystemInfo> wpisy=null;
                try{wpisy=katalog.EnumerateFileSystemInfos().GetEnumerator();
                    while(true){
                        FileSystemInfo info;try{if(!wpisy.MoveNext())break;info=wpisy.Current;}catch(UnauthorizedAccessException){stan.Bledy++;break;}catch(IOException){stan.Bledy++;break;}catch(System.Security.SecurityException){stan.Bledy++;break;}
                        if(token.IsCancellationRequested){stan.Przerwane=true;break;}
                        stan.Elementy++;FileAttributes atrybuty;try{atrybuty=info.Attributes;}catch(IOException){stan.Bledy++;continue;}
                        bool folder=(atrybuty&FileAttributes.Directory)!=0;
                        if(folder&&!kryteria.Systemowe&&(FolderySystemowe.Contains(info.Name)||(atrybuty&(FileAttributes.Hidden|FileAttributes.System))==(FileAttributes.Hidden|FileAttributes.System)))continue;
                        var element=Element(info);
                        if(test(element,indeks)){if(wyniki.Count>=limit){stan.Limit=true;break;}element.Duplikat=!element.Folder&&indeks.JestDuplikatem(element.Sciezka);wyniki.Add(element);}
                        // Bez przechodzenia przez linki/junction (pętle, inne woluminy).
                        if(folder&&kryteria.Podfoldery&&(atrybuty&FileAttributes.ReparsePoint)==0){var podfolder=info as DirectoryInfo;if(podfolder!=null)podfoldery.Add(podfolder);}
                        if(postep!=null&&zegar.ElapsedMilliseconds-ostatni>=250){ostatni=zegar.ElapsedMilliseconds;stan.Znalezione=wyniki.Count;stan.Czas=zegar.Elapsed;postep(stan,wyniki);}
                    }
                }catch(UnauthorizedAccessException){stan.Bledy++;}catch(IOException){stan.Bledy++;}catch(System.Security.SecurityException){stan.Bledy++;}
                finally{if(wpisy!=null)wpisy.Dispose();}
                for(int i=podfoldery.Count-1;i>=0;i--)stos.Push(podfoldery[i]);
            }
            foreach(var w in wyniki.Where(e=>e.Folder&&e.Rozmiar<0).Take(20000))indeks.UzupelnijRozmiar(w);
        }
        stan.Znalezione=wyniki.Count;stan.Czas=zegar.Elapsed;return wyniki;
    }

    // ---------- sortowanie ----------
    [DllImport("shlwapi.dll",CharSet=CharSet.Unicode,EntryPoint="StrCmpLogicalW")] static extern int PorownajNaturalnie(string pierwsza,string druga);
    public static int Naturalnie(string a,string b){try{return PorownajNaturalnie(a??"",b??"");}catch(DllNotFoundException){return String.Compare(a,b,StringComparison.CurrentCultureIgnoreCase);}catch(EntryPointNotFoundException){return String.Compare(a,b,StringComparison.CurrentCultureIgnoreCase);}}
    public static Comparison<WynikWyszukiwania> Porownanie(string pole,bool malejaco){
        Comparison<WynikWyszukiwania> glowne;
        switch(pole){
            case "Rodzaj":glowne=(a,b)=>String.Compare(a.Rodzaj,b.Rodzaj,StringComparison.CurrentCultureIgnoreCase);break;
            case "Rozszerzenie":glowne=(a,b)=>String.Compare(a.Rozszerzenie,b.Rozszerzenie,StringComparison.OrdinalIgnoreCase);break;
            case "Rozmiar":glowne=(a,b)=>a.Rozmiar.CompareTo(b.Rozmiar);break;
            case "Utworzono":glowne=(a,b)=>a.Utworzono.CompareTo(b.Utworzono);break;
            case "Zmodyfikowano":glowne=(a,b)=>a.Zmodyfikowano.CompareTo(b.Zmodyfikowano);break;
            case "Dostep":glowne=(a,b)=>a.Dostep.CompareTo(b.Dostep);break;
            case "Atrybuty":glowne=(a,b)=>String.Compare(a.AtrybutyTekst,b.AtrybutyTekst,StringComparison.CurrentCultureIgnoreCase);break;
            case "Duplikat":glowne=(a,b)=>a.Duplikat.CompareTo(b.Duplikat);break;
            case "Lokalizacja":glowne=(a,b)=>Naturalnie(a.Lokalizacja,b.Lokalizacja);break;
            default:glowne=(a,b)=>Naturalnie(a.Nazwa,b.Nazwa);break;
        }
        // Remis rozstrzyga nazwa, potem pełna ścieżka — kolejność jest stabilna i powtarzalna.
        return (a,b)=>{int wynik=glowne(a,b);if(malejaco)wynik=-wynik;if(wynik==0&&pole!="Nazwa")wynik=Naturalnie(a.Nazwa,b.Nazwa);if(wynik==0)wynik=String.Compare(a.Sciezka,b.Sciezka,StringComparison.OrdinalIgnoreCase);return wynik;};
    }
    public static string Csv(IEnumerable<WynikWyszukiwania> wyniki){
        var tekst=new StringBuilder("Nazwa;Rodzaj;Rozszerzenie;Rozmiar (B);Utworzono;Zmodyfikowano;Dostęp;Atrybuty;Duplikat;Ścieżka\r\n");
        Func<string,string> pole=s=>"\""+(s??"").Replace("\"","\"\"")+"\"";
        foreach(var w in wyniki)tekst.Append(String.Join(";",new[]{pole(w.Nazwa),pole(w.Rodzaj),pole(w.Rozszerzenie),w.Rozmiar<0?"":w.Rozmiar.ToString(CultureInfo.InvariantCulture),w.UtworzonoTekst,w.ZmodyfikowanoTekst,w.DostepTekst,pole(w.AtrybutyTekst),w.Duplikat?"tak":"",pole(w.Sciezka)})).Append("\r\n");
        return tekst.ToString();
    }
}

// Dane z lokalnego indeksu używane przez warunki: potwierdzone duplikaty i rozmiary przeskanowanych folderów.
// Brak lub błąd indeksu = brak tych informacji (wyszukiwanie po systemie plików działa dalej).
public sealed class ZrodloIndeksu : IDisposable {
    Baza baza;readonly HashSet<string> duplikaty=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public ZrodloIndeksu(IEnumerable<string> zakresy,bool wczytajDuplikaty){
        try{if(String.IsNullOrEmpty(Program.Indeks)||(!Baza.WPamieci(Program.Indeks)&&!File.Exists(Program.Indeks)))return;baza=new Baza(Program.Indeks,false);
            if(wczytajDuplikaty)foreach(string zakres in zakresy){foreach(var r in baza.Zapytaj("SELECT sciezka FROM lokalizacje_duplikatow WHERE sciezka LIKE ? ESCAPE '^'",Program.Prefiks(zakres)))duplikaty.Add(Convert.ToString(r[0]));}
        }catch(Exception blad){if(blad is OutOfMemoryException)throw;Zamknij();}
    }
    public bool JestDuplikatem(string sciezka){return duplikaty.Contains(sciezka);}
    public void UzupelnijRozmiar(WynikWyszukiwania w){if(baza==null||!w.Folder||w.Rozmiar>=0)return;try{var wartosc=baza.Wartosc("SELECT rozmiar FROM widok_folderow WHERE sciezka=?",w.Sciezka);if(wartosc!=null&&!(wartosc is DBNull)){w.Rozmiar=Convert.ToInt64(wartosc);w.RozmiarZIndeksu=true;}}catch(Exception blad){if(blad is OutOfMemoryException)throw;Zamknij();}}
    void Zamknij(){if(baza!=null){try{baza.Dispose();}catch(Exception){}baza=null;}}
    public void Dispose(){Zamknij();}
}

public sealed class OknoWyszukiwania {
    public Window Okno;readonly KryteriaWyszukiwania kryteria;readonly Action<string> otworzFolder;
    readonly WrapPanel zakresyPanel=new WrapPanel();readonly StackPanel warunkiPanel=new StackPanel();readonly DataGrid lista;readonly TextBlock stan,podsumowanie;
    readonly Button szukaj,anuluj,eksport;List<WynikWyszukiwania> wyniki=new List<WynikWyszukiwania>();CancellationTokenSource odwolanie;string sortowanie;bool malejaco;
    public bool Zakonczone=true;
    public List<WynikWyszukiwania> Wyniki {get{return wyniki;}}
    public OknoWyszukiwania(string poczatkowyZakres,Action<string> otworz){
        otworzFolder=otworz;kryteria=Kopia(Kafelki.Ustawienia.OstatnieWyszukiwanie)??new KryteriaWyszukiwania();
        if(!String.IsNullOrEmpty(poczatkowyZakres))kryteria.Zakresy=new List<string>{poczatkowyZakres};
        if(kryteria.Warunki.Count==0)kryteria.Warunki.Add(new WarunekWyszukiwania());
        Okno=new Window {Title="Wyszukiwanie zaawansowane — Mapa dysków",Width=1320,Height=860,MinWidth=900,MinHeight=560,Background=Program.Kolor("#221A12"),Foreground=Brushes.White,FontFamily=new FontFamily("Segoe UI"),WindowStartupLocation=Program.Wysrodkuj,Left=Program.StartX,Top=Program.StartY};Okno.Resources=Program.Zasoby;
        var uklad=new Grid {Margin=new Thickness(18)};foreach(var wysokosc in new[]{GridLength.Auto,GridLength.Auto,GridLength.Auto,new GridLength(1,GridUnitType.Star),GridLength.Auto})uklad.RowDefinitions.Add(new RowDefinition {Height=wysokosc});Okno.Content=uklad;

        // Zakres
        var gora=new StackPanel();uklad.Children.Add(gora);
        gora.Children.Add(Program.Tekst("ZAKRES — dyski i foldery do przeszukania",10,"#AC9D88"));
        gora.Children.Add(zakresyPanel);
        var dodawanie=new WrapPanel {Margin=new Thickness(0,4,0,0)};gora.Children.Add(dodawanie);
        var wyborZakresu=new ComboBox {IsEditable=true,Width=380,Foreground=Brushes.Black,ToolTip="Wpisz ścieżkę albo wybierz dysk"};
        try{foreach(var dysk in DriveInfo.GetDrives().Where(d=>d.IsReady&&(d.DriveType==DriveType.Fixed||d.DriveType==DriveType.Removable||d.DriveType==DriveType.Network)))wyborZakresu.Items.Add(dysk.Name);}catch(IOException){}catch(UnauthorizedAccessException){}
        dodawanie.Children.Add(wyborZakresu);
        dodawanie.Children.Add(Program.Przycisk("Dodaj",()=>{string sciezka=(wyborZakresu.Text??"").Trim();if(sciezka.Length==0)return;if(!Directory.Exists(sciezka)){MessageBox.Show(Okno,"Folder nie istnieje lub jest niedostępny:\n"+sciezka,"Zakres");return;}if(!kryteria.Zakresy.Contains(sciezka,StringComparer.OrdinalIgnoreCase))kryteria.Zakresy.Add(sciezka);wyborZakresu.Text="";OdswiezZakresy();}));
        dodawanie.Children.Add(Program.Przycisk("Przeglądaj…",()=>{using(var dialog=new System.Windows.Forms.FolderBrowserDialog {Description="Wybierz folder do przeszukania",ShowNewFolderButton=false}){if(dialog.ShowDialog()==System.Windows.Forms.DialogResult.OK&&!kryteria.Zakresy.Contains(dialog.SelectedPath,StringComparer.OrdinalIgnoreCase)){kryteria.Zakresy.Add(dialog.SelectedPath);OdswiezZakresy();}}}));
        var podfoldery=new CheckBox {Content="Z podfolderami",IsChecked=kryteria.Podfoldery,Foreground=Brushes.White,Margin=new Thickness(14,0,0,0),VerticalAlignment=VerticalAlignment.Center};podfoldery.Click+=(s,e)=>kryteria.Podfoldery=podfoldery.IsChecked==true;dodawanie.Children.Add(podfoldery);
        var systemowe=new CheckBox {Content="Także foldery systemowe i ukryte systemowe",IsChecked=kryteria.Systemowe,Foreground=Brushes.White,Margin=new Thickness(14,0,0,0),VerticalAlignment=VerticalAlignment.Center,ToolTip="Windows, Program Files, AppData, $Recycle.Bin, System Volume Information…"};systemowe.Click+=(s,e)=>kryteria.Systemowe=systemowe.IsChecked==true;dodawanie.Children.Add(systemowe);

        // Warunki
        var srodek=new StackPanel {Margin=new Thickness(0,14,0,0)};Grid.SetRow(srodek,1);uklad.Children.Add(srodek);
        var naglowekWarunkow=new WrapPanel();srodek.Children.Add(naglowekWarunkow);
        naglowekWarunkow.Children.Add(new TextBlock {Text="WARUNKI   dopasuj:",FontSize=10,Foreground=Program.Kolor("#AC9D88"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,6,0)});
        var tryb=new ComboBox {Width=250,Foreground=Brushes.Black,ItemsSource=new[]{"wszystkie warunki (I)","dowolny z warunków (LUB)"},SelectedIndex=kryteria.WszystkieWarunki?0:1};tryb.SelectionChanged+=(s,e)=>kryteria.WszystkieWarunki=tryb.SelectedIndex==0;naglowekWarunkow.Children.Add(tryb);
        srodek.Children.Add(new ScrollViewer {Content=warunkiPanel,MaxHeight=230,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,6,0,0)});
        var przyciskiWarunkow=new WrapPanel();srodek.Children.Add(przyciskiWarunkow);
        przyciskiWarunkow.Children.Add(Program.Przycisk("+ Dodaj warunek",()=>{var nowy=new WarunekWyszukiwania();kryteria.Warunki.Add(nowy);warunkiPanel.Children.Add(Wiersz(nowy));}));
        przyciskiWarunkow.Children.Add(Program.Przycisk("Wyczyść warunki",()=>{kryteria.Warunki.Clear();kryteria.Warunki.Add(new WarunekWyszukiwania());OdswiezWarunki();}));

        // Akcje
        var akcje=new DockPanel {Margin=new Thickness(0,10,0,6)};Grid.SetRow(akcje,2);uklad.Children.Add(akcje);
        var przyciski=new StackPanel {Orientation=Orientation.Horizontal};DockPanel.SetDock(przyciski,Dock.Left);akcje.Children.Add(przyciski);
        szukaj=Program.Przycisk("Szukaj",()=>Uruchom());szukaj.IsDefault=true;szukaj.Background=Program.Kolor("#E8A93F");szukaj.BorderBrush=Program.Kolor("#E8A93F");szukaj.Foreground=Program.Kolor("#221607");szukaj.FontWeight=FontWeights.SemiBold;przyciski.Children.Add(szukaj);
        anuluj=Program.Przycisk("Zatrzymaj",()=>{if(odwolanie!=null)odwolanie.Cancel();});anuluj.IsEnabled=false;przyciski.Children.Add(anuluj);
        eksport=Program.Przycisk("Eksportuj CSV…",Eksportuj);eksport.IsEnabled=false;przyciski.Children.Add(eksport);
        stan=new TextBlock {Foreground=Program.Kolor("#D3C5B1"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(14,0,0,0),TextTrimming=TextTrimming.CharacterEllipsis,Text="Ustaw zakres i warunki, potem Szukaj (Enter). Sortowanie: kliknij nagłówek kolumny."};akcje.Children.Add(stan);

        // Wyniki
        lista=new DataGrid {AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,CanUserDeleteRows=false,CanUserSortColumns=true,CanUserReorderColumns=true,CanUserResizeColumns=true,EnableRowVirtualization=true,EnableColumnVirtualization=true,Background=Program.Kolor("#2C2219"),Foreground=Program.Kolor("#F5F1EA"),RowBackground=Program.Kolor("#3A2D20"),AlternatingRowBackground=Program.Kolor("#41331F"),HeadersVisibility=DataGridHeadersVisibility.Column,GridLinesVisibility=DataGridGridLinesVisibility.None,SelectionMode=DataGridSelectionMode.Extended,RowHeight=26};
        VirtualizingPanel.SetVirtualizationMode(lista,VirtualizationMode.Recycling);VirtualizingPanel.SetIsVirtualizingWhenGrouping(lista,true);
        Grid.SetRow(lista,3);uklad.Children.Add(lista);
        var ikona=new FrameworkElementFactory(typeof(IkonaPliku));ikona.SetValue(FrameworkElement.WidthProperty,18.0);ikona.SetValue(FrameworkElement.HeightProperty,18.0);ikona.SetBinding(IkonaPliku.ElementProperty,new Binding("Element"));
        lista.Columns.Add(new DataGridTemplateColumn {Header="",CellTemplate=new DataTemplate {VisualTree=ikona},Width=30,CanUserSort=false,CanUserResize=false});
        Kolumna("Nazwa","Nazwa","Nazwa",new DataGridLength(1.4,DataGridLengthUnitType.Star));Kolumna("Rodzaj","Rodzaj","Rodzaj",110);Kolumna("Rozsz.","Rozszerzenie","Rozszerzenie",64);
        Kolumna("Rozmiar","RozmiarTekst","Rozmiar",110,true);Kolumna("Utworzono","UtworzonoTekst","Utworzono",128);Kolumna("Zmodyfikowano","ZmodyfikowanoTekst","Zmodyfikowano",128);Kolumna("Dostęp","DostepTekst","Dostep",128);
        Kolumna("Atrybuty","AtrybutyTekst","Atrybuty",120);Kolumna("Duplikat","DuplikatTekst","Duplikat",76);Kolumna("Lokalizacja","Lokalizacja","Lokalizacja",new DataGridLength(1.6,DataGridLengthUnitType.Star));
        lista.Sorting+=(s,e)=>{e.Handled=true;string pole=e.Column.SortMemberPath;bool nowyMalejaco=pole==sortowanie?!malejaco:(pole=="Rozmiar"||pole=="Utworzono"||pole=="Zmodyfikowano"||pole=="Dostep"||pole=="Duplikat");Sortuj(pole,nowyMalejaco);};
        lista.MouseDoubleClick+=(s,e)=>{var w=lista.SelectedItem as WynikWyszukiwania;if(w!=null)Otworz(w);};
        lista.PreviewKeyDown+=(s,e)=>{var w=lista.SelectedItem as WynikWyszukiwania;if(w!=null&&e.Key==Key.Enter){e.Handled=true;Otworz(w);}};
        lista.ContextMenu=Menu();
        podsumowanie=new TextBlock {Foreground=Program.Kolor("#AC9D88"),Margin=new Thickness(0,8,0,0),TextWrapping=TextWrapping.Wrap,Text="Przeszukiwany jest bieżący stan dysków (nie indeks). Rozmiar folderu (ⓘ) pochodzi z ostatniego skanu, a „Duplikat” z indeksu potwierdzonych duplikatów."};Grid.SetRow(podsumowanie,4);uklad.Children.Add(podsumowanie);
        Okno.Closed+=(s,e)=>{if(odwolanie!=null)odwolanie.Cancel();};
        Okno.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape&&odwolanie!=null){e.Handled=true;odwolanie.Cancel();}};
        OdswiezZakresy();OdswiezWarunki();
    }
    static KryteriaWyszukiwania Kopia(KryteriaWyszukiwania zrodlo){if(zrodlo==null)return null;try{return Program.Json.Deserialize<KryteriaWyszukiwania>(Program.Json.Serialize(zrodlo));}catch(Exception){return null;}}
    void Kolumna(string naglowek,string pole,string sortowaniePola,DataGridLength szerokosc,bool doPrawej=false){
        var styl=new Style(typeof(TextBlock));styl.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center));styl.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));if(doPrawej)styl.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Right));
        lista.Columns.Add(new DataGridTextColumn {Header=naglowek,Binding=new Binding(pole),SortMemberPath=sortowaniePola,Width=szerokosc,ElementStyle=styl,CanUserSort=true});
    }
    public void Sortuj(string pole,bool wMalejacym){
        sortowanie=pole;malejaco=wMalejacym;var kolejnosc=Wyszukiwarka.Porownanie(pole,malejaco);wyniki.Sort(kolejnosc);
        if(Object.ReferenceEquals(lista.ItemsSource,wyniki))lista.Items.Refresh();else lista.ItemsSource=wyniki;
        // Strzałka sortowania ustawiana po podpięciu danych — zmiana ItemsSource czyści stan kolumn.
        foreach(var kolumna in lista.Columns)kolumna.SortDirection=kolumna.SortMemberPath==pole&&kolumna.CanUserSort?(malejaco?System.ComponentModel.ListSortDirection.Descending:System.ComponentModel.ListSortDirection.Ascending):(System.ComponentModel.ListSortDirection?)null;
        if(wyniki.Count>0)lista.ScrollIntoView(wyniki[0]);
    }
    void OdswiezZakresy(){
        zakresyPanel.Children.Clear();
        if(kryteria.Zakresy.Count==0)zakresyPanel.Children.Add(Program.Tekst("Brak — dodaj dysk lub folder.",12,"#C9A35A"));
        foreach(string zakres in kryteria.Zakresy.ToList()){string biezacy=zakres;var chip=new Border {Background=Program.Kolor("#41331F"),BorderBrush=Program.Kolor("#634D33"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(4),Padding=new Thickness(8,2,2,2),Margin=new Thickness(0,4,6,0)};var zawartosc=new StackPanel {Orientation=Orientation.Horizontal};zawartosc.Children.Add(new TextBlock {Text=zakres,VerticalAlignment=VerticalAlignment.Center,Foreground=Program.Kolor("#F5F1EA")});var usun=new Button {Content="✕",Padding=new Thickness(6,0,6,0),Margin=new Thickness(6,0,0,0),Background=Brushes.Transparent,BorderThickness=new Thickness(0),Foreground=Program.Kolor("#C7BBA9"),ToolTip="Usuń z zakresu"};usun.Click+=(s,e)=>{kryteria.Zakresy.Remove(biezacy);OdswiezZakresy();};zawartosc.Children.Add(usun);chip.Child=zawartosc;zakresyPanel.Children.Add(chip);}
    }
    void OdswiezWarunki(){warunkiPanel.Children.Clear();foreach(var w in kryteria.Warunki)warunkiPanel.Children.Add(Wiersz(w));}
    FrameworkElement Wiersz(WarunekWyszukiwania w){
        var wiersz=new DockPanel {Margin=new Thickness(0,3,0,3),LastChildFill=true};
        var atrybut=new ComboBox {Width=150,Foreground=Brushes.Black,ItemsSource=Wyszukiwarka.Atrybuty,SelectedItem=Wyszukiwarka.Atrybuty.Contains(w.Atrybut)?w.Atrybut:"Nazwa"};
        var op=new ComboBox {Width=210,Foreground=Brushes.Black,Margin=new Thickness(6,0,6,0)};
        var edytor=new WrapPanel {VerticalAlignment=VerticalAlignment.Center};
        var usun=Program.Przycisk("✕",()=>{kryteria.Warunki.Remove(w);OdswiezWarunki();});usun.Padding=new Thickness(8,2,8,2);usun.ToolTip="Usuń warunek";
        DockPanel.SetDock(atrybut,Dock.Left);DockPanel.SetDock(op,Dock.Left);DockPanel.SetDock(usun,Dock.Right);wiersz.Children.Add(atrybut);wiersz.Children.Add(op);wiersz.Children.Add(usun);wiersz.Children.Add(edytor);
        bool budowanie=false;
        Action przebuduj=()=>Edytor(edytor,w);
        Action<bool> operatory=zmianaAtrybutu=>{budowanie=true;var lista2=Wyszukiwarka.Operatory(w.Atrybut);op.ItemsSource=lista2;op.SelectedItem=!zmianaAtrybutu&&lista2.Contains(w.Operator)?w.Operator:lista2[0];w.Operator=(string)op.SelectedItem;budowanie=false;przebuduj();};
        atrybut.SelectionChanged+=(s,e)=>{if(atrybut.SelectedItem==null)return;w.Atrybut=(string)atrybut.SelectedItem;w.Wartosc="";w.Wartosc2="";w.Wartosci.Clear();operatory(true);};
        op.SelectionChanged+=(s,e)=>{if(budowanie||op.SelectedItem==null)return;w.Operator=(string)op.SelectedItem;przebuduj();};
        w.Atrybut=(string)atrybut.SelectedItem;operatory(false);
        return wiersz;
    }
    TextBox Pole(string tekst,double szerokosc,Action<string> zmiana,string podpowiedz){var pole=new TextBox {Text=tekst??"",Width=szerokosc,VerticalContentAlignment=VerticalAlignment.Center,ToolTip=podpowiedz};pole.TextChanged+=(s,e)=>zmiana(pole.Text);return pole;}
    FrameworkElement PoleDaty(string tekst,Action<string> zmiana){DateTime data;var wybor=new DatePicker {Width=140,Foreground=Brushes.Black,SelectedDateFormat=DatePickerFormat.Short,ToolTip="RRRR-MM-DD"};if(Wyszukiwarka.Data(tekst,out data))wybor.SelectedDate=data;wybor.SelectedDateChanged+=(s,e)=>zmiana(wybor.SelectedDate.HasValue?wybor.SelectedDate.Value.ToString("yyyy-MM-dd"):"");return wybor;}
    static TextBlock Etykieta(string tekst){return new TextBlock {Text=tekst,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,6,0),Foreground=Program.Kolor("#DFD2BF")};}
    void Edytor(WrapPanel edytor,WarunekWyszukiwania w){
        edytor.Children.Clear();
        switch(w.Atrybut){
            case "Nazwa":case "Ścieżka":edytor.Children.Add(Pole(w.Wartosc,300,t=>w.Wartosc=t,w.Operator=="pasuje do wzorca (* ?)"?"np. IMG_2024*.jpg":w.Operator=="wyrażenie regularne"?"np. ^raport.*\\d{4}$":"fraza, bez rozróżniania wielkości liter"));break;
            case "Rozszerzenie":edytor.Children.Add(Pole(w.Wartosc,300,t=>w.Wartosc=t,"np. jpg, png, heic"));break;
            case "Rodzaj":foreach(string rodzaj in Wyszukiwarka.Rodzaje){string r=rodzaj;var pole=new CheckBox {Content=r,IsChecked=w.Wartosci.Contains(r),Foreground=Brushes.White,Margin=new Thickness(0,2,12,2)};pole.Click+=(s,e)=>{w.Wartosci.Remove(r);if(pole.IsChecked==true)w.Wartosci.Add(r);};edytor.Children.Add(pole);}break;
            case "Rozmiar":{
                edytor.Children.Add(Pole(w.Wartosc,90,t=>w.Wartosc=t,"liczba, np. 10 lub 1,5"));
                if(w.Operator=="między"){edytor.Children.Add(Etykieta("i"));edytor.Children.Add(Pole(w.Wartosc2,90,t=>w.Wartosc2=t,"liczba"));}
                var jednostka=new ComboBox {Width=60,Foreground=Brushes.Black,Margin=new Thickness(6,0,0,0),ItemsSource=Wyszukiwarka.Jednostki,SelectedItem=Wyszukiwarka.Jednostki.Contains(w.Jednostka)?w.Jednostka:"GB"};w.Jednostka=(string)jednostka.SelectedItem;jednostka.SelectionChanged+=(s,e)=>w.Jednostka=(string)jednostka.SelectedItem;edytor.Children.Add(jednostka);
                edytor.Children.Add(Etykieta("(foldery: rozmiar z ostatniego skanu)"));break;}
            case "Data utworzenia":case "Data modyfikacji":case "Data dostępu":
                if(w.Operator=="w ostatnich (dni)"){edytor.Children.Add(Pole(w.Wartosc,70,t=>w.Wartosc=t,"liczba dni"));edytor.Children.Add(Etykieta("dniach"));}
                else{edytor.Children.Add(PoleDaty(w.Wartosc,t=>w.Wartosc=t));if(w.Operator=="między"){edytor.Children.Add(Etykieta("a"));edytor.Children.Add(PoleDaty(w.Wartosc2,t=>w.Wartosc2=t));edytor.Children.Add(Etykieta("(włącznie)"));}}
                break;
            case "Atrybut pliku":{var wybor=new ComboBox {Width=190,Foreground=Brushes.Black,ItemsSource=Wyszukiwarka.AtrybutyPliku,SelectedItem=Wyszukiwarka.AtrybutyPliku.Contains(w.Wartosc)?w.Wartosc:"Ukryty"};w.Wartosc=(string)wybor.SelectedItem;wybor.SelectionChanged+=(s,e)=>w.Wartosc=(string)wybor.SelectedItem;edytor.Children.Add(wybor);break;}
            case "Duplikat":edytor.Children.Add(Etykieta("wg indeksu potwierdzonych duplikatów (SHA-256)"));break;
        }
    }
    public async void Uruchom(){
        if(odwolanie!=null)return;
        if(kryteria.Zakresy.Count==0){MessageBox.Show(Okno,"Dodaj co najmniej jeden dysk lub folder do zakresu.","Wyszukiwanie");return;}
        string blad;if(Wyszukiwarka.Kompiluj(kryteria,DateTime.Now,out blad)==null){MessageBox.Show(Okno,blad,"Wyszukiwanie");return;}
        try{Kafelki.Ustawienia.OstatnieWyszukiwanie=Kopia(kryteria);Kafelki.Zapisz();}catch(IOException){}catch(UnauthorizedAccessException){}
        var token=new CancellationTokenSource();odwolanie=token;Zakonczone=false;szukaj.IsEnabled=false;anuluj.IsEnabled=true;eksport.IsEnabled=false;stan.Text="Szukam…";
        wyniki=new List<WynikWyszukiwania>();lista.ItemsSource=null;var kopia=Kopia(kryteria)??kryteria;var dyspozytor=Okno.Dispatcher;int pokazane=0;
        var zadanie=Task.Run(()=>{StanWyszukiwania s;var dane=Wyszukiwarka.Szukaj(kopia,token.Token,(biezacy,czesciowe)=>{string opis=Opis(biezacy,true);int liczba=czesciowe.Count;List<WynikWyszukiwania> migawka=liczba!=pokazane&&liczba<=5000?czesciowe.GetRange(0,liczba):null;dyspozytor.BeginInvoke(new Action(()=>{if(!Object.ReferenceEquals(odwolanie,token))return;stan.Text=opis;if(migawka!=null){pokazane=migawka.Count;lista.ItemsSource=migawka;}}));},out s,Wyszukiwarka.LimitWynikow);return Tuple.Create(dane,s);});
        try{var wynik=await zadanie;wyniki=wynik.Item1;if(sortowanie!=null)Sortuj(sortowanie,malejaco);else{lista.ItemsSource=wyniki;foreach(var k in lista.Columns)k.SortDirection=null;}
            stan.Text=Opis(wynik.Item2,false);long suma=wyniki.Where(w=>!w.Folder&&w.Rozmiar>0).Sum(w=>w.Rozmiar);
            podsumowanie.Text=wyniki.Count.ToString("N0")+" wyników: "+wyniki.Count(w=>w.Folder).ToString("N0")+" folderów, "+wyniki.Count(w=>!w.Folder).ToString("N0")+" plików o łącznym rozmiarze "+Program.Rozmiar(suma)+". Dwuklik: folder otwiera się w Mapie Dysków, plik w domyślnym programie. Prawy przycisk: więcej akcji.";
            eksport.IsEnabled=wyniki.Count>0;
        }catch(ArgumentException bladWyszukiwania){stan.Text=bladWyszukiwania.Message;}
        finally{token.Dispose();odwolanie=null;szukaj.IsEnabled=true;anuluj.IsEnabled=false;Zakonczone=true;}
    }
    static string Opis(StanWyszukiwania s,bool trwa){
        string tekst=(trwa?"Szukam… ":s.Przerwane?"Zatrzymano. ":s.Limit?"Osiągnięto limit "+Wyszukiwarka.LimitWynikow.ToString("N0")+" wyników — zawęź warunki. ":"Gotowe. ")+"Znaleziono "+s.Znalezione.ToString("N0")+" • przejrzano "+s.Elementy.ToString("N0")+" elementów w "+s.Foldery.ToString("N0")+" folderach";
        if(s.Bledy>0)tekst+=" • bez dostępu: "+s.Bledy.ToString("N0");return tekst+" • "+s.Czas.TotalSeconds.ToString("0.0")+" s";
    }
    void Otworz(WynikWyszukiwania w){
        if(w.Folder){if(otworzFolder!=null){otworzFolder(w.Sciezka);if(Okno.Owner!=null)Okno.Owner.Activate();}return;}
        try{if(!File.Exists(w.Sciezka))throw new IOException("Plik nie jest już dostępny w tej lokalizacji.");System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(w.Sciezka){UseShellExecute=true});}catch(Exception blad){MessageBox.Show(Okno,blad.Message,"Otwieranie pliku");}
    }
    ContextMenu Menu(){
        var menu=new ContextMenu();
        Func<string,Action<WynikWyszukiwania>,MenuItem> pozycja=(tekst,akcja)=>{var p=new MenuItem {Header=tekst};p.Click+=(s,e)=>{var w=lista.SelectedItem as WynikWyszukiwania;if(w!=null)akcja(w);};return p;};
        menu.Items.Add(pozycja("Otwórz",Otworz));
        menu.Items.Add(pozycja("Pokaż w Mapie Dysków (folder nadrzędny)",w=>{if(otworzFolder!=null){otworzFolder(w.Lokalizacja);if(Okno.Owner!=null)Okno.Owner.Activate();}}));
        menu.Items.Add(pozycja("Pokaż w Eksploratorze Windows",w=>{try{System.Diagnostics.Process.Start("explorer.exe","/select,\""+w.Sciezka+"\"");}catch(Exception blad){MessageBox.Show(Okno,blad.Message,"Eksplorator");}}));
        var kopiuj=new MenuItem {Header="Kopiuj ścieżki zaznaczonych"};kopiuj.Click+=(s,e)=>{var sciezki=lista.SelectedItems.Cast<WynikWyszukiwania>().Select(w=>w.Sciezka).ToList();if(sciezki.Count>0)Program.Kopiuj(String.Join("\r\n",sciezki));};menu.Items.Add(kopiuj);
        return menu;
    }
    void Eksportuj(){
        var dialog=new Microsoft.Win32.SaveFileDialog {Filter="CSV (rozdzielany średnikami)|*.csv",FileName="wyniki-wyszukiwania-"+DateTime.Now.ToString("yyyy-MM-dd-HHmm")+".csv",OverwritePrompt=true};
        if(dialog.ShowDialog(Okno)!=true)return;
        try{File.WriteAllText(dialog.FileName,Wyszukiwarka.Csv(wyniki),new UTF8Encoding(true));stan.Text="Zapisano "+wyniki.Count.ToString("N0")+" wierszy: "+dialog.FileName;}catch(Exception blad){MessageBox.Show(Okno,blad.Message,"Eksport CSV");}
    }
}
}
