using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using Omni;

partial class Voz {
    static Color ink=Color.FromArgb(16,20,29),tile=Color.FromArgb(25,31,43),raised=Color.FromArgb(40,50,68),
        teal=Color.FromArgb(91,230,189),white=Color.FromArgb(239,244,251),muted=Color.FromArgb(170,185,208),
        rose=Color.FromArgb(255,154,158);
    const int WidthPage=804;
    static Font Face(float size,bool bold=false){return new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular);}
    static T Put<T>(Control parent,T c,int x,int y,int w,int h,bool stretch=false) where T:Control{
        c.SetBounds(x,y,w,h);
        parent.Controls.Add(c);
        if(stretch)c.Anchor=AnchorStyles.Top|AnchorStyles.Right|AnchorStyles.Left;
        return c;
    }
    static Label Caption(Control p,string text,int x,int y,int w,int h,float size=10,bool bold=false,Color? color=null,bool stretch=false){
        return Put(p,new Label{Text=text,UseMnemonic=false,Font=Face(size,bold),ForeColor=color??white,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true},x,y,w,h,stretch);
    }
    static Button ActionButton(Control p,string text,int x,int y,int w,int h,Action click,bool primary=false){
        var b=Put(p,new Button{Text=text,BackColor=primary?teal:raised,ForeColor=primary?ink:white,Font=Face(10,true),
            FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,UseVisualStyleBackColor=false},x,y,w,h);
        b.FlatAppearance.BorderSize=0;
        b.Click+=(s,e)=>click();return b;
    }
    static ComboBox Choice(Control p,int x,int y,int w,string name,params string[] items){
        var c=Put(p,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,BackColor=raised,
            ForeColor=white,Font=Face(11),AccessibleName=name},x,y,w,32);
        if(items.Length>0){c.Items.AddRange(items);c.SelectedIndex=0;}return c;
    }
    static CheckBox Check(Control p,string name,int x,int y,int w,bool value){
        return Put(p,new CheckBox{Text=name,AutoSize=false,ForeColor=white,Checked=value},x,y,w,29);
    }
    static TextBox Area(Control p,int x,int y,int w,int h,bool read,string name){
        return Put(p,new TextBox{Multiline=true,ReadOnly=read,AccessibleName=name,BackColor=tile,ForeColor=read?muted:white,BorderStyle=BorderStyle.None,
            Font=Face(read?10:12),ScrollBars=ScrollBars.Vertical},x,y,w,h,true);
    }
    static void RightSide(Control c){c.Anchor=AnchorStyles.Top|AnchorStyles.Right;}
    readonly Panel[] pages=new Panel[7];
    readonly Button[] navigation=new Button[7];
    readonly string[] titles={"Comando","Ficheiros e processos","Terminal","Ligações MCP","Preferências","Atividade","Ferramentas"};
    WorkspacePanel workspace;
    ConsolePanel terminal;
    ToolPanel tools;
    Label pageTitle,status,substatus;
    ComboBox modes,profiles;
    CheckBox update,flow;
    ListBox events;
    TextBox details,snippet;
    Wave wave;
    string Mode {get{return new[]{"background","dry-run","guide"}[modes.SelectedIndex];}}
    Preferences prefs=Preferences.Load();
    Target permission;
    string permissionMode;
    string source,destination;
    System.Threading.CancellationTokenSource transfer;
    public Voz(){
        SuspendLayout();
        Font=Face(10);
        AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
        Text="OmniCommander AI";BackColor=ink;ForeColor=white;
        Icon=Icon.ExtractAssociatedIcon(typeof(Voz).Assembly.Location);
        KeyPreview=true;StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(1064,666);MinimumSize=Size;
        var rail=Put(this,new Panel{BackColor=tile},0,0,208,666);
        rail.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Bottom;
        Put(rail,new PictureBox{Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom},16,25,36,36);
        Caption(rail,"OmniCommander",58,21,148,27,11,true);
        Caption(rail,"AI    /    0.1.0",60,46,131,18,8,true,teal);
        Caption(rail,"FERRAMENTAS",18,92,170,24,8,true,muted);
        Caption(rail,"SISTEMA",18,339,170,24,8,true,muted);
        string[] labels={"Comando","Ficheiros e processos","Terminal","Ligações MCP","Preferências","Atividade","Ferramentas"};
        for(int i=0;i<pages.Length;i++){
            int n=i;
            var b=ActionButton(rail,labels[i],11,124+(i==6?3:i<3?i:i+1)*49+(i>=3&&i!=6?51:0),186,43,()=>ShowPage(n));
            b.TextAlign=ContentAlignment.MiddleLeft;b.Padding=new Padding(8,0,0,0);b.Font=Face(10,true);
            navigation[i]=b;
            var panel=Put(this,new Panel{Visible=false,BackColor=ink},234,95,WidthPage,551);
            panel.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Bottom|AnchorStyles.Right;pages[i]=panel;
        }
        var stop=ActionButton(rail,"■    Parar tarefas",14,592,180,46,Emergency);
        stop.ForeColor=rose;stop.BackColor=Color.FromArgb(60,37,48);stop.Anchor=AnchorStyles.Bottom|AnchorStyles.Left;
        Caption(this,"OMNICOMMANDER    /    WINDOWS",235,14,400,21,8,true,teal);
        pageTitle=Caption(this,titles[0],232,34,490,48,21,true);
        status=Caption(this,"",745,27,292,25,10,true,teal);status.TextAlign=ContentAlignment.MiddleRight;RightSide(status);
        substatus=Caption(this,"",637,53,400,22,9,false,muted);substatus.TextAlign=ContentAlignment.MiddleRight;RightSide(substatus);
        BuildHome(pages[0]);
        BuildConnections(pages[3]);
        BuildSettings(pages[4]);
        Caption(pages[5],"Só nesta sessão. Os pedidos, os títulos das janelas e o áudio não ficam neste registo.",0,0,777,42,10,false,muted,true);
        events=Put(pages[5],new ListBox{BackColor=tile,ForeColor=white,BorderStyle=BorderStyle.None,IntegralHeight=false,Font=Face(11)},0,57,804,425,true);
        events.Anchor|=AnchorStyles.Bottom;
        var clear=ActionButton(pages[5],"Limpar registo",0,500,165,40,()=>events.Items.Clear());clear.Anchor=AnchorStyles.Bottom|AnchorStyles.Left;
        workspace=new WorkspacePanel(Track);pages[1].Controls.Add(workspace);
        tools=new ToolPanel(Track);pages[6].Controls.Add(tools);
        terminal=new ConsolePanel(Track);pages[2].Controls.Add(terminal);
        playReady=()=>PlayTone(false);playEnded=()=>PlayTone(true);
        Disposed+=(s,e)=>DisposeTone();
        floating.CheckedChanged+=(s,e)=>ShowMini();
        auto.CheckedChanged+=(s,e)=>State();
        apps.DropDown+=(s,e)=>{if(audio==null&&!busy)Reload();};
        apps.SelectionChangeCommitted+=(s,e)=>PickWindow();
        apps.SelectedIndexChanged+=(s,e)=>State();
        request.TextChanged+=(s,e)=>State();
        modes.SelectedIndexChanged+=(s,e)=>{permission=null;State();};
        timer.Tick+=(s,e)=>CheckSpeech();
        Shown+=(s,e)=>{
            Microsoft.Win32.SystemEvents.SessionSwitch+=OnSwitch;
            Microsoft.Win32.SystemEvents.PowerModeChanged+=OnPower;
            hotkey=RegisterHotKey(Handle,1,0x4003,0x78);
            Reload();State();Track("Aplicação iniciada · microfone desligado");
            if(update.Checked)CheckUpdates(true);
        };
        FormClosing+=(s,e)=>{
            closing=true;
            Microsoft.Win32.SystemEvents.SessionSwitch-=OnSwitch;
            Microsoft.Win32.SystemEvents.PowerModeChanged-=OnPower;
            Emergency();if(mini!=null)mini.Dispose();timer.Dispose();
            if(hotkey)UnregisterHotKey(Handle,1);
            try{SavePrefs();}catch(Exception ex){MessageBox.Show("Preferências por guardar. "+ex.Message);}
        };
        KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape&&(audio!=null||busy))Emergency();};
        ShowPage(0);State();ResumeLayout();
        var area=Screen.FromControl(this).WorkingArea;
        if(Width>area.Width||Height>area.Height){
            AutoScroll=true;AutoScrollMinSize=ClientSize;
            MinimumSize=new Size(Math.Min(area.Width,920),Math.Min(area.Height,580));
            Size=new Size(Math.Min(area.Width,Width),Math.Min(area.Height,Height));
        }
    }
    void BuildHome(Panel p){
        var banner=Put(p,new Panel{BackColor=tile},0,0,804,86,true);
        Caption(banner,"Voz em português",20,12,370,31,13,true);
        Caption(banner,"Ditado local    /    ChatGPT via Codex",20,44,400,26,10,false,muted);
        wave=Put(banner,new Wave(),478,9,306,68);RightSide(wave);
        Caption(p,"Aplicação ou espaço de trabalho",0,98,350,28,10,true);
        Caption(p,"Modo",588,98,190,28,10,true).Anchor=AnchorStyles.Right|AnchorStyles.Top;
        apps=Choice(p,0,131,446,"Janela da aplicação");apps.DropDownWidth=650;apps.Anchor|=AnchorStyles.Right;
        refresh=ActionButton(p,"Atualizar",457,128,112,33,Reload);RightSide(refresh);
        modes=Choice(p,588,131,216,"Modo","Executar","Simular","Orientar");RightSide(modes);modes.SelectedIndex=prefs.Mode;
        Caption(p,"O que queres fazer?",0,177,408,26,10,true);
        smart=Check(p,"Combinar ações com IA",292,175,235,false);
        rootButton=ActionButton(p,"Pasta de trabalho…",588,172,216,32,PickRoot);RightSide(rootButton);
        smart.CheckedChanged+=(s,e)=>State();
        var box=Put(p,new Panel{BackColor=tile},0,211,804,92,true);
        request=Area(box,14,12,780,68,false,"Pedido");request.MaxLength=1500;
        mic=ActionButton(p,"Falar",0,317,218,46,ToggleMic,true);
        cancel=ActionButton(p,"Cancelar",229,317,123,46,CancelTask);
        floating=Check(p,"Botão flutuante",374,325,186,false);
        execute=ActionButton(p,"Executar   →",588,317,216,46,RunTask);RightSide(execute);
        auto=Check(p,"Executar após ditado",0,376,214,prefs.Auto);
        continuous=Check(p,"Conversa contínua",225,376,192,prefs.Continuous);
        signal=Check(p,"Sinais sonoros",425,376,156,prefs.Sound);
        Caption(p,"Pausa",590,376,66,29,10,false,muted);
        pause=Choice(p,661,377,143,"Pausa","0,8 s","1,3 s","2,0 s","3,0 s");pause.SelectedIndex=prefs.Pause;
        flow=Check(p,"Rever e copiar novos ficheiros após a tarefa",0,413,420,false);
        flow.CheckedChanged+=(s,e)=>{if(flow.Checked&&source==null&&!ConfigureFlow())flow.Checked=false;};
        var edit=ActionButton(p,"Escolher pastas…",588,411,216,35,()=>{if(ConfigureFlow())flow.Checked=true;});RightSide(edit);
        flow.Tag=edit;
        log=Area(p,0,461,804,81,true,"Estado do comando");log.Anchor|=AnchorStyles.Bottom;
    }
    void ShowPage(int n){
        if(n!=0&&(audio!=null||busy)){System.Media.SystemSounds.Beep.Play();return;}
        for(int i=0;i<pages.Length;i++){
            pages[i].Visible=n==i;navigation[i].BackColor=n==i?raised:tile;navigation[i].ForeColor=n==i?teal:muted;
        }
        pageTitle.Text=titles[n];
        if(n==3)RefreshConnections();
    }
    void Track(string line){
        if(IsDisposed||closing)return;
        if(InvokeRequired){try{BeginInvoke((Action<string>)Track,line);}catch(InvalidOperationException){}return;}
        if(events.Items.Count>=150)events.Items.RemoveAt(149);
        events.Items.Insert(0,"  "+DateTime.Now.ToString("HH:mm:ss")+"    "+line);
    }
    void UpdateBar(){
        bool idle=audio==null&&!busy;
        smart.Enabled=idle&&!LocalTarget;
        rootButton.Enabled=idle;
        modes.Enabled=flow.Enabled=((Button)flow.Tag).Enabled=idle;
        execute.Text=PlanMode?"Criar plano   →":modes.SelectedItem+"   →";
        status.Text=audio!=null?"●   A ouvir":busy?(transcribing?"●   A transcrever":"●   Tarefa em curso"):"○   Microfone desligado";
        substatus.Text=audio!=null?"Diz «Terminar conversa» para sair":busy?"Esc para interromper":hotkey?"Ctrl + Alt + F9 para falar":"Início manual";
        wave.On=!idle;wave.Invalidate();
        foreach(var n in navigation)n.Enabled=idle;
    }
    void Emergency(){
        planConsent=false;aborted=true;CancelTask();Motor.Stop();permission=null;
        if(transfer!=null)transfer.Cancel();
        workspace.Stop();terminal.Stop();tools.Stop();StopPlan();
        if(!closing){Track("Paragem solicitada");ShowPage(0);log.Text="Paragem solicitada. Confirma as ações já realizadas.";}
    }
    bool ConfirmVision(Target t,string mode){
        if(PlanMode&&!showingVisual)return AllowPlan();
        if(!Runtime.Freefall){log.Text="Instala o Freefall para usar uma janela. Consulta Ligações MCP.";return false;}
        if(permission==t&&permissionMode==mode)return true;
        string message="O ChatGPT via Codex recebe o pedido e imagens de "+t.name+". O Freefall pode ver outras janelas da mesma aplicação. "+
            (mode=="background"?"Pode clicar e escrever na aplicação. ":"Modo de simulação ou orientação. ")+
            "Autorizar este modo para a janela selecionada até mudares de janela ou parares as tarefas?";
        if(MessageBox.Show(this,message,"Acesso à aplicação",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return false;
        permission=t;permissionMode=mode;return true;
    }
    class Wave:Control {
        public bool On;
        public Wave(){DoubleBuffered=true;}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            for(int i=0;i<50;i++){
                double key=Math.Sin(i*.21)*Math.Sin(i*.142);
                float y=(float)(2+Math.Abs(key)*(10+18*Math.Abs(Math.Cos(i*1.52))));
                using(var pen=new Pen(Color.FromArgb(On?255:125+i*2,teal),3)){
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    g.DrawLine(pen,4+i*6,Height/2-y,4+i*6,Height/2+y);
                }
            }
        }
    }
}
