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
[assembly: AssemblyVersion("1.6.7.0")]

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
        urlFile = Path.Combine(root,"amursky-update-url.txt"); pausedFile = Path.Combine(root,"amursky-pause-updates.txt");
        Text="AMURSKY ONLINE"; ClientSize=new Size(650,405); StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false; BackColor=bg; ForeColor=Color.White;
        Font=new Font("Segoe UI",10); AutoScaleMode=AutoScaleMode.Font;
        Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Label brand = new Label {Text="AMURSKY ONLINE",Font=new Font("Segoe UI",28,FontStyle.Bold),ForeColor=Color.White,AutoSize=false,Bounds=new Rectangle(28,26,594,66)};
        Label sub = new Label {Text="ИГРОВОЙ КЛИЕНТ  /  ENGINE 1.6",ForeColor=muted,Bounds=new Rectangle(32,100,586,26)};
        Label server = new Label {Text="195.18.27.241:22267",ForeColor=muted,Bounds=new Rectangle(32,130,586,24)};
        Controls.Add(brand); Controls.Add(sub); Controls.Add(server);
        MakeButton(play,"ИГРАТЬ",32,178,586,55,true);
        MakeButton(check,"Проверить обновления",32,247,286,42,false);
        MakeButton(settings,"Настройки лаунчера",332,247,286,42,false);
        MakeButton(rollback,"Предыдущая версия",32,301,286,34,false);
        version.Bounds=new Rectangle(332,301,286,34); version.ForeColor=muted; version.TextAlign=ContentAlignment.MiddleRight; Controls.Add(version);
        progress.Bounds=new Rectangle(32,350,586,7); progress.Style=ProgressBarStyle.Marquee; progress.MarqueeAnimationSpeed=25; progress.Visible=false; Controls.Add(progress);
        status.Bounds=new Rectangle(32,369,586,30); status.ForeColor=muted; Controls.Add(status);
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
