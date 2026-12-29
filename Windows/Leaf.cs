using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Net;
using System.Threading.Tasks;
using System.Xml.Serialization;

public class Entry {
 public string Title,Source=""; public DateTime At,End; public bool All,Remote;
 public bool On(DateTime d){return At.Date<=d && End>d;}
}
public class Feed {
 public string Id=Guid.NewGuid().ToString(),Name="日历",Url="",Status="";
 public int Tint=Color.SteelBlue.ToArgb(); public bool Enabled=true;
 public override string ToString(){return (Enabled?"":"[停用] ")+Name+"   "+Status;}
}
public class Data {
 public List<Feed> Feeds=new List<Feed>();
 public bool FixedHeight;
 public int Theme=0,Accent=0,W=376,MaxH=760,Text=100,Head=0,View=0,Gap=1,Mark=1,Days=7,Cap=3,Layer=0,Alert=0;
 public bool Weekend=true,Merge=true,HidePast=false,Countdown=true,Progress=true,Through,Motion=true,Glass,Privacy,Lunar=true,Holidays=true,Footer=true,ShowDate=true,ShowTime=true;
 public string Chinese="",Latin="";
 public Data Copy(){var d=(Data)MemberwiseClone();d.Feeds=Feeds.ConvertAll(f=>new Feed{Id=f.Id,Name=f.Name,Url=f.Url,Status=f.Status,Tint=f.Tint,Enabled=f.Enabled});d.Items=new List<Entry>(Items);return d;}

