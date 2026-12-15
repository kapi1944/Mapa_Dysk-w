using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MapaDyskow {
// Wspólna oprawa każdego okna aplikacji: style z Interfejs.xaml, pasek tytułu w kolorach palety
// zamiast koloru akcentu Windows oraz półprzezroczystość podczas przesuwania okna.
public static class Oprawa {
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr okno,int atrybut,ref int wartosc,int rozmiar);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetWindowLong(IntPtr okno,int indeks);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int SetWindowLong(IntPtr okno,int indeks,int wartosc);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr okno,uint klucz,byte alfa,uint flagi);
    const int GWL_EXSTYLE=-20,WS_EX_LAYERED=0x80000;const uint LWA_ALPHA=2;
    const int WM_ENTERSIZEMOVE=0x0231,WM_EXITSIZEMOVE=0x0232,WM_MOVING=0x0216,WM_STYLECHANGING=0x007C;
    // Krycie okna w trakcie przesuwania (0–255): ok. 78%, treść pod spodem jest widoczna, a okno nadal czytelne.
    internal const byte KrycieWRuchu=200;
    // Okna z włączoną półprzezroczystością. WPF zdejmuje WS_EX_LAYERED z okien bez AllowsTransparency,
    // więc na czas przesuwania hook podtrzymuje ten bit w WM_STYLECHANGING.
    static readonly HashSet<IntPtr> obsluzone=new HashSet<IntPtr>(),polprzezroczyste=new HashSet<IntPtr>();
    static bool zarejestrowano;

    public static void Zarejestruj(){
        if(zarejestrowano)return;zarejestrowano=true;
        EventManager.RegisterClassHandler(typeof(Window),FrameworkElement.LoadedEvent,new RoutedEventHandler((s,e)=>Zastosuj(s as Window)));
    }

    public static void Zastosuj(Window okno){
        if(okno==null)return;
        if(Program.Zasoby!=null&&okno.Resources!=Program.Zasoby&&okno.Resources.Count==0&&okno.Resources.MergedDictionaries.Count==0)okno.Resources=Program.Zasoby;
        var uchwyt=new WindowInteropHelper(okno).Handle;if(uchwyt==IntPtr.Zero||!obsluzone.Add(uchwyt))return;
        okno.Closed+=(s,e)=>{obsluzone.Remove(uchwyt);polprzezroczyste.Remove(uchwyt);};
        try{
            int ciemny=1;DwmSetWindowAttribute(uchwyt,20,ref ciemny,4);           // DWMWA_USE_IMMERSIVE_DARK_MODE
            int pasek=Bgr(0x2C,0x22,0x19);DwmSetWindowAttribute(uchwyt,35,ref pasek,4); // DWMWA_CAPTION_COLOR (Windows 11)
            int tekst=Bgr(0xF4,0xEC,0xE0);DwmSetWindowAttribute(uchwyt,36,ref tekst,4); // DWMWA_TEXT_COLOR
            int ramka=Bgr(0x4F,0x40,0x32);DwmSetWindowAttribute(uchwyt,34,ref ramka,4); // DWMWA_BORDER_COLOR
        }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
        var zrodlo=HwndSource.FromHwnd(uchwyt);if(zrodlo==null)return;
        bool wRuchu=false;
        zrodlo.AddHook((IntPtr h,int komunikat,IntPtr w,IntPtr l,ref bool obsluzony)=>{
            if(komunikat==WM_STYLECHANGING&&w.ToInt64()==GWL_EXSTYLE&&polprzezroczyste.Contains(h)){Marshal.WriteInt32(l,4,Marshal.ReadInt32(l,4)|WS_EX_LAYERED);obsluzony=true;}
            else if(komunikat==WM_ENTERSIZEMOVE)wRuchu=false;
            // WM_MOVING przychodzi tylko przy przesuwaniu, nie przy zmianie rozmiaru, więc rozmiar zmieniamy bez efektu.
            else if(komunikat==WM_MOVING&&!wRuchu){wRuchu=true;UstawKrycie(h,KrycieWRuchu);}
            else if(komunikat==WM_EXITSIZEMOVE&&wRuchu){wRuchu=false;UstawKrycie(h,255);}
            return IntPtr.Zero;});
    }

    // 255 przywraca zwykłe, nieprzezroczyste okno (zdejmuje styl warstwowy).
    internal static void UstawKrycie(IntPtr okno,byte krycie){
        int styl=GetWindowLong(okno,GWL_EXSTYLE);
        if(krycie==255)polprzezroczyste.Remove(okno);else polprzezroczyste.Add(okno);
        if(krycie==255){if((styl&WS_EX_LAYERED)!=0)SetWindowLong(okno,GWL_EXSTYLE,styl&~WS_EX_LAYERED);return;}
        if((styl&WS_EX_LAYERED)==0)SetWindowLong(okno,GWL_EXSTYLE,styl|WS_EX_LAYERED);
        SetLayeredWindowAttributes(okno,0,krycie,LWA_ALPHA);
    }
    internal static bool CzyWarstwowe(IntPtr okno){return (GetWindowLong(okno,GWL_EXSTYLE)&WS_EX_LAYERED)!=0;}
    static int Bgr(int r,int g,int b){return r|(g<<8)|(b<<16);}
}
}
