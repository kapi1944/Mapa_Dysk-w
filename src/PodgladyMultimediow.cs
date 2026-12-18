using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MapaDyskow {
// Podglądy pozycji w trybie duplikatów: miniatury zdjęć i filmów oraz przebieg (waveform) plików audio.
// Generowane wyłącznie dla widocznych wierszy, poza wątkiem UI, z anulowaniem i ograniczoną równoległością.
public static class PodgladyMultimediow {
    public const double SkalaMinimalna=40,SkalaMaksymalna=320,SkalaDomyslna=96,KrokKola=16;
    public const int LiczbaPasmFali=180,LimitPamieci=300;
    public static event Action<double> ZmianaSkali;
    static System.Windows.Threading.DispatcherTimer zapisSkali;

    public static double Ogranicz(double wartosc){if(Double.IsNaN(wartosc)||wartosc<=0)return SkalaDomyslna;return Math.Round(Math.Max(SkalaMinimalna,Math.Min(SkalaMaksymalna,wartosc)));}
    public static double Skala {get{return Ogranicz(Kafelki.Ustawienia.SkalaMiniaturDuplikatow);}}
    public static double SkalaPoKole(double skala,int delta){return Ogranicz(skala+(delta>0?KrokKola:delta<0?-KrokKola:0));}
    public static double WysokoscWiersza(double skala){return Ogranicz(skala)+8;}
    // Pole 16:9 mieści kadr filmu i przebieg audio; zdjęcia pionowe są wyśrodkowane.
    public static double SzerokoscKolumny(double skala){return Math.Round(Ogranicz(skala)*16/9)+12;}
    public static void UstawSkale(double wartosc){
        double nowa=Ogranicz(wartosc);if(nowa==Skala&&Kafelki.Ustawienia.SkalaMiniaturDuplikatow==nowa)return;Kafelki.Ustawienia.SkalaMiniaturDuplikatow=nowa;
        if(Application.Current!=null&&Application.Current.Dispatcher.CheckAccess()){if(zapisSkali==null){zapisSkali=new System.Windows.Threading.DispatcherTimer {Interval=TimeSpan.FromMilliseconds(400)};zapisSkali.Tick+=(s,e)=>{zapisSkali.Stop();ZapiszCicho();};Application.Current.Exit+=(s,e)=>{if(zapisSkali.IsEnabled){zapisSkali.Stop();ZapiszCicho();}};}zapisSkali.Stop();zapisSkali.Start();}
        var zdarzenie=ZmianaSkali;if(zdarzenie!=null)zdarzenie(nowa);
    }
    public static void ZatrzymajZapis(){if(zapisSkali!=null)zapisSkali.Stop();}
    static void ZapiszCicho(){try{Kafelki.Zapisz();}catch(IOException){}catch(UnauthorizedAccessException){}}
    // Rozmiar dekodowania w pikselach urządzenia: kilka progów, żeby skalowanie nie generowało miniatur dla każdego piksela.
    public static int Kubelek(double piksele){return piksele<=72?96:piksele<=144?192:piksele<=256?320:512;}
    public static string Typ(string sciezka){if(String.IsNullOrEmpty(sciezka))return null;string typ=Kafelki.Kategoria(new Wiersz {Rodzaj="plik",Sciezka=sciezka});return typ=="Zdjęcie"||typ=="Film"||typ=="Audio"?typ:null;}

    // Pasek: „Miniatury” + suwak + wartość + szybkie rozmiary. Zsynchronizowany ze wszystkimi oknami przez ZmianaSkali.
    public static FrameworkElement Sterowanie(){
        var panel=new WrapPanel {VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,0,0)};
        panel.Children.Add(new TextBlock {Text="Miniatury",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,6,0),Foreground=Program.Kolor("#DFD2BF")});
        var suwak=new Slider {Minimum=SkalaMinimalna,Maximum=SkalaMaksymalna,Width=150,SmallChange=4,LargeChange=KrokKola,TickFrequency=KrokKola,IsSnapToTickEnabled=false,VerticalAlignment=VerticalAlignment.Center,Value=Skala,ToolTip="Wielkość miniatur (Ctrl + kółko myszy nad listą)"};
        var opis=new TextBlock {Width=52,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,4,0),Foreground=Program.Kolor("#DFD2BF"),Text=Skala.ToString("0")+" px"};
        panel.Children.Add(suwak);panel.Children.Add(opis);
        foreach(var para in new[]{Tuple.Create("S",64.0),Tuple.Create("M",128.0),Tuple.Create("L",224.0)}){var rozmiar=para.Item2;var przycisk=Program.Przycisk(para.Item1,()=>UstawSkale(rozmiar));przycisk.Padding=new Thickness(7,2,7,2);przycisk.ToolTip=rozmiar.ToString("0")+" px";panel.Children.Add(przycisk);}
        bool synchronizacja=false;suwak.ValueChanged+=(s,e)=>{if(synchronizacja)return;UstawSkale(e.NewValue);};
        Action<double> zmiana=wartosc=>{synchronizacja=true;suwak.Value=wartosc;synchronizacja=false;opis.Text=wartosc.ToString("0")+" px";};
        panel.Loaded+=(s,e)=>{ZmianaSkali-=zmiana;ZmianaSkali+=zmiana;zmiana(Skala);};panel.Unloaded+=(s,e)=>ZmianaSkali-=zmiana;
        return panel;
    }
    // Kolumna z podglądem dla DataGrid; szerokość i wysokość wierszy podąża za skalą.
    public static DataGridTemplateColumn Kolumna(DataGrid lista,string naglowek){
        var fabryka=new FrameworkElementFactory(typeof(MiniaturaPozycji));fabryka.SetValue(FrameworkElement.MarginProperty,new Thickness(2,3,2,3));
        var kolumna=new DataGridTemplateColumn {Header=naglowek,CellTemplate=new DataTemplate {VisualTree=fabryka},Width=SzerokoscKolumny(Skala),CanUserSort=false,CanUserResize=false};
        lista.RowHeight=WysokoscWiersza(Skala);return kolumna;
    }
    public static void UstawRozmiar(DataGrid lista,DataGridColumn kolumna,double skala){if(kolumna==null||!lista.Columns.Contains(kolumna))return;kolumna.Width=SzerokoscKolumny(skala);lista.RowHeight=WysokoscWiersza(skala);}
    public static void ObslugaKola(object nadawca,MouseWheelEventArgs e){if((Keyboard.Modifiers&ModifierKeys.Control)==0)return;e.Handled=true;UstawSkale(SkalaPoKole(Skala,e.Delta));}

    // ---------- pamięć podręczna ----------
    sealed class Wpis {public string Klucz;public ImageSource Obraz;public long Rozmiar;public long Zmiana;public long Bajty;}
    // Oprócz liczby wpisów pamięć ma limit bajtów (miniatury 512 px po ~0,6 MB każda), żeby 300 dużych obrazów nie zajmowało setek MB.
    public const long LimitBajtow=96L*1024*1024;
    static long sumaBajtow;
    static long Bajty(ImageSource obraz){var bitmapa=obraz as BitmapSource;return bitmapa==null?4096:(long)bitmapa.PixelWidth*bitmapa.PixelHeight*4;}
    internal static long BajtyWPamieci {get{lock(blokada)return sumaBajtow;}}
    static readonly object blokada=new object();
    static readonly Dictionary<string,LinkedListNode<Wpis>> pamiec=new Dictionary<string,LinkedListNode<Wpis>>(StringComparer.OrdinalIgnoreCase);
    static readonly LinkedList<Wpis> kolejnosc=new LinkedList<Wpis>();
    static readonly SemaphoreSlim pracownicyObrazow=new SemaphoreSlim(2),pracownicyAudio=new SemaphoreSlim(1);
    public static int LiczbaWpisow {get{lock(blokada)return pamiec.Count;}}
    public static string Klucz(string sciezka,string typ,int kubelek){return typ=="Audio"?sciezka+"|fala":sciezka+"|"+kubelek;}
    static bool Odczytaj(string klucz,long rozmiar,long zmiana,out ImageSource obraz){lock(blokada){LinkedListNode<Wpis> wezel;obraz=null;if(!pamiec.TryGetValue(klucz,out wezel))return false;if(wezel.Value.Rozmiar!=rozmiar||wezel.Value.Zmiana!=zmiana){kolejnosc.Remove(wezel);pamiec.Remove(klucz);sumaBajtow-=wezel.Value.Bajty;return false;}kolejnosc.Remove(wezel);kolejnosc.AddFirst(wezel);obraz=wezel.Value.Obraz;return true;}}
    static void Zapamietaj(string klucz,long rozmiar,long zmiana,ImageSource obraz){lock(blokada){LinkedListNode<Wpis> stary;if(pamiec.TryGetValue(klucz,out stary)){kolejnosc.Remove(stary);pamiec.Remove(klucz);sumaBajtow-=stary.Value.Bajty;}long bajty=Bajty(obraz);var wezel=kolejnosc.AddFirst(new Wpis {Klucz=klucz,Obraz=obraz,Rozmiar=rozmiar,Zmiana=zmiana,Bajty=bajty});pamiec[klucz]=wezel;sumaBajtow+=bajty;while(pamiec.Count>LimitPamieci||(sumaBajtow>LimitBajtow&&pamiec.Count>1)){var ostatni=kolejnosc.Last;kolejnosc.RemoveLast();pamiec.Remove(ostatni.Value.Klucz);sumaBajtow-=ostatni.Value.Bajty;}}}

    // Zwraca zamrożony ImageSource albo null (brak pliku, brak kodeka, plik w chmurze itp.). Nie modyfikuje pliku.
    public static async Task<ImageSource> Pobierz(string sciezka,string typ,int kubelek,CancellationToken token){
        token.ThrowIfCancellationRequested();if(typ==null)return null;
        var pracownicy=typ=="Audio"?pracownicyAudio:pracownicyObrazow;await pracownicy.WaitAsync(token).ConfigureAwait(false);
        try{return await Task.Run(()=>{
            token.ThrowIfCancellationRequested();FileInfo plik;try{plik=new FileInfo(sciezka);if(!plik.Exists)return null;}catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}catch(ArgumentException){return null;}catch(NotSupportedException){return null;}
            // Offline/pliki tylko w chmurze: nie wymuszamy pobierania danych dla samego podglądu.
            if((plik.Attributes&FileAttributes.Offline)!=0||(((int)plik.Attributes)&0x440000)!=0)return null;
            long rozmiar=plik.Length,zmiana=plik.LastWriteTimeUtc.Ticks;string klucz=Klucz(sciezka,typ,kubelek);ImageSource gotowy;
            if(Odczytaj(klucz,rozmiar,zmiana,out gotowy))return gotowy;
            ImageSource wynik=null;
            try{
                if(typ=="Audio"){var fala=FalaAudio.Odczytaj(sciezka,LiczbaPasmFali,token);if(fala!=null)wynik=RysujFale(fala.Pasma,fala.Czas);}
                else{wynik=MetadaneWindows.PobierzMiniatureShell(sciezka,kubelek);if(wynik==null&&typ=="Zdjęcie")wynik=DekodujZdjecie(sciezka,rozmiar,kubelek);}
            }catch(OperationCanceledException){throw;}catch(Exception blad){if(blad is OutOfMemoryException)throw;wynik=null;}
            token.ThrowIfCancellationRequested();Zapamietaj(klucz,rozmiar,zmiana,wynik);return wynik;
        },token).ConfigureAwait(false);}finally{pracownicy.Release();}
    }
    static ImageSource DekodujZdjecie(string sciezka,long rozmiar,int kubelek){
        if(rozmiar>256L*1024*1024)return null;
        using(var strumien=new FileStream(sciezka,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            var dekoder=BitmapDecoder.Create(strumien,BitmapCreateOptions.DelayCreation|BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None);var klatka=dekoder.Frames[0];
            strumien.Position=0;var obraz=new BitmapImage();obraz.BeginInit();obraz.CacheOption=BitmapCacheOption.OnLoad;obraz.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
            if(klatka.PixelWidth>=klatka.PixelHeight)obraz.DecodePixelWidth=Math.Min(kubelek,Math.Max(1,klatka.PixelWidth));else obraz.DecodePixelHeight=Math.Min(kubelek,Math.Max(1,klatka.PixelHeight));
            obraz.StreamSource=strumien;obraz.EndInit();obraz.Freeze();return obraz;
        }
    }
    // Przebieg jako grafika wektorowa: ostry przy każdym powiększeniu, bez dodatkowego dekodowania.
    public static DrawingImage RysujFale(float[] pasma,TimeSpan czas){
        const double szerokosc=320,wysokosc=180,srodek=wysokosc/2,margines=10;
        var grupa=new DrawingGroup();
        using(var kontekst=grupa.Open()){
            var tlo=new SolidColorBrush(Color.FromRgb(0x14,0x10,0x0C));tlo.Freeze();kontekst.DrawRectangle(tlo,null,new Rect(0,0,szerokosc,wysokosc));
            var linia=new Pen(new SolidColorBrush(Color.FromArgb(0x55,0x7D,0x91,0xB1)),1);linia.Freeze();kontekst.DrawLine(linia,new Point(0,srodek),new Point(szerokosc,srodek));
            var geometria=new StreamGeometry();
            using(var rysunek=geometria.Open()){
                int n=Math.Max(1,pasma.Length);double krok=szerokosc/n,pasek=Math.Max(1,krok*.72);
                for(int i=0;i<pasma.Length;i++){double wartosc=Math.Max(0,Math.Min(1,pasma[i]));double h=Math.Max(1,wartosc*(srodek-margines));double x=i*krok+(krok-pasek)/2;
                    rysunek.BeginFigure(new Point(x,srodek-h),true,true);rysunek.PolyLineTo(new[]{new Point(x+pasek,srodek-h),new Point(x+pasek,srodek+h),new Point(x,srodek+h)},true,false);}
            }
            geometria.Freeze();
            var wypelnienie=new LinearGradientBrush(Color.FromRgb(0xEB,0xAA,0x52),Color.FromRgb(0xCF,0x8A,0x2E),new Point(0,0),new Point(0,1));wypelnienie.Freeze();
            kontekst.DrawGeometry(wypelnienie,null,geometria);
        }
        grupa.Freeze();var obraz=new DrawingImage(grupa);obraz.Freeze();return obraz;
    }
}

