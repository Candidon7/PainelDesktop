using System.Text.Json;
internal sealed class GameHistory {
    public List<string> Stars {get;set;}=[];
    public List<string> Recent {get;set;}=[];
    static string FileName=>Path.Combine(Store.DirectoryPath,"Biblioteca.json");
    public static GameHistory Load(){
        try{if(File.Exists(FileName)&&JsonSerializer.Deserialize<GameHistory>(File.ReadAllText(FileName)) is {Stars:not null,Recent:not null} data)return data;}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){}
        return new();
    }
    public void Save(){
        try{File.WriteAllText(FileName+".tmp",JsonSerializer.Serialize(this));File.Move(FileName+".tmp",FileName,true);}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){MessageBox.Show(e.Message,"Salvar biblioteca");}
    }
}
