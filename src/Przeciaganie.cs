using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MapaDyskow {
// Przeciąganie bez przenoszenia danych użytkownika:
// - na zewnątrz (Eksplorator, poczta, komunikatory) elementy wychodzą wyłącznie jako KOPIA — źródło nigdy nie jest przenoszone ani usuwane;
// - do aplikacji można upuścić folder lub plik z zewnątrz: Mapa Dysków tylko otwiera jego folder.
// W trakcie przeciągania przeciągane kafelki i wiersze są półprzezroczyste; po upuszczeniu lub anulowaniu wracają do pełnego krycia.
public sealed partial class OknoGlowne {
    internal const double KrycieWPrzeciaganiu=0.5;
    Point poczatekPrzeciagania;Wiersz wcisniety;bool przeciaganieWlasne;

    void PrzygotujPrzeciaganie(){
        foreach(var zrodlo in new Control[]{kafelki,lista}){
            zrodlo.PreviewMouseLeftButtonDown+=(s,e)=>{poczatekPrzeciagania=e.GetPosition(Okno);wcisniety=WierszPod(e.OriginalSource as DependencyObject);};
            zrodlo.PreviewMouseLeftButtonUp+=(s,e)=>wcisniety=null;
            zrodlo.PreviewMouseMove+=(s,e)=>{
                if(wcisniety==null||e.LeftButton!=MouseButtonState.Pressed||przeciaganieWlasne)return;
                Vector ruch=e.GetPosition(Okno)-poczatekPrzeciagania;
                if(Math.Abs(ruch.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(ruch.Y)<SystemParameters.MinimumVerticalDragDistance)return;
                var element=wcisniety;wcisniety=null;Przeciagnij((DependencyObject)s,element);};
        }
        Okno.AllowDrop=true;
        Okno.DragOver+=(s,e)=>{e.Effects=!przeciaganieWlasne?EfektOdczytu(e.Data,e.AllowedEffects):DragDropEffects.None;e.Handled=true;};
        Okno.Drop+=(s,e)=>{if(przeciaganieWlasne)return;var sciezki=SciezkiZPrzeciagania(e.Data);if(sciezki.Count==0)return;e.Effects=EfektOdczytu(e.Data,e.AllowedEffects);e.Handled=true;string folderDoOtwarcia=FolderDlaUpuszczonego(sciezki[0]);if(folderDoOtwarcia!=null)OtworzFolder(folderDoOtwarcia);};
    }

    // Pole ścieżki (np. zakres skanu) przyjmuje upuszczony folder; plik ustawia jego folder.
    internal static void PrzyjmujFolder(TextBox pole){
        pole.AllowDrop=true;
        pole.PreviewDragOver+=(s,e)=>{e.Effects=EfektOdczytu(e.Data,e.AllowedEffects);e.Handled=true;};
        pole.PreviewDrop+=(s,e)=>{var sciezki=SciezkiZPrzeciagania(e.Data);if(sciezki.Count==0)return;string folderDoUstawienia=FolderDlaUpuszczonego(sciezki[0]);if(folderDoUstawienia!=null)pole.Text=folderDoUstawienia;e.Effects=EfektOdczytu(e.Data,e.AllowedEffects);e.Handled=true;};
    }

    // Upuszczenie do aplikacji tylko czyta ścieżkę. Zwracamy Link albo Copy, nigdy Move — Move pozwoliłby źródłu usunąć oryginał.
    internal static DragDropEffects EfektOdczytu(IDataObject dane,DragDropEffects dozwolone){
        if(SciezkiZPrzeciagania(dane).Count==0)return DragDropEffects.None;
        if((dozwolone&DragDropEffects.Link)!=0)return DragDropEffects.Link;
        if((dozwolone&DragDropEffects.Copy)!=0)return DragDropEffects.Copy;
        return DragDropEffects.None;
    }
    static List<string> SciezkiZPrzeciagania(IDataObject dane){
        if(dane==null||!dane.GetDataPresent(DataFormats.FileDrop))return new List<string>();
        var sciezki=dane.GetData(DataFormats.FileDrop) as string[];return sciezki==null?new List<string>():sciezki.Where(p=>!String.IsNullOrEmpty(p)).ToList();
    }
    internal static string FolderDlaUpuszczonego(string sciezka){
        try{if(Directory.Exists(sciezka))return sciezka;if(File.Exists(sciezka))return Path.GetDirectoryName(sciezka);}catch(Exception){}
        return null;
    }

    Wiersz WierszPod(DependencyObject element){
        for(;element!=null;element=element is Visual||element is System.Windows.Media.Media3D.Visual3D?VisualTreeHelper.GetParent(element):LogicalTreeHelper.GetParent(element)){
            var ramka=element as Border;if(ramka!=null&&ramka.Tag is Wiersz)return (Wiersz)ramka.Tag;
            var wiersz=element as DataGridRow;if(wiersz!=null)return wiersz.Item as Wiersz;
            if(element==kafelki||element==lista)return null;
        }
        return null;
    }

    // Zaznaczenie wygrywa, gdy przeciągany element do niego należy; inaczej przeciągamy tylko wskazany element.
    internal List<Wiersz> ElementyDoPrzeciagniecia(Wiersz wskazany){
        var elementy=zaznaczone.Contains(wskazany)?ostatnie.Where(w=>zaznaczone.Contains(w)).ToList():new List<Wiersz>{wskazany};
        return elementy.Where(w=>(w.Rodzaj=="plik"&&File.Exists(w.Sciezka))||(w.Rodzaj=="folder"&&Directory.Exists(w.Sciezka))).ToList();
    }

    internal static DataObject DaneKopii(IEnumerable<string> sciezki){
        var pliki=new StringCollection();pliki.AddRange(sciezki.ToArray());
        var dane=new DataObject();dane.SetFileDropList(pliki);
        // Eksplorator czyta „Preferred DropEffect”; 1 = DROPEFFECT_COPY, więc wklejenie i upuszczenie zawsze kopiują.
        dane.SetData("Preferred DropEffect",new MemoryStream(BitConverter.GetBytes(1)));
        return dane;
    }

    void Przeciagnij(DependencyObject zrodlo,Wiersz wskazany){
        var elementy=ElementyDoPrzeciagniecia(wskazany);if(elementy.Count==0)return;
        var wizualne=ElementyWizualne(elementy);
        przeciaganieWlasne=true;
        try{
            UstawKrycie(wizualne,KrycieWPrzeciaganiu);
            // Dozwolona jest tylko kopia: cel nie może przenieść ani usunąć pliku źródłowego.
            DragDrop.DoDragDrop(zrodlo,DaneKopii(elementy.Select(w=>w.Sciezka)),DragDropEffects.Copy);
        }finally{
            UstawKrycie(wizualne,1);przeciaganieWlasne=false;
        }
    }

    List<UIElement> ElementyWizualne(List<Wiersz> elementy){
        var szukane=new HashSet<Wiersz>(elementy);var wynik=new List<UIElement>();
        foreach(var w in elementy){var wiersz=lista.ItemContainerGenerator.ContainerFromItem(w) as DataGridRow;if(wiersz!=null)wynik.Add(wiersz);}
        ZbierzKafelki(kafelki,szukane,wynik);
        return wynik;
    }
    static void ZbierzKafelki(DependencyObject element,HashSet<Wiersz> szukane,List<UIElement> wynik){
        var ramka=element as Border;if(ramka!=null&&ramka.Tag is Wiersz&&szukane.Contains((Wiersz)ramka.Tag)){wynik.Add(ramka);return;}
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(element);i++)ZbierzKafelki(VisualTreeHelper.GetChild(element,i),szukane,wynik);
    }
    static void UstawKrycie(List<UIElement> elementy,double krycie){foreach(var e in elementy)e.Opacity=krycie;}
}
}
