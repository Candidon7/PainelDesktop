using System.Drawing.Drawing2D;

internal sealed partial class DesktopBar {
    GamesMenu? games;
    long closedGames;
    void DrawGamesButton(Graphics g,RectangleF box,Color ink){
        bool light=ink.GetBrightness()<.4f;
        var relief=Relief.Of(current);
        var pale=relief!=null?relief.Accent:light?Color.FromArgb(27,67,100):DesktopBar.pale;
        // No relevo quem afunda o botão é o desenho da barra.
        if(relief==null&&(hovered=="Jogos"||games!=null))Fill(g,box,21,Color.FromArgb(35,pale));
        var state=g.Save();
        g.TranslateTransform(box.X,box.Y+(pressed=="Jogos"?1:0));
        using var pen=new Pen(pale,1.6f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round};
        gamesBox=box;
        hardwareIcons.Draw(g,new(11,0,34,42),pale,HardwareIcon.Kind.Controller,light,current.BrilhoIconeJogos);
        DrawText(g,"Jogos",bold,ink,new(42,0,45,42));
        int d=games==null?2:-2;
        g.DrawLines(pen,new PointF[]{new(87,21-d),new(91,21+d),new(95,21-d)});
        g.Restore(state);
        hits.Add(new(box,"Jogos",()=>OpenGames(box),true));
    }
    Rectangle GamesAnchor(RectangleF box)=>RectangleToScreen(Rectangle.Ceiling(new RectangleF(box.X*ratio,box.Y*ratio,box.Width*ratio,box.Height*ratio)));
    // O menu parado é sempre igual: o quadro fica guardado e abrir é só copiá-lo.
    Bitmap? gamesFrame;
    string gamesFrameKey="";
    RectangleF gamesBox;
    void OpenGames(RectangleF box){
        if(games!=null){games.Close();return;}
        if(Environment.TickCount64-closedGames<180){Render();return;}
        var anchor=GamesAnchor(box);
        games=new GamesMenu(this,anchor);
        games.FormClosed+=(_,_)=>{games=null;closedGames=Environment.TickCount64;if(!Disposing){Render();ReleaseFocus();}};
        MenuSpring.Play(games,anchor);games.Show();games.Activate();games.Update();Render();
    }
    // Ícones e sombras ficam prontos logo depois de o painel abrir, um por vez para a barra não engasgar:
    // em máquina modesta o primeiro clique em Jogos esperava tudo isso.
    System.Windows.Forms.Timer? warm;
    void WarmGames(){
        warm?.Dispose();warm=null;
        if(!current.Visiveis["Jogos"])return;
        var files=new Queue<string>(current.Atalhos.Where(x=>x.Group!="ModoJogo").Select(x=>x.File).Where(x=>!icons.ContainsKey(x)));
        warm=new(){Interval=1500};
        warm.Tick+=(_,_)=>{
            if(IsDisposed){warm!.Stop();return;}
            warm!.Interval=60;
            if(files.Count>0){LoadIcon(files.Dequeue());return;}
            warm.Stop();
            if(games!=null||gamesBox.IsEmpty)return;
            using var menu=new GamesMenu(this,GamesAnchor(gamesBox));
            menu.Rehearse();
        };
        warm.Start();
    }
    sealed class GamesMenu:Form {
        // Os botões iguais têm a sombra desenhada uma vez, e cada ícone é reduzido uma vez.
        readonly Dictionary<SizeF,Bitmap> raised=new();
        readonly Dictionary<(Bitmap,int),Bitmap> sized=new();
        void RaisedTile(Graphics g,Relief relief,RectangleF r){
            const float edge=10;
            if(!raised.TryGetValue(r.Size,out var image)){
                image=new Bitmap((int)Math.Ceiling((r.Width+2*edge)*scale),(int)Math.Ceiling((r.Height+2*edge)*scale),System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                using var copy=Graphics.FromImage(image);
                copy.ScaleTransform(scale,scale);copy.SmoothingMode=SmoothingMode.AntiAlias;copy.InterpolationMode=InterpolationMode.HighQualityBicubic;
                relief.Raised(copy,new RectangleF(edge,edge,r.Width,r.Height),16,2);
                raised[r.Size]=image;
            }
            var saved=g.Save();
            g.ResetTransform();g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(image,new Rectangle((int)Math.Round((r.X-edge)*scale),(int)Math.Round((r.Y-edge)*scale),image.Width,image.Height),0,0,image.Width,image.Height,GraphicsUnit.Pixel);
            g.Restore(saved);
        }
        Bitmap Sized(Bitmap icon,int pixels){
            if(sized.TryGetValue((icon,pixels),out var image))return image;
            image=new Bitmap(pixels,pixels,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(image)){
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.Half;
                g.DrawImage(icon,new Rectangle(0,0,pixels,pixels),0,0,icon.Width,icon.Height,GraphicsUnit.Pixel);
            }
            return sized[(icon,pixels)]=image;
        }
        // Desenha uma vez fora da tela: sombras, fontes e o próprio código ficam prontos.
        internal void Rehearse(){
            using var shot=new Bitmap(Width,Height);
            DrawToBitmap(shot,new Rectangle(Point.Empty,Size));
        }
        // Área de um botão, com a sobra da sombra: ao passar o mouse só ela é redesenhada.
        Rectangle Area(int i){
            var r=i<=-2?Tab(-2-i):i>=0&&i<=items.Length?Tile(i):RectangleF.Empty;
            if(r.IsEmpty)return Rectangle.Empty;
            r.Inflate(10,10);
            return Rectangle.FromLTRB((int)Math.Floor(r.Left*scale),(int)Math.Floor(r.Top*scale),(int)Math.Ceiling(r.Right*scale),(int)Math.Ceiling(r.Bottom*scale));
        }
        void Redraw(int i){var area=Area(i);if(!area.IsEmpty)Invalidate(area);}
        Rectangle Ghost(Point at){int half=(int)Math.Ceiling(36*scale);return new(at.X-half,at.Y-half,2*half,2*half);}
        static void Faded(Graphics g,Image image,Rectangle target,float alpha){
            using var attributes=new System.Drawing.Imaging.ImageAttributes();
            attributes.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix{Matrix33=alpha});
            g.DrawImage(image,target,0,0,image.Width,image.Height,GraphicsUnit.Pixel,attributes);
        }
        readonly DesktopBar bar;
        Shortcut[] items;
        int count;
        readonly int rows;
        readonly Shortcut[] all;
        readonly GameHistory history=GameHistory.Load();
        readonly TextBox search=new(){PlaceholderText="Buscar jogo",AccessibleName="Buscar jogo",BorderStyle=BorderStyle.None};
        bool navigating;
        int filter;
        Point start;
        bool dragging;
        Point pointer;
        readonly System.Windows.Forms.Timer ease=new(){Interval=16};
        float lift;
        long hoverAt;
        static readonly string[] tabs=["Todos","Favoritos","Recentes"];
        static RectangleF Tab(int i)=>new(199+i*88,22,84,33);
        void Filter(int mode){
            filter=mode;first=0;hot=down=-1;
            var games=all.AsEnumerable();
            if(mode==1)games=games.Where(x=>history.Stars.Contains(x.File));
            if(mode==2)games=games.Where(x=>history.Recent.Contains(x.File)).OrderBy(x=>history.Recent.IndexOf(x.File));
            string query=search.Text.Trim();
            if(query.Length>0)games=games.Where(x=>System.Globalization.CultureInfo.CurrentCulture.CompareInfo.IndexOf(
                x.Name,query,System.Globalization.CompareOptions.IgnoreCase|System.Globalization.CompareOptions.IgnoreNonSpace)>=0);
            items=games.ToArray();
            count=items.Length;Invalidate();
        }
        void Drop(int from,int to){
            if(bar.settingsWindow!=null){MessageBox.Show("Feche Personalizar antes de reordenar os jogos.");return;}
            var next=bar.saved.Clone();
            int a=next.Atalhos.IndexOf(items[from]),b=next.Atalhos.IndexOf(items[to]);
            if(a<0||b<0)return;
            var item=next.Atalhos[a];next.Atalhos.RemoveAt(a);next.Atalhos.Insert(b,item);
            try{Store.Save(next);}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){MessageBox.Show(ex.Message);return;}
            bar.saved=next;bar.current=next.Clone();
            Array.Copy(next.Atalhos.Where(x=>x.Group!="ModoJogo").ToArray(),all,count);
            Filter(0);
        }
        readonly float scale,height;
        int first,hot=-1,down=-1;
        const int W=602;
        public GamesMenu(DesktopBar owner,Rectangle anchor){
            Text="Biblioteca de jogos";
            bar=owner;
            var cfg=bar.current;
            all=items=cfg.Atalhos.Where(x=>x.Group!="ModoJogo").ToArray();
            count=items.Length;
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
            DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;
            BackColor=Color.FromArgb(17,29,47);
            var area=Screen.FromRectangle(anchor).WorkingArea;
            int space=Math.Max(area.Bottom-anchor.Bottom,anchor.Top-area.Top)-16;
            scale=Math.Min(Math.Clamp(bar.ratio,.85f,2f),Math.Min((area.Width-16f)/W,space/274f));
            rows=Math.Clamp((int)((space/scale-214)/64),1,Math.Max(1,(count+1)/2));
            height=134+rows*64+((count+1)/2>rows?16:0);
            ClientSize=new Size((int)Math.Ceiling(W*scale),(int)Math.Ceiling(height*scale));
            Location=new Point(Math.Clamp(anchor.Left,area.Left,area.Right-Width),anchor.Bottom+8+Height<=area.Bottom?anchor.Bottom+8:anchor.Top-8-Height);
            using var path=Rounded(new(0,0,Width,Height),20*scale);
            Region=new Region(path);
            var relief=Relief.Of(cfg);
            var surface=relief!=null?MenuSurface.Create(Bounds,relief.Base,0,0)
                :MenuSurface.Create(Bounds,SafeColor(cfg.Fundo,BackColor),cfg.VidroJogos,cfg.TransparenciaJogos);
            BackgroundImage=surface;BackgroundImageLayout=ImageLayout.None;
            Disposed+=(_,_)=>surface.Dispose();
            int Px(float x)=>(int)Math.Round(x*scale);
            search.Font=new Font("Segoe UI",14*scale,GraphicsUnit.Pixel);
            search.BackColor=relief?.Sunken??Color.FromArgb(28,45,65);search.ForeColor=relief?.Ink??Color.White;
            search.Width=Px(W-65);search.Location=new(Px(47),Px(87)-search.PreferredHeight/2);
            search.MouseDown+=(_,_)=>navigating=false;
            search.TextChanged+=(_,_)=>{navigating=false;dragging=false;Filter(filter);if(count>0&&search.TextLength>0)Highlight(0);};
            Controls.Add(search);
            Shown+=(_,_)=>search.Focus();
            bool animate=SystemInformation.IsMenuAnimationEnabled;
            if(animate)Opacity=.78;
            long opening=Environment.TickCount64;
            ease.Tick+=(_,_)=>{
                float t=Math.Clamp((Environment.TickCount64-opening)/145f,0,1);
                Opacity=1-.22*Math.Pow(1-t,3);
                lift=Math.Clamp((Environment.TickCount64-hoverAt)/145f,0,1);
                if(hot>=0&&hot<count)Redraw(hot);
                if(t==1&&lift==1)ease.Stop();
            };
            if(animate)ease.Start();
            Disposed+=(_,_)=>{ease.Dispose();foreach(var image in raised.Values)image.Dispose();foreach(var image in sized.Values)image.Dispose();};
            Deactivate+=(_,_)=>Close();
            MouseLeave+=(_,_)=>Highlight(-1);
            MouseMove+=(_,e)=>{
                var before=pointer;pointer=e.Location;
                if(!dragging&&search.TextLength==0&&filter==0&&down>=0&&down<count&&Math.Abs(start.X-e.X)+Math.Abs(start.Y-e.Y)>8*scale){dragging=true;Redraw(down);}
                Highlight(Index(e.Location));
                // Arrastando: só o lugar de onde a silhueta saiu e o lugar para onde foi são redesenhados.
                if(dragging){Cursor=Cursors.SizeAll;Invalidate(Ghost(before));Invalidate(Ghost(pointer));}
            };
            MouseDown+=(_,e)=>{
                int i=Index(e.Location);
                if(e.Button==MouseButtons.Right&&i>=0&&i<count){
                    var path=items[i].File;
                    if(!history.Stars.Remove(path))history.Stars.Add(path);
                    history.Save();Filter(filter);return;
                }
                if(e.Button==MouseButtons.Left){dragging=false;start=e.Location;down=i;Invalidate();}
            };
            MouseUp+=(_,e)=>{
                if(e.Button!=MouseButtons.Left)return;
                int i=down,j=Index(e.Location);down=-1;Invalidate();
                if(dragging){dragging=false;Cursor=Cursors.Default;if(j>=0&&j<count&&i>=0&&i<count&&i!=j)Drop(i,j);return;}
                if(i!=j)return;
                if(i<=-2)Filter(-2-i);else if(i>=0)Choose(i);
            };
            MouseWheel+=(_,e)=>{first=Math.Clamp(first-Math.Sign(e.Delta),0,Math.Max(0,(count+1)/2-rows));Highlight(Index(e.Location));Invalidate();};
        }
        void Highlight(int i){
            if(hot==i)return;
            if(i>=0&&i<count&&SystemInformation.IsMenuAnimationEnabled){
                hoverAt=Environment.TickCount64;lift=0;ease.Start();
            }else lift=1;
            int old=hot;hot=i;Cursor=i==-1?Cursors.Default:Cursors.Hand;Redraw(old);Redraw(i);
        }
        void Choose(int i){
            if(i==items.Length){
                bar.BeginInvoke((Action)(()=>{bar.Configure();bar.settingsWindow?.ShowGames();}));
                Close();return;
            }
            var path=items[i].File;Close();
            if(Launch(path)&&i<count){
                history.Recent.Remove(path);history.Recent.Insert(0,path);
                history.Recent=history.Recent.Take(14).ToList();history.Save();
            }
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key){
            if(key==Keys.Escape){if(search.TextLength>0)search.Clear();else Close();return true;}
            if(key==(Keys.Control|Keys.F)){navigating=false;search.Focus();search.SelectAll();return true;}
            if(!navigating && search.Focused && key is Keys.Left or Keys.Right)return base.ProcessCmdKey(ref msg,key);
            if(search.TextLength>0 && key==Keys.Enter && (count==0 || hot>=count))return true;
            if(!navigating && search.Focused && key==Keys.Enter){
                if(count>0)Choose(hot>=0&&hot<count?hot:0);
                return true;
            }
            if(!navigating && search.Focused && key is Keys.Down or Keys.Up or Keys.Tab){
                navigating=true;Highlight(count>0?0:items.Length);return true;
            }
            if(key==Keys.Enter&&hot>=0){Choose(hot);return true;}
            int step=key switch{Keys.Down=>2,Keys.Up=>-2,Keys.Left=>-1,Keys.Right or Keys.Tab=>1,_=>0};
            if(step==0)return base.ProcessCmdKey(ref msg,key);
            int limit=search.TextLength==0?items.Length:count-1;
            if(limit<0)return true;
            int i=hot<0?0:Math.Clamp(hot+step,0,limit);
            int before=first;if(i<count)first=Math.Clamp(first,i/2-rows+1,i/2);if(first!=before)Invalidate();
            Highlight(i);return true;
        }
        RectangleF Tile(int i){
            if(i==items.Length)return new(W-128,22,109,33);
            int row=i/2-first;
            return row<0||row>=rows?RectangleF.Empty:new(14+i%2*290,118+row*64,284,59);
        }
        int Index(Point p){
            for(int t=0;t<3;t++)if(Tab(t).Contains(p.X/scale,p.Y/scale))return -2-t;
            for(int i=0;i<=items.Length;i++)if(Tile(i).Contains(p.X/scale,p.Y/scale))return i;
            return -1;
        }
        static Color Tint(Bitmap? icon){
            if(icon==null)return pale;
            Color best=pale;
            float max=0;
            int step=Math.Max(6,icon.Width/9);
            for(int y=2;y<icon.Height;y+=step)for(int x=2;x<icon.Width;x+=step){
                var c=icon.GetPixel(x,y);
                float score=c.GetSaturation()*c.A*(1-Math.Abs(.58f-c.GetBrightness()));
                if(score>max){max=score;best=c;}
            }
            return best;
        }
        protected override void OnPaint(PaintEventArgs e){
            // No relevo o fundo é liso: parado, o menu vem pronto. Com mouse, busca ou rolagem, é desenhado na hora.
            if(Relief.Of(bar.current)==null||hot!=-1||down!=-1||filter!=0||first!=0||search.TextLength>0){DrawMenu(e.Graphics,e.ClipRectangle);return;}
            string key=$"{Width}x{Height}|{string.Join("|",items.Select(x=>x.File+x.Name+history.Stars.Contains(x.File)))}";
            if(bar.gamesFrame==null||bar.gamesFrameKey!=key){
                bar.gamesFrame?.Dispose();
                bar.gamesFrame=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                bar.gamesFrameKey=key;
                using var copy=Graphics.FromImage(bar.gamesFrame);
                if(BackgroundImage!=null)copy.DrawImage(BackgroundImage,new Rectangle(0,0,Width,Height),0,0,Width,Height,GraphicsUnit.Pixel);
                DrawMenu(copy,new Rectangle(0,0,Width,Height));
            }
            var saved=e.Graphics.Save();
            e.Graphics.ResetTransform();e.Graphics.CompositingMode=CompositingMode.SourceCopy;
            e.Graphics.InterpolationMode=InterpolationMode.NearestNeighbor;e.Graphics.PixelOffsetMode=PixelOffsetMode.Half;
            e.Graphics.DrawImage(bar.gamesFrame,new Rectangle(0,0,Width,Height),0,0,Width,Height,GraphicsUnit.Pixel);
            e.Graphics.Restore(saved);
        }
        void DrawMenu(Graphics g,Rectangle clip){
            g.ScaleTransform(scale,scale);g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using var gameTitle=new Font("Segoe UI Semibold",14,FontStyle.Regular,GraphicsUnit.Pixel);
            using var series=new Font("Segoe UI",12,FontStyle.Regular,GraphicsUnit.Pixel);
            var cfg=bar.current;
            RectangleF bounds=new(.5f,.5f,W-1,height-1);
            var relief=Relief.Of(cfg);
            if(relief==null)Stroke(g,bounds,20,Color.FromArgb(cfg.VidroJogos switch{2=>166,1=>95,_=>45},Color.White));
            Color ink=relief?.Ink??Legible(SafeColor(cfg.Fundo,BackColor),SafeColor(cfg.Texto,Color.White));
            bool light=ink.GetBrightness()<.4f;
            var pale=relief?.Muted??(light?Color.FromArgb(27,67,100):DesktopBar.pale);
            using var title=new Font("Segoe UI",23,FontStyle.Bold,GraphicsUnit.Pixel);
            if(clip.Top<112*scale){
            DrawText(g,"Bora jogar?",title,ink,new(21,6,190,42));
            DrawText(g,search.TextLength>0?$"{count} resultado(s)":filter==0?$"{count} jogos  ·  Arraste para ordenar":filter==1?$"{count} favoritos":$"{count} recentes",bar.small,pale,new(23,42,174,24));
            // No relevo as abas ficam num sulco e a escolhida salta.
            relief?.Inset(g,RectangleF.FromLTRB(Tab(0).Left-3,Tab(0).Top-2,Tab(2).Right+3,Tab(0).Bottom+2),18);
            for(int t=0;t<3;t++){
                var tab=Tab(t);
                if(relief!=null){if(hot==-2-t)relief.Inset(g,tab,16,1.8f);else if(filter==t)relief.Raised(g,tab,16,2);}
                else if(filter==t||hot==-2-t)Fill(g,tab,16,Color.FromArgb(filter==t?64:28,pale));
                DrawText(g,tabs[t],bar.bold,filter==t||relief!=null&&hot==-2-t?ink:pale,tab,true);
            }
            if(relief!=null)relief.Inset(g,new(18,69,W-36,36),18);else Fill(g,new(18,69,W-36,36),12,search.BackColor);
            using(var pen=new Pen(relief?.Muted??Color.FromArgb(159,209,248),1.6f)){
                g.DrawEllipse(pen,28,80,10,10);g.DrawLine(pen,37,89,41,93);
            }
            }
            if(count==0)DrawText(g,search.TextLength>0?"Nenhum jogo encontrado. Esc limpa a busca.":filter==1?"Clique com o botão direito em um jogo para favoritar.":filter==2?"Os jogos abertos aqui aparecerão nesta lista.":"Adicione seus jogos em Personalizar → Atalhos",bar.body,ink,new(20,111,W-40,48),true);
            int total=(count+1)/2;
            if(total>rows){
                float y=118+rows*64;
                Fill(g,new(22,y,W-44,3),1.5f,Color.FromArgb(36,pale));
                Fill(g,new(22+(W-44f)*first/total,y,(W-44f)*rows/total,3),1.5f,pale);
            }
            for(int i=0;i<=items.Length;i++){
                var r=Tile(i);if(r.IsEmpty||!Area(i).IntersectsWith(clip))continue;
                if(i==down)r.Inflate(-2,-2);
                // Relevo: cada jogo é um botão saltado; com o mouse em cima ou clicado, afunda.
                bool sunk=relief!=null&&(i==hot||i==down);
                if(relief!=null){
                    if(sunk)relief.Inset(g,r,16,i==down?4.5f:3.8f);else RaisedTile(g,relief,r);
                }else if(i>=count)Fill(g,r,17,Color.FromArgb(i==hot?65:29,pale));
                if(i==items.Length){DrawText(g,"Personalizar",bar.bold,pale,r,true);continue;}
                var item=items[i];
                // Afundado, o ícone recua junto; nos outros estilos ele cresce ao passar.
                float size=(relief!=null?(sunk?50:53):i==hot?59-6*MathF.Pow(1-lift,3):53)-(i==down?3:0);
                var icon=bar.LoadIcon(item.File);
                // O degradê de sempre; no relevo ele vem na cor do tema, por cima do botão afundado.
                if(i<count && i==hot){
                    using var glow=new LinearGradientBrush(r,Color.FromArgb((int)(28+54*lift),relief?.Accent??Tint(icon)),Color.FromArgb(6,relief?.Accent??pale),0f);
                    using var path=Rounded(r,16);
                    g.FillPath(glow,path);
                }
                if(icon!=null){
                    var saved=g.Save();
                    g.ResetTransform();
                    g.PixelOffsetMode=PixelOffsetMode.Half;
                    int pixels=(int)Math.Round(size*scale);
                    int x=(int)Math.Round((r.X+33)*scale-pixels/2f);
                    int y=(int)Math.Round((r.Y+r.Height/2)*scale-pixels/2f);
                    // O lugar de origem fica apagado enquanto o jogo é arrastado.
                    if(dragging&&i==down)Faded(g,Sized(icon,pixels),new Rectangle(x,y,pixels,pixels),.3f);
                    else g.DrawImage(Sized(icon,pixels),new Rectangle(x,y,pixels,pixels),0,0,pixels,pixels,GraphicsUnit.Pixel);
                    g.Restore(saved);
                }
                if(i<count&&(history.Stars.Contains(item.File)||hot==i)){
                    var badge=new RectangleF(r.X+43,r.Y+35,20,20);
                    Fill(g,badge,10,Color.FromArgb(241,14,27,45));
                    if(history.Stars.Contains(item.File))DrawText(g,"★",bar.bold,Color.Gold,badge,true);
                    else {using var brush=new SolidBrush(relief?.Accent??green);g.FillPolygon(brush,new PointF[]{new(badge.X+7,badge.Y+5),new(badge.X+15,badge.Y+10),new(badge.X+7,badge.Y+15)});}
                }
                string name=item.Name;
                var parts=name.Split(": ",2);
                var label=new RectangleF(r.X+69,r.Y,r.Width-75,r.Height);
                if(parts.Length==2){
                    DrawText(g,parts[0],series,pale,new(label.X,r.Y+9,label.Width,20));
                    DrawText(g,parts[1],gameTitle,ink,new(label.X,r.Y+26,label.Width,23));
                }else DrawText(g,name,gameTitle,ink,label);
            }
            // Uma silhueta do jogo caminha com o mouse para mostrar que ele está sendo movido.
            if(dragging&&down>=0&&down<count){
                var at=new RectangleF(pointer.X/scale-30,pointer.Y/scale-30,60,60);
                var tint=relief?.Accent??pale;
                Fill(g,at,16,Color.FromArgb(52,tint));
                Stroke(g,at,16,Color.FromArgb(190,tint));
                var moving=bar.LoadIcon(items[down].File);
                if(moving!=null)Faded(g,moving,Rectangle.Round(RectangleF.Inflate(at,-6,-6)),.66f);
            }
        }
    }
}
