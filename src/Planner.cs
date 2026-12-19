using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Omni;

partial class Voz {
    CheckBox smart;
    Button rootButton;
    string planRoot=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    bool showingVisual,planConsent;
    Process planner;
    System.Threading.CancellationTokenSource planCancel;
    bool LocalTarget {get{var t=apps.SelectedItem as Target;return t!=null&&t.local;}}
    bool PlanMode {get{return LocalTarget||smart.Checked;}}
    static readonly Dictionary<string,string> Operations=new Dictionary<string,string>{
        {"visual","Controlar janela"},{"list","Listar pasta"},{"find","Procurar nomes"},{"read","Ler texto"},
        {"copy","Copiar ficheiro"},{"move","Mover ficheiro"},{"mkdir","Criar pasta"},{"write","Criar texto"},
        {"processes","Listar processos"},{"ask","Esclarecimento"}};

    void PickRoot(){
        using(var d=new FolderBrowserDialog{Description="Pasta para os pedidos do assistente",SelectedPath=planRoot}){
            if(d.ShowDialog(this)!=DialogResult.OK)return;
            planRoot=d.SelectedPath;
            log.Text="Pasta de trabalho nesta sessão — "+planRoot;
        }
    }
    void StopPlan(){
        if(planCancel!=null)planCancel.Cancel();
        try{if(planner!=null&&!planner.HasExited)planner.Kill();}catch(InvalidOperationException){}
    }
    bool AllowPlan(){
        if(!Runtime.Freefall){log.Text="Em Ligações MCP, escolhe Instalar tudo para preparar o assistente.";return false;}
        if(planConsent)return true;
        planConsent=MessageBox.Show(this,"Enviar o texto dos pedidos ao ChatGPT via Codex para criar planos nesta sessão? Revê cada plano antes de executar. Os resultados da pesquisa local não são enviados ao modelo.","Assistente",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
        return planConsent;
    }

    async Task<Dictionary<string,string>[]> MakePlan(string task,bool window){
        var json=new JavaScriptSerializer();
        var info=new ProcessStartInfo(Runtime.Python,"-I -B "+Motor.Quote(Runtime.Script("ligacao.py"))+" plan"){
            WorkingDirectory=Runtime.FreefallDir,CreateNoWindow=true,UseShellExecute=false,RedirectStandardInput=true,
            RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8};
        using(var p=Process.Start(info)){
            planner=p;
            try{
                var lines=p.StandardOutput.ReadToEndAsync();p.BeginErrorReadLine();
                byte[] input=Encoding.UTF8.GetBytes(json.Serialize(new {task,window})+"\n");
                p.StandardInput.BaseStream.Write(input,0,input.Length);p.StandardInput.Close();
                if(!await Task.Run(()=>p.WaitForExit(115000))){StopPlan();throw new TimeoutException("O planeamento demorou demasiado.");}
                string line=(await lines).Split('\n').SingleOrDefault(x=>x.StartsWith("OMNI_PLAN ",StringComparison.Ordinal));
                if(p.ExitCode!=0||line==null)throw new IOException("Sem plano válido. Verifica a sessão no Codex ou reformula o pedido.");
                var steps=json.Deserialize<Dictionary<string,string>[]>(line.Substring(10));
                if(steps.Length<1||steps.Length>6)throw new InvalidDataException();
                foreach(var step in steps){
                    if(step.Count!=3||!Operations.ContainsKey(step["op"])||step["input"]==null||step["dest"]==null||
                        step.Values.Any(x=>x.Length>1600||x.Any(c=>c=='\0'||Char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format)))
                        throw new InvalidDataException("A resposta do modelo não é um plano válido.");
                    if(step["op"]=="visual"&&!window)throw new InvalidDataException("Escolhe uma janela e ativa Combinar ações com IA.");
                }
                return steps;
            }finally{planner=null;}
        }
    }
    bool ApprovePlan(string plan){
        using(var review=new Form{Text="Rever plano · OmniCommander AI",ClientSize=new Size(650,452),Font=Face(10),
            StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,BackColor=ink,ForeColor=white}){
            Caption(review,"Confirmar ações",20,13,580,40,16,true);
            var view=Area(review,20,67,610,246,true,"Passos");view.Text=plan;
            Caption(review,"Se um passo falhar, o plano para. As ações já concluídas mantêm-se.",20,321,600,45,10,false,muted);
            var cancelStep=ActionButton(review,"Cancelar",20,388,175,43,()=>review.DialogResult=DialogResult.Cancel);
            review.CancelButton=cancelStep;
            ActionButton(review,"Executar plano",413,388,214,43,()=>review.DialogResult=DialogResult.OK,true);
            return review.ShowDialog(this)==DialogResult.OK;
        }
    }
    async Task RunPlan(Target target,string task,bool resume){
        if(!AllowPlan())return;
        string mode=Mode;
        string root=planRoot;
        planCancel=new System.Threading.CancellationTokenSource();
        var token=planCancel.Token;
        busy=true;aborted=false;State();
        StringBuilder outcome=new StringBuilder();
        bool complete=false;
        try{
            log.Text="A preparar o plano. Ainda não foi executada nenhuma ação.";
            var steps=await MakePlan(task,!target.local);
            token.ThrowIfCancellationRequested();
            var question=steps.FirstOrDefault(x=>x["op"]=="ask");
            if(question!=null){log.Text=question["input"];return;}
            string summary="Pasta — "+root+"\r\n"+(target.local?"":"Janela — "+target+"\r\n")+"\r\n"+
                String.Join("\r\n\r\n",steps.Select((x,i)=>(i+1)+". "+Operations[x["op"]]+"    "+x["input"]+
                (x["dest"].Length==0?"":"\r\n      → "+x["dest"])));
            if(mode!="background"){log.Text="Pré-visualização sem execução\r\n"+summary;return;}
            if(!ApprovePlan(summary)){log.Text="Plano cancelado.";return;}
            if(steps.Any(x=>x["op"]=="visual")){
                showingVisual=true;
                try{if(!ConfirmVision(target,mode)){log.Text="Acesso à janela recusado.";return;}}
                finally{showingVisual=false;}
            }
            var plan=flow.Checked?new ImportPlan(source,destination):null;
            for(int i=0;i<steps.Length;i++){
                token.ThrowIfCancellationRequested();
                var step=steps[i];
                string op=step["op"],input=step["input"],dest=step["dest"];
                log.Text=(i+1)+" / "+steps.Length+"    "+Operations[op];
                string result;
                if(op=="visual"){
                    bool brave=IsBrave(target),ok=false;
                    if(!CanDictate(target)||(brave&&!await PrepareBrave(target)))throw new IOException("Janela indisponível. Volta a selecioná-la.");
                    token.ThrowIfCancellationRequested();
                    WindowState=FormWindowState.Minimized;
                    if(!brave)SetForegroundWindow(target.window);
                    try{
                        result=await Task.Run(()=>Motor.Act(target.name,input,()=>!aborted&&!closing&&(brave?ReadyBrave(target):
                            ValidTarget(target)&&(!target.Browser||FrontBrowser(target))),out ok,brave));
                        if(brave)await Task.Delay(450);
                    }finally{if(!closing){WindowState=FormWindowState.Normal;Activate();}}
                    if(!ok)throw new IOException(result);
                }else result=await Task.Run(()=>LocalSteps.Run(root,op,input,dest,token));
                outcome.AppendLine(Operations[op]+"    "+result);
                Track("Plano · "+Operations[op]);
            }
            token.ThrowIfCancellationRequested();
            log.Text=outcome.ToString();
            if(plan!=null)await ReviewFiles(plan);
            complete=true;
        }catch(Exception e){
            if(!closing)log.Text=outcome+(aborted?"Interrompido. Verifica os passos já concluídos.":e.Message);
        }finally{
            busy=false;planner=null;planCancel.Dispose();planCancel=null;
            if(!closing&&!IsDisposed){
                if(complete&&resume&&Conversation&&!aborted&&CanDictate(target))BeginListening(log.Text,true);
                else State();
            }
        }
    }
}
