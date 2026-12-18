using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MapaDyskow {
public sealed class Konfiguracja {
    public string plikBazy {get;set;} public int rozmiarStrony {get;set;}
    public double duzyFolderGiB {get;set;} public double bardzoDuzyFolderGiB {get;set;}
    public int stareDaneDni {get;set;} public bool domyslniePokazSystemowe {get;set;} public bool pelneHashePrzyOdswiezaniu {get;set;}
}
public sealed class Wiersz {
    public long Piksele {get{return MetadanePodgladu==null?0:(long)MetadanePodgladu.Szerokosc*MetadanePodgladu.Wysokosc;}}
    public double Sekundy {get{return MetadanePodgladu==null||!MetadanePodgladu.Czas.HasValue?0:MetadanePodgladu.Czas.Value.TotalSeconds;}}
    public string WymiaryTekst {get{return Piksele==0?"—":MetadanePodgladu.Szerokosc+" × "+MetadanePodgladu.Wysokosc;}}
    public string CzasTekst {get{return Sekundy==0?"—":TimeSpan.FromSeconds(Sekundy).ToString();}}
    public string SymbolSzczegolow {get{return Rodzaj=="folder"?"\uE8B7":TypTekst=="Film"?"\uE714":TypTekst=="Zdjęcie"?"\uE91B":TypTekst=="Audio"?"\uE8D6":"\uE8A5";}}
    public string TagiKrotkie {get{var tagi=(Oznaczenia??"").Split(new[]{" · "},StringSplitOptions.RemoveEmptyEntries);return String.Join(" · ",tagi.Take(2).Select(t=>System.Globalization.CultureInfo.GetCultureInfo("pl-PL").TextInfo.ToTitleCase(t.ToLowerInvariant())))+(tagi.Length>2?" · +"+(tagi.Length-2):"");}}
    public DateTime? Utworzenie {get;set;} public long Kopie {get;set;} public long Kandydaci {get;set;} public bool Przyklad {get;set;} public string Reprezentant;
    public bool WIndeksie; public string BladOdczytu; public DateTime? Dostep; public FileAttributes? Atrybuty; public MetadaneKafelka MetadanePodgladu;
    public BitmapSource PrzykladowaMiniatura {get;set;}
    public string UtworzenieTekst {get{return Utworzenie.HasValue?Utworzenie.Value.ToString("yyyy-MM-dd"):"Brak danych";}}
    public string Rozszerzenie {get{return Rodzaj=="plik"?Path.GetExtension(Sciezka).TrimStart('.').ToUpperInvariant():"";}}
    public string TypTekst {get{return Kafelki.Kategoria(this);}}
    public string StatusDuplikatu {get{return Kopie>1?"⧉ "+Kopie+" · SHA-256":Kandydaci>1?"?⧉ "+Kandydaci+" · rozmiar":Rodzaj=="folder"&&Duplikaty>0?"Grupy w poddrzewie":"—";}}
    public string Nazwa {get;set;} public string Sciezka {get;set;} public string Rodzaj {get;set;} public string Hash {get;set;}
    public long Rozmiar {get;set;} public long Pliki {get;set;} public long Podfoldery {get;set;} public double Zmiana {get;set;}
    public long[] Typy=new long[5]; public long Duplikaty; public bool Sygnal; public bool Systemowy; public string Uwagi=""; public long Grupa; public long Potencjal; public long Zajete; public long Niepewne;
    public string Oznaczenia {get;set;}
    public string RozmiarTekst {get{return Program.Rozmiar(Rozmiar);}}
    public string PlikiTekst {get{return Pliki<0?"—":Pliki.ToString("N0");}}
    public string PodfolderyTekst {get{return Podfoldery<0?"—":Podfoldery.ToString("N0");}}
    public string DataTekst {get{return Program.Data(Zmiana);}}
    public string PotencjalTekst {get{return Program.Rozmiar(Potencjal);}}
    public string ZajeteTekst {get{return Program.Rozmiar(Zajete);}}
}
}
