using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace MapaDyskow {
public sealed class Baza : IDisposable {
    // Baza w pamięci RAM, wspólna dla wszystkich połączeń procesu (cache=shared). Nic nie trafia na dysk;
    // baza istnieje, dopóki trzyma ją połączenie z Utrzymaj, i znika po zamknięciu programu.
    public static string BazaWPamieci(string nazwa){return "file:"+nazwa+"?mode=memory&cache=shared";}
    public static bool WPamieci(string nazwa){return nazwa!=null&&nazwa.StartsWith("file:",StringComparison.Ordinal)&&nazwa.Contains("mode=memory");}
    static readonly Dictionary<string,Baza> utrzymywane=new Dictionary<string,Baza>(StringComparer.Ordinal);
    public static void Utrzymaj(string nazwa){lock(utrzymywane){if(!utrzymywane.ContainsKey(nazwa))utrzymywane[nazwa]=new Baza(nazwa,true);}}
    public static void Zwolnij(string nazwa){lock(utrzymywane){Baza baza;if(utrzymywane.TryGetValue(nazwa,out baza)){baza.Dispose();utrzymywane.Remove(nazwa);}}}
    // Zajętość bazy w pamięci (strony × rozmiar strony); 0, gdy jej nie ma.
    public static long RozmiarWPamieci(string nazwa){lock(utrzymywane){Baza baza;if(!utrzymywane.TryGetValue(nazwa,out baza))return 0;return Convert.ToInt64(baza.Wartosc("PRAGMA page_count"))*Convert.ToInt64(baza.Wartosc("PRAGMA page_size"));}}
    public static void UtworzPustyIndeks(string sciezka){
        if(WPamieci(sciezka))Utrzymaj(sciezka);else System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(sciezka));
        using(var baza=new Baza(sciezka,true)){
            baza.Wykonaj("BEGIN IMMEDIATE");
            try{
                foreach(string sql in new[]{
                    "CREATE TABLE pliki(id INTEGER PRIMARY KEY,sciezka TEXT COLLATE NOCASE UNIQUE,folder TEXT,rozmiar INTEGER,zmiana REAL,typ TEXT,atrybuty INTEGER,urzadzenie TEXT,tozsamosc TEXT,probka TEXT,sha256 TEXT)",
                    "CREATE TABLE zdarzenia(sciezka TEXT COLLATE NOCASE,rodzaj TEXT,opis TEXT)",
                    "CREATE TABLE widok_folderow(sciezka TEXT COLLATE NOCASE PRIMARY KEY,rodzic TEXT,nazwa TEXT,rozmiar INTEGER,pliki INTEGER,podfoldery INTEGER,zmiana REAL,filmy INTEGER,zdjecia INTEGER,dokumenty INTEGER,archiwa INTEGER,inne INTEGER,duplikaty INTEGER,sygnal INTEGER,systemowy INTEGER,uwagi TEXT,ostatni_skan REAL)",
                    "CREATE TABLE grupy_duplikatow(id INTEGER PRIMARY KEY,sha256 TEXT,rozmiar INTEGER,lokalizacje INTEGER,niezalezne INTEGER,zajete INTEGER,potencjal INTEGER,niepewne INTEGER)",
                    "CREATE TABLE lokalizacje_duplikatow(grupa INTEGER,sciezka TEXT COLLATE NOCASE,folder TEXT)",
                    "CREATE TABLE dyski(sciezka TEXT PRIMARY KEY,pojemnosc INTEGER,zajete INTEGER,wolne INTEGER)",
                    "CREATE INDEX rozmiary ON pliki(rozmiar)",
                    "CREATE INDEX probki ON pliki(rozmiar,probka)",
                    "CREATE INDEX hashe ON pliki(rozmiar,sha256)",
                    "CREATE INDEX folder_pliku ON pliki(folder)",
                    "CREATE INDEX foldery_rodzic ON widok_folderow(rodzic,systemowy,rozmiar DESC)",
                    "CREATE INDEX foldery_rozmiar ON widok_folderow(rozmiar DESC)",
                    "CREATE INDEX foldery_filmy ON widok_folderow(filmy DESC)",
                    "CREATE INDEX foldery_zdjecia ON widok_folderow(zdjecia DESC)",
                    "CREATE INDEX foldery_sygnal ON widok_folderow(sygnal,rozmiar DESC)",
                    "CREATE INDEX foldery_zmiana ON widok_folderow(zmiana DESC)",
                    "CREATE INDEX duplikaty_potencjal ON grupy_duplikatow(potencjal DESC)",
                    "CREATE INDEX lokalizacje_grupa ON lokalizacje_duplikatow(grupa)",
                    "CREATE INDEX lokalizacje_sciezka ON lokalizacje_duplikatow(sciezka)",
                    "CREATE INDEX zdarzenia_rodzaj ON zdarzenia(rodzaj,sciezka)"
                })baza.Wykonaj(sql);
                baza.Wykonaj("COMMIT");
            }catch{baza.Wykonaj("ROLLBACK");throw;}
        }
    }
    IntPtr uchwyt;
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open_v2(byte[] nazwa,out IntPtr baza,int flagi,IntPtr vfs);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close_v2(IntPtr baza);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_busy_timeout(IntPtr baza,int czas);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_prepare_v2(IntPtr baza,byte[] sql,int rozmiar,out IntPtr instrukcja,IntPtr koniec);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_bind_text(IntPtr instrukcja,int indeks,byte[] tekst,int rozmiar,IntPtr destruktor);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_bind_int64(IntPtr instrukcja,int indeks,long liczba);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_bind_double(IntPtr instrukcja,int indeks,double liczba);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_bind_null(IntPtr instrukcja,int indeks);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr instrukcja);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr instrukcja);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_reset(IntPtr instrukcja);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_clear_bindings(IntPtr instrukcja);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_column_count(IntPtr instrukcja);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_column_type(IntPtr instrukcja,int indeks);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern long sqlite3_column_int64(IntPtr instrukcja,int indeks);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern double sqlite3_column_double(IntPtr instrukcja,int indeks);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text(IntPtr instrukcja,int indeks);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_column_bytes(IntPtr instrukcja,int indeks);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_errmsg(IntPtr baza);
    static byte[] Utf8(string tekst) { return Encoding.UTF8.GetBytes(tekst+"\0"); }
    static string Tekst(IntPtr adres,int rozmiar) { if(adres==IntPtr.Zero)return ""; byte[] bajty=new byte[rozmiar]; Marshal.Copy(adres,bajty,0,rozmiar);return Encoding.UTF8.GetString(bajty); }
    string Blad() { IntPtr adres=sqlite3_errmsg(uchwyt);int rozmiar=0;while(Marshal.ReadByte(adres,rozmiar)!=0)rozmiar++;return Tekst(adres,rozmiar); }
    public Baza(string sciezka,bool zapis) {
        bool pamiec=WPamieci(sciezka);
        // Baza w pamięci zawsze otwierana do zapisu z obsługą URI (0x40); tylko do odczytu pilnuje query_only.
        int wynik=sqlite3_open_v2(Utf8(sciezka),out uchwyt,pamiec?6|0x40:zapis?6:1,IntPtr.Zero);
        if(wynik!=0){ string opis=uchwyt==IntPtr.Zero?"Nie można otworzyć indeksu.":Blad();Dispose();throw new InvalidOperationException(opis); }
        sqlite3_busy_timeout(uchwyt,10000);
        Wykonaj("PRAGMA temp_store=MEMORY");
        if(!zapis)Wykonaj("PRAGMA query_only=ON");
        // Wspólna baza w pamięci blokuje całe tabele na czas zapisu; odczyt okna nie czeka na koniec skanu.
        if(pamiec&&!zapis)Wykonaj("PRAGMA read_uncommitted=1");
    }
    // Blokada wspólnej bazy w pamięci (SQLITE_LOCKED) nie podlega busy_timeout: czekamy do 10 s jak przy pliku.
    static bool Zaczekaj(ref int poczatek){
        if(poczatek==0)poczatek=Environment.TickCount|1;
        if(unchecked(Environment.TickCount-poczatek)>10000)return false;
        System.Threading.Thread.Sleep(5);return true;
    }
    // Przygotowane polecenia są zapamiętywane w połączeniu i używane ponownie (reset + clear_bindings),
    // zamiast kompilować ten sam SQL przy każdym wierszu skanu. Po każdym użyciu polecenie jest resetowane,
    // więc nie zostaje otwarta transakcja odczytu. Ponad limit polecenia są jednorazowe, jak wcześniej.
    const int LimitPolecen=64;
    readonly Dictionary<string,IntPtr> polecenia=new Dictionary<string,IntPtr>(StringComparer.Ordinal);
    internal int LiczbaZapamietanychPolecen{get{return polecenia.Count;}}
    public List<object[]> Zapytaj(string sql,params object[] argumenty) {
        IntPtr instrukcja;bool zapamietana=polecenia.TryGetValue(sql,out instrukcja);
        try {
            int wynik,czekanie=0;
            if(zapamietana)sqlite3_clear_bindings(instrukcja);
            else{
                byte[] tekst=Utf8(sql);
                while((wynik=sqlite3_prepare_v2(uchwyt,tekst,tekst.Length,out instrukcja,IntPtr.Zero))==6&&Zaczekaj(ref czekanie)){}
                if(wynik!=0)throw new InvalidOperationException(Blad());
                if(instrukcja!=IntPtr.Zero&&polecenia.Count<LimitPolecen){polecenia[sql]=instrukcja;zapamietana=true;}
            }
            for(int i=0;i<argumenty.Length;i++) {
                object wartosc=argumenty[i]; int kod;
                if(wartosc==null)kod=sqlite3_bind_null(instrukcja,i+1);
                else if(wartosc is double || wartosc is float)kod=sqlite3_bind_double(instrukcja,i+1,Convert.ToDouble(wartosc,CultureInfo.InvariantCulture));
                else if(wartosc is long || wartosc is int || wartosc is bool)kod=sqlite3_bind_int64(instrukcja,i+1,Convert.ToInt64(wartosc));
                else { byte[] bajty=Utf8(Convert.ToString(wartosc,CultureInfo.InvariantCulture));kod=sqlite3_bind_text(instrukcja,i+1,bajty,bajty.Length-1,new IntPtr(-1)); }
                if(kod!=0)throw new InvalidOperationException(Blad());
            }
            List<object[]> wiersze=new List<object[]>();
            while((wynik=sqlite3_step(instrukcja))==100||(wynik==6&&wiersze.Count==0&&Zaczekaj(ref czekanie)&&sqlite3_reset(instrukcja)>=0)) {
                if(wynik==6)continue;
                object[] wiersz=new object[sqlite3_column_count(instrukcja)];
                for(int i=0;i<wiersz.Length;i++) {
                    int typ=sqlite3_column_type(instrukcja,i);
                    wiersz[i]=typ==5?null:typ==1?(object)sqlite3_column_int64(instrukcja,i):typ==2?(object)sqlite3_column_double(instrukcja,i):Tekst(sqlite3_column_text(instrukcja,i),sqlite3_column_bytes(instrukcja,i));
                }
                wiersze.Add(wiersz);
            }
            if(wynik!=101)throw new InvalidOperationException(Blad());return wiersze;
        } finally { if(instrukcja!=IntPtr.Zero){if(zapamietana)sqlite3_reset(instrukcja);else sqlite3_finalize(instrukcja);} }
    }
    public void Wykonaj(string sql,params object[] argumenty){ Zapytaj(sql,argumenty); }
    public object Wartosc(string sql,params object[] argumenty){var wynik=Zapytaj(sql,argumenty);return wynik.Count==0?null:wynik[0][0];}
    public void Dispose(){foreach(IntPtr instrukcja in polecenia.Values)sqlite3_finalize(instrukcja);polecenia.Clear();if(uchwyt!=IntPtr.Zero){sqlite3_close_v2(uchwyt);uchwyt=IntPtr.Zero;}}
}
}