// Wynik analizy audio: amplituda szczytowa w równych odcinkach czasu (0..1, znormalizowana do najgłośniejszego odcinka).
public sealed class FalaAudio {
    public float[] Pasma;public TimeSpan Czas;
    // Krótkie pliki dekodowane są w całości; długie próbkowane skokami (seek), żeby godzinny plik nie blokował podglądu.
    const long PelneDekodowanieDo=8L*60*10000000;const int ProbekNaSkok=3;
    public static FalaAudio Odczytaj(string sciezka,int liczbaPasm,CancellationToken token){
        if(liczbaPasm<1)throw new ArgumentOutOfRangeException("liczbaPasm");
        int com=MF.CoInitializeEx(IntPtr.Zero,0);MF.CzytnikMF czytnik=null;MF.TypMF typ=null,biezacy=null;
        try{
            if(!MF.Uruchom())return null;
            if(MF.MFCreateSourceReaderFromURL(sciezka,IntPtr.Zero,out czytnik)<0||czytnik==null)return null;
            czytnik.SetStreamSelection(MF.WszystkieStrumienie,0);if(czytnik.SetStreamSelection(MF.PierwszyAudio,1)<0)return null;
            if(MF.MFCreateMediaType(out typ)<0||typ==null)return null;
            Guid klucz=MF.TypGlowny,wartosc=MF.Audio;typ.SetGUID(ref klucz,ref wartosc);klucz=MF.Podtyp;wartosc=MF.Pcm;typ.SetGUID(ref klucz,ref wartosc);klucz=MF.BityProbki;typ.SetUINT32(ref klucz,16);
            if(czytnik.SetCurrentMediaType(MF.PierwszyAudio,IntPtr.Zero,typ)<0)return null;
            if(czytnik.GetCurrentMediaType(MF.PierwszyAudio,out biezacy)<0||biezacy==null)return null;
            uint kanaly,czestotliwosc,bity;klucz=MF.Kanaly;if(biezacy.GetUINT32(ref klucz,out kanaly)<0||kanaly==0)return null;klucz=MF.Czestotliwosc;if(biezacy.GetUINT32(ref klucz,out czestotliwosc)<0||czestotliwosc==0)return null;klucz=MF.BityProbki;if(biezacy.GetUINT32(ref klucz,out bity)<0||bity!=16)return null;
            long czas=0;var wartoscCzasu=new MF.Wariant();klucz=MF.CzasTrwania;try{if(czytnik.GetPresentationAttribute(MF.ZrodloMediow,ref klucz,out wartoscCzasu)>=0&&(wartoscCzasu.Typ==21||wartoscCzasu.Typ==20))czas=wartoscCzasu.Dluga;}finally{MF.PropVariantClear(ref wartoscCzasu);}
            var szczyty=new float[liczbaPasm];bool cokolwiek=false;
            Action<MF.ProbkaMF,long,int> przetworz=(probka,znacznik,wymuszonePasmo)=>{
                MF.BuforMF bufor=null;IntPtr dane=IntPtr.Zero;
                try{if(probka.ConvertToContiguousBuffer(out bufor)<0||bufor==null)return;int maks,dlugosc;if(bufor.Lock(out dane,out maks,out dlugosc)<0)return;
                    try{int ramki=dlugosc/(2*(int)kanaly);if(ramki<=0)return;var probki=new short[ramki*(int)kanaly];Marshal.Copy(dane,probki,0,probki.Length);cokolwiek=true;
                        for(int r=0;r<ramki;r++){int pasmo=wymuszonePasmo;if(pasmo<0){long t=znacznik+(long)r*10000000L/czestotliwosc;pasmo=czas>0?(int)Math.Min(liczbaPasm-1,Math.Max(0,t*liczbaPasm/czas)):0;}
                            int szczyt=0;for(int k=0;k<kanaly;k++){int v=probki[r*(int)kanaly+k];if(v<0)v=-v;if(v>szczyt)szczyt=v;}float w=szczyt/32768f;if(w>szczyty[pasmo])szczyty[pasmo]=w;}
                    }finally{bufor.Unlock();}
                }finally{if(bufor!=null)Marshal.ReleaseComObject(bufor);}
            };
            if(czas>0&&czas<=PelneDekodowanieDo){
                while(true){token.ThrowIfCancellationRequested();uint strumien,flagi;long znacznik;MF.ProbkaMF probka;if(czytnik.ReadSample(MF.PierwszyAudio,0,out strumien,out flagi,out znacznik,out probka)<0)break;
                    try{if(probka!=null)przetworz(probka,znacznik,-1);}finally{if(probka!=null)Marshal.ReleaseComObject(probka);}if((flagi&MF.KoniecStrumienia)!=0||(flagi&MF.BladStrumienia)!=0)break;}
            }else if(czas>0){
                Guid formatCzasu=Guid.Empty;
                for(int i=0;i<liczbaPasm;i++){token.ThrowIfCancellationRequested();var pozycja=new MF.Wariant {Typ=20,Dluga=czas*i/liczbaPasm};if(czytnik.SetCurrentPosition(ref formatCzasu,ref pozycja)<0)continue;
                    for(int p=0;p<ProbekNaSkok;p++){uint strumien,flagi;long znacznik;MF.ProbkaMF probka;if(czytnik.ReadSample(MF.PierwszyAudio,0,out strumien,out flagi,out znacznik,out probka)<0)break;
                        try{if(probka!=null)przetworz(probka,znacznik,i);}finally{if(probka!=null)Marshal.ReleaseComObject(probka);}if((flagi&(MF.KoniecStrumienia|MF.BladStrumienia))!=0)break;}}
            }else{
                // Nieznany czas: dekodujemy maksymalnie limit pełnego dekodowania i rozkładamy wynik na pasma po fakcie.
                var lista=new List<float>();long ostatni=0;
                while(true){token.ThrowIfCancellationRequested();uint strumien,flagi;long znacznik;MF.ProbkaMF probka;if(czytnik.ReadSample(MF.PierwszyAudio,0,out strumien,out flagi,out znacznik,out probka)<0)break;
                    try{if(probka!=null){Array.Clear(szczyty,0,szczyty.Length);przetworz(probka,znacznik,0);lista.Add(szczyty[0]);ostatni=znacznik;}}finally{if(probka!=null)Marshal.ReleaseComObject(probka);}
                    if((flagi&(MF.KoniecStrumienia|MF.BladStrumienia))!=0||ostatni>PelneDekodowanieDo)break;}
                Array.Clear(szczyty,0,szczyty.Length);for(int i=0;i<lista.Count;i++){int pasmo=(int)((long)i*liczbaPasm/Math.Max(1,lista.Count));if(lista[i]>szczyty[pasmo])szczyty[pasmo]=lista[i];}czas=ostatni;
            }
            if(!cokolwiek)return null;
            return new FalaAudio {Pasma=Normalizuj(szczyty),Czas=TimeSpan.FromTicks(Math.Max(0,czas))};
        }catch(COMException){return null;}catch(InvalidCastException){return null;}
        finally{if(biezacy!=null)Marshal.ReleaseComObject(biezacy);if(typ!=null)Marshal.ReleaseComObject(typ);if(czytnik!=null)Marshal.ReleaseComObject(czytnik);if(com>=0)MF.CoUninitialize();}
    }
    public static float[] Normalizuj(float[] szczyty){var wynik=new float[szczyty.Length];float maks=0;foreach(float s in szczyty)if(s>maks)maks=s;if(maks<=0.0005f)return wynik;for(int i=0;i<szczyty.Length;i++)wynik[i]=Math.Min(1f,szczyty[i]/maks);return wynik;}

