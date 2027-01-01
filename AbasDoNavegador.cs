using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

// Lê o nome das abas do navegador pela acessibilidade do Windows, para reconhecer o YouTube
// mesmo com a aba escondida. Só é consultado quando aparece um vídeo novo.
internal static class AbasDoNavegador {
    static readonly string[] navegadores={"brave","chrome","msedge","firefox","opera","vivaldi"};
    delegate bool WindowCallback(IntPtr window,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback callback,IntPtr data);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);

    public static bool TemNoYouTube(string titulo){
        var janelas=new List<IntPtr>();
        EnumWindows(delegate(IntPtr window,IntPtr data){
            if(!IsWindowVisible(window))return true;
            uint id;GetWindowThreadProcessId(window,out id);
            try{
                using(var processo=Process.GetProcessById((int)id))
                    if(Array.IndexOf(navegadores,processo.ProcessName.ToLowerInvariant())>=0)janelas.Add(window);
            }catch(ArgumentException){}catch(InvalidOperationException){}
            return true;
        },IntPtr.Zero);
        if(janelas.Count==0)return false;
        try{
            var automacao=(IUIAutomation)new CUIAutomation();
            IUIAutomationCondition abas;
            // 30003 = tipo do controle; 50019 = aba.
            if(automacao.CreatePropertyCondition(30003,50019,out abas)<0||abas==null)return false;
            foreach(var janela in janelas){
                IUIAutomationElement raiz;
                if(automacao.ElementFromHandle(janela,out raiz)<0||raiz==null)continue;
                IUIAutomationElementArray achadas;
                if(raiz.FindAll(4,abas,out achadas)<0||achadas==null)continue;
                int total;
                if(achadas.get_Length(out total)<0)continue;
                for(int i=0;i<total;i++){
                    IUIAutomationElement aba;string nome;
                    if(achadas.GetElement(i,out aba)<0||aba==null||aba.get_CurrentName(out nome)<0||nome==null)continue;
                    if(nome.IndexOf(titulo,StringComparison.Ordinal)>=0&&nome.IndexOf("YouTube",StringComparison.Ordinal)>=0)return true;
                }
            }
        }catch(COMException){}catch(InvalidCastException){}
        return false;
    }

    // Só os métodos usados têm assinatura; os demais apenas guardam o lugar na tabela do COM.
    [ComImport,Guid("ff48dba4-60ef-4201-aa87-54103eef594e")] class CUIAutomation{}
    [ComImport,Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomation{
        void m1();void m2();void m3();
        [PreserveSig] int ElementFromHandle(IntPtr window,out IUIAutomationElement element);
        void m5();void m6();void m7();void m8();void m9();void m10();void m11();void m12();
        void m13();void m14();void m15();void m16();void m17();void m18();void m19();void m20();
        [PreserveSig] int CreatePropertyCondition(int property,[MarshalAs(UnmanagedType.Struct)] object value,out IUIAutomationCondition condition);
    }
    [ComImport,Guid("352ffba8-0973-437c-a61f-f64cafd81df9"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomationCondition{}
    [ComImport,Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomationElement{
        void m1();void m2();void m3();
        [PreserveSig] int FindAll(int scope,IUIAutomationCondition condition,out IUIAutomationElementArray found);
        void m5();void m6();void m7();void m8();void m9();void m10();void m11();void m12();
        void m13();void m14();void m15();void m16();void m17();void m18();void m19();void m20();
        [PreserveSig] int get_CurrentName([MarshalAs(UnmanagedType.BStr)] out string name);
    }
    [ComImport,Guid("14314595-b4bc-4055-95f2-58f2e42c9855"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomationElementArray{
        [PreserveSig] int get_Length(out int length);
        [PreserveSig] int GetElement(int index,out IUIAutomationElement element);
    }
}
