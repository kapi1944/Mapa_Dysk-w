using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MapaDyskow {
// Podglądy w trybie duplikatów: skala, progi dekodowania, cache, miniatura zdjęcia i przebieg audio (sztuczny WAV).
public static class TestyPodgladow {
    static void Wymagaj(bool warunek,string opis){TestyOperacji.Wymagaj(warunek,"Podglądy: "+opis);}
    // 16-bit PCM mono 8 kHz: pierwsza połowa cisza, druga sinus o pełnej amplitudzie.
    public static void ZapiszWav(string sciezka,int sekundy){
        const int czestotliwosc=8000;int probki=czestotliwosc*sekundy;var dane=new byte[probki*2];
        for(int i=probki/2;i<probki;i++){short v=(short)(Math.Sin(2*Math.PI*440*i/czestotliwosc)*30000);dane[2*i]=(byte)(v&0xFF);dane[2*i+1]=(byte)((v>>8)&0xFF);}
        using(var plik=new FileStream(sciezka,FileMode.CreateNew,FileAccess.Write))using(var zapis=new BinaryWriter(plik)){
            zapis.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));zapis.Write(36+dane.Length);zapis.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));zapis.Write(16);zapis.Write((short)1);zapis.Write((short)1);zapis.Write(czestotliwosc);zapis.Write(czestotliwosc*2);zapis.Write((short)2);zapis.Write((short)16);
            zapis.Write(System.Text.Encoding.ASCII.GetBytes("data"));zapis.Write(dane.Length);zapis.Write(dane);}
    }
    static void ZapiszPng(string sciezka,int szerokosc,int wysokosc,byte jasnosc){var obraz=BitmapSource.Create(szerokosc,wysokosc,96,96,PixelFormats.Bgra32,null,Enumerable.Repeat(jasnosc,szerokosc*wysokosc*4).ToArray(),szerokosc*4);var koder=new PngBitmapEncoder();koder.Frames.Add(BitmapFrame.Create(obraz));using(var cel=new FileStream(sciezka,FileMode.Create,FileAccess.Write))koder.Save(cel);}
    public static void Uruchom(string katalog,List<string> wyniki){
        double zapamietana=Kafelki.Ustawienia.SkalaMiniaturDuplikatow;
        try{
            Wymagaj(PodgladyMultimediow.Ogranicz(0)==PodgladyMultimediow.SkalaDomyslna&&PodgladyMultimediow.Ogranicz(Double.NaN)==PodgladyMultimediow.SkalaDomyslna&&PodgladyMultimediow.Ogranicz(5)==PodgladyMultimediow.SkalaMinimalna&&PodgladyMultimediow.Ogranicz(9999)==PodgladyMultimediow.SkalaMaksymalna,"Ograniczenie skali");
            Wymagaj(PodgladyMultimediow.SkalaPoKole(96,120)==112&&PodgladyMultimediow.SkalaPoKole(96,-120)==80&&PodgladyMultimediow.SkalaPoKole(PodgladyMultimediow.SkalaMaksymalna,120)==PodgladyMultimediow.SkalaMaksymalna,"Ctrl+kółko");
            Wymagaj(PodgladyMultimediow.Kubelek(40)==96&&PodgladyMultimediow.Kubelek(100)==192&&PodgladyMultimediow.Kubelek(200)==320&&PodgladyMultimediow.Kubelek(600)==512,"Progi dekodowania");
            Wymagaj(PodgladyMultimediow.SzerokoscKolumny(180)>PodgladyMultimediow.SzerokoscKolumny(96)&&PodgladyMultimediow.WysokoscWiersza(96)==104,"Rozmiar kolumny i wiersza");
            Wymagaj(new Wyglad().SkalaMiniaturDuplikatow==PodgladyMultimediow.SkalaDomyslna,"Domyślna skala w nowym wyglądzie");
            var odczyt=Program.Json.Deserialize<Wyglad>(Program.Json.Serialize(new Wyglad {SkalaMiniaturDuplikatow=200}));Wymagaj(odczyt.SkalaMiniaturDuplikatow==200,"Trwałość skali w wyglad.json");
            Wymagaj(Program.Json.Deserialize<Wyglad>("{}").SkalaMiniaturDuplikatow==PodgladyMultimediow.SkalaDomyslna,"Stary wyglad.json bez pola");
            double odebrana=0;Action<double> sluchacz=s=>odebrana=s;PodgladyMultimediow.ZmianaSkali+=sluchacz;try{PodgladyMultimediow.UstawSkale(150);}finally{PodgladyMultimediow.ZmianaSkali-=sluchacz;}Wymagaj(odebrana==150&&PodgladyMultimediow.Skala==150,"Zdarzenie zmiany skali");
            Wymagaj(PodgladyMultimediow.Typ("a.JPG")=="Zdjęcie"&&PodgladyMultimediow.Typ("a.mkv")=="Film"&&PodgladyMultimediow.Typ("a.flac")=="Audio"&&PodgladyMultimediow.Typ("a.pdf")==null&&PodgladyMultimediow.Typ(null)==null,"Rozpoznanie typu podglądu");
            var znormalizowane=FalaAudio.Normalizuj(new[]{0f,.25f,.5f});Wymagaj(znormalizowane[2]==1f&&Math.Abs(znormalizowane[1]-.5f)<.001f&&FalaAudio.Normalizuj(new float[3]).All(v=>v==0),"Normalizacja przebiegu");
            var rysunek=PodgladyMultimediow.RysujFale(new[]{0f,.5f,1f},TimeSpan.FromSeconds(3));Wymagaj(rysunek.IsFrozen&&rysunek.Width>0&&rysunek.Height>0,"Przebieg jako zamrożony DrawingImage");

            string folder=Path.Combine(katalog,"podglady");Directory.CreateDirectory(folder);
            string zdjecie=Path.Combine(folder,"zdjęcie podglądu.png");ZapiszPng(zdjecie,64,40,90);
            var pierwszy=PodgladyMultimediow.Pobierz(zdjecie,"Zdjęcie",192,CancellationToken.None).GetAwaiter().GetResult() as BitmapSource;
            Wymagaj(pierwszy!=null&&pierwszy.IsFrozen&&pierwszy.PixelWidth>0,"Miniatura zdjęcia");
            Wymagaj(Object.ReferenceEquals(pierwszy,PodgladyMultimediow.Pobierz(zdjecie,"Zdjęcie",192,CancellationToken.None).GetAwaiter().GetResult()),"Cache RAM miniatury");
            Thread.Sleep(20);ZapiszPng(zdjecie,96,96,200);File.SetLastWriteTimeUtc(zdjecie,DateTime.UtcNow.AddMinutes(1));
            Wymagaj(!Object.ReferenceEquals(pierwszy,PodgladyMultimediow.Pobierz(zdjecie,"Zdjęcie",192,CancellationToken.None).GetAwaiter().GetResult()),"Unieważnienie cache po zmianie pliku");
            Wymagaj(PodgladyMultimediow.Pobierz(Path.Combine(folder,"brak.png"),"Zdjęcie",192,CancellationToken.None).GetAwaiter().GetResult()==null,"Brak pliku bez wyjątku");
            using(var anuluj=new CancellationTokenSource()){anuluj.Cancel();bool anulowano=false;try{PodgladyMultimediow.Pobierz(zdjecie,"Zdjęcie",320,anuluj.Token).GetAwaiter().GetResult();}catch(OperationCanceledException){anulowano=true;}Wymagaj(anulowano,"Anulowanie żądania");}
            string uszkodzone=Path.Combine(folder,"uszkodzone");Directory.CreateDirectory(uszkodzone);for(int i=0;i<PodgladyMultimediow.LimitPamieci+20;i++){string plik=Path.Combine(uszkodzone,"uszkodzony-"+i+".png");File.WriteAllBytes(plik,new byte[]{1,2,3});Wymagaj(PodgladyMultimediow.Pobierz(plik,"Zdjęcie",96,CancellationToken.None).GetAwaiter().GetResult()==null,"Uszkodzone zdjęcie bez wyjątku");}
            Wymagaj(PodgladyMultimediow.LiczbaWpisow<=PodgladyMultimediow.LimitPamieci,"Limit pamięci podręcznej");

            string wav=Path.Combine(folder,"przebieg.wav");ZapiszWav(wav,2);
            var fala=FalaAudio.Odczytaj(wav,PodgladyMultimediow.LiczbaPasmFali,CancellationToken.None);
            Wymagaj(fala!=null&&fala.Pasma.Length==PodgladyMultimediow.LiczbaPasmFali,"Dekodowanie WAV przez Media Foundation");
            int polowa=fala.Pasma.Length/2;Wymagaj(fala.Pasma.Take(polowa-5).Max()<.05f&&fala.Pasma.Skip(polowa+5).Min()>.5f&&fala.Czas.TotalSeconds>1.9&&fala.Czas.TotalSeconds<2.1,"Kształt przebiegu: cisza, potem ton");
            var obrazFali=PodgladyMultimediow.Pobierz(wav,"Audio",96,CancellationToken.None).GetAwaiter().GetResult();Wymagaj(obrazFali is DrawingImage&&obrazFali.IsFrozen,"Podgląd audio jako przebieg");
            Wymagaj(Object.ReferenceEquals(obrazFali,PodgladyMultimediow.Pobierz(wav,"Audio",512,CancellationToken.None).GetAwaiter().GetResult()),"Jeden przebieg dla każdej skali");
            string zepsuty=Path.Combine(folder,"zepsuty.mp3");File.WriteAllBytes(zepsuty,Enumerable.Repeat((byte)7,4096).ToArray());Wymagaj(FalaAudio.Odczytaj(zepsuty,32,CancellationToken.None)==null,"Uszkodzony plik audio bez wyjątku");
            wyniki.Add("Podglądy duplikatów: skala, cache, miniatura zdjęcia, przebieg WAV: OK");
        }finally{PodgladyMultimediow.ZatrzymajZapis();Kafelki.Ustawienia.SkalaMiniaturDuplikatow=zapamietana;}
    }
}
}
