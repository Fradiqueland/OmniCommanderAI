using System;
using System.IO;
using System.Windows.Forms;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using Omni;

partial class Voz {
    Label health,check;
    CheckBox lite;
    string folder;
    bool runningCheck;
    void BuildConnections(Panel p){
        health=Caption(p,"",0,0,800,33,12,true,teal,true);
        lite=Check(p,"Modo leve · apenas ferramentas nativas",0,41,367,false);
        lite.CheckedChanged+=(s,e)=>Profile();
        ActionButton(p,"Pasta de leitura…",375,39,185,35,()=>{
            using(var pick=new FolderBrowserDialog{Description="Autorizar leitura dos ficheiros desta pasta",ShowNewFolderButton=false}){
                if(pick.ShowDialog(this)!=DialogResult.OK)return;
                folder=pick.SelectedPath;lite.Checked=true;Profile();
            }
        });
        ActionButton(p,"Retirar pasta",570,39,151,35,()=>{folder=null;Profile();});
        profiles=Choice(p,0,90,273,"Cliente MCP",Profiles.Names);
        ActionButton(p,"Copiar configuração",288,85,200,39,()=>{
            try{Clipboard.SetText(snippet.Text);details.Text="Copia apenas a entrada do OmniCommander para a configuração existente. Reinicia o cliente.";}
            catch{details.Text="Não consegui copiar. Seleciona o texto e usa Ctrl+C.";}
        },true);
        ActionButton(p,"Testar ligação local",502,85,218,39,Probe);
        snippet=Area(p,0,142,804,175,true,"Configuração do cliente");
        snippet.Font=new System.Drawing.Font("Consolas",10);
        profiles.SelectedIndexChanged+=(s,e)=>Profile();
        Profile();
        Caption(p,"O cliente MCP controla as autorizações das ferramentas. Usa apenas clientes de confiança.",0,325,801,33,10,true,white,true);
        details=Area(p,0,371,804,107,true,"Diagnóstico MCP");
        details.Text="O modo local usa stdio. O acesso HTTP exige ativação manual e autenticação. Para gerir dispositivos remotos, abre o serviço Remote Desktop Commander.";
        ActionButton(p,"Instalar tudo",0,496,156,40,()=>Modules("-All"),true);
        ActionButton(p,"Adicionar Commander",166,496,202,40,()=>Modules("-Commander"));
        ActionButton(p,"Dispositivos remotos",378,496,199,40,()=>OpenLink("https://mcp.desktopcommander.app/"));
        ActionButton(p,"Guia MCP",587,496,133,40,()=>OpenLink("https://github.com/Fradiqueland/OmniCommanderAI/blob/main/docs/mcp.md"));
    }
    void Profile(){
        snippet.Text=Profiles.Format(profiles.SelectedIndex,Application.ExecutablePath,lite.Checked,lite.Checked?folder:null);
        if(details!=null)details.Text=lite.Checked?"O perfil leve evita módulos externos. A pasta opcional pode ser lida pelo cliente. Para revogar, altera também a configuração no cliente e reinicia-o.":"O perfil completo inicia os módulos disponíveis. O Commander pode transferir o Chrome para produzir PDF.";
    }
    void OpenLink(string url){
        try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
        catch(Exception ex){MessageBox.Show(this,ex.Message);}
    }
    void RefreshConnections(){
        health.Text="Freefall   "+(Runtime.Freefall?"detetado":"em falta")+"       /       Voz local   "+(Runtime.HasVoice?"detetada":"em falta");
    }
    const string repo="Fradiqueland/OmniCommanderAI";
    static string PowerShell {get{return Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");}}
    static string ScriptArgs(string name,string options){
        string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"scripts",name+".ps1");
        if(!File.Exists(path))throw new FileNotFoundException("Falta o script "+name+".ps1. Extrai o pacote completo.");
        return "-NoProfile -NonInteractive -File "+Motor.Quote(path)+" "+options;
    }
    void Modules(string component){
        string info=component=="-All"?"Preparar motor visual, voz e Commander? Os módulos podem ocupar centenas de MB. O Commander permite operações sobre ficheiros e processos e pode transferir o Chrome. O Codex requer uma sessão ChatGPT.":component=="-Voice"?"Instalar a voz local (cerca de 159 MB) ou reutilizar o Freefall Voz?":"Instalar Desktop Commander MCP com npm? Requer Node.js, ocupa centenas de MB e pode descarregar o Chrome ao iniciar. Aceita comandos sobre ficheiros e processos.";
        if(MessageBox.Show(this,info,"Instalar módulo",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        try {
            var psi=new ProcessStartInfo(PowerShell,ScriptArgs("Modules",component)){UseShellExecute=false};
            Process.Start(psi).Dispose();details.Text="O instalador abriu no PowerShell. Depois de concluir, reabre o OmniCommander.";
        }catch(Exception e){details.Text=e.Message;}
    }
    static async Task<string> Output(string exe,string args,string scope=null){
        var start=new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
            RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8};
        if(scope!=null)start.EnvironmentVariables["OMNI_WORKSPACE"]=scope;
        using(var proc=Process.Start(start)){
            proc.StandardInput.Close();
            var response=proc.StandardOutput.ReadToEndAsync();
            proc.BeginErrorReadLine();
            if(!await Task.Run(()=>proc.WaitForExit(55000))){proc.Kill();throw new TimeoutException("O diagnóstico excedeu 55 segundos.");}
            string result=(await response).Trim();
            if(proc.ExitCode!=0&&proc.ExitCode!=2)throw new IOException(result.Length==0?"O processo falhou. Verifica os módulos e a política do PowerShell.":result);
            return result;
        }
    }
    async void Probe(){
        if(runningCheck)return;
        runningCheck=true;
        details.Text="A iniciar os módulos MCP locais…";
        try{
            bool light=lite.Checked;
            var json=await Output(Application.ExecutablePath,light?"--probe-lite":"--probe",light?folder:null);
            var data=new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string,object>;
            if(closing)return;
            details.Text=String.Format("{2} nativas, {0} do Freefall e {1} do Commander. Teste local sem iniciar o cliente de IA.\r\n",data["freefall"],data["commander"],data["native"])+String.Join(", ",(object[])data["tools"]);
            Track("Diagnóstico MCP concluído");
        }catch(Exception e){if(!closing)details.Text=e.Message;}
        finally{runningCheck=false;}
    }
    void BuildSettings(Panel p){
        Caption(p,"Privacidade e permissões",0,0,790,34,14,true);
        Caption(p,"O microfone e o botão flutuante começam desligados. O ditado é local. Nas tarefas visuais, o ChatGPT recebe o pedido e imagens da aplicação escolhida. A autorização expira quando mudas o alvo ou paras as tarefas.",0,40,785,80,10,false,muted,true);
        ActionButton(p,"Revogar acesso à janela",0,128,240,41,()=>{Emergency();log.Text="Acesso à janela revogado.";});
        ActionButton(p,"Verificar conta Codex",254,128,240,41,VerifyCodex);
        Caption(p,"Modelo e raciocínio herdados do Codex",0,179,790,32,10,true,teal);
        Caption(p,"Atualizações",0,225,760,34,14,true);
        update=Check(p,"Ao abrir, procurar e aplicar versões assinadas quando sair",0,266,785,prefs.Updates);
        Caption(p,"A versão de desenvolvimento não tem assinatura. A instalação automática requer duas versões assinadas pelo mesmo certificado. As preferências ficam separadas do executável.",0,306,783,61,10,false,muted,true);
        ActionButton(p,"Procurar atualizações",0,382,224,43,()=>CheckUpdates(false));
        ActionButton(p,"Guardar preferências",236,382,224,43,()=>{try{SavePrefs();check.Text="Preferências guardadas.";}catch(Exception ex){check.Text=ex.Message;}},true);
        ActionButton(p,"Abrir GitHub",472,382,162,43,()=>OpenLink("https://github.com/"+repo));
        check=Caption(p,"As preferências também são guardadas ao sair.",0,441,790,81,10,false,muted,true);
    }
    async void VerifyCodex(){
        check.Text="A verificar a assinatura e a sessão do Codex…";
        try{
            string result=await Output(Runtime.Python,"-I -B "+Motor.Quote(Runtime.Script("ligacao.py"))+" verify");
            if(!closing)check.Text=result.Contains("Codex configuration OK")?"Conta ChatGPT detetada no Codex.":"Não foi possível verificar a configuração.";
        }catch{if(!closing)check.Text="Verifica a instalação do Freefall e a sessão do ChatGPT no Codex da Microsoft Store.";}
    }
    async void CheckUpdates(bool apply){
        check.Text="A consultar as versões no GitHub…";
        try{
            string opts="-Repository "+repo;
            string msg=await Output(PowerShell,ScriptArgs("Update",opts));
            if(closing)return;
            check.Text=msg;
            if(apply&&msg.StartsWith("Disponível")){
                var psi=new ProcessStartInfo(PowerShell,ScriptArgs("Update",opts+" -Apply -WaitForProcessId "+Process.GetCurrentProcess().Id)){UseShellExecute=false,CreateNoWindow=true};
                Process.Start(psi).Dispose();Track("Atualização sujeita à verificação de assinatura");
            }
        }catch(Exception e){if(!closing)check.Text="Atualização indisponível. "+e.Message;}
    }
    void SavePrefs(){
        new Preferences{Pause=pause.SelectedIndex,Mode=modes.SelectedIndex,Auto=auto.Checked,Continuous=continuous.Checked,
            Sound=signal.Checked,Updates=update.Checked}.Save();
    }
    bool ConfigureFlow(){
        using(var d=new FolderBrowserDialog{Description="Pasta onde o navegador guarda as transferências",ShowNewFolderButton=false}){
            if(d.ShowDialog(this)!=DialogResult.OK)return false;
            string next=d.SelectedPath;
            d.Description="Pasta de destino das cópias";d.ShowNewFolderButton=true;
            if(d.ShowDialog(this)!=DialogResult.OK)return false;
            if(next.Equals(d.SelectedPath,StringComparison.OrdinalIgnoreCase)){log.Text="Escolhe duas pastas diferentes.";return false;}
            source=next;destination=d.SelectedPath;
            log.Text="Após a tarefa, escolhe os novos ficheiros a copiar de "+source+" para "+destination+".";
            return true;
        }
    }
    async Task ReviewFiles(ImportPlan job){
        var added=job.Added();
        if(added.Length==0){log.Text+=" Sem novos ficheiros compatíveis.";return;}
        if(added.Length>100){log.Text+=" Mais de 100 ficheiros. Usa o gestor de ficheiros.";return;}
        using(var dialog=new Form{Text="Rever transferências",ClientSize=new System.Drawing.Size(620,430),StartPosition=FormStartPosition.CenterParent,
            Font=Face(10),BackColor=ink,ForeColor=white,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false}){
            Caption(dialog,"Confirma a origem de cada ficheiro. A lista inclui outras transferências recentes na mesma pasta. Destino das cópias — "+destination,14,9,585,71);
            var list=Put(dialog,new CheckedListBox{CheckOnClick=true,BackColor=tile,ForeColor=white,HorizontalScrollbar=true},14,85,590,272);
            foreach(string item in added)list.Items.Add(Path.GetFileName(item));
            ActionButton(dialog,"Copiar seleção",14,375,180,40,()=>dialog.DialogResult=DialogResult.OK,true);
            ActionButton(dialog,"Cancelar",208,375,140,40,()=>dialog.DialogResult=DialogResult.Cancel);
            if(dialog.ShowDialog(this)!=DialogResult.OK||aborted||list.CheckedIndices.Count==0)return;
            var files=list.CheckedIndices.Cast<int>().Select(i=>added[i]).ToArray();
            transfer=new System.Threading.CancellationTokenSource();
            var token=transfer.Token;
            try{
                await Task.Run(()=>{foreach(var f in files)job.Copy(f,token);});
                if(!closing){Track("Ficheiros copiados · "+files.Length);log.Text+=" Cópias concluídas. "+destination;workspace.OpenFolder(destination);}
            }finally{transfer.Dispose();transfer=null;}
        }
    }
}
