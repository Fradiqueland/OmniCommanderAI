using System;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Collections.Generic;

using Omni;
using System.Reflection;

partial class Voz : Form {
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mod,uint key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 delegate bool Visit(IntPtr h,IntPtr data);
 [DllImport("user32.dll")] static extern bool EnumWindows(Visit visit,IntPtr data);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint command);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder text,int n);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder text,int n);
 [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int cmd);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int bytes);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out BoundsRect rect);
 [StructLayout(LayoutKind.Sequential)] struct BoundsRect{public int left,top,right,bottom;}
 static readonly Dictionary<string,string> Browsers=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
  {"brave","Brave"},{"chrome","Google Chrome"},{"msedge","Microsoft Edge"},{"firefox","Firefox"},
  {"opera","Opera"},{"vivaldi","Vivaldi"},{"librewolf","LibreWolf"},{"waterfox","Waterfox"}
 };
 static bool OnDesktop(IntPtr h){
  int hidden;BoundsRect b;
  return IsWindowVisible(h)&&DwmGetWindowAttribute(h,14,out hidden,4)==0&&hidden==0&&GetWindowRect(h,out b)&&b.right>b.left&&b.bottom>b.top;
 }
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
 static bool IsBrave(Target t){return t!=null&&String.Equals(t.name,"brave",StringComparison.OrdinalIgnoreCase);}
 static bool CanDictate(Target t){return IsBrave(t)?t.Exists():ValidTarget(t);}
 static bool ReadyBrave(Target t){
  return IsBrave(t)&&t.Valid()&&IsZoomed(t.window)&&GetForegroundWindow()==t.window&&FrontBrowser(t);
 }
 async Task<bool> PrepareBrave(Target t){
  if(!IsBrave(t)||!t.Exists()||closing||aborted)return false;
  IntPtr window=t.window;
  if(IsIconic(window)){
   ShowWindowAsync(window,9);
   for(int i=0;i<20&&IsIconic(window);i++){
    await Task.Delay(50);
    if(closing||aborted||!t.Exists())return false;
   }
  }
  if(!t.Exists()||IsIconic(window))return false;
  if(!IsZoomed(window))ShowWindowAsync(window,3);
  if(GetForegroundWindow()!=window)SetForegroundWindow(window);
  for(int i=0;i<25;i++){
   await Task.Delay(65);
   if(closing||aborted||!t.Exists())return false;
   if(ReadyBrave(t)){
    await Task.Delay(220);
    return !closing&&!aborted&&ReadyBrave(t);
   }
   if(i==3&&IsZoomed(window)&&GetForegroundWindow()!=window)SetForegroundWindow(window);
  }
  return false;
 }
 class Target {
  public bool local;public string name,title;public int id;public IntPtr window;
  public bool Browser{get{return Browsers.ContainsKey(name);}}
  public override string ToString(){if(local)return "Assistente   ·   Ficheiros e processos";return (Browser?Browsers[name]:name)+(IsIconic(window)?" (minimizada)":"")+"   ·   "+title;}
  public bool Exists(){
   if(local)return true;
   int owner;
   try{using(var p=Process.GetProcessById(id)){
    return GetWindowThreadProcessId(window,out owner)!=0 && owner==id && p.ProcessName==name && OnDesktop(window) && (Browser||p.MainWindowHandle==window);
   }}catch{return false;}
  }
  public bool Valid(){return Exists()&&!IsIconic(window);}
 }
 static List<Target> BrowserWindows(){
  var result=new List<Target>();
  EnumWindows((h,unused)=>{
   try{
    if(!IsWindowVisible(h)||GetWindow(h,4)!=IntPtr.Zero||!OnDesktop(h))return true;
    int id;GetWindowThreadProcessId(h,out id);
    using(var p=Process.GetProcessById(id)){
     var name=p.ProcessName;if(!Browsers.ContainsKey(name))return true;
     var b=new StringBuilder(512);GetClassName(h,b,b.Capacity);
     string cls=b.ToString();
     if(!cls.StartsWith("Chrome_WidgetWin_")&&cls!="MozillaWindowClass")return true;
     b.Clear();GetWindowText(h,b,b.Capacity);string title=b.ToString().Trim();
     if(title.Length!=0)result.Add(new Target{name=name,id=id,window=h,title=title});
    }
   }catch{}
   return true;
  },IntPtr.Zero);
  return result;
 }
 // Freefall binds by executable, in the Windows stacking order. Never silently switch to another instance.
 static bool FrontBrowser(Target t){
  bool found=false;
  EnumWindows((h,unused)=>{
   try{
    if(!IsWindowVisible(h)||IsIconic(h)||!OnDesktop(h))return true;
    int pid;GetWindowThreadProcessId(h,out pid);
    using(var process=Process.GetProcessById(pid)){
     if(!String.Equals(t.name,process.ProcessName,StringComparison.OrdinalIgnoreCase))return true;
     found=pid==t.id&&h==t.window;return false;
    }
   }catch{return true;}
  },IntPtr.Zero);return found;
 }
 ComboBox apps;TextBox request,log;Button mic,execute,refresh,cancel;
 CheckBox auto,continuous,signal; bool transcribing; volatile bool aborted;
 Audio audio;Timer timer=new Timer{Interval=75};bool busy,hotkey;
 Stopwatch elapsed=new Stopwatch(); ComboBox pause; CheckBox floating;
 Form mini; Button speak; volatile bool closing;
 void StopOnLeave(){
  if(closing||IsDisposed)return;
  if(InvokeRequired){try{BeginInvoke((Action)StopOnLeave);}catch(InvalidOperationException){}return;}
  Emergency();
 }
 void OnSwitch(object sender,Microsoft.Win32.SessionSwitchEventArgs e){
  if(e.Reason==Microsoft.Win32.SessionSwitchReason.SessionLock||e.Reason==Microsoft.Win32.SessionSwitchReason.ConsoleDisconnect||e.Reason==Microsoft.Win32.SessionSwitchReason.RemoteDisconnect)StopOnLeave();
 }
 void OnPower(object sender,Microsoft.Win32.PowerModeChangedEventArgs e){
  if(e.Mode==Microsoft.Win32.PowerModes.Suspend)StopOnLeave();
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x312 && m.WParam.ToInt32()==1){
   if(busy){if(Conversation)CancelTask();}
   else {if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;Activate();ToggleMic();}
  }
  base.WndProc(ref m);
 }
 void ToggleMic(){
  ShowPage(0);
  if(Conversation&&audio!=null)CancelTask();else Record();
 }
 void ShowMini(){
  if(closing)return;
  if(!floating.Checked){if(mini!=null)mini.Hide();return;}
  if(mini==null||mini.IsDisposed){
   mini=new Form{Text="OmniCommander AI",ShowInTaskbar=false,TopMost=true,FormBorderStyle=FormBorderStyle.FixedToolWindow,StartPosition=FormStartPosition.Manual,ClientSize=new Size(176,51),KeyPreview=true};
   var bounds=Screen.FromControl(this).WorkingArea;
   mini.Location=new Point(bounds.Right-mini.Width-24,bounds.Bottom-mini.Height-36);
   speak=new Button{Text="Falar",Dock=DockStyle.Fill,Font=new Font("Segoe UI",11,FontStyle.Bold),BackColor=teal,ForeColor=Color.White,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
   speak.Click+=(s,e)=>{
    if(audio!=null||transcribing){CancelTask();return;}
    if(busy)return;
    ShowPage(0);
    if(!CanDictate(apps.SelectedItem as Target)){WindowState=FormWindowState.Normal;Activate();log.Text="Escolhe uma aplicação visível antes de falar.";return;}
    Record();
   };
   mini.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)CancelTask();};
   mini.FormClosing+=(s,e)=>{if(!closing&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;if(audio!=null||transcribing)CancelTask();floating.Checked=false;}};
   mini.Controls.Add(speak);
  }
  mini.Show();State();
 }
 bool Conversation { get {return auto.Checked&&continuous.Checked;} }
 long voiceStart=-1;
 string lastResult="";
 Target listeningTarget;
 // Short rising notes for readiness, slower descending notes for a spoken stop.
 static byte[] ToneWave(bool ended){
  const int rate=16000;
  int first=ended?1760:1040,total=ended?4480:2400;
  using(var ms=new MemoryStream())using(var w=new BinaryWriter(ms)){
   w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+total*2);w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
   w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(rate);w.Write(rate*2);w.Write((short)2);w.Write((short)16);
   w.Write(Encoding.ASCII.GetBytes("data"));w.Write(total*2);
   for(int i=0;i<total;i++){
    int t=i<first?i:i-first,n=i<first?first:total-first;
    double fade=Math.Min(1.0,Math.Min(t/112.0,(n-1-t)/320.0));
    double hz=ended?(i<first?784.0:523.25):(i<first?784.0:1046.5);
    w.Write((short)(8500*fade*Math.Sin(2*Math.PI*hz*t/rate)));
   }
   return ms.ToArray();
  }
 }
 [DllImport("winmm.dll",EntryPoint="PlaySoundW",ExactSpelling=true)]
 static extern bool PlaySound(IntPtr sound,IntPtr module,uint flags);
 GCHandle[] waves=new GCHandle[2];
 bool PlayTone(bool ended){
  const uint Async=1,NoDefault=2,Memory=4;
  // PlaySound uses the buffer after returning. Keep it pinned until playback stops.
  int index=ended?1:0;
  if(!waves[index].IsAllocated)waves[index]=GCHandle.Alloc(ToneWave(ended),GCHandleType.Pinned);
  return PlaySound(waves[index].AddrOfPinnedObject(),IntPtr.Zero,Async|NoDefault|Memory);
 }
 void DisposeTone(){
  if(!waves[0].IsAllocated&&!waves[1].IsAllocated)return;
  PlaySound(IntPtr.Zero,IntPtr.Zero,0);
  for(int i=0;i<waves.Length;i++)if(waves[i].IsAllocated)waves[i].Free();
 }
 Func<bool> playReady,playEnded;
 bool awaitingAudio,resuming;
 void BeginListening(string previous,bool resume=false){
  if(!Omni.Runtime.HasVoice){log.Text="Módulo de voz em falta. Consulta Ligações para o instalar.";return;}
  var chosen=apps.SelectedItem as Target;
  if(auto.Checked&&!CanDictate(chosen)){log.Text="Escolhe uma aplicação visível antes de ditar. Atualiza a lista se necessário.";return;}
  if(auto.Checked&&!ConfirmVision(chosen,Mode))return;
  bool chat=Conversation;
  try{
   audio=new Audio(new int[]{800,1300,2000,3000}[pause.SelectedIndex]);
   audio.OpenDevice();
   listeningTarget=chosen;
   awaitingAudio=true;resuming=resume;
   lastResult=previous;voiceStart=-1;aborted=false;elapsed.Restart();
   mic.BackColor=Color.Firebrick;mic.ForeColor=Color.White;
   mic.Text=chat?"A ligar · Parar":"Terminar   0 / 30 s";
   log.Text=chat?Waiting():"Fala em português. O ditado termina quando fizeres uma pausa.";
   State();timer.Start();
  }catch(Exception e){
   timer.Stop();if(audio!=null){audio.Dispose();audio=null;}
   log.Text=e.Message;State();
  }
 }
 string Waiting(){
  if(audio.Millis==0)return "A ligar o microfone… Espera por «A ouvir».";
  return "A ouvir sem limite de silêncio. Diz «terminar conversa» para parar."+
    (lastResult.Length==0?"":Environment.NewLine+lastResult);
 }
 void CheckSpeech(){
  if(audio==null||busy)return;
  try{
   bool chat=Conversation;
   if(chat&&(listeningTarget!=apps.SelectedItem||!listeningTarget.Exists())){
    CancelTask();log.Text="A janela escolhida deixou de estar disponível. Conversa terminada.";return;
   }
   audio.Poll();
   if(awaitingAudio&&audio.Millis>0){
    awaitingAudio=false;
    if(chat){
     mic.Text="A ouvir · Parar";State();
     if(resuming&&signal.Checked&&!closing&&!aborted&&!audio.Speaking){
      try{
       if(!playReady())lastResult="Sinal sonoro indisponível. "+lastResult;
      }catch(Exception){lastResult="Sinal sonoro indisponível. "+lastResult;}
     }
    }
   }
   long ms=Math.Max(audio.Millis,elapsed.ElapsedMilliseconds);
   if(!audio.Speaking){
    if(!chat&&ms>=10000){
     CancelTask();log.Text="Sem fala durante 10 segundos. Escuta desligada. Clica em Falar para recomeçar.";return;
    }
    string status=chat?Waiting():"À espera de fala… Esc cancela.";
    if(log.Text!=status)log.Text=status;
    return;
   }
   if(voiceStart<0)voiceStart=chat?ms:0;
   if(ms-voiceStart>=30000){Record(true);return;}
   if(audio.Ended){Record();return;}
   mic.Text=(chat?"Parar   ":"Terminar   ")+((ms-voiceStart)/1000)+" / 30 s";
   log.Text="A ouvir. O ditado termina após uma pausa de "+pause.Text+".";
  }catch(Exception e){CancelTask();log.Text=e.Message;}
 }
 internal static bool StopPhrase(string text){
  var s=System.Text.RegularExpressions.Regex.Replace(text.ToLowerInvariant(),@"[^\p{L}]+"," ").Trim();
  s=System.Text.RegularExpressions.Regex.Replace(s,@"^(?:por favor |freefall |free fall |omni |omni commander )+| por favor$","").Trim();
  return System.Text.RegularExpressions.Regex.IsMatch(s,
   @"^(?:(?:parar|pára|para|pare|cancelar|cancela|cancele|terminar|termina|termine|acabar|acaba|encerrar|encerra|desligar|desliga)(?: (?:a |o |de )?(?:conversa|conversação|escuta|ouvir|gravação|ditado|sessão|microfone))?|fim (?:da |de )?conversa|anular|stop)$");
 }
 void Reload(){
  var prev=apps.SelectedItem as Target;var items=BrowserWindows();
  int self=Process.GetCurrentProcess().Id;
  foreach(var p in Process.GetProcesses()){
   try{
    if(p.Id==self||p.MainWindowHandle==IntPtr.Zero||IsIconic(p.MainWindowHandle)||String.IsNullOrWhiteSpace(p.MainWindowTitle))continue;
    var name=p.ProcessName;if(Browsers.ContainsKey(name)||new[]{"windowsterminal","conhost","cmd","powershell","pwsh","freefallvoz"}.Contains(name.ToLowerInvariant()))continue;
    items.Add(new Target{id=p.Id,name=name,title=p.MainWindowTitle,window=p.MainWindowHandle});
   }catch{}finally{p.Dispose();}
  }
  apps.BeginUpdate();
  try{
   apps.Items.Clear();
   apps.Items.Add(new Target{local=true,name="Assistente"});
   foreach(var item in items.OrderBy(t=>t.name,StringComparer.CurrentCultureIgnoreCase).ThenBy(t=>IsIconic(t.window))){
    if(!item.Browser&&items.Count(t=>String.Equals(t.name,item.name,StringComparison.OrdinalIgnoreCase))!=1)continue;
    apps.Items.Add(item);
    if(prev!=null&&item.id==prev.id&&prev.window==item.window&&prev.name==item.name)apps.SelectedItem=item;
   }
     if(prev==null||prev.local)apps.SelectedIndex=0;
  }finally{apps.EndUpdate();}
  log.Text="Escolhe uma janela para a controlar ou pede uma tarefa na pasta de trabalho. Exemplo — «Procura os ficheiros com relatório no nome».";
  State();
 }
 void PickWindow(){
  var t=apps.SelectedItem as Target;
  if(t==null||!t.Browser||!t.Exists())return;
  if(IsBrave(t)){log.Text="Antes de cada comando de voz, a janela escolhida do Brave passa para a frente e fica maximizada. Minimiza as outras janelas que não queres partilhar.";return;}
  if(IsIconic(t.window))ShowWindowAsync(t.window,9);
  log.Text=Browsers[t.name]+" selecionado. O Freefall pode ver outras janelas do mesmo processo. Minimiza as que não queres partilhar.";
 }
 void State(){
  UpdateBar();
  bool free=!busy&&audio==null;
  continuous.Enabled=free&&auto.Checked;
  cancel.Text=Conversation&&(busy||audio!=null)?"Parar":"Cancelar";
  pause.Enabled=auto.Enabled=apps.Enabled=refresh.Enabled=request.Enabled=free;mic.Enabled=!busy;
  if(audio==null){mic.Text=hotkey?"Falar   Ctrl+Alt+F9":"Falar";mic.BackColor=teal;mic.ForeColor=ink;}
  execute.Enabled=free&&apps.SelectedItem!=null&&request.Text.Trim().Length>0;
  cancel.Enabled=audio!=null||busy;
  if(!closing&&mini!=null&&!mini.IsDisposed&&floating.Checked){
   if(busy&&!transcribing)mini.Hide();
   else if(!mini.Visible)mini.Show();
   speak.Text=audio!=null?(Conversation?(audio.Millis==0?"A ligar · Parar":"A ouvir · Parar"):"A ouvir · Cancelar"):transcribing?"A transcrever…":"Falar";
   speak.BackColor=audio!=null?Color.Firebrick:teal;
  }
 }
 void CancelTask(){
  if(audio!=null){timer.Stop();audio.Dispose();audio=null;log.Text=Conversation?"Conversa terminada. Microfone desligado.":"Gravação cancelada.";State();}
  else if(transcribing){aborted=true;Motor.Stop();log.Text="Ditado cancelado.";}
  else if(busy){aborted=true;StopPlan();Motor.Stop();log.Text="A interromper…";}
 }
 async void Record(bool limit=false){
  if(busy)return;
  try{
   if(audio==null){BeginListening("");return;}
   timer.Stop();var current=audio;audio=null;byte[] data;
   using(current)data=current.Finish();
   await Transcribe(data,limit);
  }catch(Exception e){if(!IsDisposed){log.Text=e.Message;State();}}
 }
 static bool ValidTarget(Target t){
  if(t!=null&&t.local)return true;
  if(t==null||!t.Valid())return false;
  if(t.Browser)return true;
  foreach(var p in Process.GetProcessesByName(t.name)){
   using(p){try{if(p.Id!=t.id&&p.MainWindowHandle!=IntPtr.Zero&&IsWindowVisible(p.MainWindowHandle)&&!IsIconic(p.MainWindowHandle))return false;}catch{return false;}}
  }
  return true;
 }
 internal enum DictationAction { Stop, Cancel, Review, ReviewMicrophone, Execute }
 internal static DictationAction AssessDictation(string result,bool automatic){
  if(StopPhrase(result))return DictationAction.Stop;
  if(result.Length>1500||!result.Any(char.IsLetterOrDigit)||result.StartsWith("[")||result.StartsWith("(")||result.StartsWith("<")||
    new[]{"cancelar","cancela","parar","para","anular"}.Contains(result.TrimEnd('.','!','?',',').ToLowerInvariant()))
   return DictationAction.Cancel;
  if(!automatic)return DictationAction.Review;
  // A missed "des" in "desliga o microfone" reverses the meaning. Never infer
  // intent or send ambiguous microphone requests to the provider automatically.
  if(System.Text.RegularExpressions.Regex.IsMatch(result.ToLowerInvariant(),@"\bmicro[\s-]*(?:fone|phone)s?\b"))
   return DictationAction.ReviewMicrophone;
  return DictationAction.Execute;
 }
 async Task Transcribe(byte[] data,bool limit){
  var dest=apps.SelectedItem as Target;
  bool automatic=auto.Checked&&!limit;
  busy=true;transcribing=true;aborted=false;State();log.Text="A transcrever no computador… Esc cancela.";
  try{
   string result=await Task.Run(()=>Motor.Dictate(data));
   if(closing||IsDisposed||aborted)return;
   result=result.Trim();
   var action=AssessDictation(result,automatic);
   if(action==DictationAction.Stop){
    request.Clear();log.Text="Escuta terminada. Microfone desligado.";
    if(signal.Checked&&audio==null&&!timer.Enabled){
     bool played=false;
     try{played=playEnded();}catch(Exception){}
     if(!played)log.Text+=" Sinal sonoro indisponível.";
    }
    return;
   }
   if(action==DictationAction.Cancel){
      request.Clear();log.Text="Ditado cancelado ou sem comando reconhecido.";return;
   }
   request.Text=result;
   if(action==DictationAction.ReviewMicrophone){
    log.Text="A escuta parou. O ditado menciona o microfone. Confere o texto antes de clicares em Executar.";return;
   }
   if(action!=DictationAction.Execute){
    log.Text=limit?"A gravação atingiu 30 segundos. Revê o pedido antes de executar.":"Revê o texto e clica em Executar.";return;
   }
   if(dest!=apps.SelectedItem||!CanDictate(dest)){log.Text="A aplicação mudou. Execução cancelada.";return;}
  }catch(Exception e){if(!IsDisposed)log.Text=e.Message;return;}
  finally{transcribing=false;busy=false;if(!IsDisposed)State();}
  if(!closing&&!IsDisposed&&!aborted)await ExecuteTask(Conversation);
 }
 async void RunTask(){await ExecuteTask();}
 async Task ExecuteTask(bool listenAgain=false){
  bool completed=false,deliveredOnly=false;
  var target=apps.SelectedItem as Target;var task=request.Text.Trim();
  if(target==null||task.Length==0||busy||audio!=null)return;
  if(PlanMode){await RunPlan(target,task,listenAgain);return;}
  string mode=Mode;
  if(!ConfirmVision(target,mode))return;
  Track("Pedido visual · "+mode);
  bool focusBrave=IsBrave(target);
  ImportPlan plan=null;
  if(!(focusBrave?CanDictate(target):ValidTarget(target))){log.Text="A janela mudou. Restaura a janela e atualiza a lista.";return;}
  busy=true;aborted=false;State();
  try{
   if(flow.Checked&&mode=="background")plan=new ImportPlan(source,destination);
   if(focusBrave){
    log.Text="A maximizar o Brave…";
    if(!await PrepareBrave(target)){
     if(!closing&&!IsDisposed)log.Text=aborted?"Pedido cancelado.":"Não foi possível pôr a janela escolhida do Brave em primeiro plano. Pedido cancelado.";
     return;
    }
   }
   if(closing||aborted||IsDisposed)return;
   log.Text="A executar em "+target.name+". Prime Esc duas vezes para parar.";
   WindowState=FormWindowState.Minimized;
   if(!focusBrave)SetForegroundWindow(target.window);
   string r=await Task.Run(()=>Motor.Act(target.name,task,()=>!aborted&&!closing&&(focusBrave?ReadyBrave(target):ValidTarget(target)&&(!target.Browser||FrontBrowser(target))),out completed,out deliveredOnly,focusBrave,mode));
   // Give Brave time to process queued input before the launcher regains focus.
   if(focusBrave&&!aborted&&!closing)await Task.Delay(450);
   if(!IsDisposed)log.Text=aborted?"Interrompido. Verifica as ações já realizadas.":r;
   if(plan!=null&&completed&&!aborted&&!closing){WindowState=FormWindowState.Normal;Activate();await ReviewFiles(plan);}
  }catch(Exception e){if(!IsDisposed)log.Text=e.Message;}
  finally{
   busy=false;
   if(!closing&&!IsDisposed){
    WindowState=FormWindowState.Normal;Activate();
    Track(completed?"Pedido visual processado":"Pedido interrompido ou sem confirmação");
    if((completed||(deliveredOnly&&plan==null))&&listenAgain&&Conversation&&!aborted&&target==apps.SelectedItem&&CanDictate(target)){
     BeginListening(log.Text,true);
    }else State();
   }
  }
 }
}
