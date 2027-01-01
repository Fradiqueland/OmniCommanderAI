using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Linq;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using System.Reflection;
using System.Windows.Forms;
using System.Threading;
using Omni;

[assembly: AssemblyTitle("OmniCommander AI")]
[assembly: AssemblyProduct("OmniCommander AI")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.0")]

namespace Omni {
    public sealed class Preferences {
        public int Pause {get;set;}
        public int Mode {get;set;}
        public bool Auto {get;set;}
        public bool Continuous {get;set;}
        public bool Sound {get;set;}
        public bool Updates {get;set;}
        public Preferences(){ Pause=1; Auto=Continuous=Sound=true; }
        static readonly string FileName=Path.Combine(Runtime.Home,"preferences.json");
        internal static Preferences Parse(string s) {
            var p=new JavaScriptSerializer().Deserialize<Preferences>(s);
            if(p==null||p.Pause<0||p.Pause>3||p.Mode<0||p.Mode>2)
                throw new InvalidDataException();
            return p;
        }
        public static Preferences Load(){
            try{return Parse(File.ReadAllText(FileName));}
            catch{return new Preferences();}
        }
        public void Save(){
            Directory.CreateDirectory(Runtime.Home);
            var temp=FileName+"."+Guid.NewGuid().ToString("N");
            File.WriteAllText(temp,new JavaScriptSerializer().Serialize(this));
            if(File.Exists(FileName))File.Replace(temp,FileName,null);
            else File.Move(temp,FileName);
        }
    }

    internal static class Runtime {
        public static readonly string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        public static readonly string Home=Path.Combine(Local,"OmniCommanderAI");
        static readonly string PrivateEngine=Path.Combine(Home,@"runtime-freefall\Freefall");
        public static readonly string FreefallDir=File.Exists(Path.Combine(PrivateEngine,@"brain\python\python.exe"))
            ?PrivateEngine:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Freefall");
        public static readonly string Python=Path.Combine(FreefallDir,@"brain\python\python.exe");
        public static bool Freefall {get{return File.Exists(Python)&&File.Exists(Path.Combine(FreefallDir,@"bin\freefall-windows.exe"));}}
        public static bool VoiceAt(string path){
            return new[]{@"whisper\Release\whisper.dll",@"whisper\Release\whisper-cli.exe",@"whisper\Release\ggml.dll","ggml-base.bin","ggml-silero-v5.1.2.bin"}.All(f=>File.Exists(Path.Combine(path,f)));
        }
        public static string Voice {get{
            string local=Path.Combine(Home,"voice");
            return VoiceAt(local)?local:Path.Combine(Local,"FreefallVoz");
        }}
        public static bool HasVoice {get{return VoiceAt(Voice);}}
        static readonly string[] files={"ligacao.py","servidor.py","voz.toml"};
        static byte[] Resource(string name){
            using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using(var dst=new MemoryStream()){
                src.CopyTo(dst);return dst.ToArray();
            }
        }
        public static string Script(string name){
            if(!files.Contains(name))throw new ArgumentException();
            var parts=files.Select(Resource).ToArray();
            string hash;
            using(var h=SHA256.Create())hash=BitConverter.ToString(h.ComputeHash(parts.SelectMany(p=>p).ToArray())).Replace("-","");
            string dest=Path.Combine(Home,"runtime",hash.Substring(0,20));
            Directory.CreateDirectory(dest);
            for(int i=0;i<files.Length;i++){
                string file=Path.Combine(dest,files[i]);
                if(!File.Exists(file)){
                    string tmp=file+"."+Guid.NewGuid().ToString("N");
                    File.WriteAllBytes(tmp,parts[i]);
                    try{File.Move(tmp,file);}catch(IOException){File.Delete(tmp);if(!File.Exists(file))throw;}
                }
                if(!File.ReadAllBytes(file).SequenceEqual(parts[i]))throw new InvalidDataException("A integração local foi alterada. Verifica a pasta runtime.");
            }
            return Path.Combine(dest,name);
        }
        public static int Test(){
            // No microphone, external providers, network or active window required for core tests.
            if(!Voz.StopPhrase("Omni, terminar conversa!")||!Voz.StopPhrase("Termina a conversa.")||
               !Voz.StopPhrase("Por favor, parar.")||Voz.StopPhrase("escreve terminar conversa no documento")||
               Voz.AssessDictation("Desliga o microfone.",true)!=Voz.DictationAction.Stop||
               Voz.AssessDictation("Liga o microfone.",true)!=Voz.DictationAction.ReviewMicrophone||
               Voz.AssessDictation("Não desligues o microfone!",true)!=Voz.DictationAction.ReviewMicrophone||
               Voz.AssessDictation("O MICRO-PHONE.",true)!=Voz.DictationAction.ReviewMicrophone||
               Voz.AssessDictation("[silêncio]",true)!=Voz.DictationAction.Cancel||
               Voz.AssessDictation("Clica no botão azul.",false)!=Voz.DictationAction.Review||
               Voz.AssessDictation("Clica no botão azul.",true)!=Voz.DictationAction.Execute||
               !Motor.ClickRequest("Clica no botão")||Motor.ClickRequest("não cliques")||
               Motor.Quote("a \"b\"")!="\"a \\\"b\\\"\""||Preferences.Parse("{\"Pause\":2}").Pause!=2||
               !Encoding.UTF8.GetString(Resource("voz.toml")).Contains("confirmations = true")||
               !Encoding.UTF8.GetString(Resource("servidor.py")).Contains("desktop_fallback=False")||
               !Encoding.UTF8.GetString(Resource("ligacao.py")).Contains("trusted_store_binary")||
               !ImportPlan.Test()||!LocalSteps.Test())return 1;
            const string uncheckedText="c_000000000002 ok=true typed, but not verified: the app's text could not be read back (read_failed)";
            if(!Motor.UnverifiedTyping("c_000000000001 ok=true \r\n"+uncheckedText+"\r\n")||
               Motor.UnverifiedTyping("say: "+uncheckedText)||Motor.UnverifiedTyping("c_000000000001 ok=true \n"))return 1;
            const string sid="s_0123456789abcdef0123456789abcdef";
            const string page="session "+sid+" with freefall/0.6.0\r\n";
            Motor.Observe("say: FFV_PAGE "+sid+" wrong");
            Motor.Observe("FFV_PAGE "+sid+" invalid");
            if(Motor.PageWarning(page)!=null)return 1;
            Motor.Observe("FFV_PAGE "+sid+" wrong");
            if(!Motor.PageWarning(page).Contains("diferente")||Motor.PageWarning("say: "+page)!=null||
               Motor.PageWarning(page.Replace(sid,"s_ffffffffffffffffffffffffffffffff"))!=null)return 1;
            Motor.Observe("FFV_PAGE "+sid+" unchanged");
            if(!Motor.PageWarning(page).Contains("mudado"))return 1;
            Motor.Observe("FFV_PAGE "+sid+" unknown");
            if(!Motor.PageWarning(page).Contains("Não consegui confirmar"))return 1;
            const string end="error: task stopped\r\n",command="c_000000000001";
            const string sent=page+command+" ok=true \r\n";
            Motor.Observe("FFV_SINGLE "+sid);
            if(Motor.DeliveredOnly(sent,end,1))return 1;
            Motor.Observe("FFV_DELIVERY_ONLY "+sid+" "+command);
            if(!Motor.DeliveredOnly(sent,end,1)||Motor.DeliveredOnly(sent,end,0)||
               Motor.DeliveredOnly(sent.Replace(command,"c_000000000002"),end,1)||
               Motor.DeliveredOnly(sent.Replace("0.6.0","0.5.0"),end,1)||
               Motor.DeliveredOnly(sent.Replace(sid,"s_ffffffffffffffffffffffffffffffff"),end,1)||
               Motor.DeliveredOnly(sent.Replace(command,"say: "+command),end,1)||
               Motor.DeliveredOnly(sent+"log: confirm false",end,1)||Motor.DeliveredOnly(sent+"stopped: Esc pressed twice",end,1)||
               Motor.DeliveredOnly(sent+"c_000000000002 ok=false",end,1)||Motor.DeliveredOnly(sent,"error: timeout",1))return 1;
            const string policy="capture: Windows screen capture is turned off by Group Policy";
            if(Motor.ClientFailure("say: error: "+policy)!=null||Motor.ClientFailure("error: unrelated")!=null||
               !Motor.ClientFailure("error: first capture: "+policy+"\r\n").Contains("administrador")||
               !Motor.ClientFailure("error: capture: graphicsCaptureProgrammatic is denied for this desktop app").Contains("Freefall")||
               !Motor.ClientFailure("error: capture: graphicsCaptureProgrammatic is denied for all users").Contains("recusou")||
               !Motor.ClientFailure("error: Windows refused screen capture: check Settings").Contains("recusou")||
               !Motor.ClientFailure("error: capture: this process runs in Windows session 0").Contains("sessão")||
               !Motor.ClientFailure("error: capture: Windows says screen capture (Windows.Graphics.Capture) is not available in this session.").Contains("sessão")||
               !Motor.ClientFailure("error: nothing to do: every task in the list is already checked off\r\n").Contains("concluídos"))return 1;
            var config=Path.Combine(Home,"preferences.json");
            if(File.Exists(config))Preferences.Parse(File.ReadAllText(config));
            return 0;
        }
    }
}

partial class Voz {
    [STAThread] static int Main(string[] args){
        try{
            if(args.Length>0){
                switch(args[0]){
                    case "--http":return LocalHttp.Run();
                    case "--probe-lite":case "--mcp-lite":case "--mcp":case "--probe":return Gateway.Run(args);
                    case "--self-test":return Runtime.Test();
                    case "--status":
                        using(var output=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false))){
                            output.WriteLine(new JavaScriptSerializer().Serialize(new { version="0.1.0",freefall=Runtime.Freefall,voice=Runtime.HasVoice,core=Runtime.Test()==0 }));
                        }
                        return 0;
                    default:return 2;
                }
            }
            using(var once=new Mutex(false,@"Local\OmniCommanderAI")){
                bool held;
                try{held=once.WaitOne(0);}catch(AbandonedMutexException){held=true;}
                if(!held){MessageBox.Show("O OmniCommander AI já está aberto.");return 0;}
                SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new Voz());
                once.ReleaseMutex();
            }
            return 0;
        }catch(Exception e){
            if(args.Length==0)MessageBox.Show(e.Message,"OmniCommander AI");
            return 1;
        }
    }
}