 public int Zoom=100, Alpha=100, Minutes=30; public bool Locked,Compact,Sunday,Snap=true;
 public int X=int.MinValue,Y; public string Url="";
 public List<Entry> Items=new List<Entry>();
}
class Leaf:Form {
 [StructLayout(LayoutKind.Sequential)]struct WindowEdges{public int left,top,right,bottom;}
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out WindowEdges rect);
 Rectangle Actual(){WindowEdges r;GetWindowRect(Handle,out r);return Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom);}
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 static string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Dayleaf"),path=Path.Combine(dir,"calendar.xml");
 Data data=new Data();
 XmlSerializer xml=new XmlSerializer(typeof(Data));
 Data settingsBase;
 Data Live{get{return settingsBase??data;}}
 bool pendingSync;
 int generation;
 Timer fallback=new Timer{Interval=250};
 int fallbackTicks;
 void WatchDesktop(){
 if(foregroundHook!=IntPtr.Zero||closing)return;
 foregroundHook=SetWinEventHook(3,3,IntPtr.Zero,foreground,0,0,2);
 fallback.Enabled=foregroundHook==IntPtr.Zero;
 }
 void CheckDesktop(){
 if(++fallbackTicks>=240){fallbackTicks=0;WatchDesktop();}
 if(!hidden&&!dialog&&data.Layer==0)RestoreDesktop();
 }
 void Save(){if(readOnly)return;try{using(var f=File.Create(path+".tmp"))xml.Serialize(f,Live);if(File.Exists(path))File.Replace(path+".tmp",path,path+".bak");else File.Move(path+".tmp",path);}catch(Exception e){if(path.EndsWith("test.xml"))throw;MessageBox.Show(e.Message,"保存失败");}}

 [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,int cmd);
 [DllImport("user32.dll")]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string name,string title);
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int n);
 [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr h,int n,int v);
 [DllImport("user32.dll")]static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dst,ref Point p,ref Size s,IntPtr src,ref Point zero,int key,ref Blend blend,int flags);
 [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr h);
 [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr h);
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr h);
 [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr h,IntPtr obj);
 [StructLayout(LayoutKind.Sequential)]struct Blend{public byte op,flags,alpha,format;}
 [StructLayout(LayoutKind.Sequential)]struct Composition{public int attr;public IntPtr ptr;public int length;}
 [DllImport("user32.dll")]static extern int SetWindowCompositionAttribute(IntPtr h,ref Composition a);
 [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int val,int len);
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int val,int len);
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08080080;return p;}}
 protected override bool ShowWithoutActivation{get{return true;}}
 delegate void ForegroundCallback(IntPtr hook,uint type,IntPtr hwnd,int obj,int child,uint thread,uint time);
 [DllImport("user32.dll")]static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,ForegroundCallback callback,uint process,uint thread,uint flags);
 [DllImport("user32.dll")]static extern bool UnhookWinEvent(IntPtr hook);
 [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr hwnd,int command);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr hwnd);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder name,int capacity);
 ForegroundCallback foreground;
 IntPtr foregroundHook;
 Timer settle=new Timer{Interval=120};
 bool pendingRestore;
 void OnForeground(IntPtr hook,uint type,IntPtr hwnd,int obj,int child,uint thread,uint time){
 if(closing||hidden||!IsHandleCreated||data.Layer!=0)return;
 var name=new System.Text.StringBuilder(80);
 GetClassName(hwnd,name,name.Capacity);
 string cls=name.ToString();
 if(cls=="Progman"||cls=="WorkerW"||cls=="Shell_TrayWnd"||cls=="Shell_SecondaryTrayWnd")QueueRestore();
 }
 void QueueRestore(){
 if(pendingRestore||testing||hidden||closing||!IsHandleCreated||!timer.Enabled)return;
 pendingRestore=true;
 BeginInvoke((Action)(()=>{pendingRestore=false;if(closing||hidden)return;RestoreDesktop();settle.Stop();settle.Start();}));
 }
 void RestoreDesktop(){
 if(hidden||closing||sizing||dragging||!IsHandleCreated)return;
 if(IsIconic(Handle)||!Visible){ShowWindow(Handle,4);Draw();}
 Layer();
 }
 protected override void WndProc(ref Message m){
 if(m.Msg==0x21){m.Result=(IntPtr)3;return;}
 if(m.Msg==0x7e||m.Msg==0x1a||m.Msg==0x218)dirty=true;
 if(m.Msg==0x20a){ScrollBy((short)(m.WParam.ToInt64()>>16)>0?-1:1);return;}
 base.WndProc(ref m);
 if(m.Msg==5&&m.WParam==(IntPtr)1)QueueRestore();}
 static System.Threading.EventWaitHandle signal;
 bool dirty,dialog,busy,testing,closing,sizing,readOnly,hidden;
 DateTime day=DateTime.Today,today=DateTime.Today,next=DateTime.Now;
 string state="";
 NotifyIcon tray=new NotifyIcon(); ContextMenuStrip menu=new ContextMenuStrip();
 Timer trayClick=new Timer{Interval=SystemInformation.DoubleClickTime};
 Timer timer=new Timer(); int scroll,maxScroll,bodyTop,contentEnd,gridTop,rows,hover=-1,topHover=-1,frame;
 float scale,dpi; Point anchor,startPos;bool dragging;int startWidth,startHeight;
 List<Tuple<Rectangle,Entry>> hits=new List<Tuple<Rectangle,Entry>>();
 HashSet<Tuple<string,string,DateTime,DateTime>> reminded=new HashSet<Tuple<string,string,DateTime,DateTime>>();
 bool MarkReminder(Entry e){return reminded.Add(Tuple.Create(e.Source,e.Title,e.At,e.End));}
 Color ink,pine,gray,mint,cream,card;
 PrivateFontCollection cn=new PrivateFontCollection(),en=new PrivateFontCollection();
 static Color C(string s){return ColorTranslator.FromHtml("#"+s);}
 static int Clamp(int v,int min,int max){return Math.Max(min,Math.Min(v,max));}
 static Data Read(string p){using(var f=File.OpenRead(p))using(var reader=System.Xml.XmlReader.Create(f,new System.Xml.XmlReaderSettings{DtdProcessing=System.Xml.DtdProcessing.Prohibit,MaxCharactersInDocument=64000000})){
 var d=(Data)new XmlSerializer(typeof(Data)).Deserialize(reader);
 if(d.Url!=""){var source=new Feed{Url=d.Url,Name="原有订阅"};d.Feeds.Add(source);foreach(var i in d.Items.Where(i=>i.Remote))i.Source=source.Id;d.Url="";}
 foreach(var v in new[]{new[]{d.Zoom,50,180},new[]{d.Alpha,10,100},new[]{d.W,280,900},new[]{d.MaxH,220,1600},new[]{d.Text,75,135},new[]{d.Theme,0,3},new[]{d.View,0,2},new[]{d.Gap,0,2},new[]{d.Head,0,2},new[]{d.Mark,0,3},new[]{d.Days,1,31},new[]{d.Cap,0,30},new[]{d.Layer,0,2},new[]{d.Minutes,0,1440},new[]{d.Alert,0,60}})if(v[0]<v[1]||v[0]>v[2])throw new InvalidDataException();
 if(d.Feeds.Any(x=>x==null||String.IsNullOrEmpty(x.Id)||String.IsNullOrEmpty(x.Url))||d.Items.Any(i=>i==null||i.Title==null))throw new InvalidDataException();
 if(d.Compact&&d.View==2)d.View=0;
 return d;}}
 public Leaf(bool test){
 testing=test;Text="叶历 · Dayleaf";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
 cn.AddFontFile(Path.GetFullPath("assets/hand.ttf"));en.AddFontFile(Path.GetFullPath("assets/round.ttf"));
 Directory.CreateDirectory(dir);
 if(!test&&File.Exists(path))try{data=Read(path);}catch{readOnly=true;MessageBox.Show("日历数据无法读取，已保护原文件。请在设置中恢复备份。","叶历");}
 using(var dc=CreateGraphics())dpi=dc.DpiX/96f;
 menu.Items.Add("设置…",null,(s,e)=>Settings(0));
 menu.Items.Add("找回窗口并解锁",null,(s,e)=>Recover());
 var hideItem=menu.Items.Add("隐藏窗口",null,(s,e)=>SetHidden(!hidden));
 menu.Items.Add("回到今天",null,(s,e)=>SelectDay(DateTime.Today));
 menu.Items.Add("新建日程",null,(s,e)=>Edit(null));
 menu.Items.Add("日历源…",null,(s,e)=>Settings(4));
 menu.Items.Add("立即同步",null,(s,e)=>Sync());
 menu.Items.Add("退出叶历",null,(s,e)=>Close());
 menu.Opening+=(s,e)=>{if(dialog)e.Cancel=true;else hideItem.Text=hidden?"显示窗口":"隐藏窗口";};
 MenuStyle();
 if(!test){tray.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);tray.Text="叶历 · 单击隐藏/显示，双击找回，右键设置";tray.ContextMenuStrip=menu;trayClick.Tick+=(s,e)=>{trayClick.Stop();SetHidden(!hidden);};
 tray.MouseClick+=(s,e)=>{trayClick.Stop();if(e.Button==MouseButtons.Left&&!dialog)trayClick.Start();};
 tray.MouseDoubleClick+=(s,e)=>{trayClick.Stop();if(e.Button==MouseButtons.Left)Recover();};tray.Visible=true;}
 if(data.Minutes==0)Schedule();
 timer.Interval=1000;timer.Tick+=(s,e)=>Tick();
 Shown+=(s,e)=>{Apply();if(!test){timer.Start();settle.Tick+=(sender,args)=>{settle.Stop();RestoreDesktop();};
 foreground=OnForeground;fallback.Tick+=(sender,args)=>CheckDesktop();WatchDesktop();Remind();
 Task.Run(()=>SystemFonts());}};
 FormClosed+=(s,e)=>{closing=true;fallback.Dispose();if(foregroundHook!=IntPtr.Zero)UnhookWinEvent(foregroundHook);settle.Dispose();timer.Stop();trayClick.Dispose();tray.Dispose();};
 }
 void SetHidden(bool hide){
 if(dialog)return;
 hidden=hide;
 if(hidden)Hide();
 else{Show();Apply();frame=0;}
 }
 void Recover(){
 if(dialog)return;hidden=false;data.Through=false;data.Locked=false;data.Layer=0;data.X=int.MinValue;data.Alpha=Math.Max(65,data.Alpha);
 Show();Apply();Remember();SetWindowPos(Handle,IntPtr.Zero,0,0,0,0,83);frame=-3;
 }
 void Layer(){
 if(hidden||(dialog&&data.Layer!=0))return;
 if(data.Layer==2){SetWindowPos(Handle,(IntPtr)(-1),0,0,0,0,19);return;}
 if((GetWindowLong(Handle,-20)&8)!=0)SetWindowPos(Handle,(IntPtr)(-2),0,0,0,0,19);
 if(data.Layer!=0)return;
 IntPtr desk=IntPtr.Zero;
 for(int j=0;j<1500;j++){desk=FindWindowEx(IntPtr.Zero,desk,null,null);if(desk==IntPtr.Zero||FindWindowEx(desk,IntPtr.Zero,"SHELLDLL_DefView",null)!=IntPtr.Zero)break;}
 if(desk!=IntPtr.Zero){
 var prev=GetWindow(desk,3);
 if(prev!=Handle)SetWindowPos(Handle,prev==IntPtr.Zero||(GetWindowLong(prev,-20)&8)!=0?IntPtr.Zero:prev,0,0,0,0,19);
 }else dirty=true;
 }
 void Tick(){
 if(closing)return;
 var date=DateTime.Today;
 if(today!=date){if(day==today)day=date;today=date;scroll=0;if(!hidden)Draw();}
 Remind();
 if(!busy&&!readOnly&&DateTime.Now>=next)Sync(true);
 if(dialog||dragging||sizing||menu.Visible)return;
 if(signal!=null&&signal.WaitOne(0)){Recover();return;}
 if(!hidden){
 if(WindowState==FormWindowState.Minimized){WindowState=FormWindowState.Normal;dirty=true;}
 if(!Visible){Show();dirty=true;}
 if(!Screen.AllScreens.Any(s=>s.WorkingArea.IntersectsWith(new Rectangle(Left,Top,Width,36))))data.X=int.MinValue;
 if(dirty||data.X==int.MinValue){dirty=false;Apply();Remember();}
 if(++frame>=0&&frame%3==0)Layer();
 }else frame++;
 if(frame%15==0&&!hidden)Draw();
 }
 void Apply(){
 bool dark=data.Theme==2||data.Theme==3||(data.Theme==1&&Convert.ToInt32(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1)??1)==0);
 ink=C(dark?"EFF5F1":"213933");gray=C(dark?"B4C2BC":"647A72");pine=data.Accent==0?C(dark?"85D9B9":"236452"):Color.FromArgb(data.Accent);
 cream=C(data.Theme==3?"000000":dark?"18231F":"F8FAF6");card=C(data.Theme==3?"101010":dark?"24332D":"FFFFFF");mint=Mix(card,pine,.15);
 int ex=GetWindowLong(Handle,-20);SetWindowLong(Handle,-20,data.Locked&&data.Through?ex|32:ex&~32);
 int pref=data.Glass?2:0;try{glassRound=DwmSetWindowAttribute(Handle,33,ref pref,4)==0&&data.Glass;}catch{glassRound=false;}
 var ptr=Marshal.AllocHGlobal(16);try{Marshal.Copy(new[]{data.Glass?3:0,0,0,0},0,ptr,4);var comp=new Composition{attr=19,ptr=ptr,length=16};SetWindowCompositionAttribute(Handle,ref comp);}catch(EntryPointNotFoundException){}finally{Marshal.FreeHGlobal(ptr);}
 Draw();Layer();
 }
 static Color Mix(Color a,Color b,double t){return Color.FromArgb((int)(a.R*(1-t)+b.R*t),(int)(a.G*(1-t)+b.G*t),(int)(a.B*(1-t)+b.B*t));}
 void Remember(){var rect=Actual();data.X=rect.X;data.Y=rect.Y;if(!readOnly)Save();}
 void SelectDay(DateTime d){if(d.Year<1902||d.Year>2099)return;day=d.Date;expanded=false;scroll=0;Draw();}
  static GraphicsPath Round(float x,float y,float w,float h,float r){
 var p=new GraphicsPath();float d=r*2;p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;}
 Graphics g;
 void Box(float x,float y,float w,float h,float r,Color c){using(var b=new SolidBrush(c)){if(r<=0)g.FillRectangle(b,x,y,w,h);else using(var p=Round(x,y,w,h,r))g.FillPath(b,p);}}
 void T(string s,float x,float y,float size,Color color,bool center=false,float max=360){
 size*=data.Text/100f;using(var b=new SolidBrush(color))using(var fmt=(StringFormat)StringFormat.GenericTypographic.Clone()){
 var a=Cached(data.Chinese,cn,size);var n=Cached(data.Latin,en,size);
 fmt.FormatFlags|=StringFormatFlags.MeasureTrailingSpaces;
 Func<string,Font> face=v=>v[0]>=32&&v[0]<127?n:a;
 Func<string,float> width=v=>g.MeasureString(v,face(v),10000,fmt).Width;
 Func<string,string[]> split=v=>Regex.Matches(v,@"[ -~]+|[^ -~]+").Cast<Match>().Select(m=>m.Value).ToArray();
 var runs=split(s);float total=runs.Sum(width);
 if(!center&&total>max&&s.Length>1){
 float ell=width("…");var cuts=System.Globalization.StringInfo.ParseCombiningCharacters(s);int lo=0,hi=cuts.Length-1;
 while(lo<hi){int mid=(lo+hi+1)/2;if(split(s.Substring(0,cuts[mid])).Sum(width)+ell<=max)lo=mid;else hi=mid-1;}
 runs=split(lo>0?s.Substring(0,cuts[lo]).TrimEnd()+"…":"…");}
 if(center)x-=total/2;
 var saved=g.Save();g.SetClip(new RectangleF(x-1,y-size,max+1,size*2),CombineMode.Intersect);
 foreach(var v in runs){var f=face(v);if(f==a){using(var glyph=new GraphicsPath()){glyph.AddString(v,f.FontFamily,0,size,new PointF(x,y-f.GetHeight(g)/2),fmt);g.FillPath(b,glyph);}}else g.DrawString(v,f,b,x,y-f.GetHeight(g)/2,fmt);x+=width(v);}
 g.Restore(saved);}}

 Dictionary<string,Font> faces=new Dictionary<string,Font>();
 Font Cached(string name,PrivateFontCollection f,float size){
 string id=(f==cn?"cn":"en")+size+"@"+name;
 Font x;if(!faces.TryGetValue(id,out x))faces[id]=x=Make(name,f,size);return x;}
 Font Make(string name,PrivateFontCollection fallback,float sz){
 if(!String.IsNullOrEmpty(name))try{return new Font(name,sz,FontStyle.Regular,GraphicsUnit.Pixel);}catch{}
 return new Font(fallback.Families[0],sz,FontStyle.Regular,GraphicsUnit.Pixel);}
 static ChineseLunisolarCalendar lc=new ChineseLunisolarCalendar();
 static string Lunar(DateTime d){
 if(d<lc.MinSupportedDateTime||d>lc.MaxSupportedDateTime)return "";
 int n=lc.GetDayOfMonth(d),m=lc.GetMonth(d),leap=lc.GetLeapMonth(lc.GetYear(d));
 if(n==1)return (leap==m?"闰":"")+"正二三四五六七八九十冬腊"[m-1-(leap!=0&&m>=leap?1:0)]+"月";
 return n==10?"初十":n==20?"二十":n==30?"三十":"初十廿"[n/10].ToString()+"一二三四五六七八九"[n%10-1];}
 static double Sun(DateTime d){
 double t=((d-new DateTime(2000,1,1,20,0,0)).TotalDays+.0008)/36525,m=(357.52911+35999.05029*t)*Math.PI/180;
 return (280.46646+36000.76983*t+.0003032*t*t+(1.914602-.004817*t)*Math.Sin(m)+(.019993-.000101*t)*Math.Sin(2*m)+.000289*Math.Sin(3*m)-.00569-.00478*Math.Sin((125.04-1934.136*t)*Math.PI/180)+72000)%360;}
 static string Term(DateTime d){
 int a=(int)(Sun(d)/15),b=(int)(Sun(d.AddDays(1))/15);
 return a==b?"":"春分清明谷雨立夏小满芒种夏至小暑大暑立秋处暑白露秋分寒露霜降立冬小雪大雪冬至小寒大寒立春雨水惊蛰".Substring(2*b,2);}
 static string Off(DateTime d){
 int k=d.Month*100+d.Day;
 if(d.Year==2026){
 if(new[]{104,214,228,509,920,1010}.Contains(k))return "班";
 return k<=103||k>=215&&k<=223||k>=404&&k<=406||k>=501&&k<=505||k>=619&&k<=621||k>=925&&k<=927||k>=1001&&k<=1007?"休":"";}
 if(d.Year==2027){
 if(new[]{131,214,508,926,1009}.Contains(k))return "班";
 return k<=103||k>=205&&k<=213||k>=403&&k<=405||k>=501&&k<=505||k==609||k==915||k>=1001&&k<=1007?"休":"";}
 return "";}
 DateTime First(){var d=data.View==1?day:new DateTime(day.Year,day.Month,1);return d.AddDays(-(((int)d.DayOfWeek+(data.Sunday?0:6))%7));}
 IEnumerable<Entry> Entries(Data source=null){
 var data=source??this.data;
 var ids=new HashSet<string>(data.Feeds.Where(f=>f.Enabled).Select(f=>f.Id));
 var list=data.Items.Where(i=>!i.Remote||ids.Contains(i.Source)).OrderBy(i=>i.Remote);
 return data.Merge?list.GroupBy(i=>new{i.Title,i.At,i.End}).Select(gr=>gr.First()):list;}
 Color Tint(Entry e){var f=data.Feeds.Find(v=>v.Id==e.Source);return f==null?C("DA8854"):Color.FromArgb(f.Tint);}
 int W{get{return data.W;}}int head{get{return data.Head==2?34:58;}}
 int rh{get{return (data.Lunar?48:39)+6*(data.Gap-1)+(data.Text>112?7:0);}}
 int line{get{return 42+8*(data.Gap-1);}}
 int H,viewBottom;bool expanded;
 List<Tuple<DateTime,Entry[],int>> groups=new List<Tuple<DateTime,Entry[],int>>();
 List<Entry> entries;
 void LayoutDay(){
 entries=Entries().OrderBy(x=>x.At).ToList();
 rows=data.View==2?0:data.View==1?1:6;gridTop=head+84;
 bodyTop=rows==0?head+47:gridTop+rows*rh+16;
 int y=bodyTop;
 groups.Clear();if(!data.Compact){
 for(int k=0;k<data.Days;k++){
 var d=day.AddDays(k);var items=entries.Where(i=>i.On(d)&&(!data.HidePast||i.End>DateTime.Now)).ToArray();
 if(k>0&&items.Length==0)continue;
 groups.Add(Tuple.Create(d,items,y));int n=data.Cap==0||expanded?items.Length:Math.Min(data.Cap,items.Length);
 y+=54+Math.Max(1,n)*line+(n<items.Length?32:0)+10;
 }}
 contentEnd=y;H=data.FixedHeight?data.MaxH:Math.Min(data.MaxH,y+(data.Footer?24:4));viewBottom=H-(data.Footer?24:4);maxScroll=Math.Max(0,y-viewBottom);scroll=Clamp(scroll,0,maxScroll);
 }
 bool drawing,glassRound;
 void Draw(){if(drawing)return;drawing=true;try{DrawFrame();}finally{drawing=false;}}
 void DrawFrame(){
 if(closing||IsDisposed||hidden)return;
 if(faces.Count>120){foreach(var font in faces.Values)font.Dispose();faces.Clear();}
 LayoutDay();
 var a=(data.X==int.MinValue?Screen.PrimaryScreen:Screen.FromPoint(new Point(data.X,data.Y))).WorkingArea;
 scale=Math.Min(dpi*data.Zoom/100f,(a.Width-4)/(float)W);
 H=Math.Min(H,(int)((a.Height-4)/scale));viewBottom=H-(data.Footer?24:4);maxScroll=Math.Max(0,contentEnd-viewBottom);scroll=Clamp(scroll,0,maxScroll);
 var sz=new Size((int)Math.Ceiling(W*scale),(int)Math.Ceiling(H*scale));
 var pos=data.X==int.MinValue?new Point(a.Right-sz.Width-4,a.Top+4):new Point(Clamp(data.X,a.Left,a.Right-sz.Width),Clamp(data.Y,a.Top,a.Bottom-sz.Height));
 var target=new Rectangle(pos,sz);
 if(Bounds!=target)Bounds=target;
 using(var bmp=new Bitmap(sz.Width,sz.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){
 using(g=Graphics.FromImage(bmp)){g.ScaleTransform(scale,scale);g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;PaintLeaf();}
 if(testing&&capture!=null){bmp.Save(capture,System.Drawing.Imaging.ImageFormat.Png);capture=null;}
 var dc=CreateCompatibleDC(IntPtr.Zero);var hb=bmp.GetHbitmap(Color.FromArgb(0));var old=SelectObject(dc,hb);
 try{Point zero=Point.Empty;var blend=new Blend{alpha=255,format=1};
 if(!UpdateLayeredWindow(Handle,IntPtr.Zero,ref pos,ref sz,dc,ref zero,0,ref blend,2))dirty=true;
 }finally{SelectObject(dc,old);DeleteObject(hb);DeleteDC(dc);}
 }}
 string capture;
 Color Bg(Color c){return Color.FromArgb(255*data.Alpha/100,c);}
 void PaintLeaf(){
 hits.Clear();Box(0,0,W,H,data.Glass?(glassRound?8f*dpi/scale:0):21,Bg(cream));Box(W/2-24,7,48,3,1.5f,Mix(cream,pine,.35));
 if(data.Head!=2){
 using(var leaf=new GraphicsPath())using(var b=new SolidBrush(pine))using(var vein=new Pen(cream,1.4f)){
 leaf.AddBezier(18,43,13,25,29,27,40,19);leaf.AddBezier(40,19,42,39,35,46,18,43);g.FillPath(b,leaf);g.DrawLine(vein,17,44,34,28);}
 T(data.Head==1?DateTime.Now.ToString(W>344?"HH:mm  M/d":"HH:mm"):"叶历",50,33,data.Head==1?17:20,pine,false,W-226);}
 int hy=data.Head==2?20:33;
 if(topHover==0)Box(W-176,hy-12,44,24,10,mint);
 if(topHover==1)Box(W-128,hy-12,44,24,10,mint);
 if(topHover==2)Box(W-80,hy-12,30,24,10,mint);
 if(topHover==3)Box(W-45,hy-12,32,24,10,mint);
 T("今天",W-154,hy,14,pine,true);T("同步",W-106,hy,14,pine,true);
 Box(W-71,hy-1,12,2.2f,1.1f,ink);
 for(int k=0;k<3;k++)Box(W-38+k*7,hy-2,4,4,2,ink);
 var save=g.Save();g.SetClip(new Rectangle(2,head,W-4,viewBottom-head));g.TranslateTransform(0,-scroll);
 T(day.Month+"月",18,head+20,25,ink);if(data.ShowDate)T(day.Year.ToString(),99,head+22,16,gray);
 foreach(int x in new[]{W-83,W-34}){int k=x==W-83?-1:1;bool hot=topHover==(k<0?4:5);Box(x-16,head+5,32,32,15,hot?Mix(card,pine,.3):mint);using(var p=new Pen(pine,2))g.DrawLines(p,new[]{new Point(x-k*3,head+15),new Point(x+k*3,head+21),new Point(x-k*3,head+27)});}
 if(rows>0){
 Box(11,head+47,W-22,rows*rh+42,17,Bg(card));
 for(int j=0;j<rows*7;j++){
 var d=First().AddDays(j);float x=15+(j%7+.5f)*(W-30)/7f,y=gridTop+(j/7+.5f)*rh;bool weekend=data.Weekend&&((int)d.DayOfWeek%6==0);
 if(j<7)T("日一二三四五六"[(int)d.DayOfWeek].ToString(),x,gridTop-18,13,weekend?pine:gray,true);
 float cw=Math.Min(32,(W-30)/7f-2);if(d==day||d==today||j==hover)Box(x-cw/2,y-rh/2+1,cw,rh-5,12,d==day?pine:mint);
 Color c=d==day?(pine.GetBrightness()>.62?Color.Black:Color.White):d.Month!=day.Month?Mix(gray,card,.52):weekend?pine:ink;
 string off=data.Holidays?Off(d):"";float ds=Math.Min(15,Math.Min(18,(W-30)/7f*.45f)*100/data.Text);T(d.Day.ToString(),x-(off==""?0:3),y-(data.Lunar?8:2),off==""?ds:ds*.87f,c,true);
 if(data.Lunar){string term=Term(d);string lunar=term==""?Lunar(d):term;T(lunar,x,y+8,lunar.Length>2?8:10,d==day?c:term!=""?C("CD7548"):gray,true);}
 if(off!="")T(off,x+11,y-12,Math.Min(8,850f/data.Text),d==day?c:off=="休"?C("CE665A"):gray,true);
 var marks=entries.Where(i=>i.On(d)).Select(i=>Tint(i)).Distinct().Take(3).ToList();
 for(int k=0;k<marks.Count;k++)Box(x-2+6*k-(marks.Count-1)*3,y+rh/2-4,4,4,2,marks[k]);
 }}
 foreach(var gr in groups){
 var d=gr.Item1;var items=gr.Item2;int y=gr.Item3,n=expanded||data.Cap==0?items.Length:Math.Min(data.Cap,items.Length);
 int height=54+Math.Max(1,n)*line+(n<items.Length?32:0);
 if(y+height<scroll+head||y>scroll+viewBottom)continue;
 Box(11,y,W-22,height,17,Bg(card));
 T(d.ToString("M月d日")+"  周"+"日一二三四五六"[(int)d.DayOfWeek],25,y+24,16,ink,false,W-130);
 if(d==day){Box(W-101,y+9,77,30,15,topHover==6?Mix(card,pine,.3):mint);T("+ 新建",W-63,y+24,14,pine,true);}
 if(n==0)T("这一天还没有安排",W/2,y+48+line/2,14,gray,true);
 for(int k=0;k<n;k++){
 var i=items[k];int cy=y+46+k*line+line/2;if(cy+line<scroll+head||cy-line>scroll+viewBottom)continue;
 hits.Add(Tuple.Create(new Rectangle(16,cy-line/2,W-32,line),i));
 var color=Tint(i);int left=data.ShowTime?(data.Text>118?94:86):26;
 if(data.Mark==2)Box(20,cy-line/2+2,W-40,line-4,9,Color.FromArgb(43,color));
 if(data.ShowTime)T(i.All?"全天":i.At.Date<d?"跨日":i.At.ToString("HH:mm"),25,cy,13,gray);
 if(data.Mark==0)Box(left,cy-10,4,20,2,color);if(data.Mark==1)Box(left,cy-4,8,8,4,color);
 var now=DateTime.Now;double remain=(i.At-now).TotalMinutes;
 string count=!i.All&&data.Countdown&&remain>0&&remain<=60?Math.Ceiling(remain)+"分后":"";
 T(data.Privacy?"忙碌":i.Title.Replace('\n',' '),left+15,cy,15,i.End<now?gray:ink,false,W-left-43-(count==""?0:64));
 if(count!="")T(count,W-58,cy,12,pine,true);
 if(data.Progress&&!i.All&&i.At<=now&&now<i.End){float ratio=(float)((now-i.At).TotalSeconds/(i.End-i.At).TotalSeconds);Box(left+15,cy+line/2-4,W-left-45,3,1,mint);Box(left+15,cy+line/2-4,Math.Max(3,(W-left-45)*ratio),3,1,color);}
 }
 if(n<items.Length){T("展开另外 "+(items.Length-n)+" 项",W/2,y+height-20,13,pine,true);hits.Add(Tuple.Create(new Rectangle(16,y+height-35,W-32,34),(Entry)null));}
 }
 g.Restore(save);
 if(maxScroll>0)Box(W-8,head+(viewBottom-head-28)*scroll/maxScroll,3,28,1.5f,gray);
 if(data.Footer)T(state==""?(maxScroll>0?"滚轮查看更多  ·  右键设置":"拖动顶部移动  ·  右键设置"):state,W/2,H-13,11,gray,true);
 if(!data.Locked)using(var p=new Pen(gray,1.6f))for(int k=0;k<2;k++){g.DrawLine(p,W-27+k*6,H-10,W-11,H-26+k*6);g.DrawLine(p,27-k*6,H-10,11,H-26+k*6);}
 }

 void ScrollBy(int sign){if(maxScroll==0)return;scroll=Clamp(scroll+sign*line*2,0,maxScroll);Draw();}
 int Cell(int x,int y){if(x<15||x>=W-15||y<gridTop||y>=gridTop+rows*rh)return -1;return (y-gridTop)/rh*7+(x-15)*7/(W-30);}
 int edge;
 float baseScale;
 Rectangle initialRect;
 int TopBtn(int x,int y){int hy=data.Head==2?20:33;
 if(y<head&&y>=hy-12&&y<hy+12){
 if(x>=W-176&&x<W-132)return 0;
 if(x>=W-128&&x<W-84)return 1;
 if(x>=W-80&&x<W-50)return 2;
 if(x>=W-45&&x<W-13)return 3;
 }if(y>=head&&y<viewBottom){int sy=y+scroll;if(sy>=head+5&&sy<head+37){if(x>=W-99&&x<W-67)return 4;if(x>=W-50&&x<W-18)return 5;}if(!data.Compact&&sy>=bodyTop+9&&sy<bodyTop+39&&x>=W-101&&x<W-24)return 6;}return -1;}
 int Edge(int x,int y){
 if(data.Locked)return 0;
 bool bx=(x<31||x>W-31)&&y>H-31,tx=(x<12||x>W-12)&&y<12;
 int pad=bx?31:tx?12:10;
 return (x<pad?1:x>W-pad?2:0)|(y<pad?4:y>H-pad?8:0);}
 System.Windows.Forms.Cursor EdgeCursor(int e){
 switch(e){case 1:case 2:return Cursors.SizeWE;case 4:case 8:return Cursors.SizeNS;case 5:case 10:return Cursors.SizeNWSE;case 6:case 9:return Cursors.SizeNESW;default:return Cursors.Default;}}
 protected override void OnMouseDown(MouseEventArgs e){
 if(dialog)return;
 if(e.Button==MouseButtons.Right){menu.Show(Cursor.Position);return;}
 if(e.Button!=MouseButtons.Left)return;
 int x=(int)(e.X/scale),y=(int)(e.Y/scale);
 edge=Edge(x,y);if(edge!=0){initialRect=Actual();baseScale=scale;sizing=true;anchor=Cursor.Position;startWidth=W;startHeight=H;Capture=true;return;}
 int button=TopBtn(x,y);
 if(y<head){
 if(button<0){if(!data.Locked){dragging=true;startPos=Location;anchor=Cursor.Position;Capture=true;}}
 else if(button==0)SelectDay(today);else if(button==1){if(data.Feeds.Count==0)Settings(4);else Sync();}else if(button==2)SetHidden(true);else menu.Show(Cursor.Position);return;}
 if(y>=viewBottom)return;y+=scroll;
 if(button==4||button==5){int dir=button==4?-1:1;SelectDay(data.View==1?day.AddDays(7*dir):day.AddMonths(dir));return;}
 int j=Cell(x,y);if(j>=0){SelectDay(First().AddDays(j));if(e.Clicks==2)Edit(null);return;}
 if(button==6){Edit(null);return;}
 var hit=hits.FirstOrDefault(t=>t.Item1.Contains(x,y));if(hit!=null){if(hit.Item2==null){expanded=true;Draw();}else Edit(hit.Item2);}
 }
 protected override void OnMouseMove(MouseEventArgs e){
 if(dragging||sizing){MoveDesk(Cursor.Position);return;}
 int x=(int)(e.X/scale),y=(int)(e.Y/scale);
 int ed=Edge(x,y),tb=ed==0?TopBtn(x,y):-1;
 Cursor=ed!=0?EdgeCursor(ed):tb>=0?Cursors.Hand:Cursors.Default;
 int j=y<head?-1:Cell(x,y+scroll);
 if((data.Motion&&j!=hover)||tb!=topHover){if(data.Motion)hover=j;topHover=tb;Draw();}
 }
 protected override void OnMouseLeave(EventArgs e){if(hover!=-1||topHover!=-1){hover=-1;topHover=-1;Draw();}}
 void MoveDesk(Point p){
 if(sizing){
 var area=Screen.FromRectangle(initialRect).WorkingArea;
 int dx=p.X-anchor.X,dy=p.Y-anchor.Y;
 if((edge&3)!=0){
 int room=(edge&1)!=0?initialRect.Right-area.Left:area.Right-initialRect.Left;
 data.W=Clamp(startWidth+(int)Math.Round(((edge&1)!=0?-dx:dx)/baseScale),280,Math.Min(900,(int)Math.Round(room/baseScale)));
 }
 if((edge&12)!=0){
 int room=(edge&4)!=0?initialRect.Bottom-area.Top:area.Bottom-initialRect.Top;
 data.FixedHeight=true;
 data.MaxH=Clamp(startHeight+(int)Math.Round(((edge&4)!=0?-dy:dy)/baseScale),220,Math.Min(1600,(int)Math.Round(room/baseScale)));
 }
 data.X=(edge&1)!=0?initialRect.Right-(int)Math.Ceiling(data.W*baseScale):initialRect.Left;
 data.Y=(edge&4)!=0?initialRect.Bottom-(int)Math.Ceiling(data.MaxH*baseScale):initialRect.Top;
 Draw();return;}
 var a=Screen.FromPoint(p).WorkingArea;int x=startPos.X+p.X-anchor.X,y=startPos.Y+p.Y-anchor.Y;
 int gap=data.Snap?16:0;
 Location=new Point(x<a.Left+gap?a.Left:x+Width>a.Right-gap?a.Right-Width:x,y<a.Top+gap?a.Top:y+Height>a.Bottom-gap?a.Bottom-Height:y);}
 void Finish(){if(!sizing&&!dragging)return;sizing=dragging=false;Capture=false;Remember();Layer();}
 protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)Finish();}
 protected override void OnMouseUp(MouseEventArgs e){Finish();}
  Form Panel(string title,int height){return new Form{Text=title,StartPosition=FormStartPosition.CenterScreen,ClientSize=new Size(390,height),Font=new Font("Microsoft YaHei UI",10),BackColor=Color.WhiteSmoke,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false};}
 Button Btn(Form f,string t,int x,DialogResult result){
 var b=new Button{Text=t,Left=x,Top=f.ClientSize.Height-52,Width=94,Height=35,DialogResult=result,BackColor=Color.Honeydew,FlatStyle=FlatStyle.Flat};b.FlatAppearance.BorderSize=0;f.Controls.Add(b);if(result==DialogResult.OK)f.AcceptButton=b;return b;}
 DialogResult Ask(Form f){bool prev=dialog,top=!testing&&!prev&&(GetWindowLong(Handle,-20)&8)!=0;dialog=true;if(top)SetWindowPos(Handle,(IntPtr)(-2),0,0,0,0,19);try{f.Shown+=(s,e)=>f.Activate();return f.ShowDialog();}finally{dialog=prev;if(top)Layer();}}
 DialogResult Notice(string text,string caption="叶历",MessageBoxButtons buttons=MessageBoxButtons.OK){bool prev=dialog,top=!testing&&!prev&&(GetWindowLong(Handle,-20)&8)!=0;dialog=true;if(top)SetWindowPos(Handle,(IntPtr)(-2),0,0,0,0,19);try{return MessageBox.Show(text,caption,buttons);}finally{dialog=prev;if(top)Layer();}}
 static decimal Minutes(Entry item){
    return item==null?60:Math.Max(1m,Math.Min(10080m,(decimal)(item.End-item.At).TotalMinutes));
 }
 class Stepper:Control{
 int val,zone;string buf="";DateTime bufAt;
 int ButtonWidth{get{return Math.Min(Height,Width*3/10);}}
 public Action<int> Adjust;
 public void MoveBy(int delta){buf="";if(Adjust!=null)Adjust(delta);else Value+=delta;}
 protected override void OnLostFocus(EventArgs e){buf="";base.OnLostFocus(e);}
 public int Min,Max,Step=1;public bool Wrap;public Func<int,string> Fmt;
 public event EventHandler ValueChanged;
 public int Value{get{return val;}set{int n=Wrap?((value-Min)%(Max-Min+1)+(Max-Min+1))%(Max-Min+1)+Min:Clamp(value,Min,Max);if(n==val)return;val=n;Invalidate();if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty);}}
 public Stepper(){DoubleBuffered=true;TabStop=true;Cursor=Cursors.Hand;SetStyle(ControlStyles.Selectable|ControlStyles.ResizeRedraw,true);}
 protected override void OnMouseMove(MouseEventArgs e){int z=!Enabled?0:e.X<ButtonWidth?-1:e.X>=Width-ButtonWidth?1:0;if(z!=zone){zone=z;Invalidate();}}
 protected override void OnMouseLeave(EventArgs e){if(zone!=0){zone=0;Invalidate();}}
 protected override void OnMouseDown(MouseEventArgs e){if(!Enabled||e.Button!=MouseButtons.Left)return;Focus();if(e.X<ButtonWidth)MoveBy(-Step);else if(e.X>=Width-ButtonWidth)MoveBy(Step);}
 protected override void OnMouseWheel(MouseEventArgs e){if(!Enabled)return;MoveBy(e.Delta>0?Step:-Step);}
 protected override bool IsInputKey(Keys k){return k==Keys.Left||k==Keys.Right||k==Keys.Up||k==Keys.Down||base.IsInputKey(k);}
 protected override void OnKeyDown(KeyEventArgs e){if(!Enabled)return;if(e.KeyCode==Keys.Up||e.KeyCode==Keys.Right)MoveBy(Step);else if(e.KeyCode==Keys.Down||e.KeyCode==Keys.Left)MoveBy(-Step);}
 protected override void OnKeyPress(KeyPressEventArgs e){if(!Enabled||!char.IsDigit(e.KeyChar))return;if((DateTime.UtcNow-bufAt).TotalMilliseconds>900)buf="";bufAt=DateTime.UtcNow;buf+=e.KeyChar;int v;if(int.TryParse(buf,out v))Value=Clamp(v,Min,Max);}
 protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);zone=0;Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
 var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent.BackColor);
 float h=Height,w=Width,r=h*.3f,bw=ButtonWidth;
 Fill(g,Enabled?C("EDF5F0"):C("F5F7F6"),0,0,w,h,r);
 if(Enabled&&zone==-1)Fill(g,C("DCECE3"),2,2,bw-4,h-4,r*.8f);
 if(Enabled&&zone==1)Fill(g,C("DCECE3"),w-bw+2,2,bw-4,h-4,r*.8f);
 var ic=Enabled?C("23604C"):C("B2C0B8");float cy=h/2f,arm=h*.16f;
 using(var p=new Pen(ic,Math.Max(1.4f,h*.055f))){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;
 g.DrawLine(p,bw/2f-arm,cy,bw/2f+arm,cy);
 g.DrawLine(p,w-bw/2f-arm,cy,w-bw/2f+arm,cy);g.DrawLine(p,w-bw/2f,cy-arm,w-bw/2f,cy+arm);}
 string text=Fmt==null?val.ToString():Fmt(val);
 Txt(g,text,Font,Enabled?C("1E4E3D"):C("9FB0A7"),new Rectangle((int)bw,0,(int)(w-2*bw),(int)h),true);
 if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-2,-2));}
 }
 static DateTime ShiftTime(DateTime at,int minutes){
 if(minutes>0&&at>DateTime.MaxValue.AddMinutes(-minutes)||minutes<0&&at<DateTime.MinValue.AddMinutes(-minutes))return at;
 return at.AddMinutes(minutes);
 }
 class MiniCal:Form{
 DateTime view,sel;bool sun;float u;int hot=-1;Action<DateTime> pick;
 public MiniCal(DateTime current,bool sunday,float factor,Point at,Action<DateTime> onPick){
 sel=current.Date;view=new DateTime(sel.Year,sel.Month,1);sun=sunday;u=factor;pick=onPick;
 DoubleBuffered=true;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;TopMost=true;KeyPreview=true;BackColor=Color.White;
 var sz=new Size((int)(258*u),(int)(292*u));
 var wa=Screen.FromPoint(at).WorkingArea;
 Location=new Point(Clamp(at.X,wa.Left+4,wa.Right-sz.Width-4),Clamp(at.Y+sz.Height>wa.Bottom-4?at.Y-sz.Height-(int)(40*u):at.Y,wa.Top+4,wa.Bottom-sz.Height-4));
 ClientSize=sz;
 using(var p=Round(0,0,Width,Height,14*u))Region=new Region(p);
 Deactivate+=(s,e)=>Close();
 KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Close();};
 }
 int LeadingBlank(){return view==DateTime.MinValue&&sun?1:0;}
 DateTime GridFirst(){int off=((int)view.DayOfWeek-(sun?0:1)+7)%7;return view==DateTime.MinValue?view:view.AddDays(-off);}
 int Hit(Point p){
 float x=p.X/u,y=p.Y/u;
 if(y>=10&&y<=42){if(x>=12&&x<=44)return -2;if(x>=214&&x<=246)return -3;return -1;}
 if(y>=254&&y<=284&&x>=74&&x<=184)return -4;
 if(y>=74&&y<248&&x>=12&&x<246){int c=(int)((x-12)/(234f/7f)),r=(int)((y-74)/29f);if(c>=0&&c<7&&r>=0&&r<6)return r*7+c;}
 return -1;
 }
 protected override void OnMouseMove(MouseEventArgs e){int h=Hit(e.Location);Cursor=h!=-1?Cursors.Hand:Cursors.Default;if(h!=hot){hot=h;Invalidate();}}
 protected override void OnMouseLeave(EventArgs e){if(hot!=-1){hot=-1;Invalidate();}}
 protected override void OnMouseDown(MouseEventArgs e){
 if(e.Button!=MouseButtons.Left)return;
 int h=Hit(e.Location);
 if(h==-2&&view>DateTime.MinValue){view=view.AddMonths(-1);Invalidate();}
 else if(h==-3&&view<new DateTime(9999,12,1)){view=view.AddMonths(1);Invalidate();}
 else if(h==-4){pick(DateTime.Today);Close();}
 else if(h>=0){h-=LeadingBlank();if(h<0)return;var first=GridFirst();if(first<=DateTime.MaxValue.AddDays(-h)){pick(first.AddDays(h));Close();}}
 }
 protected override void OnPaint(PaintEventArgs e){
 var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
 g.Clear(Color.White);
 using(var p=Round(1,1,Width-2,Height-2,13.5f*u))using(var pen=new Pen(C("CFE0D6"),1.2f*u))g.DrawPath(pen,p);
 g.ScaleTransform(u,u);
 if(hot==-2)Fill(g,C("E7F2EC"),12,11,30,30,10);
 if(hot==-3)Fill(g,C("E7F2EC"),216,11,30,30,10);
 using(var pen=new Pen(C("23604C"),1.8f)){pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
 g.DrawLines(pen,new[]{new PointF(29,21),new PointF(24,26),new PointF(29,31)});
 g.DrawLines(pen,new[]{new PointF(229,21),new PointF(234,26),new PointF(229,31)});}
 using(var fh=new Font("Microsoft YaHei UI",14.5f,FontStyle.Bold,GraphicsUnit.Pixel))
 Txt(g,view.ToString("yyyy年 M月"),fh,C("1E483A"),new Rectangle(46,12,166,28),true);
 string wk=sun?"日一二三四五六":"一二三四五六日";float cw=234f/7f;
 using(var fw=new Font("Microsoft YaHei UI",11.5f,GraphicsUnit.Pixel))
 for(int c=0;c<7;c++)Txt(g,wk[c].ToString(),fw,C("7B9086"),new Rectangle((int)(12+c*cw),46,(int)cw,22),true);
 var first=GridFirst();var now=DateTime.Today;
 using(var fd=new Font("Microsoft YaHei UI",12.5f,GraphicsUnit.Pixel))
 for(int i=0;i<42;i++){
 int offset=i-LeadingBlank();if(offset<0)continue;if(first>DateTime.MaxValue.AddDays(-offset))break;
 var d=first.AddDays(offset);int c=i%7,r=i/7;float rx=12+c*cw,ry=74+r*29;
 bool isSel=d==sel,isNow=d==now,inM=d.Month==view.Month;
 if(isSel)Fill(g,C("23694F"),rx+3,ry+2,cw-6,25,9);
 else if(isNow)Fill(g,C("E0EFE6"),rx+3,ry+2,cw-6,25,9);
 else if(hot==i)Fill(g,C("EFF6F2"),rx+3,ry+2,cw-6,25,9);
 Txt(g,d.Day.ToString(),fd,isSel?Color.White:isNow?C("1E5C46"):inM?C("233B33"):C("A8B8B0"),new Rectangle((int)rx,(int)ry,(int)cw,29),true);}
 Fill(g,hot==-4?C("DCECE3"):C("EDF5F0"),78,255,102,26,9);
 using(var ft=new Font("Microsoft YaHei UI",12.5f,GraphicsUnit.Pixel))
 Txt(g,"回到今天",ft,C("23604C"),new Rectangle(78,255,102,26),true);
 }
 }
 void ShowRemote(Entry item){
 var feed=data.Feeds.Find(v=>v.Id==item.Source);
 var srcName=feed!=null&&!string.IsNullOrWhiteSpace(feed.Name)?feed.Name:"订阅日历";
 var accent=Tint(item);
 var wk="日一二三四五六";
 DateTime a=item.At,b=item.End>item.At?item.End:item.At;
 string timeText,durText;
 if(item.All){
  var last=b.Date>a.Date?b.Date.AddDays(-1):a.Date;
  timeText=last==a.Date?a.ToString("yyyy年M月d日")+" · 周"+wk[(int)a.DayOfWeek]+"（全天）":a.ToString("yyyy年M月d日")+" — "+last.ToString(last.Year==a.Year?"M月d日":"yyyy年M月d日")+"（全天）";
  int days=Math.Max(1,(int)Math.Round((b.Date-a.Date).TotalDays));
  durText="全天 · 共 "+days+" 天";
 }else{
  timeText=a.Date==b.Date?a.ToString("yyyy年M月d日")+" · 周"+wk[(int)a.DayOfWeek]+"   "+a.ToString("HH:mm")+" – "+b.ToString("HH:mm"):a.ToString("yyyy年M月d日 HH:mm")+"  —  "+b.ToString(a.Year==b.Year?"M月d日 HH:mm":"yyyy年M月d日 HH:mm");
  int tm=Math.Max(1,(int)Math.Round((b-a).TotalMinutes));
  if(tm>=1440){int d=tm/1440,h=(tm%1440)/60,m=tm%60;durText="时长 "+d+" 天"+(h>0?" "+h+" 小时":"")+(m>0?" "+m+" 分":"");}
  else if(tm>=60){int h=tm/60,m=tm%60;durText="时长 "+h+" 小时"+(m>0?" "+m+" 分钟":"");}
  else durText="时长 "+tm+" 分钟";
 }
 var now=DateTime.Now;
 string state=now<a?"未开始":now<b?"进行中":"已结束";
 Color stateCol=now<a?C("5C7268"):now<b?C("1E6B50"):C("8A9B93");
 using(var w=new Form{Text="叶历 · 订阅日程",StartPosition=FormStartPosition.CenterScreen,ClientSize=new Size(440,290),BackColor=C("F1F6F2"),ForeColor=C("223A32"),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,AutoScaleMode=AutoScaleMode.None}){
  var dot=new System.Windows.Forms.Panel{Left=22,Top=25,Width=10,Height=10,BackColor=C("F1F6F2")};
  dot.Paint+=(s,e)=>{e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(var br=new SolidBrush(accent))e.Graphics.FillEllipse(br,0,0,dot.Width-1,dot.Height-1);};
  var headTitle=new SmoothLabel{Text=srcName,Left=38,Top=16,Width=274,Height=28,ForeColor=C("1D4C3A"),TextAlign=ContentAlignment.MiddleLeft};
  var tag=new SmoothLabel{Text="只读订阅",Left=316,Top=18,Width=106,Height=24,ForeColor=C("6A8076"),TextAlign=ContentAlignment.MiddleRight};
  var cardBox=new System.Windows.Forms.Panel{Left=18,Top=56,Width=404,Height=166,BackColor=Color.White};
  var titleLab=new Label{Text=item.Title??"",Left=20,Top=16,Width=364,Height=58,ForeColor=C("1D4C3A"),BackColor=Color.White,AutoEllipsis=true,UseMnemonic=false};
  var div=new System.Windows.Forms.Panel{Left=20,Top=82,Width=364,Height=1,BackColor=C("E8EFEA")};
  var timeLab=new SmoothLabel{Text=timeText,Left=20,Top=94,Width=364,Height=26,ForeColor=C("223A32"),TextAlign=ContentAlignment.MiddleLeft};
  var metaLab=new SmoothLabel{Text=durText+"  ·  "+state,Left=20,Top=124,Width=364,Height=24,ForeColor=stateCol,TextAlign=ContentAlignment.MiddleLeft};
  cardBox.Controls.AddRange(new Control[]{titleLab,div,timeLab,metaLab});
  bool hasTitle=!string.IsNullOrEmpty(item.Title);
  var copyBtn=new Pill{Text="复制标题",Left=18,Top=236,Width=96,Height=36,BackColor=C("E6EFE9"),ForeColor=hasTitle?C("285744"):C("9FB0A7"),Enabled=hasTitle};
  copyBtn.Click+=(s,e)=>{if(!hasTitle)return;try{Clipboard.SetText(item.Title);copyBtn.Text="已复制";copyBtn.Invalidate();}catch{copyBtn.Text="复制失败";copyBtn.Invalidate();}};
  var ok=new Pill{Text="知道了",DialogResult=DialogResult.OK,Left=324,Top=236,Width=98,Height=36,BackColor=C("23694F"),ForeColor=Color.White};
  w.Controls.AddRange(new Control[]{dot,headTitle,tag,cardBox,copyBtn,ok});
  w.AcceptButton=ok;w.CancelButton=ok;
  float factor=Math.Min(dpi,Math.Min((Screen.FromControl(this).WorkingArea.Height-80)/290f,(Screen.FromControl(this).WorkingArea.Width-40)/440f));
  w.Scale(new SizeF(factor,factor));w.ClientSize=new Size((int)(440*factor),(int)(290*factor));
  using(var fBase=new Font("Microsoft YaHei UI",14*factor,GraphicsUnit.Pixel))
  using(var fHead=new Font("Microsoft YaHei UI",16*factor,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var fTag=new Font("Microsoft YaHei UI",12.5f*factor,GraphicsUnit.Pixel))
  using(var fTitle=new Font("Microsoft YaHei UI",18*factor,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var fMeta=new Font("Microsoft YaHei UI",13*factor,GraphicsUnit.Pixel)){
   w.Font=fBase;headTitle.Font=fHead;tag.Font=fTag;titleLab.Font=fTitle;timeLab.Font=fBase;metaLab.Font=fMeta;
   using(var rc=Round(0,0,cardBox.Width,cardBox.Height,16*factor))cardBox.Region=new Region(rc);
   using(var statusTimer=new Timer{Interval=1000}){
    statusTimer.Tick+=(s,e)=>{
     var stamp=DateTime.Now;
     var current=stamp<a?"未开始":stamp<b?"进行中":"已结束";
     if(state==current)return;
     state=current;metaLab.Text=durText+"  ·  "+state;
     metaLab.ForeColor=stamp<a?C("5C7268"):stamp<b?C("1E6B50"):C("8A9B93");
     metaLab.Invalidate();
    };
    statusTimer.Start();Ask(w);
   }
  }
 }
 }
 void Edit(Entry item){
 if(dialog||readOnly)return;
 if(data.Privacy&&item!=null){Notice("请先在设置中关闭隐私模式。");return;}if(item!=null&&item.Remote){ShowRemote(item);return;}
 using(var w=new Form{Text=item==null?"叶历 · 新建日程":"叶历 · 编辑日程",StartPosition=FormStartPosition.CenterScreen,ClientSize=new Size(460,400),BackColor=C("F1F6F2"),ForeColor=C("223A32"),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,AutoScaleMode=AutoScaleMode.None}){
 var headTitle=new SmoothLabel{Text=item==null?"新建日程":"编辑日程",Left=22,Top=16,Width=200,Height=32,ForeColor=C("1D4C3A"),TextAlign=ContentAlignment.MiddleLeft};
 var initAt=item==null?day.AddHours(9):item.At;
 var pickedDate=initAt.Date;
 int initMin=(int)Minutes(item);
 var dateHint=new SmoothLabel{Text=pickedDate.ToString("yyyy年M月d日")+" · 周"+"日一二三四五六"[(int)pickedDate.DayOfWeek],Left=220,Top=20,Width=220,Height=26,ForeColor=C("6A8076"),TextAlign=ContentAlignment.MiddleRight};
 var cardBox=new System.Windows.Forms.Panel{Left=18,Top=58,Width=424,Height=272,BackColor=Color.White};
 var lTitle=new SmoothLabel{Text="日程标题",Left=18,Top=14,Width=120,Height=22,ForeColor=C("5C7268"),TextAlign=ContentAlignment.MiddleLeft};
 var titleWrap=new System.Windows.Forms.Panel{Left=18,Top=40,Width=388,Height=38,BackColor=C("F2F7F4")};
 var title=new TextBox{Text=item==null?"":item.Title,Left=12,Top=9,Width=364,Height=22,MaxLength=160,BorderStyle=BorderStyle.None,BackColor=C("F2F7F4"),ForeColor=C("1F3730")};
 titleWrap.Controls.Add(title);
 var all=new Toggle{Text="全天日程",Left=18,Top=92,Width=388,Height=32,Checked=item!=null&&item.All,BackColor=Color.White,ForeColor=C("233D35")};
 var lStart=new SmoothLabel{Text="开始时间",Left=18,Top=140,Width=88,Height=32,ForeColor=C("5C7268"),TextAlign=ContentAlignment.MiddleLeft};
 var dateBtn=new Pill{Text=pickedDate.ToString("yyyy-MM-dd"),Left=114,Top=139,Width=138,Height=34,BackColor=C("EDF5F0"),ForeColor=C("1E4E3D")};
 var hourStep=new Stepper{Left=260,Top=139,Width=70,Height=34,Min=0,Max=23,Step=1,Wrap=true,Value=initAt.Hour,Fmt=v=>v.ToString("00"),Enabled=!all.Checked};
 var colon=new SmoothLabel{Text=":",Left=330,Top=139,Width=8,Height=34,ForeColor=C("5C7268"),TextAlign=ContentAlignment.MiddleCenter};
 var minStep=new Stepper{Left=338,Top=139,Width=68,Height=34,Min=0,Max=59,Step=5,Wrap=true,Value=initAt.Minute,Fmt=v=>v.ToString("00"),Enabled=!all.Checked};
 var lDur=new SmoothLabel{Text="持续时长",Left=18,Top=188,Width=88,Height=32,ForeColor=C("5C7268"),TextAlign=ContentAlignment.MiddleLeft};
 var durStep=new Stepper{Left=114,Top=187,Width=150,Height=34,Min=1,Max=10080,Step=15,Value=initMin,Fmt=v=>v+" 分钟",Enabled=!all.Checked};
 var presets=new List<Pill>();
 int[] mins={30,60,120,240};string[] pNames={"30分","1小时","2小时","半天"};
 Action syncPresets=()=>{for(int k=0;k<4;k++){presets[k].BackColor=!all.Checked&&durStep.Value==mins[k]?C("D3E9DD"):C("EDF5F0");presets[k].Invalidate();}};
 for(int k=0;k<4;k++){int m=mins[k];var p=new Pill{Text=pNames[k],Left=114+k*74,Top=230,Width=68,Height=28,BackColor=C("EDF5F0"),ForeColor=C("24604E"),Enabled=!all.Checked};p.Click+=(s,e)=>{durStep.Value=m;syncPresets();};presets.Add(p);cardBox.Controls.Add(p);}
 durStep.ValueChanged+=(s,e)=>syncPresets();
 syncPresets();
 all.CheckedChanged+=(s,e)=>{bool timed=!all.Checked;hourStep.Enabled=timed;minStep.Enabled=timed;durStep.Enabled=timed;colon.ForeColor=timed?C("5C7268"):C("BCC8C1");foreach(var p in presets)p.Enabled=timed;syncPresets();};
 cardBox.Controls.AddRange(new Control[]{lTitle,titleWrap,all,lStart,dateBtn,hourStep,colon,minStep,lDur,durStep});
 if(item!=null)w.Controls.Add(new Pill{Text="删除",DialogResult=DialogResult.No,Left=18,Top=346,Width=86,Height=38,BackColor=C("FBE9E7"),ForeColor=C("B54742")});
 var cancel=new Pill{Text="取消",DialogResult=DialogResult.Cancel,Left=240,Top=346,Width=90,Height=38,BackColor=C("E6EFE9"),ForeColor=C("285744")};
 var ok=new Pill{Text="保存日程",Left=340,Top=346,Width=102,Height=38,BackColor=C("23694F"),ForeColor=Color.White};
 ok.Click+=(s,e)=>{if(title.Text.Trim()==""){MessageBox.Show(w,"请先填写日程标题。","叶历");title.Focus();return;}w.DialogResult=DialogResult.OK;};
 w.Controls.AddRange(new Control[]{headTitle,dateHint,cardBox,cancel,ok});w.CancelButton=cancel;w.AcceptButton=ok;
 float factor=Math.Min(dpi,Math.Min((Screen.FromControl(this).WorkingArea.Height-80)/400f,(Screen.FromControl(this).WorkingArea.Width-40)/460f));
 Action<DateTime> setDate=d=>{pickedDate=d.Date;dateBtn.Text=d.ToString("yyyy-MM-dd");dateHint.Text=d.ToString("yyyy年M月d日")+" · 周"+"日一二三四五六"[(int)d.DayOfWeek];};
 Action<int> shift=delta=>{var at=ShiftTime(pickedDate.AddHours(hourStep.Value).AddMinutes(minStep.Value),delta);setDate(at);hourStep.Value=at.Hour;minStep.Value=at.Minute;};
 hourStep.Adjust=n=>shift(n*60);minStep.Adjust=shift;
 dateBtn.Click+=(s,e)=>{
 var pt=dateBtn.PointToScreen(new Point(0,dateBtn.Height+(int)(4*factor)));
 new MiniCal(pickedDate,data.Sunday,factor,pt,setDate).Show(w);};
 w.Scale(new SizeF(factor,factor));w.ClientSize=new Size((int)(460*factor),(int)(400*factor));
 DialogResult r;
 using(var fBase=new Font("Microsoft YaHei UI",14*factor,GraphicsUnit.Pixel))
 using(var fHead=new Font("Microsoft YaHei UI",20*factor,FontStyle.Bold,GraphicsUnit.Pixel))
 using(var fHint=new Font("Microsoft YaHei UI",13*factor,GraphicsUnit.Pixel)){
 w.Font=fBase;headTitle.Font=fHead;dateHint.Font=fHint;
 using(var rc=Round(0,0,cardBox.Width,cardBox.Height,16*factor))cardBox.Region=new Region(rc);
 using(var rt=Round(0,0,titleWrap.Width,titleWrap.Height,10*factor))titleWrap.Region=new Region(rt);
 w.Shown+=(s,e)=>title.Focus();
 r=Ask(w);}
 if(r==DialogResult.No){if(Notice("删除这条日程？","叶历",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;data.Items.Remove(item);}
 else if(r==DialogResult.OK&&title.Text.Trim()!=""){
 var at=all.Checked?pickedDate:pickedDate.AddHours(hourStep.Value).AddMinutes(minStep.Value);
 var span=all.Checked?TimeSpan.FromDays(1):TimeSpan.FromMinutes(durStep.Value);
 if(item!=null&&item.All==all.Checked&&durStep.Value==initMin&&item.End>item.At)span=item.End-item.At;
 if(at>DateTime.MaxValue-span){Notice("结束时间超出日期范围");return;}
 if(item==null){item=new Entry();data.Items.Add(item);}
 item.Title=title.Text.Trim();item.At=at;item.All=all.Checked;item.End=at+span;SelectDay(at);}
 else return;Save();Draw();}
 }
 // Unicode CLDR 47, see assets/Unicode-LICENSE.txt.
 static readonly Dictionary<string,string> Zones=@"Africa/Abidjan|Greenwich Standard Time
Africa/Accra|Greenwich Standard Time
Africa/Addis_Ababa|E. Africa Standard Time
Africa/Algiers|W. Central Africa Standard Time
Africa/Asmera|E. Africa Standard Time
Africa/Bamako|Greenwich Standard Time
Africa/Bangui|W. Central Africa Standard Time
Africa/Banjul|Greenwich Standard Time
Africa/Bissau|Greenwich Standard Time
Africa/Blantyre|South Africa Standard Time
Africa/Brazzaville|W. Central Africa Standard Time
Africa/Bujumbura|South Africa Standard Time
Africa/Cairo|Egypt Standard Time
Africa/Casablanca|Morocco Standard Time
Africa/Ceuta|Romance Standard Time
Africa/Conakry|Greenwich Standard Time
Africa/Dakar|Greenwich Standard Time
Africa/Dar_es_Salaam|E. Africa Standard Time
Africa/Djibouti|E. Africa Standard Time
Africa/Douala|W. Central Africa Standard Time
Africa/El_Aaiun|Morocco Standard Time
Africa/Freetown|Greenwich Standard Time
Africa/Gaborone|South Africa Standard Time
Africa/Harare|South Africa Standard Time
Africa/Johannesburg|South Africa Standard Time
Africa/Juba|South Sudan Standard Time
Africa/Kampala|E. Africa Standard Time
Africa/Khartoum|Sudan Standard Time
Africa/Kigali|South Africa Standard Time
Africa/Kinshasa|W. Central Africa Standard Time
Africa/Lagos|W. Central Africa Standard Time
Africa/Libreville|W. Central Africa Standard Time
Africa/Lome|Greenwich Standard Time
Africa/Luanda|W. Central Africa Standard Time
Africa/Lubumbashi|South Africa Standard Time
Africa/Lusaka|South Africa Standard Time
Africa/Malabo|W. Central Africa Standard Time
Africa/Maputo|South Africa Standard Time
Africa/Maseru|South Africa Standard Time
Africa/Mbabane|South Africa Standard Time
Africa/Mogadishu|E. Africa Standard Time
Africa/Monrovia|Greenwich Standard Time
Africa/Nairobi|E. Africa Standard Time
Africa/Ndjamena|W. Central Africa Standard Time
Africa/Niamey|W. Central Africa Standard Time
Africa/Nouakchott|Greenwich Standard Time
Africa/Ouagadougou|Greenwich Standard Time
Africa/Porto-Novo|W. Central Africa Standard Time
Africa/Sao_Tome|Sao Tome Standard Time
Africa/Tripoli|Libya Standard Time
Africa/Tunis|W. Central Africa Standard Time
Africa/Windhoek|Namibia Standard Time
America/Adak|Aleutian Standard Time
America/Anchorage|Alaskan Standard Time
America/Anguilla|SA Western Standard Time
America/Antigua|SA Western Standard Time
America/Araguaina|Tocantins Standard Time
America/Argentina/La_Rioja|Argentina Standard Time
America/Argentina/Rio_Gallegos|Argentina Standard Time
America/Argentina/Salta|Argentina Standard Time
America/Argentina/San_Juan|Argentina Standard Time
America/Argentina/San_Luis|Argentina Standard Time
America/Argentina/Tucuman|Argentina Standard Time
America/Argentina/Ushuaia|Argentina Standard Time
America/Aruba|SA Western Standard Time
America/Asuncion|Paraguay Standard Time
America/Bahia|Bahia Standard Time
America/Bahia_Banderas|Central Standard Time (Mexico)
America/Barbados|SA Western Standard Time
America/Belem|SA Eastern Standard Time
America/Belize|Central America Standard Time
America/Blanc-Sablon|SA Western Standard Time
America/Boa_Vista|SA Western Standard Time
America/Bogota|SA Pacific Standard Time
America/Boise|Mountain Standard Time
America/Buenos_Aires|Argentina Standard Time
America/Cambridge_Bay|Mountain Standard Time
America/Campo_Grande|Central Brazilian Standard Time
America/Cancun|Eastern Standard Time (Mexico)
America/Caracas|Venezuela Standard Time
America/Catamarca|Argentina Standard Time
America/Cayenne|SA Eastern Standard Time
America/Cayman|SA Pacific Standard Time
America/Chicago|Central Standard Time
America/Chihuahua|Central Standard Time (Mexico)
America/Ciudad_Juarez|Mountain Standard Time
America/Coral_Harbour|SA Pacific Standard Time
America/Cordoba|Argentina Standard Time
America/Costa_Rica|Central America Standard Time
America/Creston|US Mountain Standard Time
America/Cuiaba|Central Brazilian Standard Time
America/Curacao|SA Western Standard Time
America/Danmarkshavn|Greenwich Standard Time
America/Dawson|Yukon Standard Time
America/Dawson_Creek|US Mountain Standard Time
America/Denver|Mountain Standard Time
America/Detroit|Eastern Standard Time
America/Dominica|SA Western Standard Time
America/Edmonton|Mountain Standard Time
America/Eirunepe|SA Pacific Standard Time
America/El_Salvador|Central America Standard Time
America/Fort_Nelson|US Mountain Standard Time
America/Fortaleza|SA Eastern Standard Time
America/Glace_Bay|Atlantic Standard Time
America/Godthab|Greenland Standard Time
America/Goose_Bay|Atlantic Standard Time
America/Grand_Turk|Turks And Caicos Standard Time
America/Grenada|SA Western Standard Time
America/Guadeloupe|SA Western Standard Time
America/Guatemala|Central America Standard Time
America/Guayaquil|SA Pacific Standard Time
America/Guyana|SA Western Standard Time
America/Halifax|Atlantic Standard Time
America/Havana|Cuba Standard Time
America/Hermosillo|US Mountain Standard Time
America/Indiana/Knox|Central Standard Time
America/Indiana/Marengo|US Eastern Standard Time
America/Indiana/Petersburg|Eastern Standard Time
America/Indiana/Tell_City|Central Standard Time
America/Indiana/Vevay|US Eastern Standard Time
America/Indiana/Vincennes|Eastern Standard Time
America/Indiana/Winamac|Eastern Standard Time
America/Indianapolis|US Eastern Standard Time
America/Inuvik|Mountain Standard Time
America/Iqaluit|Eastern Standard Time
America/Jamaica|SA Pacific Standard Time
America/Jujuy|Argentina Standard Time
America/Juneau|Alaskan Standard Time
America/Kentucky/Monticello|Eastern Standard Time
America/Kralendijk|SA Western Standard Time
America/La_Paz|SA Western Standard Time
America/Lima|SA Pacific Standard Time
America/Los_Angeles|Pacific Standard Time
America/Louisville|Eastern Standard Time
America/Lower_Princes|SA Western Standard Time
America/Maceio|SA Eastern Standard Time
America/Managua|Central America Standard Time
America/Manaus|SA Western Standard Time
America/Marigot|SA Western Standard Time
America/Martinique|SA Western Standard Time
America/Matamoros|Central Standard Time
America/Mazatlan|Mountain Standard Time (Mexico)
America/Mendoza|Argentina Standard Time
America/Menominee|Central Standard Time
America/Merida|Central Standard Time (Mexico)
America/Metlakatla|Alaskan Standard Time
America/Mexico_City|Central Standard Time (Mexico)
America/Miquelon|Saint Pierre Standard Time
America/Moncton|Atlantic Standard Time
America/Monterrey|Central Standard Time (Mexico)
America/Montevideo|Montevideo Standard Time
America/Montserrat|SA Western Standard Time
America/Nassau|Eastern Standard Time
America/New_York|Eastern Standard Time
America/Nome|Alaskan Standard Time
America/Noronha|UTC-02
America/North_Dakota/Beulah|Central Standard Time
America/North_Dakota/Center|Central Standard Time
America/North_Dakota/New_Salem|Central Standard Time
America/Nuuk|Greenland Standard Time
America/Ojinaga|Central Standard Time
America/Panama|SA Pacific Standard Time
America/Paramaribo|SA Eastern Standard Time
America/Phoenix|US Mountain Standard Time
America/Port-au-Prince|Haiti Standard Time
America/Port_of_Spain|SA Western Standard Time
America/Porto_Velho|SA Western Standard Time
America/Puerto_Rico|SA Western Standard Time
America/Punta_Arenas|Magallanes Standard Time
America/Rankin_Inlet|Central Standard Time
America/Recife|SA Eastern Standard Time
America/Regina|Canada Central Standard Time
America/Resolute|Central Standard Time
America/Rio_Branco|SA Pacific Standard Time
America/Santarem|SA Eastern Standard Time
America/Santiago|Pacific SA Standard Time
America/Santo_Domingo|SA Western Standard Time
America/Sao_Paulo|E. South America Standard Time
America/Scoresbysund|Azores Standard Time
America/Sitka|Alaskan Standard Time
America/St_Barthelemy|SA Western Standard Time
America/St_Johns|Newfoundland Standard Time
America/St_Kitts|SA Western Standard Time
America/St_Lucia|SA Western Standard Time
America/St_Thomas|SA Western Standard Time
America/St_Vincent|SA Western Standard Time
America/Swift_Current|Canada Central Standard Time
America/Tegucigalpa|Central America Standard Time
America/Thule|Atlantic Standard Time
America/Tijuana|Pacific Standard Time (Mexico)
America/Toronto|Eastern Standard Time
America/Tortola|SA Western Standard Time
America/Vancouver|Pacific Standard Time
America/Whitehorse|Yukon Standard Time
America/Winnipeg|Central Standard Time
America/Yakutat|Alaskan Standard Time
Antarctica/Casey|Central Pacific Standard Time
Antarctica/Davis|SE Asia Standard Time
Antarctica/DumontDUrville|West Pacific Standard Time
Antarctica/Macquarie|Tasmania Standard Time
Antarctica/Mawson|West Asia Standard Time
Antarctica/McMurdo|New Zealand Standard Time
Antarctica/Palmer|SA Eastern Standard Time
Antarctica/Rothera|SA Eastern Standard Time
Antarctica/Syowa|E. Africa Standard Time
Antarctica/Vostok|Central Asia Standard Time
Arctic/Longyearbyen|W. Europe Standard Time
Asia/Aden|Arab Standard Time
Asia/Almaty|West Asia Standard Time
Asia/Amman|Jordan Standard Time
Asia/Anadyr|Russia Time Zone 11
Asia/Aqtau|West Asia Standard Time
Asia/Aqtobe|West Asia Standard Time
Asia/Ashgabat|West Asia Standard Time
Asia/Atyrau|West Asia Standard Time
Asia/Baghdad|Arabic Standard Time
Asia/Bahrain|Arab Standard Time
Asia/Baku|Azerbaijan Standard Time
Asia/Bangkok|SE Asia Standard Time
Asia/Barnaul|Altai Standard Time
Asia/Beirut|Middle East Standard Time
Asia/Bishkek|Central Asia Standard Time
Asia/Brunei|Singapore Standard Time
Asia/Calcutta|India Standard Time
Asia/Chita|Transbaikal Standard Time
Asia/Colombo|Sri Lanka Standard Time
Asia/Damascus|Syria Standard Time
Asia/Dhaka|Bangladesh Standard Time
Asia/Dili|Tokyo Standard Time
Asia/Dubai|Arabian Standard Time
Asia/Dushanbe|West Asia Standard Time
Asia/Famagusta|GTB Standard Time
Asia/Gaza|West Bank Standard Time
Asia/Hebron|West Bank Standard Time
Asia/Hong_Kong|China Standard Time
Asia/Hovd|W. Mongolia Standard Time
Asia/Irkutsk|North Asia East Standard Time
Asia/Jakarta|SE Asia Standard Time
Asia/Jayapura|Tokyo Standard Time
Asia/Jerusalem|Israel Standard Time
Asia/Kabul|Afghanistan Standard Time
Asia/Kamchatka|Russia Time Zone 11
Asia/Karachi|Pakistan Standard Time
Asia/Kathmandu|Nepal Standard Time
Asia/Katmandu|Nepal Standard Time
Asia/Khandyga|Yakutsk Standard Time
Asia/Kolkata|India Standard Time
Asia/Krasnoyarsk|North Asia Standard Time
Asia/Kuala_Lumpur|Singapore Standard Time
Asia/Kuching|Singapore Standard Time
Asia/Kuwait|Arab Standard Time
Asia/Macau|China Standard Time
Asia/Magadan|Magadan Standard Time
Asia/Makassar|Singapore Standard Time
Asia/Manila|Singapore Standard Time
Asia/Muscat|Arabian Standard Time
Asia/Nicosia|GTB Standard Time
Asia/Novokuznetsk|North Asia Standard Time
Asia/Novosibirsk|N. Central Asia Standard Time
Asia/Omsk|Omsk Standard Time
Asia/Oral|West Asia Standard Time
Asia/Phnom_Penh|SE Asia Standard Time
Asia/Pontianak|SE Asia Standard Time
Asia/Pyongyang|North Korea Standard Time
Asia/Qatar|Arab Standard Time
Asia/Qostanay|West Asia Standard Time
Asia/Qyzylorda|Qyzylorda Standard Time
Asia/Rangoon|Myanmar Standard Time
Asia/Riyadh|Arab Standard Time
Asia/Saigon|SE Asia Standard Time
Asia/Sakhalin|Sakhalin Standard Time
Asia/Samarkand|West Asia Standard Time
Asia/Seoul|Korea Standard Time
Asia/Shanghai|China Standard Time
Asia/Singapore|Singapore Standard Time
Asia/Srednekolymsk|Russia Time Zone 10
Asia/Taipei|Taipei Standard Time
Asia/Tashkent|West Asia Standard Time
Asia/Tbilisi|Georgian Standard Time
Asia/Tehran|Iran Standard Time
Asia/Thimphu|Bangladesh Standard Time
Asia/Tokyo|Tokyo Standard Time
Asia/Tomsk|Tomsk Standard Time
Asia/Ulaanbaatar|Ulaanbaatar Standard Time
Asia/Urumqi|Central Asia Standard Time
Asia/Ust-Nera|Vladivostok Standard Time
Asia/Vientiane|SE Asia Standard Time
Asia/Vladivostok|Vladivostok Standard Time
Asia/Yakutsk|Yakutsk Standard Time
Asia/Yekaterinburg|Ekaterinburg Standard Time
Asia/Yerevan|Caucasus Standard Time
Atlantic/Azores|Azores Standard Time
Atlantic/Bermuda|Atlantic Standard Time
Atlantic/Canary|GMT Standard Time
Atlantic/Cape_Verde|Cape Verde Standard Time
Atlantic/Faeroe|GMT Standard Time
Atlantic/Madeira|GMT Standard Time
Atlantic/Reykjavik|Greenwich Standard Time
Atlantic/South_Georgia|UTC-02
Atlantic/St_Helena|Greenwich Standard Time
Atlantic/Stanley|SA Eastern Standard Time
Australia/ACT|AUS Eastern Standard Time
Australia/Adelaide|Cen. Australia Standard Time
Australia/Brisbane|E. Australia Standard Time
Australia/Broken_Hill|Cen. Australia Standard Time
Australia/Darwin|AUS Central Standard Time
Australia/Eucla|Aus Central W. Standard Time
Australia/Hobart|Tasmania Standard Time
Australia/Lindeman|E. Australia Standard Time
Australia/Lord_Howe|Lord Howe Standard Time
Australia/Melbourne|AUS Eastern Standard Time
Australia/Perth|W. Australia Standard Time
Australia/Sydney|AUS Eastern Standard Time
Etc/GMT|UTC
Etc/GMT+1|Cape Verde Standard Time
Etc/GMT+10|Hawaiian Standard Time
Etc/GMT+11|UTC-11
Etc/GMT+12|Dateline Standard Time
Etc/GMT+2|UTC-02
Etc/GMT+3|SA Eastern Standard Time
Etc/GMT+4|SA Western Standard Time
Etc/GMT+5|SA Pacific Standard Time
Etc/GMT+6|Central America Standard Time
Etc/GMT+7|US Mountain Standard Time
Etc/GMT+8|UTC-08
Etc/GMT+9|UTC-09
Etc/GMT-1|W. Central Africa Standard Time
Etc/GMT-10|West Pacific Standard Time
Etc/GMT-11|Central Pacific Standard Time
Etc/GMT-12|UTC+12
Etc/GMT-13|UTC+13
Etc/GMT-14|Line Islands Standard Time
Etc/GMT-2|South Africa Standard Time
Etc/GMT-3|E. Africa Standard Time
Etc/GMT-4|Arabian Standard Time
Etc/GMT-5|West Asia Standard Time
Etc/GMT-6|Central Asia Standard Time
Etc/GMT-7|SE Asia Standard Time
Etc/GMT-8|Singapore Standard Time
Etc/GMT-9|Tokyo Standard Time
Etc/UTC|UTC
Europe/Amsterdam|W. Europe Standard Time
Europe/Andorra|W. Europe Standard Time
Europe/Astrakhan|Astrakhan Standard Time
Europe/Athens|GTB Standard Time
Europe/Belgrade|Central Europe Standard Time
Europe/Berlin|W. Europe Standard Time
Europe/Bratislava|Central Europe Standard Time
Europe/Brussels|Romance Standard Time
Europe/Bucharest|GTB Standard Time
Europe/Budapest|Central Europe Standard Time
Europe/Busingen|W. Europe Standard Time
Europe/Chisinau|E. Europe Standard Time
Europe/Copenhagen|Romance Standard Time
Europe/Dublin|GMT Standard Time
Europe/Gibraltar|W. Europe Standard Time
Europe/Guernsey|GMT Standard Time
Europe/Helsinki|FLE Standard Time
Europe/Isle_of_Man|GMT Standard Time
Europe/Istanbul|Turkey Standard Time
Europe/Jersey|GMT Standard Time
Europe/Kaliningrad|Kaliningrad Standard Time
Europe/Kiev|FLE Standard Time
Europe/Kirov|Russian Standard Time
Europe/Kyiv|FLE Standard Time
Europe/Lisbon|GMT Standard Time
Europe/Ljubljana|Central Europe Standard Time
Europe/London|GMT Standard Time
Europe/Luxembourg|W. Europe Standard Time
Europe/Madrid|Romance Standard Time
Europe/Malta|W. Europe Standard Time
Europe/Mariehamn|FLE Standard Time
Europe/Minsk|Belarus Standard Time
Europe/Monaco|W. Europe Standard Time
Europe/Moscow|Russian Standard Time
Europe/Oslo|W. Europe Standard Time
Europe/Paris|Romance Standard Time
Europe/Podgorica|Central Europe Standard Time
Europe/Prague|Central Europe Standard Time
Europe/Riga|FLE Standard Time
Europe/Rome|W. Europe Standard Time
Europe/Samara|Russia Time Zone 3
Europe/San_Marino|W. Europe Standard Time
Europe/Sarajevo|Central European Standard Time
Europe/Saratov|Saratov Standard Time
Europe/Simferopol|Russian Standard Time
Europe/Skopje|Central European Standard Time
Europe/Sofia|FLE Standard Time
Europe/Stockholm|W. Europe Standard Time
Europe/Tallinn|FLE Standard Time
Europe/Tirane|Central Europe Standard Time
Europe/Ulyanovsk|Astrakhan Standard Time
Europe/Vaduz|W. Europe Standard Time
Europe/Vatican|W. Europe Standard Time
Europe/Vienna|W. Europe Standard Time
Europe/Vilnius|FLE Standard Time
Europe/Volgograd|Volgograd Standard Time
Europe/Warsaw|Central European Standard Time
Europe/Zagreb|Central European Standard Time
Europe/Zurich|W. Europe Standard Time
GMT|UTC
Indian/Antananarivo|E. Africa Standard Time
Indian/Chagos|Central Asia Standard Time
Indian/Christmas|SE Asia Standard Time
Indian/Cocos|Myanmar Standard Time
Indian/Comoro|E. Africa Standard Time
Indian/Kerguelen|West Asia Standard Time
Indian/Mahe|Mauritius Standard Time
Indian/Maldives|West Asia Standard Time
Indian/Mauritius|Mauritius Standard Time
Indian/Mayotte|E. Africa Standard Time
Indian/Reunion|Mauritius Standard Time
Pacific/Apia|Samoa Standard Time
Pacific/Auckland|New Zealand Standard Time
Pacific/Bougainville|Bougainville Standard Time
Pacific/Chatham|Chatham Islands Standard Time
Pacific/Easter|Easter Island Standard Time
Pacific/Efate|Central Pacific Standard Time
Pacific/Enderbury|UTC+13
Pacific/Fakaofo|UTC+13
Pacific/Fiji|Fiji Standard Time
Pacific/Funafuti|UTC+12
Pacific/Galapagos|Central America Standard Time
Pacific/Gambier|UTC-09
Pacific/Guadalcanal|Central Pacific Standard Time
Pacific/Guam|West Pacific Standard Time
Pacific/Honolulu|Hawaiian Standard Time
Pacific/Kiritimati|Line Islands Standard Time
Pacific/Kosrae|Central Pacific Standard Time
Pacific/Kwajalein|UTC+12
Pacific/Majuro|UTC+12
Pacific/Marquesas|Marquesas Standard Time
Pacific/Midway|UTC-11
Pacific/Nauru|UTC+12
Pacific/Niue|UTC-11
Pacific/Norfolk|Norfolk Standard Time
Pacific/Noumea|Central Pacific Standard Time
Pacific/Pago_Pago|UTC-11
Pacific/Palau|Tokyo Standard Time
Pacific/Pitcairn|UTC-08
Pacific/Ponape|Central Pacific Standard Time
Pacific/Port_Moresby|West Pacific Standard Time
Pacific/Rarotonga|Hawaiian Standard Time
Pacific/Saipan|West Pacific Standard Time
Pacific/Tahiti|Hawaiian Standard Time
Pacific/Tarawa|UTC+12
Pacific/Tongatapu|Tonga Standard Time
Pacific/Truk|West Pacific Standard Time
Pacific/Wake|UTC+12
Pacific/Wallis|UTC+12
US/Eastern|Eastern Standard Time
US/Pacific|Pacific Standard Time".Replace("\r","").Split('\n')
    .Select(x=>x.Split('|')).ToDictionary(x=>x[0],x=>x[1],StringComparer.OrdinalIgnoreCase);
 static string ValueOf(string line){return line==null?"":line.Substring(line.IndexOf(':')+1).Trim();}
 static TimeZoneInfo ZoneOf(string line,TimeZoneInfo fallback){
    if(ValueOf(line).EndsWith("Z"))return TimeZoneInfo.Utc;
    var z=Regex.Match(line,@"(?i);TZID=([^;:]+)");
    if(!z.Success)return fallback;
    string id=z.Groups[1].Value.Trim().Trim('"'),mapped;
    if(Zones.TryGetValue(id,out mapped))id=mapped;
    return TimeZoneInfo.FindSystemTimeZoneById(id);
 }
 static DateTime Wall(string line){
    return DateTime.ParseExact(ValueOf(line).TrimEnd('Z'),new[]{"yyyyMMdd","yyyyMMdd'T'HHmm","yyyyMMdd'T'HHmmss"},CultureInfo.InvariantCulture,DateTimeStyles.None);
 }
 static DateTime Local(DateTime wall,TimeZoneInfo zone){
    return zone==null?wall:TimeZoneInfo.ConvertTime(wall,zone,TimeZoneInfo.Local);
 }
 static DateTime Stamp(string line,TimeZoneInfo fallback){
    return Local(Wall(line),ValueOf(line).Length==8?null:ZoneOf(line,fallback));
 }
 static TimeSpan Span(string raw){
    var m=Regex.Match(raw,@"^\+?P(\d+)W$");
    if(m.Success)return TimeSpan.FromDays(7.0*int.Parse(m.Groups[1].Value));
    if(!Regex.IsMatch(raw,@"^\+?P(?:\d+D)?(?:T(?:\d+H)?(?:\d+M)?(?:\d+S)?)?$"))throw new FormatException();
    return System.Xml.XmlConvert.ToTimeSpan(raw.TrimStart('+'));
 }
 static int Weekday(string code){
    int n=Array.IndexOf(new[]{"SU","MO","TU","WE","TH","FR","SA"},code);
    if(n<0)throw new FormatException();return n;
 }
 static DateTime horizon {get{return testDate??DateTime.Today;}}
 static DateTime? testDate;
 static IEnumerable<DateTime> Occurrences(DateTime start,TimeZoneInfo zone,string rule){
    if(rule==null){yield return start;yield break;}
    var fields=rule.Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries)
       .Select(s=>s.Trim().Split('=')).ToDictionary(x=>x[0],x=>x.Length==2?x[1]:"");
    var supported=new[]{"FREQ","INTERVAL","COUNT","UNTIL","WKST","BYDAY"};
    if(fields.Any(pair=>!supported.Contains(pair.Key)||String.IsNullOrWhiteSpace(pair.Value)))
       throw new FormatException("不支持的重复规则参数");
    Func<string,string> part=k=>fields.ContainsKey(k)?fields[k]:"";
    string freq=part("FREQ"),limit=part("UNTIL");
    if(fields.ContainsKey("BYDAY")&&freq!="WEEKLY")throw new FormatException("仅支持按周指定星期");
    if(!new[]{"YEARLY","MONTHLY","WEEKLY","DAILY"}.Contains(freq))throw new FormatException();
    int step=part("INTERVAL")==""?1:int.Parse(part("INTERVAL"));
    int count=part("COUNT")==""?int.MaxValue:int.Parse(part("COUNT"));
    if(step<=0||count<=0)throw new FormatException();
    var stop=horizon.AddYears(3);
    var until=DateTime.MaxValue;
    if(limit.Length==8){var last=Wall(":"+limit);if(last<stop)stop=last;}
    else if(limit!="")until=Stamp(":"+limit,zone??TimeZoneInfo.Local);
    int first=Weekday(part("WKST")==""?"MO":part("WKST"));
    int[] days={0};
    var origin=start;
    if(freq=="WEEKLY"){
       int offset=((int)start.DayOfWeek+7-first)%7;
       origin=start.AddDays(-offset);
       days=part("BYDAY")==""?new[]{offset}:part("BYDAY").Split(',').Select(s=>(Weekday(s)+7-first)%7).Distinct().OrderBy(n=>n).ToArray();
    }
    for(long k=0;count>0;k+=step){
       double range=(stop-origin.Date).TotalDays;
       if(k>range)yield break;
       DateTime basis;
       if(freq=="WEEKLY")basis=origin.AddDays(k*7);
       else if(freq=="DAILY")basis=origin.AddDays(k);
       else if(freq=="MONTHLY")basis=origin.AddMonths((int)k);
       else basis=origin.AddYears((int)k);
       if(basis.Date>stop)yield break;
       if((freq=="MONTHLY"||freq=="YEARLY")&&basis.Day!=start.Day)continue;
       foreach(int offset in days){
          var candidate=basis.AddDays(offset);
          if(candidate<start)continue;
          if(candidate.Date>stop||count==0)yield break;
          if(zone!=null&&zone.IsInvalidTime(candidate))continue;
          if(Local(candidate,zone)>until)yield break;
          yield return candidate;
          count--;
       }
    }
 }
 static string UnescapeText(string text){
    return Regex.Replace(text,@"\\([nN,;\\])",m=>{
       var value=m.Groups[1].Value;
       return value=="n"||value=="N"?"\n":value;
    });
 }
 static IEnumerable<string> EventsIn(string raw){
    bool inside=false,complete=false;
    System.Text.StringBuilder block=null;
    string unfolded=Regex.Replace(raw.TrimStart('\uFEFF'),@"\r?\n[ \t]","");
    using(var reader=new StringReader(unfolded)){
       string row;
       while((row=reader.ReadLine())!=null){
          var line=row.TrimEnd();
          if(line.Equals("BEGIN:VCALENDAR",StringComparison.OrdinalIgnoreCase)){
             if(inside)throw new FormatException();
             inside=true;
          }else if(line.Equals("END:VCALENDAR",StringComparison.OrdinalIgnoreCase)){
             if(!inside||block!=null)throw new FormatException();
             inside=false;complete=true;
          }else if(line.Equals("BEGIN:VEVENT",StringComparison.OrdinalIgnoreCase)){
             if(!inside||block!=null)throw new FormatException();
             block=new System.Text.StringBuilder();
          }else if(line.Equals("END:VEVENT",StringComparison.OrdinalIgnoreCase)){
             if(block==null)throw new FormatException();
             yield return block.ToString();
             block=null;
          }else if(block!=null){
             int pos=line.IndexOfAny(new[]{';',':'});
             block.Append(pos<0?line:line.Substring(0,pos).ToUpperInvariant()+line.Substring(pos)).Append('\n');
          }
       }
    }
    if(!complete||inside||block!=null)throw new FormatException("日历内容不完整");
 }
 static List<Entry> Parse(string raw,out int skipped){
    skipped=0;
    var pending=new List<Tuple<string,Entry>>();
    var overrides=new HashSet<Tuple<string,DateTime>>();
    int valid=0,work=0,total=0;
    foreach(var block in EventsIn(raw)){
       if(++total>10000)throw new FormatException("日程过多");
       int checkpoint=pending.Count;
       try{
          var lines=Regex.Replace(block,@"(?ims)^BEGIN:VALARM[ \t]*$.*?^END:VALARM[ \t]*$","")
             .Split('\n').Select(l=>l.TrimEnd()).Where(l=>l.Contains(":")).ToArray();
          Func<string,string> get=k=>lines.FirstOrDefault(l=>l.StartsWith(k+":")||l.StartsWith(k+";"));
          var uid=ValueOf(get("UID"));var rec=get("RECURRENCE-ID");
          var key=rec==null||uid==""?null:Tuple.Create(uid,Stamp(rec,TimeZoneInfo.Local));
          if(ValueOf(get("STATUS")).Equals("CANCELLED",StringComparison.OrdinalIgnoreCase)){if(key!=null)overrides.Add(key);valid++;continue;}
          string s=get("DTSTART");if(s==null)throw new FormatException();
          bool all=ValueOf(s).Length==8;
          var zone=all?null:ZoneOf(s,TimeZoneInfo.Local);
          var start=Wall(s);var at=Local(start,zone);
          var end=get("DTEND");
          var duration=end!=null?Stamp(end,zone??TimeZoneInfo.Local)-at:
             get("DURATION")!=null?Span(ValueOf(get("DURATION"))):(all?TimeSpan.FromDays(1):TimeSpan.FromMilliseconds(1));
          if(duration<=TimeSpan.Zero)duration=TimeSpan.FromMilliseconds(1);
          string title=UnescapeText(ValueOf(get("SUMMARY")));
          if(title=="")title="未命名日程";
          var excluded=new HashSet<DateTime>();
          foreach(var l in lines.Where(l=>l.StartsWith("EXDATE:")||l.StartsWith("EXDATE;")))
             foreach(var v in ValueOf(l).Split(','))excluded.Add(Stamp(l.Substring(0,l.IndexOf(':')+1)+v,zone??TimeZoneInfo.Local));
          if(lines.Count(l=>l.StartsWith("RRULE:")||l.StartsWith("RRULE;"))>1)throw new FormatException();
          string rule=get("RRULE")==null?null:ValueOf(get("RRULE")).ToUpperInvariant();
          foreach(var wall in Occurrences(start,zone,rule)){
             if(++work>2000000)throw new InvalidDataException("重复日程过多");
             var d=Local(wall,zone);
             if(excluded.Contains(d)||(rule!=null&&d+duration<=horizon.AddYears(-2)))continue;
             if(pending.Count>=30000)throw new InvalidDataException("日程过多");
             pending.Add(Tuple.Create(rec==null?uid:"",new Entry{Title=title,At=d,End=d+duration,All=all,Remote=true}));
          }
          if(key!=null)overrides.Add(key);
          valid++;
       }catch(Exception ex){
          if(!(ex is FormatException||ex is ArgumentException||ex is OverflowException||
               ex is TimeZoneNotFoundException||ex is InvalidTimeZoneException))throw;
          pending.RemoveRange(checkpoint,pending.Count-checkpoint);skipped++;
       }
    }
    if(total>0&&valid==0)throw new FormatException("日历内容不完整");
    return pending.Where(p=>p.Item1==""||!overrides.Contains(Tuple.Create(p.Item1,p.Item2.At))).Select(p=>p.Item2).ToList();
 }
 void Schedule(){next=Live.Minutes==0?DateTime.MaxValue:DateTime.Now.AddMinutes(Live.Minutes);}
 static List<Entry> LoadFeed(string url,out int skipped){
 if(Path.IsPathRooted(url)){
 if(!Local(url)||new FileInfo(url).Length>8000000)throw new FormatException();
 return Parse(File.ReadAllText(url),out skipped);}
 var uri=new Uri(url);if(uri.Scheme!="https")throw new FormatException();
 var req=(HttpWebRequest)WebRequest.Create(uri);req.Timeout=18000;req.ReadWriteTimeout=18000;req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
 using(var res=req.GetResponse())using(var stream=new StreamReader(res.GetResponseStream())){
 var buf=new char[8192];var text=new System.Text.StringBuilder();int k;
 while((k=stream.Read(buf,0,buf.Length))>0){text.Append(buf,0,k);if(text.Length>8000000)throw new FormatException();}
 
 return Parse(text.ToString(),out skipped);}}
 static bool Local(string url){return Regex.IsMatch(url,@"^[a-zA-Z]:[\\/]")&&url.EndsWith(".ics",StringComparison.OrdinalIgnoreCase);}
 void StoreFeed(Data target,Feed source,List<Entry> entries,string status){
 var f=target.Feeds.Find(x=>x.Id==source.Id&&x.Url==source.Url);
 if(f==null)return;
 f.Status=status;
 if(entries==null)return;
 target.Items.RemoveAll(i=>i.Source==f.Id);target.Items.AddRange(entries);
 }
 async void Sync(bool automatic=false){
 if((dialog&&!automatic)||busy||readOnly)return;Schedule();
 int revision=generation;
 var feeds=Live.Feeds.Where(f=>f.Enabled).ToList();if(feeds.Count==0){state="";Draw();return;}
 busy=true;state="正在同步…";Draw();int errors=0;
 foreach(var f in feeds){
 List<Entry> entries=null;string status;
 try{int skipped=0;entries=await Task.Run(()=>LoadFeed(f.Url,out skipped));
 foreach(var i in entries)i.Source=f.Id;
 status=DateTime.Now.ToString("HH:mm")+" · "+entries.Count+" 项"+(skipped==0?"":" · 跳过 "+skipped+" 项");}
 catch{errors++;entries=null;status="同步失败，保留缓存";}
 if(closing||revision!=generation)break;
 StoreFeed(Live,f,entries,status);
 if(settingsBase!=null)StoreFeed(data,f,entries,status);
 }
 if(closing||revision!=generation){busy=false;pendingSync=false;if(!closing)next=DateTime.Now;return;}
 try{state=errors==0?"同步完成  "+DateTime.Now.ToString("HH:mm"):errors+" 个日历同步失败";Save();}finally{busy=false;}Remind();Draw();if(pendingSync){pendingSync=false;next=DateTime.Now;}}
 void Remind(){
 var data=Live;
 if(data.Alert<=0||testing)return;
 var now=DateTime.Now;
 var cutoff=now.AddMinutes(data.Alert);
 reminded.RemoveWhere(key=>key.Item3<=now);
 var due=data.Items.Where(x=>!x.All&&x.At>now&&x.At<=cutoff&&(!x.Remote||data.Feeds.Exists(f=>f.Enabled&&f.Id==x.Source)));
 if(data.Merge)due=due.OrderBy(x=>x.Remote).GroupBy(x=>new{x.Title,x.At,x.End}).Select(g=>g.First());
 foreach(var i in due){
 if(MarkReminder(i))tray.ShowBalloonTip(5000,"叶历 · "+i.At.ToString("HH:mm"),data.Privacy?"即将有日程开始":i.Title,ToolTipIcon.Info);}
 }

 const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
 bool Auto(){using(var k=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey))return k!=null&&k.GetValue("Dayleaf")!=null;}
 void Auto(bool yes){using(var k=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey)){if(yes)k.SetValue("Dayleaf","\""+Application.ExecutablePath+"\"");else k.DeleteValue("Dayleaf",false);}}
 static void Fill(Graphics g,Color c,float x,float y,float w,float h,float r){
 if(w<=0||h<=0)return;
 using(var b=new SolidBrush(c))using(var p=Round(x,y,w,h,Math.Min(r,Math.Min(w,h)/2)))g.FillPath(b,p);}
 static void Txt(Graphics g,string text,Font font,Color c,Rectangle rect,bool center=false,bool right=false){
 if(String.IsNullOrEmpty(text)||rect.Width<=0)return;
 var saved=g.Save();try{
 g.SetClip(rect,CombineMode.Intersect);g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
 float size=font.Unit==GraphicsUnit.Pixel?font.Size:font.SizeInPoints*g.DpiY/72f;
 using(var fmt=(StringFormat)StringFormat.GenericTypographic.Clone())
 using(var b=new SolidBrush(c))using(var p=new GraphicsPath()){
 fmt.FormatFlags|=StringFormatFlags.NoWrap;
 p.AddString(text,font.FontFamily,(int)font.Style,size,PointF.Empty,fmt);
 var box=p.GetBounds();
 if(box.Width>rect.Width-3){
 fmt.Trimming=StringTrimming.EllipsisCharacter;fmt.LineAlignment=StringAlignment.Center;
 if(right)fmt.Alignment=StringAlignment.Far;else if(center)fmt.Alignment=StringAlignment.Center;
 g.DrawString(text,font,b,rect,fmt);return;}
 float x=rect.X+(right?rect.Width-box.Width-2:center?(rect.Width-box.Width)*.5f:2)-box.X;
 float y=rect.Y+(rect.Height-box.Height)*.5f-box.Y;
 g.TranslateTransform((float)Math.Round(x),(float)Math.Round(y));
 g.FillPath(b,p);
 }}finally{g.Restore(saved);}}
 class SmoothLabel:Label{
 public SmoothLabel(){DoubleBuffered=true;}
 protected override void OnPaint(PaintEventArgs e){
 Txt(e.Graphics,Text,Font,ForeColor,ClientRectangle,TextAlign==ContentAlignment.MiddleCenter,TextAlign==ContentAlignment.MiddleRight);}}
 class LeafRenderer:ToolStripRenderer{
 readonly float unit;
 public LeafRenderer(float scale){unit=scale;}
 protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(C("FAFCFA"));}
 protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
 var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
 using(var p=Round(1,1,e.ToolStrip.Width-2,e.ToolStrip.Height-2,13*unit))using(var pen=new Pen(C("D4E3DA"),1.2f*unit))g.DrawPath(pen,p);}
 protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){
 int gap=(int)(16*unit);using(var p=new Pen(C("DFE8E2")))e.Graphics.DrawLine(p,gap,e.Item.Height/2,e.ToolStrip.Width-gap,e.Item.Height/2);}
 protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
 var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
 var item=e.Item;bool quit=item.Text=="退出叶历",hot=item.Selected;
 if(hot)Fill(g,quit?C("FDECE9"):C("E0F0E6"),6*unit,3*unit,e.ToolStrip.Width-12*unit,item.Height-6*unit,9*unit);
 var col=quit?C("AC514B"):hot?C("135D41"):C("203A2F");
 using(var icons=new Font("Segoe MDL2 Assets",16*unit,GraphicsUnit.Pixel)){
 Txt(g,(string)item.Tag,icons,quit?col:C("327858"),new Rectangle((int)(4*unit),0,(int)(43*unit),item.Height),true);}
 int x=(int)(47*unit);
 Txt(g,item.Text,item.Font,col,new Rectangle(x,0,item.Width-x-6,item.Height));}
 protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){}
 }
 void MenuStyle(){
 menu.ShowImageMargin=false;menu.ShowCheckMargin=false;menu.Renderer=new LeafRenderer(.875f*dpi);
 menu.BackColor=C("FAFCFA");menu.Font=new Font("Microsoft YaHei UI",13*dpi,GraphicsUnit.Pixel);
 menu.AutoSize=false;menu.Padding=new Padding((int)(6*dpi));menu.DropShadowEnabled=true;
 var glyphs=new[]{"\uE713","\uE8A7","\uE921","\uE823","\uE710","\uE787","\uE72C","\uE7E8"};
 for(int k=0;k<menu.Items.Count;k++){menu.Items[k].Tag=glyphs[k];menu.Items[k].Text=menu.Items[k].Text.TrimEnd('…');}
 menu.Items.Insert(7,new ToolStripSeparator());menu.Items.Insert(5,new ToolStripSeparator());menu.Items.Insert(3,new ToolStripSeparator());
 foreach(ToolStripItem item in menu.Items){
 item.AutoSize=false;item.Margin=Padding.Empty;item.Padding=Padding.Empty;item.Size=new Size((int)(180*dpi),(int)((item is ToolStripSeparator?7:32)*dpi));}
 menu.SizeChanged+=(s,e)=>{if(menu.Width<30||menu.Height<30)return;var old=menu.Region;using(var p=Round(0,0,menu.Width,menu.Height,12*dpi))menu.Region=new Region(p);if(old!=null)old.Dispose();};
 menu.Size=new Size((int)(180*dpi),menu.Items.Cast<ToolStripItem>().Sum(i=>i.Height)+menu.Padding.Vertical+3);menu.MinimumSize=menu.Size;
 }
 class Pill:Button{
 public bool nav,chosen;public string glyph="";
 public Pill(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;DoubleBuffered=true;}
 protected override void OnPaint(PaintEventArgs e){
 var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent.BackColor);bool hot=ClientRectangle.Contains(PointToClient(Cursor.Position));
 var col=nav?(chosen?C("D7E9DF"):hot?C("E4EFE7"):Parent.BackColor):hot?Mix(BackColor,C("277357"),.12):BackColor;
 Fill(g,col,0,0,Width,Height,Height*.3f);
 if(nav){int gap=Height/3;using(var f=new Font("Segoe MDL2 Assets",Height*.39f,GraphicsUnit.Pixel))Txt(g,glyph,f,chosen?C("175D46"):C("60766A"),new Rectangle(0,0,Height+gap,Height),true);
 Txt(g,Text,Font,chosen?C("175D46"):C("485C52"),new Rectangle(Height+gap,0,Width-Height-gap,Height));}
 else Txt(g,Text,Font,ForeColor,ClientRectangle,true);
 if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-4,-4));}}
 class Toggle:CheckBox{
 public Toggle(){DoubleBuffered=true;Cursor=Cursors.Hand;}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(BackColor);
 int h=(int)(Height*.69),w=(int)(h*1.83),dy=(Height-h)/2;
 Txt(g,Text,Font,ForeColor,new Rectangle(0,0,Width-w-5,Height));
 Fill(g,Checked?C("237457"):C("D1DAD5"),Width-w,dy,w,h,h/2);
 int k=Checked?Width-h:Width-w;g.FillEllipse(Brushes.White,k+3,dy+3,h-6,h-6);
 if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);}}
 class Track:Control{
 int val;public int Minimum,Maximum;public event EventHandler ValueChanged;
 public int Value{get{return val;}set{int next=Clamp(value,Minimum,Maximum);if(next==val)return;val=next;Invalidate();if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty);}}
 public Track(){DoubleBuffered=true;Cursor=Cursors.Hand;TabStop=true;SetStyle(ControlStyles.Selectable,true);}
 void Set(int x){Value=Minimum+(int)Math.Round((Maximum-Minimum)*(x-Height*.35)/(Width-Height*.7));}
 protected override void OnMouseDown(MouseEventArgs e){Focus();Capture=true;Set(e.X);}
 protected override void OnMouseMove(MouseEventArgs e){if(Capture&&e.Button==MouseButtons.Left)Set(e.X);}
 protected override void OnMouseUp(MouseEventArgs e){Capture=false;}
 protected override bool IsInputKey(Keys k){return k==Keys.Left||k==Keys.Right||base.IsInputKey(k);}
 protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Left)Value--;if(e.KeyCode==Keys.Right)Value++;}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
 float h=Height,y=h/2,t=h*.16f,r=h*.28f,x=h*.35f+(Width-h*.7f)*(Value-Minimum)/(Maximum-Minimum);
 Fill(g,C("E2EBE6"),h*.35f,y-t/2,Width-h*.7f,t,t/2);Fill(g,C("368565"),h*.35f,y-t/2,x-h*.35f,t,t/2);
 using(var b=new SolidBrush(C("246F53")))g.FillEllipse(b,x-r,y-r,r*2,r*2);
 g.FillEllipse(Brushes.White,x-r*.68f,y-r*.68f,r*1.36f,r*1.36f);
 if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);}}
 class Side:System.Windows.Forms.Panel{
 public Side(){DoubleBuffered=true;}
 protected override void OnPaint(PaintEventArgs e){
 var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;float s=Width/194f;g.ScaleTransform(s,s);
 using(var leaf=new GraphicsPath())using(var b=new SolidBrush(C("21684C")))using(var p=new Pen(BackColor,1.6f)){
 leaf.AddBezier(25,58,14,34,41,35,52,23);leaf.AddBezier(52,23,55,50,44,61,25,58);g.FillPath(b,leaf);g.DrawLine(p,21,61,45,35);}
 using(var f=new Font("Microsoft YaHei UI",21,FontStyle.Bold,GraphicsUnit.Pixel))using(var b=new SolidBrush(C("204C3A")))g.DrawString("叶历",f,b,61,26);
 g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;using(var f=new Font("Segoe UI",11,GraphicsUnit.Pixel))using(var b=new SolidBrush(C("597969")))g.DrawString("D A Y L E A F",f,b,64,54);
 float y=Height/s;
 using(var b=new SolidBrush(C("DDEBE1"))){g.FillEllipse(b,-110,y-153,320,310);}
 using(var b=new SolidBrush(C("C9DFD0")))g.FillEllipse(b,35,y-100,320,240);
 using(var p=new Pen(C("91BBA2"),1.4f)){g.DrawBezier(p,51,y+10,63,y-57,139,y-70,157,y-154);
 for(int i=0;i<4;i++){float x=75+i*21,t=y-36-i*24;g.DrawBezier(p,x,t,x-25,t-15,x-19,t-34,x-18,t-41);g.DrawBezier(p,x,t,x+8,t-14,x+35,t-1,x+47,t-21);}}
 }}
 class Deck:System.Windows.Forms.Panel{
 public List<Page> pages=new List<Page>();public List<Pill> buttons=new List<Pill>();public Label title;public int current;
 public void Choose(int k){current=k;title.Text=new[]{"外观与尺寸","日历排版","日程显示","窗口与交互","日历源","备份与恢复"}[k];
 for(int i=0;i<pages.Count;i++){pages[i].Visible=i==k;buttons[i].chosen=i==k;buttons[i].Invalidate();}}}
 class Page:System.Windows.Forms.Panel{
 int y=16;Action preview;
 public Page(Deck tabs,string title,Action p){Text=title;tabs.pages.Add(this);tabs.Controls.Add(this);Visible=false;Dock=DockStyle.Fill;preview=p;BackColor=Color.White;AutoScroll=true;DoubleBuffered=true;}
 public U Put<U>(U c,int x,int width,int h=32)where U:Control{c.SetBounds(x,y,width,h);Controls.Add(c);return c;}
 public void Step(int n=47){y+=n;}
 public void Label(string s,int width=175){Put(new SmoothLabel{Text=s,TextAlign=ContentAlignment.MiddleLeft},16,width);}
 public Button Button(string s,int x,int w,Action go){var b=Put(new Pill{Text=s,FlatStyle=FlatStyle.Flat,BackColor=C("E7F3ED"),ForeColor=C("225C49")},x,w,36);b.FlatAppearance.BorderSize=0;b.Click+=(a,e)=>go();return b;}
 public CheckBox Check(string s,bool v,Action<bool> change){var c=Put(new Toggle{Text=s,Checked=v},18,452);c.CheckedChanged+=(a,e)=>{change(c.Checked);preview();};Step(41);return c;}
 public ComboBox Pick(string s,string[] labels,int index,Action<int> change){Label(s);var c=Put(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},204,265);c.DrawMode=DrawMode.OwnerDrawFixed;c.DrawItem+=(a,e)=>{e.DrawBackground();int k=e.Index<0?c.SelectedIndex:e.Index;if(k>=0)Txt(e.Graphics,labels[k],c.Font,e.ForeColor,Rectangle.Inflate(e.Bounds,-4,0));};c.FontChanged+=(a,e)=>c.ItemHeight=c.Font.Height+5;c.Items.AddRange(labels);c.SelectedIndex=Math.Max(0,index);c.SelectedIndexChanged+=(a,e)=>{change(c.SelectedIndex);preview();};Step();return c;}
 public void Num(string s,int min,int max,int value,Action<int> change){
 Label(s);var t=Put(new Track{Minimum=min,Maximum=max,Value=Clamp(value,min,max),AccessibleName=s},187,190);
 var n=Put(new Stepper{Min=min,Max=max,Value=t.Value,Step=1,AccessibleName=s},385,88,30);
 t.ValueChanged+=(a,e)=>n.Value=t.Value;n.ValueChanged+=(a,e)=>{t.Value=n.Value;change(t.Value);preview();};Step(50);}
 }
 static readonly object fontGate=new object();
 static List<string> sysFonts;
 static List<string> SystemFonts(){
 lock(fontGate){var list=sysFonts;if(list!=null)return list;
 list=FontFamily.Families.Where(t=>t.IsStyleAvailable(FontStyle.Regular)).Select(t=>t.Name).Distinct().OrderBy(n=>n).ToList();
 list.Insert(0,"内置字体");sysFonts=list;return list;}
 }
 static int PickColor(int v){using(var d=new ColorDialog{Color=Color.FromArgb(v),FullOpen=true})return d.ShowDialog()==DialogResult.OK?d.Color.ToArgb():v;}
 void Settings(int selected){
 if(dialog)return;
 if(busy){Notice("正在同步，请稍后打开设置。");return;}
 var old=data;settingsBase=old;data=old.Copy();int oldScroll=scroll;bool accepted=false,restoring=false,start=!testing&&Auto(),auto=start;
 using(var w=new Form{Text="叶历   ·   设置",FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterScreen,MaximizeBox=false,MinimizeBox=false,ClientSize=new Size(750,640),BackColor=C("F6F8F6"),ForeColor=C("203932"),Font=new Font("Microsoft YaHei UI",14,GraphicsUnit.Pixel),AutoScaleMode=AutoScaleMode.None,TopMost=false}){
 w.SuspendLayout();
 var side=new Side{Left=0,Top=0,Width=194,Height=640,BackColor=C("EDF4EE")};w.Controls.Add(side);
 var title=new SmoothLabel{Left=220,Top=23,Width=310,Height=39,Font=new Font("Microsoft YaHei UI",22,FontStyle.Bold,GraphicsUnit.Pixel)};
 w.Controls.Add(title);w.Controls.Add(new SmoothLabel{Text="●  实时预览",Left=584,Top=33,Width=134,Height=25,TextAlign=ContentAlignment.MiddleRight,ForeColor=C("23765B")});
 var tabs=new Deck{Left=219,Top=82,Width=507,Height=467,title=title,BackColor=Color.White};
 tabs.SuspendLayout();
 w.Controls.Add(tabs);
 Timer throttle=null;w.FormClosed+=(s,e)=>{if(throttle!=null){throttle.Stop();throttle.Dispose();}};
 Action update=()=>{if(!restoring){if(throttle!=null)throttle.Stop();scroll=0;Apply();}};
 Action redraw=()=>{if(restoring)return;if(testing){scroll=0;Draw();return;}if(throttle==null){throttle=new Timer{Interval=24};throttle.Tick+=(s,e)=>{throttle.Stop();scroll=0;Draw();};}if(!throttle.Enabled)throttle.Start();};
 var a=new Page(tabs,"外观",redraw);
 a.Label("主题",120);var themes=new List<Pill>();for(int k=0;k<4;k++){int ix=k;var tile=new Pill{Text=new[]{"浅色","跟随系统","深色","纯黑"}[k],BackColor=k==data.Theme?C("246F53"):C("F1F5F2"),ForeColor=k==data.Theme?Color.White:C("466254")};
 themes.Add(tile);a.Put(tile,160+ix*79,73,34);tile.Click+=(s,e)=>{data.Theme=ix;foreach(var t in themes){t.BackColor=t==tile?C("246F53"):C("F1F5F2");t.ForeColor=t==tile?Color.White:C("466254");}update();};}a.Step(52);
 a.Label("强调色",123);
 int swatch=0;foreach(string code in new[]{"246F53","5079B2","8664AA","C56070","BC762F"}){
 var hue=C(code);var sw=new Pill{BackColor=hue,ForeColor=Color.White,AccessibleName="主题色 "+code};
 a.Put(sw,160+swatch++*35,27,27);
 sw.Click+=(s,e)=>{data.Accent=hue.ToArgb();update();};}
 a.Button("自选",339,61,()=>{data.Accent=PickColor(pine.ToArgb());update();});a.Button("默认",405,64,()=>{data.Accent=0;update();});a.Step(52);
 a.Num("整体缩放 (%)",50,180,data.Zoom,v=>data.Zoom=v);
 a.Num("窗口宽度",280,900,data.W,v=>data.W=v);
 var fixedToggle=new Toggle{Text="高度随内容调整",Checked=!data.FixedHeight};
 a.Num("窗口高度",220,1600,data.FixedHeight?data.MaxH:H,v=>{data.MaxH=v;data.FixedHeight=true;fixedToggle.Checked=false;});
 a.Put(fixedToggle,18,452);fixedToggle.CheckedChanged+=(s,e)=>{data.FixedHeight=!fixedToggle.Checked;redraw();};a.Step(46);
 a.Num("背景不透明度 (%)",10,100,data.Alpha,v=>data.Alpha=v);
 var glassToggle=new Toggle{Text="毛玻璃背景",Checked=data.Glass};a.Put(glassToggle,18,452);glassToggle.CheckedChanged+=(s,e)=>{data.Glass=glassToggle.Checked;update();};a.Step(41);
 a.Label("拖动日历边缘或四角也能调整大小。",465);a.Controls[a.Controls.Count-1].ForeColor=C("657C71");
 var b=new Page(tabs,"排版",redraw);
 var names=SystemFonts();
 b.Pick("中文 · 默认小赖字体",names.ToArray(),names.IndexOf(data.Chinese),v=>data.Chinese=v==0?"":names[v]);
 b.Pick("英文和数字 · Nunito",names.ToArray(),names.IndexOf(data.Latin),v=>data.Latin=v==0?"":names[v]);
 b.Num("独立字号 (%)",75,135,data.Text,v=>data.Text=v);
 b.Pick("顶部标题",new[]{"叶历","时钟和日期","隐藏标题"},data.Head,v=>data.Head=v);
 b.Pick("显示方式",new[]{"月历和日程","周历和日程","仅日程","仅月历","仅周历"},data.Compact?data.View+3:data.View,v=>{data.Compact=v>=3;data.View=v%3;});
 b.Pick("内容间距",new[]{"紧凑","适中","宽松"},data.Gap,v=>data.Gap=v);
 b.Check("周日作为每周第一天",data.Sunday,v=>data.Sunday=v);
 b.Check("高亮周末",data.Weekend,v=>data.Weekend=v);
 b.Check("显示农历和节气",data.Lunar,v=>data.Lunar=v);
 b.Check("显示中国大陆放假和调休标记（2026–2027 年）",data.Holidays,v=>data.Holidays=v);
 var c=new Page(tabs,"日程",redraw);
 c.Num("从所选日期起显示天数",1,31,data.Days,v=>data.Days=v);
 c.Num("每日上限（0 为全部）",0,30,data.Cap,v=>{data.Cap=v;expanded=false;});
 c.Pick("日历颜色标记",new[]{"色条","圆点","彩色卡片","隐藏"},data.Mark,v=>data.Mark=v);
 c.Check("合并标题和起止时间相同的日程",data.Merge,v=>data.Merge=v);
 c.Check("隐藏已经结束的日程",data.HidePast,v=>data.HidePast=v);
 c.Check("显示一小时内的倒计时",data.Countdown,v=>data.Countdown=v);
 c.Check("显示正在进行的日程进度",data.Progress,v=>data.Progress=v);
 c.Check("显示日程时间",data.ShowTime,v=>data.ShowTime=v);
 c.Check("隐私模式 · 隐藏日程和提醒标题",data.Privacy,v=>data.Privacy=v);
 var d=new Page(tabs,"交互",update);
 d.Pick("窗口层级",new[]{"桌面置底","普通窗口","始终置顶"},data.Layer,v=>data.Layer=v);
 d.Check("锁定位置和大小",data.Locked,v=>data.Locked=v);
 d.Check("锁定时鼠标穿透（托盘双击找回并解锁）",data.Through,v=>data.Through=v);
 d.Check("吸附屏幕边缘",data.Snap,v=>data.Snap=v);
 d.Check("日期悬停高亮",data.Motion,v=>data.Motion=v);
 d.Check("随 Windows 登录启动",auto,v=>auto=v);
 int[] alarms={0,5,10,15,30,60};
 d.Pick("开始前提醒",alarms.Select(x=>x==0?"关闭":"提前 "+x+" 分钟").ToArray(),Array.IndexOf(alarms,data.Alert),v=>data.Alert=alarms[v]);
 d.Check("显示底部提示和同步状态",data.Footer,v=>data.Footer=v);
 d.Check("显示年份",data.ShowDate,v=>data.ShowDate=v);
 d.Button("移回主屏幕",18,192,()=>{data.X=int.MinValue;update();});
 var f=new Page(tabs,"日历源",redraw);
 int[] periods={5,15,30,60,120,0};
 f.Pick("同步周期",periods.Select(x=>x==0?"仅手动":"每 "+x+" 分钟").ToArray(),Array.IndexOf(periods,data.Minutes),v=>data.Minutes=periods[v]);
 var list=f.Put(new ListBox{IntegralHeight=false,HorizontalScrollbar=true},17,456,184);f.Step(196);
 Action refresh=()=>{list.Items.Clear();list.Items.AddRange(data.Feeds.Cast<object>().ToArray());if(list.Items.Count>0)list.SelectedIndex=0;redraw();};
 list.Items.AddRange(data.Feeds.Cast<object>().ToArray());if(list.Items.Count>0)list.SelectedIndex=0;
 Action<Feed> add=x=>{if(FeedEditor(x)){if(!data.Feeds.Contains(x))data.Feeds.Add(x);refresh();}};
 f.Button("添加链接",17,141,()=>add(new Feed()));
 f.Button("添加 ICS 文件",167,151,()=>{using(var of=new OpenFileDialog{Filter="日历文件|*.ics"})if(of.ShowDialog(w)==DialogResult.OK)add(new Feed{Name=Path.GetFileNameWithoutExtension(of.FileName),Url=of.FileName});});
 f.Button("编辑 / 颜色",327,146,()=>{if(list.SelectedItem!=null)add((Feed)list.SelectedItem);});f.Step();
 f.Button("启用或停用",17,141,()=>{var x=list.SelectedItem as Feed;if(x!=null){x.Enabled=!x.Enabled;refresh();}});
 f.Button("移除选中来源",167,151,()=>{var x=list.SelectedItem as Feed;if(x!=null){data.Feeds.Remove(x);data.Items.RemoveAll(i=>i.Source==x.Id);refresh();}});f.Step();
 f.Label("订阅只读。保存后读取新增来源，失败时保留同源缓存。",470);
 var z=new Page(tabs,"备份",redraw);
 z.Label("备份包含设置、日程与私人订阅链接，请妥善保管。",472);z.Step();
 z.Button("导出 XML 备份",17,204,()=>{using(var file=new SaveFileDialog{FileName="Dayleaf-"+DateTime.Today.ToString("yyyyMMdd"),Filter="叶历备份|*.xml"})if(file.ShowDialog(w)==DialogResult.OK)try{using(var st=File.Create(file.FileName))xml.Serialize(st,data);}catch(Exception ex){MessageBox.Show(ex.Message);}});
 z.Button("恢复备份…",236,210,()=>{using(var file=new OpenFileDialog{Filter="叶历备份|*.xml;*.bak"})if(file.ShowDialog(w)==DialogResult.OK)try{
 var imported=Read(file.FileName);
 if(MessageBox.Show("将替换当前设置和日程。请仅使用可信备份，恢复后会按设置访问订阅来源。","恢复备份",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
 generation++;data=imported;restoring=true;readOnly=false;w.DialogResult=DialogResult.OK;}catch{MessageBox.Show("不是有效的叶历备份。");}});z.Step(70);
 z.Button("恢复默认设置",17,205,()=>{if(MessageBox.Show("保留日程和日历源，重置窗口与提醒设置？","叶历",MessageBoxButtons.OKCancel)==DialogResult.OK){data=new Data{Items=old.Items,Feeds=old.Feeds};w.DialogResult=DialogResult.OK;}});
 string[] captions={"外观与尺寸","日历排版","日程显示","窗口与交互","日历源","备份与恢复"};
 for(int j=0;j<6;j++){int ix=j;var button=new Pill{nav=true,glyph=new[]{"\uE790","\uE787","\uE8FD","\uE7F4","\uE753","\uE896"}[j],Left=13,Width=168,Height=44,Top=105+52*j,Text=captions[j]};
 button.Click+=(s,e)=>tabs.Choose(ix);side.Controls.Add(button);tabs.buttons.Add(button);}
 tabs.Choose(selected);
 var cancel=new Pill{Text="取消",DialogResult=DialogResult.Cancel,Left=508,Top=569,Width=97,Height=39,BackColor=C("E6EFE9"),ForeColor=C("285744")};
 var ok=new Pill{Text="保存设置",DialogResult=DialogResult.OK,Left=617,Top=569,Width=109,Height=39,BackColor=C("23694F"),ForeColor=Color.White};w.Controls.AddRange(new Control[]{cancel,ok});w.CancelButton=cancel;w.AcceptButton=ok;
 float factor=Math.Min(dpi,Math.Min((Screen.FromControl(this).WorkingArea.Height-80)/640f,(Screen.FromControl(this).WorkingArea.Width-40)/750f));
 w.Scale(new SizeF(factor,factor));w.ClientSize=new Size((int)(750*factor),(int)(640*factor));w.Font=new Font("Microsoft YaHei UI",14.5f*factor,GraphicsUnit.Pixel);
 title.Font=new Font("Microsoft YaHei UI",21*factor,FontStyle.Bold,GraphicsUnit.Pixel);
 tabs.ResumeLayout(false);w.ResumeLayout(true);
 using(var corner=Round(0,0,tabs.Width,tabs.Height,18*factor))tabs.Region=new Region(corner);
 if(testing){w.Show();Application.DoEvents();for(int q=0;q<6;q++){tabs.Choose(q);Application.DoEvents();}tabs.Choose(0);w.Refresh();
 var tracks=a.Controls.OfType<Track>().ToList();tracks[0].Value=85;if(data.Zoom!=85)throw new Exception("preview");
 tracks[1].Value=420;tracks[2].Value=680;
 if(!data.FixedHeight||Math.Abs(Actual().Height-680*scale)>2||Math.Abs(Actual().Width-420*scale)>2)throw new Exception("settings resize");w.Refresh();
 using(var bmp=new Bitmap(w.Width,w.Height)){w.DrawToBitmap(bmp,new Rectangle(Point.Empty,w.Size));bmp.Save("settings.png",System.Drawing.Imaging.ImageFormat.Png);}w.Hide();}
 else accepted=Ask(w)==DialogResult.OK;
 }
 settingsBase=null;
 if(!accepted){data=old;scroll=oldScroll;}
 else{
 if(start!=auto)try{Auto(auto);}catch{Notice("无法修改开机启动。");}
 Save();Schedule();
 }
 Apply();if(accepted&&data.Feeds.Any(x=>x.Enabled&&!old.Feeds.Any(y=>y.Enabled&&x.Url==y.Url&&x.Id==y.Id))){if(busy)pendingSync=true;else Sync();}
 }
 bool FeedEditor(Feed x){
 using(var w=Panel("订阅 · 名称和链接或 ICS 路径",214)){
 var name=new TextBox{Left=14,Top=20,Width=360,Text=x.Name};var url=new TextBox{Left=14,Top=65,Width=360,Text=x.Url};
 var color=Btn(w,"颜色",14,DialogResult.None);color.BackColor=Color.FromArgb(x.Tint);color.Click+=(s,e)=>color.BackColor=Color.FromArgb(PickColor(color.BackColor.ToArgb()));
 w.Controls.AddRange(new Control[]{name,url,new SmoothLabel{Text="支持 HTTPS、webcal 和本地 .ics",Left=14,Top=112,Width=360}});
 Btn(w,"确定",274,DialogResult.OK);if(Ask(w)!=DialogResult.OK)return false;
 string link=Regex.Replace(url.Text.Trim(),"^webcal:","https:",RegexOptions.IgnoreCase);Uri u;
 if(!Local(link)&&(!Uri.TryCreate(link,UriKind.Absolute,out u)||u.Scheme!="https")){MessageBox.Show("请填写有效的 HTTPS 链接或本地 ICS 文件。");return false;}
 if(link!=x.Url){data.Items.RemoveAll(i=>i.Source==x.Id);x.Status="";}
 x.Url=link;x.Name=name.Text.Trim();x.Tint=color.BackColor.ToArgb();return true;}}

 static void IcsTests(){
    int skip;
    Func<string,string> ev=s=>"BEGIN:VEVENT\r\n"+s+"\r\nEND:VEVENT\r\n";
    Func<string,string> cal=s=>"BEGIN:VCALENDAR\r\n"+s+"END:VCALENDAR";
    var rules=new[]{
       "FREQ=DAILY;BYDAY=MO,TU,WE,TH,FR","FREQ=MONTHLY;BYDAY=2MO",
       "FREQ=MONTHLY;BYMONTHDAY=1","FREQ=YEARLY;BYMONTH=3",
       "FREQ=WEEKLY;BYDAY=2MO","FREQ=WEEKLY;BYDAY=","FREQ=DAILY;COUNT=0","FREQ=DAILY;COUNT=-1"
    };
    var invalidSeries=String.Concat(rules.Select(r=>ev("DTSTART:20260601T090000\nRRULE:"+r)));
    var plain=ev("DTSTART:20260601T090000\nSUMMARY:keep");
    var kept=Parse(cal(invalidSeries+plain),out skip);
    int textSkipped;
    var escaped=Parse(cal(ev("DTSTART:20260601T090000\nSUMMARY:"+@"A\NB\nC\,D\;E\\nF\\G")),out textSkipped);
    if(kept.Count!=1||kept[0].Title!="keep"||skip!=rules.Length||textSkipped!=0||escaped.Single().Title!="A\nB\nC,D;E\\nF\\G")
       throw new Exception("unexpected recurrence or title: kept="+kept.Count+", skipped="+skip+", title="+escaped.Single().Title);
    var lower="begin:vcalendar\r\nbegin:vevent\r\ndtstart;tzid=Asia/Tokyo:20260601T090000\r\nsummary:Test BEGIN:VEVENT / END:VEVENT\r\nend:vevent\r\nend:vcalendar";
    var instant=Parse(lower,out skip).Single();
    if(instant.Title!="Test BEGIN:VEVENT / END:VEVENT"||instant.At.ToUniversalTime()!=new DateTime(2026,6,1)||
       instant.End-instant.At!=TimeSpan.FromMilliseconds(1))throw new Exception("boundary");
    var fullDay=Parse(cal(ev("DTSTART;VALUE=DATE:20260610")),out skip).Single();
    if(fullDay.End-fullDay.At!=TimeSpan.FromDays(1)||Parse(cal(""),out skip).Count!=0)throw new Exception("date");
    foreach(var incomplete in new[]{"BEGIN:VEVENT\nDTSTART:20260601T090000\n","END:VEVENT\n"}){
       try{Parse(cal(incomplete),out skip);throw new Exception("accepted truncated calendar");}catch(FormatException){}
    }
    var dupe=ev("DTSTART:20260601T090000\nrrule:freq=daily;count=1;COUNT=5");
    var two=ev("DTSTART:20260601T090000\nRRULE:FREQ=DAILY\nRRULE:FREQ=WEEKLY");
    if(Parse(cal(plain+dupe+two),out skip).Count!=1||skip!=2)throw new Exception("duplicate rule");
    if(Parse(cal(ev("dtstart:20260601T090000\nrrule:freq=daily;count=2;")),out skip).Count!=2)throw new Exception("lowercase");
    var series=ev("UID:w\nDTSTART;TZID=America/New_York:20260601T230000  \nRRULE:FREQ=WEEKLY;BYDAY=MO,WE,FR;UNTIL=20260605;\nSUMMARY:weekly");
    var moved=ev("UID:w\nRECURRENCE-ID;TZID=America/New_York:20260603T230000\nDTSTART;TZID=America/New_York:20260604T230000\nSUMMARY:rescheduled");
    var tokyo=ev("BEGIN:VALARM\nSUMMARY:alarm\nEND:VALARM\nDTSTART;TZID=Asia/Tokyo:20260601T090000  \nDURATION:P1W\nSUMMARY:Tokyo");
    var bad=ev("DTSTART;TZID=Unknown/Mars:20260101T090000");
    var list=Parse(cal(series+moved+tokyo+bad+ev("DTSTART:broken")+ev("DTSTART;VALUE=DATE:20260608  ")),out skip);
    if(skip!=2||list.Count!=5||list.Count(x=>x.All)!=1)throw new Exception("isolation "+skip+"/"+list.Count);
    var j=list.Single(x=>x.Title=="Tokyo");
    if(j.At.ToUniversalTime()!=new DateTime(2026,6,1)||j.End-j.At!=TimeSpan.FromDays(7))throw new Exception("zone/duration");
    if(!list.Where(x=>x.Title=="weekly"||x.Title=="rescheduled").Select(x=>x.At.ToUniversalTime().ToString("dd-HH")).OrderBy(x=>x).SequenceEqual(new[]{"02-03","05-03","06-03"}))throw new Exception("override");
    if(Parse(cal(series+moved.Replace("20260604T230000","broken")),out skip).Count!=3||skip!=1)throw new Exception("invalid override");
    var dst=Parse(cal(ev("DTSTART;TZID=America/New_York:20260302T090000\nRRULE:FREQ=WEEKLY;COUNT=2\nDURATION:PT30M")),out skip);
    if(dst.Count!=2||dst[0].At.ToUniversalTime().Hour!=14||dst[1].At.ToUniversalTime().Hour!=13)throw new Exception("DST");
    var cancelled=ev("UID:w\nSTATUS:CANCELLED\nRECURRENCE-ID;TZID=America/New_York:20260605T230000");
    if(Parse(cal(cancelled+series),out skip).Count!=2)throw new Exception("cancelled");
    bool invalid=false;try{Parse(cal(bad),out skip);}catch(FormatException){invalid=true;}
    if(!invalid)throw new Exception("cache");
    if(Minutes(new Entry{At=j.At,End=j.At.AddSeconds(2)})!=1||Minutes(new Entry{At=j.At,End=j.At.AddDays(9)})!=10080)throw new Exception("duration");
 }
 static void Test(){
 testDate=new DateTime(2026,12,16);
 IcsTests();
 dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());Directory.CreateDirectory(dir);path=Path.Combine(dir,"test.xml");
 using(var l=new Leaf(true)){
 System.Threading.SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
 var midnight=new DateTime(2027,1,1);
 var reminder=new Entry{Source="A",Title="Test",At=midnight.AddMinutes(10),End=midnight.AddHours(1)};
 if(!l.MarkReminder(reminder)||l.MarkReminder(reminder))throw new Exception("duplicate reminder");
 reminder.Source="B";if(!l.MarkReminder(reminder))throw new Exception("source reminder");
 if(l.TopBtn(l.W-154,33)!=0||l.TopBtn(l.W-130,33)!=-1)throw new Exception("button bounds");
 if(ShiftTime(midnight.AddMinutes(-5),5)!=midnight||ShiftTime(midnight,-5)!=midnight.AddMinutes(-5)||ShiftTime(midnight.AddHours(10),-5).Hour!=9)throw new Exception("time carry");
 if(ShiftTime(DateTime.MinValue,-5)!=DateTime.MinValue||ShiftTime(DateTime.MaxValue,5)!=DateTime.MaxValue)throw new Exception("time boundary");
 l.dialog=true;l.day=l.today=DateTime.Today.AddDays(-1);l.next=DateTime.MaxValue;l.Tick();if(l.day!=DateTime.Today||l.today!=l.day)throw new Exception("modal midnight");l.Edit(null);l.Sync();if(l.busy||l.data.Items.Count!=0)throw new Exception("dialog");l.dialog=false;
 l.data.Zoom=80;l.day=l.today=new DateTime(2026,12,16);var date=l.day;
 var f=new Feed{Name="学习",Url=Path.Combine(dir,"one.ics")};l.data.Feeds.Add(f);
 File.WriteAllText(f.Url,"BEGIN:VCALENDAR\nBEGIN:VEVENT\nSUMMARY:项目讨论 · Design Review\nDTSTART:20261216T090000\nRRULE:FREQ=WEEKLY;COUNT=3\nEND:VEVENT\nEND:VCALENDAR");
 int skipped;var items=LoadFeed(f.Url,out skipped);if(items.Count!=3)throw new Exception("ics");
 foreach(var i in items)i.Source=f.Id;l.data.Items.AddRange(items);l.data.Items.Add(items.First());
 l.data.Items.Add(new Entry{At=date.AddHours(14),End=date.AddHours(15),Title="摄影社活动 · Photo Walk"});
 if(l.Entries().Count()!=4||Off(new DateTime(2026,2,14))!="班"||Off(new DateTime(2027,2,5))!="休"||Off(new DateTime(2027,1,31))!="班"||Lunar(new DateTime(2026,2,17))!="正月")throw new Exception("dates");
 l.Show();Application.DoEvents();
 File.WriteAllText(f.Url,File.ReadAllText(f.Url).Replace("Design Review","Updated"));
 l.dialog=true;l.settingsBase=l.data;l.data=l.data.Copy();l.data.Zoom=125;l.Sync(true);
 var deadline=DateTime.UtcNow.AddSeconds(8);
 while(l.busy&&DateTime.UtcNow<deadline){Application.DoEvents();System.Threading.Thread.Sleep(5);}
 l.dialog=false;
 if(l.data.Items.Count(x=>x.Title.Contains("Updated"))!=3)throw new Exception("preview sync");
 l.data=l.settingsBase;l.settingsBase=null;
 if(l.busy||!File.Exists(path)||Read(path).Zoom!=80||Read(path).Items.Count(x=>x.Title.Contains("Updated"))!=3)
    throw new Exception("sync during editor");
 l.capture="preview.png";l.Apply();
 if(l.dirty||l.Width<200)throw new Exception("drawing "+l.Width);
 l.menu.Show(new Point(60,70));Application.DoEvents();l.menu.Items[0].Select();l.menu.Refresh();
 using(var snapshot=new Bitmap(l.menu.Width,l.menu.Height)){l.menu.DrawToBitmap(snapshot,l.menu.ClientRectangle);snapshot.Save("menu.png",System.Drawing.Imaging.ImageFormat.Png);}
 if(Math.Abs(l.menu.Width-180*l.dpi)>1||l.menu.Items[l.menu.Items.Count-1].Bounds.Bottom>l.menu.Height)throw new Exception("menu "+l.menu.Size+" "+l.menu.Items[l.menu.Items.Count-1].Bounds);l.menu.Close();l.SelectDay(date.AddDays(1));if(l.day!=date.AddDays(1))throw new Exception("date");l.SelectDay(date);l.Settings(0);if(l.data.Zoom!=80)throw new Exception("cancel");
 l.data.X=20;l.data.Y=20;l.Draw();
 l.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,l.Width-14,l.Height-14,0));
 var mouse=l.anchor;l.MoveDesk(new Point(mouse.X+60,mouse.Y-125));l.OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,0,0,0));
 if(Read(path).W<=376||l.data.MaxH>=615)throw new Exception("resize");
 var bounds=l.Actual();
 if(bounds.Width<=452||bounds.Height>=742||bounds!=l.Bounds)throw new Exception("native resize "+l.Bounds+" "+bounds+" data="+l.W+"x"+l.H);
 l.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,6,l.Height/2,0));mouse=l.anchor;l.MoveDesk(new Point(mouse.X+40,mouse.Y));l.Finish();
 if(l.Actual().Width>=bounds.Width||Math.Abs(l.Actual().Right-bounds.Right)>2)throw new Exception("left grip "+l.Bounds+" "+bounds);
 bounds=l.Actual();
 l.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,l.Width/2,l.Height-5,0));mouse=l.anchor;l.MoveDesk(new Point(mouse.X,mouse.Y+168));l.Finish();
 if(l.Actual().Height<bounds.Height+155||l.Actual().Width!=bounds.Width||!Read(path).FixedHeight)throw new Exception("grow "+l.Actual()+" "+bounds);
 foreach(int grip in new[]{1,2,4,8,5,6,9,10}){
 l.data.X=110;l.data.Y=100;l.data.W=350;l.data.MaxH=430;l.Draw();var r=l.Actual();
 int xx=(grip&1)!=0?9:(grip&2)!=0?r.Width-9:r.Width/2;
 int yy=(grip&4)!=0?9:(grip&8)!=0?r.Height-9:r.Height/2;
 l.OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,xx,yy,0));if(l.edge!=grip)throw new Exception("edge "+grip);
 mouse=l.anchor;l.MoveDesk(new Point(mouse.X+((grip&1)!=0?-25:25),mouse.Y+((grip&4)!=0?-20:20)));l.Finish();
 var actual=l.Actual();
 if(Math.Abs(actual.Width-r.Width-((grip&3)!=0?25:0))>2||Math.Abs(actual.Height-r.Height-((grip&12)!=0?20:0))>2)throw new Exception("failed "+grip+" "+actual+" "+r);
 }
 l.data.Locked=true;if(l.Edge(1,1)!=0)throw new Exception("lock");l.data.Locked=false;
 l.data.View=1;l.data.Theme=2;l.data.Privacy=true;l.data.Layer=2;l.data.Through=l.data.Locked=true;l.Apply();
 if((GetWindowLong(l.Handle,-20)&32)==0)throw new Exception("pass");
 ShowWindow(l.Handle,6);Application.DoEvents();
 if(!IsIconic(l.Handle))throw new Exception("minimize");
 l.RestoreDesktop();Application.DoEvents();
 if(IsIconic(l.Handle)||!l.Visible)throw new Exception("desktop restore");
 l.SetHidden(true);l.RestoreDesktop();l.Tick();if(l.Visible)throw new Exception("hide");l.SetHidden(false);if(!l.Visible)throw new Exception("show");
 l.Hide();l.Recover();l.Tick();if(!l.Visible||l.data.Locked)throw new Exception("restore");
 l.data.X=50000;l.data.Y=50000;l.Draw();if(!Screen.PrimaryScreen.WorkingArea.IntersectsWith(l.Bounds))throw new Exception("screen");
 l.data.Layer=0;l.Layer();
 l.data.Compact=true;l.data.View=0;l.data.Text=135;l.data.W=280;l.data.Zoom=100;l.data.Gap=0;l.data.Theme=1;l.data.Head=1;l.data.Glass=true;l.Apply();
 l.data.Alert=10;l.data.Minutes=0;l.Schedule();if(l.next!=DateTime.MaxValue)throw new Exception("schedule");
 var oldFile=Path.Combine(dir,"legacy.xml");File.WriteAllText(oldFile,"<Data><X>42</X><Url>https://example.invalid/test.ics</Url><Items><Entry><Title>test</Title><Remote>true</Remote></Entry></Items></Data>");
 var migrated=Read(oldFile);if(migrated.Feeds.Count!=1||migrated.Feeds[0].Id!=migrated.Items[0].Source)throw new Exception("migration");
 l.Close();
 }}
 [STAThread]static void Main(string[] args){
 SetProcessDPIAware();Application.EnableVisualStyles();Directory.SetCurrentDirectory(Application.StartupPath);
 ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
 if(args.Length>0&&args[0]=="--test"){try{Test();File.WriteAllText("report.txt","OK");}catch(Exception ex){File.WriteAllText("report.txt",ex.ToString());Environment.ExitCode=1;}return;}
 bool first;using(var m=new System.Threading.Mutex(true,"DayleafDesktopLocal",out first))
 using(signal=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,"DayleafDesktopShow2")){
 if(first)Application.Run(new Leaf(false));else if(!signal.Set())MessageBox.Show("请从托盘找回叶历。");}
 }
}