    // Minimalne deklaracje Media Foundation (Windows 7+). Kolejność metod odpowiada vtable; nieużywane sloty są zaślepkami.
    static class MF {
        public const uint PierwszyAudio=0xFFFFFFFD,WszystkieStrumienie=0xFFFFFFFE,ZrodloMediow=0xFFFFFFFF,BladStrumienia=0x1,KoniecStrumienia=0x2;
        public static readonly Guid TypGlowny=new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"),Podtyp=new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"),Audio=new Guid("73647561-0000-0010-8000-00AA00389B71"),Pcm=new Guid("00000001-0000-0010-8000-00AA00389B71");
        public static readonly Guid Kanaly=new Guid("37e48bf5-645e-4c5b-89de-ada9e29b696a"),Czestotliwosc=new Guid("5faeeae7-0290-4c31-9e8a-c534f68d9dba"),BityProbki=new Guid("f2deb57f-40fa-4764-aa33-ed4f2d1ff669"),CzasTrwania=new Guid("6c990d33-bb8e-477a-8598-0d5d96fcd88a");
        static int stan;static readonly object blokadaStartu=new object();
        public static bool Uruchom(){lock(blokadaStartu){if(stan==0){try{stan=MFStartup(0x00020070,1)>=0?1:-1;}catch(DllNotFoundException){stan=-1;}catch(EntryPointNotFoundException){stan=-1;}}return stan>0;}}
        [StructLayout(LayoutKind.Explicit,Size=24)] public struct Wariant {[FieldOffset(0)]public ushort Typ;[FieldOffset(8)]public long Dluga;}
        [DllImport("mfplat.dll",ExactSpelling=true)] static extern int MFStartup(int wersja,int flagi);
        [DllImport("mfplat.dll",ExactSpelling=true)] public static extern int MFCreateMediaType(out TypMF typ);
        [DllImport("mfreadwrite.dll",ExactSpelling=true)] public static extern int MFCreateSourceReaderFromURL([MarshalAs(UnmanagedType.LPWStr)]string adres,IntPtr atrybuty,out CzytnikMF czytnik);
        [DllImport("ole32.dll")] public static extern int CoInitializeEx(IntPtr zarezerwowane,uint tryb);
        [DllImport("ole32.dll")] public static extern void CoUninitialize();
        [DllImport("ole32.dll")] public static extern int PropVariantClear(ref Wariant wartosc);
        // IMFSourceReader
        [ComImport,Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface CzytnikMF {
            [PreserveSig]int GetStreamSelection(uint strumien,out int wybrany);
            [PreserveSig]int SetStreamSelection(uint strumien,int wybrany);
            [PreserveSig]int GetNativeMediaType(uint strumien,uint indeks,out TypMF typ);
            [PreserveSig]int GetCurrentMediaType(uint strumien,out TypMF typ);
            [PreserveSig]int SetCurrentMediaType(uint strumien,IntPtr zarezerwowane,TypMF typ);
            [PreserveSig]int SetCurrentPosition(ref Guid formatCzasu,ref Wariant pozycja);
            [PreserveSig]int ReadSample(uint strumien,uint sterowanie,out uint faktycznyStrumien,out uint flagi,out long znacznik,out ProbkaMF probka);
            [PreserveSig]int Flush(uint strumien);
            [PreserveSig]int GetServiceForStream(uint strumien,ref Guid usluga,ref Guid interfejs,out IntPtr obiekt);
            [PreserveSig]int GetPresentationAttribute(uint strumien,ref Guid atrybut,out Wariant wartosc);
        }
        // IMFMediaType: 30 metod IMFAttributes; używane GetUINT32 (5), SetUINT32 (19), SetGUID (22).
        [ComImport,Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface TypMF {
            void A01();void A02();void A03();void A04();
            [PreserveSig]int GetUINT32(ref Guid klucz,out uint wartosc);
            void A06();void A07();void A08();void A09();void A10();void A11();void A12();void A13();void A14();void A15();void A16();void A17();void A18();
            [PreserveSig]int SetUINT32(ref Guid klucz,uint wartosc);
            void A20();void A21();
            [PreserveSig]int SetGUID(ref Guid klucz,ref Guid wartosc);
        }
        // IMFSample: 30 metod IMFAttributes + 8 metod próbki przed ConvertToContiguousBuffer.
        [ComImport,Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface ProbkaMF {
            void A01();void A02();void A03();void A04();void A05();void A06();void A07();void A08();void A09();void A10();
            void A11();void A12();void A13();void A14();void A15();void A16();void A17();void A18();void A19();void A20();
            void A21();void A22();void A23();void A24();void A25();void A26();void A27();void A28();void A29();void A30();
            void S01();void S02();void S03();void S04();void S05();void S06();void S07();void S08();
            [PreserveSig]int ConvertToContiguousBuffer(out BuforMF bufor);
        }
        // IMFMediaBuffer
        [ComImport,Guid("045FA593-8799-42b8-BC8D-8968C6453507"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] public interface BuforMF {
            [PreserveSig]int Lock(out IntPtr dane,out int maksymalna,out int biezaca);
            [PreserveSig]int Unlock();
            [PreserveSig]int GetCurrentLength(out int dlugosc);
        }
    }
}

// Komórka podglądu: ikona typu od razu, miniatura/fala po wczytaniu w tle. Działa z wirtualizacją (recykling DataContext).
public sealed class MiniaturaPozycji : Border {
    readonly Image obraz=new Image {Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    readonly IkonaPliku ikona=new IkonaPliku {Width=32,Height=32,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Opacity=.85};
    readonly TextBlock etykieta=new TextBlock {FontSize=10,Foreground=Brushes.White,Margin=new Thickness(4,2,4,2)};
    readonly Border plakietka;
    CancellationTokenSource odwolanie;object biezacy;int wczytanyKubelek;bool trwa;
    public MiniaturaPozycji(){
        Background=Program.Kolor("#1B150F");CornerRadius=new CornerRadius(4);ClipToBounds=true;SnapsToDevicePixels=true;
        RenderOptions.SetBitmapScalingMode(obraz,BitmapScalingMode.HighQuality);
        plakietka=new Border {Background=Program.Kolor("#B01F1811"),CornerRadius=new CornerRadius(3),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(3),Child=etykieta,Visibility=Visibility.Collapsed,IsHitTestVisible=false};
        var siatka=new Grid();siatka.Children.Add(ikona);siatka.Children.Add(obraz);siatka.Children.Add(plakietka);Child=siatka;
        DataContextChanged+=(s,e)=>Odswiez(true);Loaded+=(s,e)=>Odswiez(false);Unloaded+=(s,e)=>Anuluj();
        SizeChanged+=(s,e)=>{if(!trwa&&biezacy!=null&&obraz.Source is BitmapSource&&PodgladyMultimediow.Kubelek(WysokoscUrzadzenia())>wczytanyKubelek)Odswiez(false);};
    }
    void Anuluj(){if(odwolanie!=null){odwolanie.Cancel();odwolanie=null;}trwa=false;}
    double WysokoscUrzadzenia(){double wysokosc=ActualHeight>0?ActualHeight:PodgladyMultimediow.Skala;try{wysokosc*=VisualTreeHelper.GetDpi(this).DpiScaleY;}catch(InvalidOperationException){}return Math.Max(wysokosc,ActualWidth*9/16);}
    async void Odswiez(bool nowyElement){
        var element=DataContext as Wiersz;
        if(nowyElement||!Object.ReferenceEquals(element,biezacy)){Anuluj();obraz.Source=null;plakietka.Visibility=Visibility.Collapsed;ToolTip=null;biezacy=element;wczytanyKubelek=0;ikona.Visibility=Visibility.Visible;ikona.Element=element!=null&&element.Rodzaj!="duplikat"?element:null;}
        if(element==null||!IsLoaded||element.Rodzaj=="folder"||element.Przyklad)return;
        int kubelek=PodgladyMultimediow.Kubelek(WysokoscUrzadzenia());if(obraz.Source!=null&&kubelek<=wczytanyKubelek)return;
        Anuluj();var token=new CancellationTokenSource();odwolanie=token;trwa=true;
        try{
            string sciezka=element.Sciezka;
            if(element.Rodzaj=="duplikat"){long grupa=element.Grupa;sciezka=element.Reprezentant??await Task.Run(()=>ReprezentantGrupy(grupa),token.Token);if(sciezka==null||token.IsCancellationRequested||!Object.ReferenceEquals(element,biezacy))return;element.Reprezentant=sciezka;ikona.Element=new Wiersz {Rodzaj="plik",Sciezka=sciezka,Nazwa=Path.GetFileName(sciezka)};}
            string typ=PodgladyMultimediow.Typ(sciezka);if(typ==null)return;
            var wynik=await PodgladyMultimediow.Pobierz(sciezka,typ,kubelek,token.Token);
            if(token.IsCancellationRequested||!Object.ReferenceEquals(element,biezacy)||wynik==null)return;
            obraz.Source=wynik;wczytanyKubelek=typ=="Audio"?int.MaxValue:kubelek;ikona.Visibility=Visibility.Collapsed;
            ToolTip=Path.GetFileName(sciezka)+(typ=="Audio"?"\nPrzebieg audio (amplituda szczytowa)":"");
            if(typ!="Zdjęcie"){etykieta.Text=typ=="Audio"?"♪ audio":"▶ film";plakietka.Visibility=Visibility.Visible;}
        }catch(OperationCanceledException){}catch(IOException){}catch(UnauthorizedAccessException){}catch(COMException){}
        finally{if(Object.ReferenceEquals(odwolanie,token)){odwolanie=null;trwa=false;}token.Dispose();}
    }
    // Pierwsza dostępna lokalizacja grupy duplikatów (te same bajty, więc dowolna kopia daje ten sam podgląd).
    public static string ReprezentantGrupy(long grupa){
        List<object[]> wiersze;using(var baza=new Baza(Program.Indeks,false))wiersze=baza.Zapytaj("SELECT sciezka FROM lokalizacje_duplikatow WHERE grupa=? ORDER BY sciezka LIMIT 5",grupa);
        string pierwsza=null;foreach(var r in wiersze){string sciezka=Convert.ToString(r[0]);if(pierwsza==null)pierwsza=sciezka;try{if(File.Exists(sciezka))return sciezka;}catch(IOException){}catch(UnauthorizedAccessException){}}
        return pierwsza;
    }
}
}
