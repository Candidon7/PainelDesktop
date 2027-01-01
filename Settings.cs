using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

internal sealed record Shortcut(string Name,string File,string? Group=null);

internal sealed class Settings {
    public bool IconeCpu {get;set;}
    public bool IconeGpu {get;set;}
    public bool BrilhoIconeCpu {get;set;}=true;
    public bool BrilhoIconeGpu {get;set;}=true;
    public bool BrilhoIconeJogos {get;set;}
    public Place? Cidade {get;set;}
    public double Reflexo {get;set;}=100;
    public int VidroJogos {get;set;}=-1;
    public int VidroSom {get;set;}=-1;
    public double TransparenciaJogos {get;set;}=25;
    public double TransparenciaSom {get;set;}=20;
    public Dictionary<string,Finish> Overrides {get;set;}=[];
    public bool IconesBatteryHub {get;set;}=true;
    public bool GraficosAoPassar {get;set;}=true;
    public bool FixarNaAreaDeTrabalho {get;set;}
    public bool LuzDaCapa {get;set;}=true;
    // Gráfico da janela de Volume: 0 barras, 1 onda, 2 espectro.
    public int EstiloSom {get;set;}
    // Gráfico do card de música: 0 memo de voz, 1 ponteiro, 2 espectro.
    public int EstiloCard {get;set;}=2;
    public bool NavegadorNoCard {get;set;}=true;
    public bool ProtecaoOled {get;set;}
    public int VidroMusica {get;set;}=2;
    public double TransparenciaMusica {get;set;}=20;
    public bool AlertaTemperatura {get;set;}
    public bool AvisoTemperatura {get;set;}
    public int LimiteCpu {get;set;}=90;
    public int LimiteGpu {get;set;}=85;
    public bool Cristal {get;set;}
    public bool ModoVidro {get;set;}
    // Tema em relevo, opcional: 0 = visual atual, 1 = claro, 2 = escuro, 3 = grafite verde, 4 = grafite amarelo, 5 = grafite vermelho, 6 = relevo cinza (7 vale o mesmo), 8 = grafite azul, 9 = grafite roxo, 10 = relevo areia, 11 = vermelho, 12 = branco e azul, 13 = azul e branco, 14 = água.
    public int Relevo {get;set;}
    public double Opacidade {get;set;}=.78;
    public double Sombra {get;set;}=.23;
    public double SombraHorizontal {get;set;}
    public string CorSombra {get;set;}="#000815";
    public double Distancia {get;set;}=4;
    public double Alcance {get;set;}=16;
    public double Tamanho {get;set;}=1;
    public double Espaco {get;set;}=10;
    public double Topo {get;set;}=18;
    public double Deslocamento {get;set;}
    public string Posicao {get;set;}="Centro";
    public string Monitor {get;set;}="";
    public string Fundo {get;set;}="#1A2A3F";
    public string Texto {get;set;}="#F0F5FC";
    public List<string> Ordem {get;set;}=[];
    public Dictionary<string,bool> Visiveis {get;set;}=[];
    public List<Shortcut> Atalhos {get;set;}=[];
    public static readonly string[] Defaults=["Jogos","Codex","CPU","GPU","Memoria","Disco","Rede","Bateria","Spotify","Som","Clima"];
    public static string Label(string key)=>key switch {
        "Memoria"=>"Memória","Disco"=>"C:\\","Bateria"=>"Baterias",_=>key
    };
    public Settings Clone()=>JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(this))!;
    public void Normalize(){
        Ordem??=[];Visiveis??=[];Atalhos??=[];Monitor??="";if(string.IsNullOrWhiteSpace(Cidade?.Name))Cidade=null;
        var order=Ordem.Where(Defaults.Contains).Distinct().ToList();
        if(!order.Contains("Jogos"))order.Insert(0,"Jogos");
        Ordem=order.Union(Defaults).ToList();
        foreach(var id in Defaults)Visiveis.TryAdd(id,id!="Clima");
        Overrides??=[];
        int initial=ModoVidro?(Cristal?2:1):0;
        if(VidroJogos is <0 or >2)VidroJogos=initial;
        if(VidroSom is <0 or >2)VidroSom=initial;
        TransparenciaJogos=Math.Clamp(TransparenciaJogos,0,80);
        TransparenciaSom=Math.Clamp(TransparenciaSom,0,80);
        if(VidroMusica is <0 or >2)VidroMusica=2;
        if(Relevo is <0 or >14)Relevo=0;
        TransparenciaMusica=Math.Clamp(TransparenciaMusica,0,80);
        Opacidade=Math.Clamp(Opacidade,.05,1);
        Sombra=Math.Clamp(Sombra,0,1);
        Distancia=Math.Clamp(Distancia,-20,20);
        SombraHorizontal=Math.Clamp(SombraHorizontal,-20,20);
        Alcance=Math.Clamp(Alcance,0,30);
        Tamanho=Math.Clamp(Tamanho,.65,1.45);
        Espaco=Math.Clamp(Espaco,0,32);
        LimiteCpu=Math.Clamp(LimiteCpu,40,100);
        LimiteGpu=Math.Clamp(LimiteGpu,40,100);
    }
}

internal static class Store {
    public static readonly string DirectoryPath=AppContext.BaseDirectory;
    public static readonly string Config=Path.Combine(DirectoryPath,"Preferencias.json");
    public static Settings Load(){
        if(File.Exists(Config)){
            try{
                var saved=JsonSerializer.Deserialize<Settings>(File.ReadAllText(Config)) ?? new();
                saved.Normalize();
                return saved;
            }catch(JsonException e){
                KeepDamagedConfig(e);
            }
        }
        var settings=new Settings();
        settings.Normalize();
        settings.Visiveis["Codex"]=false;
        return settings;
    }
    static void KeepDamagedConfig(Exception error){
        Support.Record(Support.Area.Preferencias,error);
        var copy=Path.Combine(DirectoryPath,"Preferencias.corrompido.json");
        string note="Uma cópia do arquivo foi guardada em "+copy;
        try{File.Copy(Config,copy,true);}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){note="Não foi possível guardar uma cópia do arquivo.";}
        MessageBox.Show("Não foi possível ler as preferências. O painel vai abrir com o padrão."+Environment.NewLine+note,"Painel Desktop");
    }
    public static void Save(Settings settings){
        var temp=Config+".tmp";
        try{
            File.WriteAllText(temp,JsonSerializer.Serialize(settings,new JsonSerializerOptions{WriteIndented=true}));
            File.Move(temp,Config,true);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
