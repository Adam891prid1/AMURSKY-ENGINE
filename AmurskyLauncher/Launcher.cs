using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Diagnostics;
using System.Linq;
using System.Globalization;

[assembly: AssemblyTitle("AMURSKY ONLINE")]
[assembly: AssemblyProduct("AMURSKY ENGINE")]
[assembly: AssemblyDescription("AMURSKY ONLINE game launcher")]
[assembly: AssemblyVersion("1.7.8.0")]

static class Program {
    [STAThread] static void Main() {
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        bool created;
        using (var mutex = new System.Threading.Mutex(true, "Local\\AmurskyOnlineLauncherV7", out created)) {
            if (!created) { MessageBox.Show("Лаунчер уже открыт."); return; }
            Application.Run(new Launcher());
        }
    }
}

sealed class Launcher : Form {
    readonly string root = AppDomain.CurrentDomain.BaseDirectory;
    string versions, pointer, urlFile, pausedFile;
    const long BaseVersion = 7;
    const string GameExe = "Multi Theft Auto.exe";
    readonly Label status = new Label(), version = new Label();
    readonly Button play = new Button(), check = new Button(), settings = new Button(), rollback = new Button();
    readonly ProgressBar progress = new ProgressBar();
    bool busy;
    readonly Color bg = Color.FromArgb(22,23,25), panel = Color.FromArgb(37,38,40), muted = Color.FromArgb(164,164,164);
    public Launcher() {
        versions = Path.Combine(root,"amursky-versions"); pointer = Path.Combine(root,"amursky-active.txt");
        urlFile = Path.Combine(root,"amursky-1.7-update-url.txt"); pausedFile = Path.Combine(root,"amursky-pause-updates.txt");
        V8BuildUi();
        
        play.Click+=(s,e)=>Play(); check.Click+=async(s,e)=>{try { if(File.Exists(pausedFile)) File.Delete(pausedFile); await CheckUpdate(); } catch(Exception ex){status.Text=ex.Message;} };
        settings.Click+=(s,e)=>Settings(); rollback.Click+=(s,e)=>Rollback();
        Shown+=async(s,e)=>{ RefreshState(); if(File.Exists(urlFile)&&!File.Exists(pausedFile)) await CheckUpdate(); };
        FormClosing+=(s,e)=>{if(busy){e.Cancel=true; status.Text="Дождитесь окончания операции обновления.";}};
        RefreshState(); status.Text="Готов к запуску. Канал обновлений задаётся в настройках.";
    }
    void MakeButton(Button b,string text,int x,int y,int w,int h,bool primary) {
        b.Text=text; b.Bounds=new Rectangle(x,y,w,h); b.FlatStyle=FlatStyle.Flat; b.FlatAppearance.BorderSize=0;
        b.BackColor=primary?Color.White:panel; b.ForeColor=primary?bg:Color.White; b.Cursor=Cursors.Hand;
        b.Font=new Font("Segoe UI",primary?13:10,primary?FontStyle.Bold:FontStyle.Regular);
        b.FlatAppearance.MouseOverBackColor=primary?Color.Gainsboro:Color.FromArgb(60,61,63); Controls.Add(b);
    }
    // V8: interface only. Game launch and signed updater are unchanged.
    void V8BuildUi() {
        Text = "AMURSKY ONLINE";
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(1080,700);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        BackColor = Color.FromArgb(16,17,19);
        ForeColor = Color.White;
        Font = new Font("Segoe UI",10);
        Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        V8Round(this, 12);
        Color sideColor = Color.FromArgb(22,24,27);
        Color soft = Color.FromArgb(166,169,174);
        Panel side = new Panel { BackColor=sideColor, Bounds=new Rectangle(0,0,200,700) };
        Controls.Add(side);
        Label badge=V8Label(side,"A",17,20,34,34,21,Color.FromArgb(20,21,23),true);
        badge.BackColor=Color.White; badge.TextAlign=ContentAlignment.MiddleCenter; V8Round(badge,4);
        V8Label(side,"AMURSKY\nONLINE",58,16,136,47,14,Color.White,true);
        Button home=new Button(); V8Button(side,home,"⌂   Главная",16,84,168,42,true,false);
        home.Click+=(a,b)=>{status.Text=busy?"Выполняется обновление...":"Главная страница клиента.";};
        V8Line(side,16,132,168);
        V8Link(side,"▤   Форум", "forum",144);
        V8Link(side,"◈   Discord", "discord",185);
        V8Link(side,"VK   ВКонтакте", "vk",226);
        V8Link(side,"➤   Telegram", "telegram",267);
        V8Line(side,16,316,168);
        V8Link(side,"▣   Магазин", "shop",328);
        V8Line(side,16,378,168);
        V8Button(side,settings,"⚙   Настройки",16,390,168,42,false,false);
        V8Button(side,check,"↻   Обновления",16,434,168,42,false,false);
        V8Button(side,rollback,"↶   Откат версии",16,478,168,42,false,false);
        V8Label(side,"AMURSKY ENGINE 1.7",20,594,176,25,9,soft,false);
        V8Link(side,"◉   Поддержка","support",636);

        Panel titlebar=new Panel {BackColor=BackColor, Bounds=new Rectangle(200,0,880,56)};
        Controls.Add(titlebar);
        Button min=new Button(), exit=new Button();
        V8Button(titlebar,min,"−",805,4,34,34,false,false);
        V8Button(titlebar,exit,"×",842,4,34,34,false,false);
        min.TextAlign=exit.TextAlign=ContentAlignment.MiddleCenter;
        min.Font=exit.Font=new Font("Segoe UI",15);
        min.Click+=(a,b)=>WindowState=FormWindowState.Minimized;
        exit.Click+=(a,b)=>Close();
        bool dragging=false; Point mouseOrigin=Point.Empty, windowOrigin=Point.Empty;
        titlebar.MouseDown+=(a,b)=>{if(b.Button==MouseButtons.Left){dragging=true;mouseOrigin=Cursor.Position;windowOrigin=Location;titlebar.Capture=true;}};
        titlebar.MouseMove+=(a,b)=>{if(dragging){Point p=Cursor.Position;Location=new Point(windowOrigin.X+p.X-mouseOrigin.X,windowOrigin.Y+p.Y-mouseOrigin.Y);}};
        titlebar.MouseUp+=(a,b)=>{dragging=false;titlebar.Capture=false;};
        titlebar.MouseCaptureChanged+=(a,b)=>{if(!titlebar.Capture)dragging=false;};

        V8Surface hero=new V8Surface {Bounds=new Rectangle(224,56,832,356),BackColor=Color.FromArgb(25,29,32)};
        Controls.Add(hero); V8Round(hero,8);
        Image heroArt=V8LoadArt("hero.jpg");
        hero.Paint+=(a,b)=>{
            Graphics g=b.Graphics; g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Rectangle r=hero.ClientRectangle;
            using(var baseBrush=new System.Drawing.Drawing2D.LinearGradientBrush(r,Color.FromArgb(22,27,30),Color.FromArgb(37,43,47),0f))g.FillRectangle(baseBrush,r);
            Rectangle art=new Rectangle(365,0,467,356);
            if(heroArt!=null){V8Cover(g,heroArt,art);using(var fade=new System.Drawing.Drawing2D.LinearGradientBrush(art,Color.FromArgb(255,22,27,30),Color.FromArgb(10,22,27,30),0f))g.FillRectangle(fade,art);}
            else {using(var f=new Font("Segoe UI",190,FontStyle.Bold,GraphicsUnit.Pixel))using(var br=new SolidBrush(Color.FromArgb(32,255,255,255)))g.DrawString("A",f,br,490,48);}
        };
        if(heroArt!=null)hero.Disposed+=(a,b)=>heroArt.Dispose();
        V8Label(hero,"Твой город — твои правила",31,24,760,51,25,Color.White,true);
        V8Label(hero,"Создай свою историю в AMURSKY ONLINE.\nВыбирай свой путь и играй вместе с друзьями.",32,81,390,53,10,soft,true);
        V8Label(hero,"Сервер: 195.18.27.241:22267",32,133,385,29,10,soft,false);
        V8Surface track=new V8Surface {Bounds=new Rectangle(32,226,320,4),BackColor=Color.FromArgb(56,60,63)};
        hero.Controls.Add(track); V8Round(track,2);
        track.Paint+=(a,b)=>{if(busy){int x=(Environment.TickCount & Int32.MaxValue)/12%400-80;using(var br=new SolidBrush(Color.White))b.Graphics.FillRectangle(br,x,0,80,4);}};
        System.Windows.Forms.Timer anim=new System.Windows.Forms.Timer {Interval=25};
        anim.Tick+=(a,b)=>track.Invalidate(); anim.Start();
        FormClosed+=(a,b)=>anim.Dispose();
        status.Bounds=new Rectangle(32,239,390,43); status.ForeColor=soft; status.BackColor=Color.Transparent;
        status.Font=new Font("Segoe UI",9); status.AutoEllipsis=true; hero.Controls.Add(status);
        V8Button(hero,play,"Подключиться к игре",32,288,238,43,true,true);
        version.Bounds=new Rectangle(283,288,160,43);version.ForeColor=soft;version.BackColor=Color.Transparent;
        version.TextAlign=ContentAlignment.MiddleLeft;hero.Controls.Add(version);
        // The original updater controls the busy flag. This custom track is indeterminate.
        progress.Visible=false;

        V8Label(this,"НОВОСТИ ПРОЕКТА",224,438,832,35,16,Color.FromArgb(170,172,175),true);
        V8Card(224,494,408,188,"news-1.jpg","AMURSKY ENGINE 1.7","Обновление игрового клиента","Фирменное меню и загрузочная заставка.","01");
        V8Card(648,494,408,188,"news-2.jpg","GRAPHITE","Новый интерфейс","Единый графитовый стиль AMURSKY ONLINE.","02");
    }
    sealed class V8Surface : Panel {
        public V8Surface(){DoubleBuffered=true;ResizeRedraw=true;}
    }
    void V8Round(Control c,int radius){
        if(c.Width<=radius*2||c.Height<=radius*2)return;
        using(var path=new System.Drawing.Drawing2D.GraphicsPath()){
            int d=radius*2; path.AddArc(0,0,d,d,180,90);path.AddArc(c.Width-d,0,d,d,270,90);
            path.AddArc(c.Width-d,c.Height-d,d,d,0,90);path.AddArc(0,c.Height-d,d,d,90,90);path.CloseFigure();
            c.Region=new Region(path);
        }
    }
    Label V8Label(Control parent,string text,int x,int y,int w,int h,float size,Color color,bool bold){
        Label l=new Label{Text=text,Bounds=new Rectangle(x,y,w,h),AutoSize=false,ForeColor=color,BackColor=Color.Transparent,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular)};
        parent.Controls.Add(l);return l;
    }
    void V8Line(Control parent,int x,int y,int w){parent.Controls.Add(new Panel{BackColor=Color.FromArgb(43,45,48),Bounds=new Rectangle(x,y,w,1)});}
    void V8Button(Control parent,Button b,string text,int x,int y,int w,int h,bool primary,bool isPlay){
        b.Text=text;b.Bounds=new Rectangle(x,y,w,h);b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
        b.UseVisualStyleBackColor=false;b.Cursor=Cursors.Hand;b.TabStop=true;
        b.BackColor=isPlay?Color.White:primary?Color.FromArgb(39,42,45):parent.BackColor;
        b.ForeColor=isPlay?Color.FromArgb(18,19,21):primary?Color.White:Color.FromArgb(168,171,176);
        b.Font=new Font("Segoe UI",10,primary?FontStyle.Bold:FontStyle.Regular);
        b.TextAlign=isPlay?ContentAlignment.MiddleCenter:ContentAlignment.MiddleLeft;
        b.FlatAppearance.MouseOverBackColor=isPlay?Color.Gainsboro:Color.FromArgb(47,50,53);
        b.FlatAppearance.MouseDownBackColor=isPlay?Color.Silver:Color.FromArgb(57,60,63);
        parent.Controls.Add(b);V8Round(b,5);
    }
    void V8Link(Control parent,string name,string key,int y){
        Button b=new Button();V8Button(parent,b,name,16,y,168,40,false,false);
        b.Click+=(a,e)=>{try{
            string file=Path.Combine(root,"launcher-links.txt");
            string value=null;
            if(File.Exists(file))foreach(string line in File.ReadAllLines(file)){int p=line.IndexOf('=');if(p>0&&line.Substring(0,p).Trim().Equals(key,StringComparison.OrdinalIgnoreCase)){value=line.Substring(p+1).Trim();break;}}
            if(String.IsNullOrWhiteSpace(value)){status.Text="Ссылка пока не настроена: "+key;return;}
            Uri uri=SecureUri(value);Process.Start(new ProcessStartInfo(uri.AbsoluteUri){UseShellExecute=true});
        }catch(Exception ex){status.Text=ex.Message;}};
    }
    Image V8LoadArt(string name){
        try{string p=Path.Combine(root,"launcher-art",name);if(File.Exists(p))using(Image src=Image.FromFile(p))return new Bitmap(src);}catch{}
        return null;
    }
    void V8Cover(Graphics g,Image image,Rectangle rect){
        float scale=Math.Max((float)rect.Width/image.Width,(float)rect.Height/image.Height);
        float w=image.Width*scale,h=image.Height*scale;
        System.Drawing.Drawing2D.GraphicsState state=g.Save();g.SetClip(rect,System.Drawing.Drawing2D.CombineMode.Intersect);
        g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        g.DrawImage(image,rect.X+(rect.Width-w)/2,rect.Y+(rect.Height-h)/2,w,h);g.Restore(state);
    }
    void V8Card(int x,int y,int w,int h,string art,string heading,string title,string body,string mark){
        V8Surface card=new V8Surface{Bounds=new Rectangle(x,y,w,h),BackColor=Color.FromArgb(30,32,35)};Controls.Add(card);V8Round(card,7);
        Image image=V8LoadArt(art);
        card.Paint+=(a,b)=>{Graphics g=b.Graphics;Rectangle r=card.ClientRectangle;
            using(var gradient=new System.Drawing.Drawing2D.LinearGradientBrush(r,Color.FromArgb(49,52,55),Color.FromArgb(19,20,22),90f))g.FillRectangle(gradient,r);
            if(image!=null){V8Cover(g,image,r);using(var shade=new System.Drawing.Drawing2D.LinearGradientBrush(r,Color.FromArgb(35,0,0,0),Color.FromArgb(235,0,0,0),90f))g.FillRectangle(shade,r);}
            else{using(var f=new Font("Segoe UI",70,FontStyle.Bold,GraphicsUnit.Pixel))using(var brush=new SolidBrush(Color.FromArgb(25,255,255,255)))g.DrawString(mark,f,brush,w-123,1);}
        };
        if(image!=null)card.Disposed+=(a,b)=>image.Dispose();
        V8Label(card,heading,16,18,w-32,40,19,Color.White,true);
        V8Label(card,title,16,109,w-32,26,12,Color.White,true);
        V8Label(card,body,16,139,w-32,42,10,Color.FromArgb(205,205,205),false);
    }
    string ClientDir(long v) { return v==BaseVersion?root:Path.Combine(versions,v.ToString(CultureInfo.InvariantCulture)); }
    bool ValidClient(string dir) { return File.Exists(Path.Combine(dir,GameExe))&&File.Exists(Path.Combine(dir,"MTA","core.dll")); }
    long ActiveVersion() { long n; if(File.Exists(pointer)&&long.TryParse(File.ReadAllText(pointer).Trim(),out n)&&n>=BaseVersion&&ValidClient(ClientDir(n))) return n; return BaseVersion; }
    void AtomicWrite(string file,string value) { string temp=file+".tmp-"+Guid.NewGuid().ToString("N"); File.WriteAllText(temp,value,new UTF8Encoding(false)); try {if(File.Exists(file)) File.Replace(temp,file,null); else File.Move(temp,file);} finally {if(File.Exists(temp)) File.Delete(temp);} }
    void RefreshState() { long v=ActiveVersion(); version.Text="Сборка V"+v; play.Enabled=!busy&&ValidClient(ClientDir(v)); check.Enabled=settings.Enabled=rollback.Enabled=!busy; }
    void Play() { try {string dir=ClientDir(ActiveVersion()); if(!ValidClient(dir)) throw new Exception("Распакуйте лаунчер рядом с игровым клиентом."); Process.Start(new ProcessStartInfo(Path.Combine(dir,GameExe)){WorkingDirectory=dir,UseShellExecute=true}); status.Text="Игровой клиент запущен.";}catch(Exception e){MessageBox.Show(e.Message,"Ошибка запуска");} }
    void Settings() {
        using(var d=new Form {Text="Настройки лаунчера",ClientSize=new Size(540,180),StartPosition=FormStartPosition.CenterParent,BackColor=bg,ForeColor=Color.White,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}) {
            var l=new Label{Text="HTTPS-адрес подписанного manifest.txt (пусто — без обновлений)",Bounds=new Rectangle(15,15,510,42)};
            var t=new TextBox{Bounds=new Rectangle(15,62,510,27),Text=File.Exists(urlFile)?File.ReadAllText(urlFile).Trim():""};
            var b=new Button{Text="Сохранить",Bounds=new Rectangle(370,113,155,37),DialogResult=DialogResult.OK,BackColor=Color.White,ForeColor=bg,FlatStyle=FlatStyle.Flat};
            d.Controls.AddRange(new Control[]{l,t,b}); d.AcceptButton=b;
            if(d.ShowDialog(this)==DialogResult.OK) { try {string u=t.Text.Trim(); if(u.Length==0){if(File.Exists(urlFile))File.Delete(urlFile);} else {SecureUri(u);AtomicWrite(urlFile,u);} status.Text="Настройки сохранены.";}catch(Exception e){MessageBox.Show(e.Message);} }
        }
    }
    void Rollback() { try {long cur=ActiveVersion(); long prev=BaseVersion; if(Directory.Exists(versions)) foreach(string dir in Directory.GetDirectories(versions)){long n;if(long.TryParse(Path.GetFileName(dir),out n)&&n<cur&&n>prev&&ValidClient(dir))prev=n;} if(prev>=cur||!ValidClient(ClientDir(prev))){status.Text="Предыдущая версия не найдена.";return;} AtomicWrite(pausedFile,"1"); AtomicWrite(pointer,prev.ToString(CultureInfo.InvariantCulture)); RefreshState(); status.Text="Возврат к V"+prev+". Автообновление приостановлено.";}catch(Exception e){status.Text=e.Message;} }
    async Task CheckUpdate() {
        if(busy)return;
        if(!File.Exists(urlFile)){status.Text="Укажите адрес канала обновлений в настройках.";return;}
        busy=true; RefreshState(); progress.Visible=true; status.Text="Проверка подписанного обновления...";
        try {string u=File.ReadAllText(urlFile).Trim(); long current=ActiveVersion(); long installed=await Task.Run(()=>UpdateClient(u,current)); status.Text=installed>current?"Установлена сборка V"+installed:"Новых обновлений нет.";}
        catch(Exception ex){status.Text="Обновление не установлено: "+ex.Message; MessageBox.Show(ex.Message,"Обновление AMURSKY",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        finally {busy=false; progress.Visible=false; RefreshState();}
    }
    static Uri SecureUri(string u) { Uri v; if(!Uri.TryCreate(u,UriKind.Absolute,out v)||v.Scheme!=Uri.UriSchemeHttps||!String.IsNullOrEmpty(v.UserInfo))throw new Exception("Требуется HTTPS-адрес без логина и пароля.");return v; }
    static HttpWebResponse Open(string url) {Uri u=SecureUri(url);for(int i=0;i<6;i++){var r=(HttpWebRequest)WebRequest.Create(u);r.AllowAutoRedirect=false;r.Timeout=30000;r.ReadWriteTimeout=30000;r.UserAgent="AMURSKY-Launcher/1.6";var res=(HttpWebResponse)r.GetResponse();int code=(int)res.StatusCode;if(code>=300&&code<400){string loc=res.Headers["Location"];res.Dispose();if(String.IsNullOrEmpty(loc))throw new Exception("Некорректное перенаправление.");u=SecureUri(new Uri(u,loc).AbsoluteUri);continue;}if(code!=200){res.Dispose();throw new Exception("HTTP "+code);}return res;}throw new Exception("Слишком много перенаправлений.");}
    static void CopyLimited(Stream input,Stream output,long limit){byte[] buf=new byte[65536];long total=0;int n;while((n=input.Read(buf,0,buf.Length))>0){total+=n;if(total>limit)throw new Exception("Превышен допустимый размер файла.");output.Write(buf,0,n);}}
    static byte[] DownloadSmall(string u){using(var r=Open(u))using(var s=r.GetResponseStream())using(var m=new MemoryStream()){CopyLimited(s,m,65536);return m.ToArray();}}
    static string Hash(string p){using(var h=SHA256.Create())using(var s=File.OpenRead(p))return BitConverter.ToString(h.ComputeHash(s)).Replace("-","").ToLowerInvariant();}
    static void Verify(byte[] payload,byte[] sig){using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Amursky.PublicKey"))using(var rd=new StreamReader(s))using(var rsa=new RSACryptoServiceProvider(new CspParameters(24))){rsa.PersistKeyInCsp=false;rsa.FromXmlString(rd.ReadToEnd());if(!rsa.VerifyData(payload,CryptoConfig.MapNameToOID("SHA256"),sig))throw new Exception("Цифровая подпись обновления недействительна.");}}
    long UpdateClient(string url,long current) {
        string[] lines=Encoding.ASCII.GetString(DownloadSmall(url)).Trim().Split('\n');if(lines.Length!=2)throw new Exception("Неверный формат манифеста.");
        byte[] payload=Convert.FromBase64String(lines[0].Trim()), sig=Convert.FromBase64String(lines[1].Trim());Verify(payload,sig);
        string[] fields=Encoding.UTF8.GetString(payload).Split('\n');long v;
        if(fields.Length!=3||!long.TryParse(fields[0],NumberStyles.None,CultureInfo.InvariantCulture,out v)||v<BaseVersion||!System.Text.RegularExpressions.Regex.IsMatch(fields[2],"^[a-f0-9]{64}$"))throw new Exception("Неверные данные манифеста.");
        SecureUri(fields[1]);if(v<=current)return current;
        Directory.CreateDirectory(versions);string target=ClientDir(v);string token=Guid.NewGuid().ToString("N"), staging=Path.Combine(versions,".staging-"+token), zip=Path.Combine(versions,".download-"+token+".zip");
        // Never overwrite an existing client directory. A rollback can reselect a verified version by downloading anew only after manual removal.
        if(Directory.Exists(target))throw new Exception("Папка этой версии уже существует. Проверьте её перед повторной установкой.");
        try{using(var r=Open(fields[1]))using(var s=r.GetResponseStream())using(var f=new FileStream(zip,FileMode.CreateNew))CopyLimited(s,f,2L*1024*1024*1024);
            if(!String.Equals(Hash(zip),fields[2],StringComparison.Ordinal))throw new Exception("Контрольная сумма архива не совпадает.");
            Directory.CreateDirectory(staging);Extract(zip,staging);if(!ValidClient(staging))throw new Exception("В архиве отсутствуют файлы клиента.");
            Directory.Move(staging,target);AtomicWrite(pointer,v.ToString(CultureInfo.InvariantCulture));return v;
        }finally{if(File.Exists(zip))File.Delete(zip);if(Directory.Exists(staging))Directory.Delete(staging,true);}
    }
    static void Extract(string zip,string dir){string prefix=Path.GetFullPath(dir)+Path.DirectorySeparatorChar;long total=0;using(var z=ZipFile.OpenRead(zip)){foreach(var e in z.Entries){string name=e.FullName.Replace('\\','/');string[] parts=name.TrimEnd('/').Split('/');foreach(string p in parts){if(p.Length==0||p=="."||p==".."||p.EndsWith(".")||p.EndsWith(" ")||p.IndexOfAny(Path.GetInvalidFileNameChars())>=0||System.Text.RegularExpressions.Regex.IsMatch(p,@"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))throw new Exception("Недопустимый путь в архиве.");}string dest=Path.GetFullPath(Path.Combine(dir,name.Replace('/',Path.DirectorySeparatorChar)));if(!dest.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new Exception("Недопустимый путь в архиве.");if(name.EndsWith("/")){Directory.CreateDirectory(dest);continue;} total+=e.Length;if(total>5L*1024*1024*1024)throw new Exception("Распакованный архив слишком большой.");Directory.CreateDirectory(Path.GetDirectoryName(dest));using(var input=e.Open())using(var output=new FileStream(dest,FileMode.CreateNew))CopyLimited(input,output,e.Length);}}}
}
