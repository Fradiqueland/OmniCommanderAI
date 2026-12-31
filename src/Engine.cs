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

class Audio : IDisposable {
 [StructLayout(LayoutKind.Sequential, Pack=2)] struct Format {
  public ushort tag, channels; public uint rate, bytes; public ushort align,bits,extra;
 }
 [StructLayout(LayoutKind.Sequential)] struct Header {
  public IntPtr data; public uint size,used; public IntPtr user; public uint flags,loops; public IntPtr next,reserved;
 }
 [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h,int device,ref Format f,IntPtr cb,IntPtr p,uint flags);
 [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h,IntPtr data,int n);
 [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h,IntPtr data,int n);
 [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h);
 [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h);
 [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h,IntPtr data,int n);
 [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);
 const int Chunk=3072;
 const int Blocks=24;
 long received,discarded;
 IntPtr h,buf,head;int n=Marshal.SizeOf(typeof(Header)),prepared,read,bytes,analysed;
 readonly byte[] pcm=new byte[40*32000];
 readonly int flagOffset=Marshal.OffsetOf(typeof(Header),"flags").ToInt32();
 Frase phrase;
 public bool Speaking{get{return phrase.Speaking;}}
 public bool Ended{get{return phrase.Ended;}}
 public long Millis{get{return received/32;}}
 static void Check(int code){if(code!=0) throw new Exception("Microfone indisponível. Verifica as permissões no Windows. Código "+code);}
 public Audio(int pause){phrase=new Frase(pause);}
 public void OpenDevice(){
  var f=new Format{tag=1,channels=1,rate=16000,bytes=32000,align=2,bits=16};
  try{
   Check(waveInOpen(out h,-1,ref f,IntPtr.Zero,IntPtr.Zero,0));
   buf=Marshal.AllocHGlobal(Chunk*Blocks);head=Marshal.AllocHGlobal(n*Blocks);
   for(int i=0;i<Blocks;i++){
    var header=IntPtr.Add(head,i*n);
    Marshal.StructureToPtr(new Header{data=IntPtr.Add(buf,Chunk*i),size=Chunk},header,false);
    Check(waveInPrepareHeader(h,header,n));prepared++;
    Check(waveInAddBuffer(h,header,n));
   }
   Check(waveInStart(h));
  }catch{Dispose();throw;}
 }
 // Keep enough history for Silero's onset padding, independently of idle time.
 void Append(IntPtr data,int size){
  if(size<0||size>Chunk||size>pcm.Length-bytes)throw new IOException("Bloco de áudio inválido.");
  Marshal.Copy(data,pcm,bytes,size);bytes+=size;received+=size;
  while(analysed+1024<=bytes){phrase.Feed(pcm,analysed);analysed+=1024;}
  if(!Speaking&&analysed>=64*1024){
   int drop=analysed-32*1024;
   Buffer.BlockCopy(pcm,drop,pcm,0,bytes-drop);
   bytes-=drop;analysed-=drop;discarded+=drop;
   Array.Clear(pcm,bytes,drop);
  }
 }
 public void Poll(bool recycle=true){
  // Requeue each completed WinMM buffer once, except while draining on stop.
  for(int i=0;i<prepared;i++){
   var header=IntPtr.Add(head,read*n);
   if((Marshal.ReadInt32(header,flagOffset)&1)==0)break;
   var chunk=(Header)Marshal.PtrToStructure(header,typeof(Header));
   Append(chunk.data,(int)chunk.used);
   read=(read+1)%prepared;
   if(recycle)Check(waveInAddBuffer(h,header,n));
  }
 }
 public byte[] Finish(){
  if(h!=IntPtr.Zero)Check(waveInReset(h));
  Poll(false);
  if(!Speaking)throw new Exception("Não detetei fala. Verifica o microfone e tenta novamente.");
  int start=checked((int)(phrase.StartByte-discarded));
  int count=checked((int)Math.Min(bytes,phrase.EndByte-discarded))-start;
  if(count<8000)throw new Exception("Não detetei uma frase completa.");
  using(var ms=new MemoryStream())using(var w=new BinaryWriter(ms)){
   w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+count);w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
   w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(16000);w.Write(32000);w.Write((short)2);w.Write((short)16);
   w.Write(Encoding.ASCII.GetBytes("data"));w.Write(count);w.Write(pcm,start,count);return ms.ToArray();
  }
 }
 public void Dispose(){
  if(h!=IntPtr.Zero){
   waveInReset(h);
   for(int i=0;i<prepared;i++)waveInUnprepareHeader(h,IntPtr.Add(head,i*n),n);
   waveInClose(h);h=IntPtr.Zero;
  }
  if(head!=IntPtr.Zero){Marshal.FreeHGlobal(head);head=IntPtr.Zero;}
  if(buf!=IntPtr.Zero){Marshal.FreeHGlobal(buf);buf=IntPtr.Zero;}
  if(phrase!=null)phrase.Dispose();
 }
}
// Silero analyses 32 ms frames. Keep one recurrent state per recording.
sealed class Frase : IDisposable {
 [StructLayout(LayoutKind.Sequential)] struct Options {public int threads;public byte gpu;public int device;}
 const CallingConvention C=CallingConvention.Cdecl;
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr LoadLibraryEx(string file,IntPtr reserved,int flags);
 [DllImport("whisper.dll",CallingConvention=C)] static extern IntPtr whisper_vad_init_from_file_with_params(string path,Options options);
 [DllImport("whisper.dll",CallingConvention=C)] static extern void whisper_vad_reset_state(IntPtr ctx);
 [DllImport("whisper.dll",CallingConvention=C)] [return:MarshalAs(UnmanagedType.I1)] static extern bool whisper_vad_detect_speech_no_reset(IntPtr ctx,float[] samples,int n);
 [DllImport("whisper.dll",CallingConvention=C)] static extern int whisper_vad_n_probs(IntPtr ctx);
 [DllImport("whisper.dll",CallingConvention=C)] static extern IntPtr whisper_vad_probs(IntPtr ctx);
 [DllImport("whisper.dll",CallingConvention=C)] static extern void whisper_vad_free(IntPtr ctx);
 [DllImport("ggml.dll",CallingConvention=C)] static extern void ggml_backend_load_all_from_path(string path);
 [DllImport("ggml.dll",CallingConvention=C)] static extern UIntPtr ggml_backend_dev_count();
 static IntPtr library;
 IntPtr context; readonly float[] samples=new float[512],prob=new float[1];
 readonly int gap; long frames,first,last;int votes;readonly bool[] recent=new bool[10];
 public bool Speaking {get{return first>0;}}
 public bool Ended {get{return Speaking && frames-last>=gap;}}
 public long StartByte {get{return Math.Max(0,first-22)*1024;}}
 public long EndByte {get{return (last+12)*1024;}}
 public Frase(int pause){
  gap=(pause+31)/32;
  if(library==IntPtr.Zero)library=LoadLibraryEx(Path.Combine(Motor.root,@"whisper\Release\whisper.dll"),IntPtr.Zero,0x1100);
  if(library==IntPtr.Zero)throw new Exception("Falta a biblioteca de voz do Whisper.");
  if(ggml_backend_dev_count().ToUInt64()==0)ggml_backend_load_all_from_path(Path.Combine(Motor.root,@"whisper\Release"));
  if(ggml_backend_dev_count().ToUInt64()==0)throw new Exception("O processador de áudio não está disponível.");
  context=whisper_vad_init_from_file_with_params(Path.Combine(Motor.root,"ggml-silero-v5.1.2.bin"),new Options{threads=1});
  if(context==IntPtr.Zero)throw new Exception("Falhou a inicialização do detetor de voz.");
  // The streaming API keeps the previous LSTM state. Clear it once per
  // recording, never between the 32 ms frames of the same utterance.
  try{whisper_vad_reset_state(context);}
  catch{Dispose();throw;}
 }
 public void Feed(byte[] pcm,int pos){
  for(int j=0;j<512;j++)samples[j]=BitConverter.ToInt16(pcm,pos+j*2)/32768f;
  if(!whisper_vad_detect_speech_no_reset(context,samples,512)||whisper_vad_n_probs(context)<1)throw new Exception("Falhou a deteção da fala. Ditado cancelado.");
  Marshal.Copy(whisper_vad_probs(context),prob,0,1);
  int i=(int)(frames++%recent.Length);if(recent[i])votes--;
  recent[i]=prob[0]>=0.55f;if(recent[i])votes++;
  if(!Speaking&&votes>=6)first=frames;
  if(Speaking&&(prob[0]>=0.30f||first==frames))last=frames;
 }
 public void Dispose(){if(context!=IntPtr.Zero){whisper_vad_free(context);context=IntPtr.Zero;}}
}
static class Motor {
 public static readonly string root=Omni.Runtime.Voice;
 static readonly string app=Omni.Runtime.FreefallDir;
 static readonly string client=Path.Combine(app,@"bin\freefall-windows.exe");
 static readonly string python=Path.Combine(app,@"brain\python\python.exe");
 internal static string Quote(string s){
  var q=new StringBuilder("\"");int n=0;
  foreach(char c in s){if(c=='\\'){n++;continue;}
   q.Append('\\',c=='"'?2*n+1:n);n=0;q.Append(c);}
  return q.Append('\\',2*n).Append('"').ToString();
 }
 static Process Start(string path,string args,string wd,string key,string address){
  var si=new ProcessStartInfo(path,args){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=wd,
    RedirectStandardInput=true,RedirectStandardError=true,RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
  if(key!=null){si.EnvironmentVariables["FREEFALL_OWNER_TOKEN"]=key;si.EnvironmentVariables["FREEFALL_OWNER_BRAIN"]=address;}
  return Process.Start(si);
 }
 static readonly object whisperStart = new object();
 static Process StartWhisper(string args){
  string program=Path.Combine(root,@"whisper\Release\whisper-cli.exe");
  // .NET Framework creates an auto-flushing StreamWriter before we can write
  // the WAV. A UTF-8 BOM in front of RIFF prevents Whisper from decoding it.
  lock(whisperStart){
   var input=Console.InputEncoding;
   if(input.GetPreamble().Length==0)return Start(program,args,root,null,null);
   Encoding binary;
   if(input.CodePage==65001)binary=new UTF8Encoding(false);
   else if(input.CodePage==1200)binary=new UnicodeEncoding(false,false);
   else throw new IOException("A codificação atual impede o envio de áudio ao Whisper.");
   // Keep the same code page and restore the managed encoding immediately.
   Console.InputEncoding=binary;
   try{return Start(program,args,root,null,null);}
   finally{Console.InputEncoding=input;}
  }
 }
 static string DictationArguments(){
  // whisper.cpp 1.9.2 treats "-" as CON on Windows, even for a redirected
  // process. A non-dash base keeps the stdout callback enabled for stdin.
  // No output format is requested, so no transcript file is written.
  int threads=Math.Max(1,Math.Min(4,Environment.ProcessorCount));
  return "-m ggml-base.bin -t "+threads+" -l pt -nt -np -of transcript -f -";
 }
 public static string Dictate(byte[] wav){
  using(var p=StartWhisper(DictationArguments())){
   dictation=p;
   try{
    var text=p.StandardOutput.ReadToEndAsync();p.BeginErrorReadLine();
    p.StandardInput.BaseStream.Write(wav,0,wav.Length);p.StandardInput.Close();
    if(!p.WaitForExit(60000)){p.Kill();throw new Exception("Tempo esgotado na transcrição.");}
    var r=text.Result.Trim().Replace("\r"," ").Replace("\n"," ");
    if(p.ExitCode!=0 || r.Length==0) throw new Exception("Não consegui transcrever. Tenta novamente.");
    return r;
   }finally{System.Threading.Interlocked.CompareExchange(ref dictation,null,p);}
  }
 }
 static volatile bool stopping;
 static Process brain,run,dictation;
 static string url,key;
 static void End(Process p){try{if(p!=null && !p.HasExited)p.Kill();}catch{}}
 public static void Stop(){stopping=true;End(run);End(brain);End(dictation);}
  static readonly object signalLock=new object();
 static string lastActivation,lastSingle,lastPage,lastDelivery;
 internal static void Observe(string line){
  const string prefix="FFV_ACTIVATED ";
  if(line!=null&&line.StartsWith("FFV_SINGLE ",StringComparison.Ordinal)){
   lock(signalLock)lastSingle=lastActivation=line.Substring("FFV_SINGLE ".Length);
  }
  if(line!=null&&line.StartsWith(prefix,StringComparison.Ordinal)){
   lock(signalLock)lastActivation=line.Substring(prefix.Length);
  }
  if(line!=null&&line.StartsWith("FFV_PAGE ",StringComparison.Ordinal)&&
     System.Text.RegularExpressions.Regex.IsMatch(line,@"\AFFV_PAGE s_[0-9a-f]{32} (wrong|unchanged|unknown)\z")){
   lock(signalLock)lastPage=line;
  }
  if(line!=null&&line.StartsWith("FFV_DELIVERY_ONLY ",StringComparison.Ordinal)&&
     System.Text.RegularExpressions.Regex.IsMatch(line,@"\AFFV_DELIVERY_ONLY s_[0-9a-f]{32} c_[0-9]{12}\z")){
   lock(signalLock)lastDelivery=line;
  }
 }
 // A command acknowledged by the client can still end as "unverified".
 // Only resume dictation for the same session and the exact command ID.
 internal static bool DeliveredOnly(string output,string error,int exit){
  if(exit!=1||error.Trim()!="error: task stopped"||output.Contains("ok=false")||
     output.Contains("Esc pressed twice")||output.Contains("confirm false")||UnverifiedTyping(output))return false;
  var sessions=System.Text.RegularExpressions.Regex.Matches(output,@"(?m)^session (s_[0-9a-f]{32}) with freefall/0\.6\.0\r?$");
  if(sessions.Count!=1)return false;
  var id=sessions[0].Groups[1].Value;
  var prefix="FFV_DELIVERY_ONLY "+id+" ";
  lock(signalLock){
   if(id!=lastSingle||lastDelivery==null||!lastDelivery.StartsWith(prefix,StringComparison.Ordinal))return false;
   var command=lastDelivery.Substring(prefix.Length);
   return System.Text.RegularExpressions.Regex.IsMatch(output,@"(?m)^"+command+@" ok=true[ \t]*\r?$");
  }
 }
 internal static string PageWarning(string output){
  var session=System.Text.RegularExpressions.Regex.Match(output,@"(?m)^session (s_[0-9a-f]{32}) with freefall/");
  if(!session.Success)return null;
  var prefix="FFV_PAGE "+session.Groups[1].Value+" ";
  lock(signalLock){
   if(lastPage==null||!lastPage.StartsWith(prefix,StringComparison.Ordinal))return null;
   if(lastPage==prefix+"wrong")return "O endereço visível é diferente do que pediste. Confirma a página antes de continuar.";
   if(lastPage==prefix+"unchanged")return "A página parece não ter mudado. Verifica o endereço antes de repetir.";
   return "Não consegui confirmar a página. Verifica o endereço no navegador.";
  }
 }
 internal static bool ClickRequest(string text){
  return System.Text.RegularExpressions.Regex.IsMatch(text,
   @"^\s*(?:por favor[,\s]+)?(?:cli(?:ca|car|que)|carreg(?:a|ar|ue)|pr(?:eme|emir|ima)|pression(?:a|ar|e)|(?:dá|dar|faz|fazer)\s+(?:um\s+)?(?:duplo\s+)?clique)\b",
   System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant);
 }
 // Since 0.4.0 Freefall can acknowledge delivery without seeing the typed text.
 // A model reply containing those words is not a client result.
 internal static bool UnverifiedTyping(string output){
  return System.Text.RegularExpressions.Regex.IsMatch(output,
   @"(?m)^c_[0-9]+ ok=true typed, but not verified:");
 }
 // Only diagnose errors from the Windows client. Never act on a model reply
 // or retry a command that may already have changed the target.
 internal static string ClientFailure(string stderr){
  foreach(var line in stderr.Split('\n')){
   if(!line.StartsWith("error: ",StringComparison.Ordinal))continue;
   if(line.Contains("screen capture is turned off by Group Policy"))
    return "A política do Windows bloqueou a captura. Contacta o administrador deste computador.";
   if(line.Contains("graphicsCaptureProgrammatic is denied for this desktop app"))
    return "O Windows bloqueou a captura para o Freefall. Consulta Privacidade e segurança nas Definições do Windows.";
   if(line.Contains("graphicsCaptureProgrammatic is denied")||line.Contains("Windows refused screen capture:"))
    return "O Windows recusou a captura da janela. Verifica as definições de privacidade e as restrições deste computador.";
   if(line.Contains("Windows.Graphics.Capture) is not available in this session")||line.Contains("Windows session 0"))
    return "A captura de janelas não está disponível nesta sessão. Usa uma sessão de ambiente de trabalho do Windows.";
   if(line.TrimEnd()=="error: nothing to do: every task in the list is already checked off")
    return "Todos os itens da lista já estão marcados como concluídos. Não executei novas ações.";
  }
  return null;
 }
 static string ClickStatus(string log,string said,out bool completed){
  completed=false;
  var session=System.Text.RegularExpressions.Regex.Match(log,@"(?m)^session (s_[0-9a-f]{32}) with freefall/");
  lock(signalLock){
   completed=session.Success&&lastActivation==session.Groups[1].Value;
   if(session.Success&&lastSingle==session.Groups[1].Value)
    return "O Freefall confirmou o envio de um clique. Verifica o efeito na página. "+said;
   if(session.Success&&lastActivation==session.Groups[1].Value)
    return "O Freefall confirmou o envio do clique ou da ativação. Verifica o efeito na página. "+said;
  }
  return "Sem confirmação do clique. Verifica a página antes de repetir o pedido. "+said;
 }
 static void Init(){
  if(brain!=null && !brain.HasExited)return;
  var token=new byte[32];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(token);
  key=BitConverter.ToString(token).Replace("-","").ToLowerInvariant();
  var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
  int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
  url="ws://127.0.0.1:"+port+"/v1/session";
  brain=Start(python,"-I -B -u "+Quote(Omni.Runtime.Script("ligacao.py"))+" "+port,app,key,url);
  var ready=new TaskCompletionSource<bool>();
  brain.OutputDataReceived+=(s,e)=>{Observe(e.Data);if(e.Data==null)ready.TrySetResult(false);else if(e.Data.Contains("brain listening on "+url)&&e.Data.Contains("provider=chatgpt:"))ready.TrySetResult(true);};
  brain.ErrorDataReceived+=(s,e)=>{if(e.Data!=null && e.Data.Contains("brain listening on "+url)&&e.Data.Contains("provider=chatgpt:"))ready.TrySetResult(true);};
  brain.BeginOutputReadLine();brain.BeginErrorReadLine();
  if(!ready.Task.Wait(70000)||!ready.Task.Result){End(brain);throw new Exception("Sem ligação. Verifica a sessão do ChatGPT no Codex e a instalação do Freefall.");}
 }
 public static string Act(string name,string text,Func<bool> valid,out bool completed,bool braveVoice=false,string mode="background"){
  bool deliveredOnly;
  return Act(name,text,valid,out completed,out deliveredOnly,braveVoice,mode);
 }
 public static string Act(string name,string text,Func<bool> valid,out bool completed,out bool deliveredOnly,bool braveVoice,string mode){
  completed=false;
  deliveredOnly=false;
  stopping=false;
  if(!valid())throw new Exception("A janela mudou.");
  if(!Omni.Runtime.Freefall)throw new Exception("Instala o Freefall para executar pedidos visuais.");
  Init();
  if(stopping || !valid())throw new Exception("A janela mudou. Atualiza a lista e escolhe de novo.");
  bool click=mode=="background"&&braveVoice&&ClickRequest(text);
  lock(signalLock)lastSingle=lastActivation=lastPage=lastDelivery=null;
  if(click){
   // Explicit multiple actions and multi-step instructions keep the normal planner.
   bool single=!System.Text.RegularExpressions.Regex.IsMatch(text,
    @"\b(e|depois|seguida|então|também|vezes|dupl[oa]|tripl[oa]|cliques|vári[ao]s|até|enquanto|sempre|repetir|repete|arrasta|escreve|digita|tecla|enter|atalho|se|caso)\b|[;!?\.]\s*\S",
    System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant);
   if(single)text="Pedido de voz no Brave. Um só clique. Usa a página atual. O estado inicial é anterior ao pedido. Após um clique confirmado neste pedido, termina imediatamente, mesmo se a página mudar. Se o alvo não estiver claro, pergunta. Pedido original: "+text;
  }
  using(var p=Start(client,"--brain "+url+" --private "+Quote(name)+" --mode "+mode+" --seconds 100 --yes --text "+Quote(text),app,key,url)){
   run=p;
   var output=p.StandardOutput.ReadToEndAsync();var err=p.StandardError.ReadToEndAsync();p.StandardInput.Close();
   if(stopping)End(p);
   if(!p.WaitForExit(115000)){End(p); throw new Exception("Tempo esgotado. Confirma o resultado na aplicação.");}
   string log=output.Result+"\n"+err.Result;
   if(stopping||log.Contains("Esc pressed twice"))return "Interrompido. Verifica as ações já realizadas.";
   if(p.ExitCode!=0){
    string failure=ClientFailure(err.Result);
    if(failure!=null)return failure;
   }
   var said=String.Join(" ",log.Split('\n').Where(x=>x.StartsWith("say: ")).Select(x=>x.Substring(5).Trim()).Distinct());
   if(log.Contains("no_frame_mapping"))return "A imagem expirou. Confirma o estado da janela antes de tentar novamente.";
   if(log.Contains("off_target_window")||log.Contains("pointer input refused"))return "Clique bloqueado fora da janela. Mantém a aplicação visível.";
   if(log.Contains("no visible window")||log.Contains("first capture"))return "Não foi possível ver a aplicação. Restaura a janela e atualiza a lista.";
   if(log.Contains("confirm false"))return "O Freefall bloqueou uma ação que exige autorização adicional.";
   if(mode=="background"){
    string warning=PageWarning(output.Result);
    if(warning!=null)return warning;
   }
   if(click&&DeliveredOnly(output.Result,err.Result,p.ExitCode)){
    deliveredOnly=true;
    return "O Freefall confirmou o envio de um clique. O efeito na página ficou por confirmar. Verifica antes de repetir.";
   }
   if(p.ExitCode!=0||log.Contains("ok=false"))return "Pedido interrompido. Verifica a aplicação. "+String.Join(" ",log.Split('\n').Where(x=>x.StartsWith("error:")||x.Contains("ok=false")).Take(2));
   if(mode!="background"){completed=true;return (mode=="dry-run"?"Simulação concluída. ":"Orientação concluída. ")+said;}
   if(UnverifiedTyping(output.Result))
    return "O Freefall enviou o texto, mas não conseguiu confirmar o que ficou escrito. Verifica o campo antes de repetir o pedido.";
   if(click)return ClickStatus(log,said,out completed);
   completed=true;
   if(braveVoice)return "Execução terminada. Verifica o resultado na página. "+said;
   return "Pedido concluído. Confirma o resultado na aplicação. "+said;
  }
 }
}
