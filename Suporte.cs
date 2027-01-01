using System.Diagnostics;

internal static class Support {
    internal const string Repo="https://github.com/Candidon7/PainelDesktop";
    internal const string Channel="https://www.youtube.com/@candidon7";
    // A barra conta onde está: entra no diagnóstico.
    internal static Func<string>? Bar;
    internal enum Area { Spotify, Clima, Preferencias }
    static readonly Queue<string> errors=new();
    internal static void Record(Area area,Exception error){
        string kind=error switch{
            TimeoutException or TaskCanceledException=>"tempo limite",
            System.Net.Http.HttpRequestException=>"conexão",
            UnauthorizedAccessException=>"acesso negado",
            IOException=>"leitura ou gravação",
            System.Runtime.InteropServices.COMException=>"comunicação com o Windows",
            _=>"falha interna"
        };
        lock(errors){
            if(errors.Count==4)errors.Dequeue();
            errors.Enqueue($"{area} • {kind} (0x{error.HResult:X8})");
        }
    }
    internal static string Report(Control owner){
        var screen=Screen.FromControl(owner).Bounds;
        string recent;
        lock(errors)recent=errors.Count==0?"Nenhuma falha registrada nesta sessão.":string.Join(Environment.NewLine,errors);
        var version=typeof(Support).Assembly.GetName().Version;
        return $"Painel Desktop {version?.ToString(version.Revision>0?4:3)} beta • Windows {Environment.OSVersion.Version}"+Environment.NewLine+
            $"Tela {screen.Width} × {screen.Height} • Escala {owner.DeviceDpi*100/96}%"+Environment.NewLine+(Bar==null?"":Bar()+Environment.NewLine)+recent;
    }
}
internal sealed partial class SettingsForm {
    void OpenChannel(){
        try{Process.Start(new ProcessStartInfo(Support.Channel){UseShellExecute=true})?.Dispose();}
        catch(Exception){MessageBox.Show(this,"Não foi possível abrir o navegador. Acesse "+Support.Channel);}
    }
    // Ícone do YouTube e endereço do canal, no centro do topo da janela.
    Button ChannelLink(){
        const string address="youtube.com/@candidon7";
        var link=new Button{FlatStyle=FlatStyle.Flat,BackColor=Canvas,Cursor=Cursors.Hand,AccessibleName="Abrir o canal "+address};
        link.FlatAppearance.BorderSize=0;
        link.FlatAppearance.MouseOverBackColor=Surface;link.FlatAppearance.MouseDownBackColor=Line;
        var font=Font;
        var text=TextRenderer.MeasureText(address,font,Size.Empty,TextFormatFlags.NoPadding);
        int high=(int)(text.Height*.82f), wide=(int)(high*1.42f), gap=high/2;
        link.Size=new Size(wide+gap+text.Width+24,text.Height+14);
        link.Paint+=(_,e)=>{
            var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var icon=new Rectangle(12,(link.Height-high)/2,wide,high);
            using(var shape=RoundedButton.Rounded(icon,Math.Max(2,high*28/100)))
            using(var red=new SolidBrush(Color.FromArgb(255,0,0)))g.FillPath(red,shape);
            float cx=icon.X+wide/2f, cy=icon.Y+high/2f, side=high*.24f;
            g.FillPolygon(Brushes.White,[new PointF(cx-side*.8f,cy-side),new PointF(cx+side*1.1f,cy),new PointF(cx-side*.8f,cy+side)]);
            TextRenderer.DrawText(g,address,font,new Point(icon.Right+gap,(link.Height-text.Height)/2),Paper,TextFormatFlags.NoPadding);
        };
        link.Click+=(_,_)=>OpenChannel();
        return link;
    }
    Control SupportPage(){
        var page=ScrollPage();
        var rows=FormRows();
        page.Controls.Add(rows);
        void Visit(string path){
            try{Process.Start(new ProcessStartInfo(Support.Repo+path){UseShellExecute=true})?.Dispose();}
            catch(Exception){MessageBox.Show(this,"Não foi possível abrir o navegador. Acesse "+Support.Repo);}
        }
        void Note(string text)=>rows.Controls.Add(new Label{Text=text,AutoSize=true,MaximumSize=new Size(645,0),ForeColor=Paper,Margin=new Padding(4,6,0,10)});
        Note("Os relatos no GitHub são públicos. Revise o texto e as imagens antes de publicar.");
        void Link(string title,string description,string id){
            var b=Button(title+"  ↗",()=>Visit("/issues/new?template="+id+".yml"));
            rows.Controls.Add(SettingRow(description,b));
        }
        Link("Relatar um erro","Algo falhou","erro");
        Link("Sugerir recurso","Nova funcionalidade","recurso");
        Link("Sugerir melhoria visual","Aparência e leitura","visual");
        Link("Pedir ajuda","Dúvidas de uso","ajuda");
        rows.Controls.Add(SettingRow("Canal do autor",Button("Canal no YouTube  ↗",OpenChannel)));
        var actions=new FlowLayoutPanel{Width=650,Height=52,WrapContents=false};
        actions.Controls.Add(Button("Ver relatos",()=>Visit("/issues")));
        actions.Controls.Add(Button("Visitar GitHub",()=>Visit("")));
        actions.Controls.Add(UpdateButton());
        rows.Controls.Add(actions);
        Note("Diagnóstico local • Confira os dados abaixo. Copiar não envia nada ao GitHub.");
        var report=new TextBox{Multiline=true,ReadOnly=true,AccessibleName="Diagnóstico técnico",BackColor=Canvas,ForeColor=Paper,BorderStyle=BorderStyle.None,Width=626,Height=145,ScrollBars=ScrollBars.Vertical,Margin=new Padding(12,3,0,8)};
        var copy=Button("Copiar diagnóstico",()=>{
            try{Clipboard.SetText(report.Text);MessageBox.Show(this,"Diagnóstico copiado. Cole no formulário se desejar.");}
            catch(System.Runtime.InteropServices.ExternalException){MessageBox.Show(this,"Não foi possível copiar. Selecione o texto e use Ctrl+C.");}
        },true);
        void RefreshReport()=>report.Text=Support.Report(this);
        page.ParentChanged+=(_,_)=>{if(page.Parent!=null)RefreshReport();};
        rows.Controls.Add(report);
        var tools=new FlowLayoutPanel{Width=650,Height=55};
        tools.Controls.Add(copy);tools.Controls.Add(Button("Atualizar dados",RefreshReport));rows.Controls.Add(tools);
        return page;
    }
}
