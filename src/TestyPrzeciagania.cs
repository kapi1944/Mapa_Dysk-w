using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Interop;

namespace MapaDyskow {
// Przeciąganie wychodzi wyłącznie jako kopia, upuszczenie do aplikacji nigdy nie zgadza się na przeniesienie,
// a okno w trakcie przesuwania jest półprzezroczyste i potem wraca do pełnego krycia.
public static class TestyPrzeciagania {
    static void Wymagaj(bool warunek,string opis){if(!warunek)throw new InvalidOperationException("TEST: "+opis);}
    public static void Uruchom(string katalog,List<string> wyniki){
        string zakres=Path.Combine(katalog,"przeciaganie");Directory.CreateDirectory(zakres);
        string plik=Path.Combine(zakres,"dokument.txt");File.WriteAllText(plik,"treść");

        var dane=OknoGlowne.DaneKopii(new[]{plik,zakres});
        var lista=dane.GetData(DataFormats.FileDrop) as string[];
        Wymagaj(lista!=null&&lista.Length==2&&lista[0]==plik&&lista[1]==zakres,"Przeciągane elementy trafiają do listy plików");
        var efekt=dane.GetData("Preferred DropEffect") as MemoryStream;
        Wymagaj(efekt!=null&&BitConverter.ToInt32(efekt.ToArray(),0)==1,"Eksplorator dostaje preferowany efekt: kopia");

        Wymagaj(OknoGlowne.FolderDlaUpuszczonego(zakres)==zakres,"Upuszczony folder otwiera się sam");
        Wymagaj(OknoGlowne.FolderDlaUpuszczonego(plik)==zakres,"Upuszczony plik wskazuje swój folder");
        Wymagaj(OknoGlowne.FolderDlaUpuszczonego(Path.Combine(zakres,"nie-ma.txt"))==null,"Nieistniejąca ścieżka niczego nie otwiera");

        var wszystkie=DragDropEffects.Copy|DragDropEffects.Move|DragDropEffects.Link;
        Wymagaj(OknoGlowne.EfektOdczytu(dane,wszystkie)==DragDropEffects.Link,"Upuszczenie do aplikacji tylko odczytuje ścieżkę");
        Wymagaj(OknoGlowne.EfektOdczytu(dane,DragDropEffects.Copy|DragDropEffects.Move)==DragDropEffects.Copy,"Bez Link aplikacja wybiera kopię");
        Wymagaj(OknoGlowne.EfektOdczytu(dane,DragDropEffects.Move)==DragDropEffects.None,"Aplikacja nigdy nie przyjmuje przeniesienia");
        Wymagaj(OknoGlowne.EfektOdczytu(new DataObject(DataFormats.Text,"tekst"),wszystkie)==DragDropEffects.None,"Tekst bez ścieżek jest odrzucany");

        var okno=new Window {Width=200,Height=120,Left=-4000,Top=-4000,ShowActivated=false,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual};
        okno.Show();
        try{
            var uchwyt=new WindowInteropHelper(okno).Handle;
            Oprawa.Zastosuj(okno);
            Wymagaj(!Oprawa.CzyWarstwowe(uchwyt),"Okno startuje nieprzezroczyste");
            Oprawa.UstawKrycie(uchwyt,Oprawa.KrycieWRuchu);
            Wymagaj(Oprawa.CzyWarstwowe(uchwyt),"Przesuwane okno staje się półprzezroczyste");
            // WPF próbuje zdjąć styl warstwowy przy kolejnym renderowaniu; w trakcie przesuwania ma on przetrwać.
            var ramka=new System.Windows.Threading.DispatcherFrame();var zegar=new System.Windows.Threading.DispatcherTimer {Interval=TimeSpan.FromMilliseconds(400)};zegar.Tick+=(s,e)=>{zegar.Stop();ramka.Continue=false;};zegar.Start();System.Windows.Threading.Dispatcher.PushFrame(ramka);
            Wymagaj(Oprawa.CzyWarstwowe(uchwyt),"Półprzezroczystość trwa przez całe przesuwanie");
            Oprawa.UstawKrycie(uchwyt,255);
            Wymagaj(!Oprawa.CzyWarstwowe(uchwyt),"Po upuszczeniu okno wraca do pełnego krycia");
            Wymagaj(Program.Zasoby==null||okno.Resources==Program.Zasoby,"Każde okno dostaje wspólne style palety");
            Wymagaj(!Oprawa.CzyWarstwowe(uchwyt),"Oprawa okna nie zostawia go półprzezroczystego");
        }finally{okno.Close();}
        // Okna testów stoją poza ekranem i nie łapią kliknięć; zapis poza katalogiem próby jest odrzucany.
        Wymagaj(Program.TrybTestowy,"Testy działają w trybie testowym");
        var probne=new Window {Width=300,Height=200,ShowActivated=false,ShowInTaskbar=false};Program.PozaEkranem(probne);
        Wymagaj(probne.Left+probne.Width<SystemParameters.VirtualScreenLeft&&probne.Top+probne.Height<SystemParameters.VirtualScreenTop,"Okno testowe stoi poza wszystkimi ekranami");
        string poza=Path.GetDirectoryName(katalog.TrimEnd('\\'));bool odrzucono=false;
        try{OperacjePlikowe.NowyFolder(poza);}catch(InvalidOperationException){odrzucono=true;}
        Wymagaj(odrzucono&&!Directory.Exists(Path.Combine(poza,"Nowy folder")),"Test nie utworzy folderu poza katalogiem próby");
        wyniki.Add("Przeciąganie jako kopia i półprzezroczystość okna przy przesuwaniu");
    }
}
}
