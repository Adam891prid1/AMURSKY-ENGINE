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

[assembly: AssemblyTitle("MTA Launcher")]
[assembly: AssemblyProduct("MTA Development Edition")]
[assembly: AssemblyDescription("MTA development launcher")]
[assembly: AssemblyVersion("1.7.9.0")]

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
        Text = "MTA Launcher";
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(1000,620);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        BackColor = Color.FromArgb(17,17,19);
        ForeColor = Color.White;
        Font = new Font("Segoe UI",10);
        DoubleBuffered = true;

        Icon = System.Drawing.Icon.ExtractAssociatedIcon(
            Application.ExecutablePath);

        V8Round(this,10);

        Color soft = Color.FromArgb(155,155,160);
        Color surface = Color.FromArgb(29,29,32);
        Color white = Color.FromArgb(245,245,245);

        Panel side = new Panel {
            BackColor=Color.FromArgb(22,22,24),
            Bounds=new Rectangle(0,0,210,620)
        };

        Controls.Add(side);

        V8Label(side,"MTA",20,22,170,45,29,white,true);
        V8Label(side,"DEVELOPMENT EDITION",
            22,69,185,24,8,soft,false);

        V8Line(side,18,110,174);

        Button home = new Button();

        V8Button(side,home,"Главная",
            16,128,178,42,true,false);

        home.Click+=(a,b)=>RefreshState();

        Button resources = new Button();

        V8Button(side,resources,"Ресурсы сервера",
            16,180,178,42,false,false);

        resources.Click+=(a,b)=>DevOpen(
            Path.Combine(DevServerDir(),
            @"mods\deathmatch\resources"));

        Button development = new Button();

        V8Button(side,development,"Разработка",
            16,228,178,42,false,false);

        development.Click+=(a,b)=>DevOpen(
            Path.GetFullPath(Path.Combine(
            root,"..","Development")));

        Button logs = new Button();

        V8Button(side,logs,"Журнал сервера",
            16,276,178,42,false,false);

        logs.Click+=(a,b)=>DevShowLog();

        Button clientFolder = new Button();

        V8Button(side,clientFolder,"Файлы клиента",
            16,324,178,42,false,false);

        clientFolder.Click+=(a,b)=>DevOpen(root);

        V8Line(side,18,388,174);

        V8Button(side,settings,"Настройки",
            16,405,178,42,false,false);

        V8Button(side,check,"Обновления",
            16,453,178,42,false,false);

        V8Button(side,rollback,"Откат версии",
            16,501,178,42,false,false);

        V8Label(side,"MTA 1.7 / V9",
            22,580,170,24,10,soft,false);

        Panel titlebar = new Panel {
            BackColor=BackColor,
            Bounds=new Rectangle(210,0,790,52)
        };

        Controls.Add(titlebar);

        V8Label(titlebar,"Рабочая среда",
            24,12,400,30,12,soft,false);

        Button min = new Button();
        Button exit = new Button();

        V8Button(titlebar,min,"-",
            704,8,36,32,false,false);

        V8Button(titlebar,exit,"×",
            744,8,36,32,false,false);

        min.TextAlign=ContentAlignment.MiddleCenter;
        exit.TextAlign=ContentAlignment.MiddleCenter;

        min.Click+=(a,b)=>
            WindowState=FormWindowState.Minimized;

        exit.Click+=(a,b)=>Close();

        bool dragging=false;
        Point mouseOrigin=Point.Empty;
        Point windowOrigin=Point.Empty;

        titlebar.MouseDown+=(a,b)=>{
            if(b.Button==MouseButtons.Left){
                dragging=true;
                mouseOrigin=Cursor.Position;
                windowOrigin=Location;
                titlebar.Capture=true;
            }
        };

        titlebar.MouseMove+=(a,b)=>{
            if(dragging){
                Point p=Cursor.Position;

                Location=new Point(
                    windowOrigin.X+p.X-mouseOrigin.X,
                    windowOrigin.Y+p.Y-mouseOrigin.Y);
            }
        };

        titlebar.MouseUp+=(a,b)=>{
            dragging=false;
            titlebar.Capture=false;
        };

        titlebar.MouseCaptureChanged+=(a,b)=>{
            if(!titlebar.Capture)dragging=false;
        };

        V8Label(this,"Главная",
            238,65,730,40,25,white,true);

        V8Label(this,
            "Разработка и тестирование модификаций",
            240,109,730,28,11,soft,false);

        Panel hero = new Panel {
            BackColor=surface,
            Bounds=new Rectangle(238,155,734,205)
        };

        Controls.Add(hero);
        V8Round(hero,10);

        V8Label(hero,"ИГРОВОЙ КЛИЕНТ",
            24,18,500,24,9,soft,true);

        V8Label(hero,"Multi Theft Auto",
            24,47,680,55,29,white,true);

        V8Label(hero,"San Andreas / 1.7",
            26,104,660,30,12,soft,false);

        V8Button(hero,play,"Запустить игру",
            24,151,240,40,true,true);

        version.Bounds=new Rectangle(290,151,350,40);
        version.ForeColor=soft;
        version.TextAlign=ContentAlignment.MiddleLeft;
        version.BackColor=Color.Transparent;
        hero.Controls.Add(version);

        Panel server = new Panel {
            BackColor=surface,
            Bounds=new Rectangle(238,377,734,148)
        };

        Controls.Add(server);
        V8Round(server,10);

        V8Label(server,"Локальный сервер",
            24,17,420,32,17,white,true);

        V8Label(server,"127.0.0.1:22003",
            25,53,400,25,11,soft,false);

        Label serverState = V8Label(
            server,"Проверка состояния",
            475,22,235,30,11,soft,false);

        serverState.TextAlign =
            ContentAlignment.MiddleRight;

        Button startServer = new Button();
        Button stopServer = new Button();
        Button serverFiles = new Button();

        V8Button(server,startServer,"Запустить сервер",
            24,94,205,36,true,true);

        V8Button(server,stopServer,"Остановка сервера",
            241,94,205,36,true,false);

        V8Button(server,serverFiles,"Открыть папку",
            458,94,252,36,true,false);

        stopServer.TextAlign =
            ContentAlignment.MiddleCenter;

        serverFiles.TextAlign =
            ContentAlignment.MiddleCenter;

        startServer.Click+=(a,b)=>DevStartServer();

        stopServer.Click+=(a,b)=>{
            MessageBox.Show(this,
                "Для безопасной остановки введите shutdown "
                +"в консоли запущенного сервера.",
                "Остановка сервера",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        };

        serverFiles.Click+=(a,b)=>
            DevOpen(DevServerDir());

        V8Label(this,"РАБОЧАЯ ПАПКА",
            240,542,700,22,9,soft,true);

        V8Label(this,"D:\\MTA_DEV",
            240,563,700,24,11,white,false);

        status.Bounds=new Rectangle(240,591,730,24);
        status.ForeColor=soft;
        status.Font=new Font("Segoe UI",9);
        status.AutoEllipsis=true;

        Controls.Add(status);

        progress.Visible=false;

        System.Windows.Forms.Timer monitor =
            new System.Windows.Forms.Timer();

        monitor.Interval=1500;

        Action refreshServer=()=>{
            bool running=DevServerRunning();

            serverState.Text=running
                ?"Сервер запущен"
                :"Сервер выключен";

            serverState.ForeColor=running
                ?white:soft;

            startServer.Enabled=
                !running && File.Exists(DevServerExe());

            stopServer.Enabled=running;
        };

        monitor.Tick+=(a,b)=>refreshServer();
        monitor.Start();
        refreshServer();

        FormClosed+=(a,b)=>monitor.Dispose();
    }

    string DevServerDir(){
        return Path.GetFullPath(
            Path.Combine(root,"..","Server","server"));
    }

    string DevServerExe(){
        return Path.Combine(
            DevServerDir(),"MTA Server64.exe");
    }

    bool DevServerRunning(){
        string expected=DevServerExe();

        foreach(Process p in Process.GetProcessesByName(
            "MTA Server64")){

            using(p){
                try{
                    if(String.Equals(
                        p.MainModule.FileName,
                        expected,
                        StringComparison.OrdinalIgnoreCase)){
                        return true;
                    }
                }catch{}
            }
        }

        return false;
    }

    void DevStartServer(){
        try{
            if(DevServerRunning()){
                status.Text="Сервер уже запущен.";
                return;
            }

            if(!File.Exists(DevServerExe())){
                throw new Exception(
                    "Файл сервера не найден.");
            }

            Process.Start(new ProcessStartInfo(
                DevServerExe()){
                    WorkingDirectory=DevServerDir(),
                    UseShellExecute=true
                });

            status.Text="Выполнен запуск сервера.";

        }catch(Exception e){
            MessageBox.Show(e.Message,
                "Ошибка запуска сервера");
        }
    }

    void DevOpen(string path){
        try{
            if(!Directory.Exists(path)){
                throw new Exception("Папка не найдена: "+path);
            }

            Process.Start(new ProcessStartInfo(path){
                UseShellExecute=true
            });

        }catch(Exception e){
            MessageBox.Show(e.Message,"Ошибка");
        }
    }

    void DevShowLog(){
        try{
            string path=Path.Combine(
                DevServerDir(),
                @"mods\deathmatch\logs\server.log");

            if(!File.Exists(path)){
                throw new Exception(
                    "Журнал сервера пока отсутствует.");
            }

            Process.Start(new ProcessStartInfo(
                "notepad.exe","\""+path+"\""));

        }catch(Exception e){
            MessageBox.Show(e.Message,"Журнал сервера");
        }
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
        catch(Exception ex){status.Text="Обновление не установлено: "+ex.Message; MessageBox.Show(ex.Message,"Обновление клиента",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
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
