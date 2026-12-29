using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;

namespace HandDatum {
    public sealed partial class WorkspacePanel:UserControl {
        readonly ISldWorks sw;
        Cad c;
        readonly float scale;
        bool busy,updating;
        readonly Label banner=new Label(),status=new Label();
        readonly ToolTip tips=new ToolTip{AutoPopDelay=20000};
        readonly Panel header=new Panel(),nav=new Panel(),body=new Panel();
        readonly Button reload=new Button();
        readonly Button[] tabs=new Button[3];
        readonly Sheet[] pages=new Sheet[3];
        string[] signs={"+X","-X","+Y","-Y","+Z","-Z","AB","BA"};
        string[] axes={"+X","−X","+Y","−Y","+Z","−Z","先 A 再 B","先 B 再 A"};
        const string Temp="本次拾取的方向";
        ComboBox model,joint,src,basis,sign,choice,tool,toolSrc,toolSign;
        CheckBox hide,autoSave,thumbRoll;
        TextBox name,baseName;
        ComboBox other;
        readonly Panel pointKinds=new Panel();
        int pointRole;
        Label toolDirection,axisHelp;
        readonly Button[] steps=new Button[3];
        Button nextLink;
        CheckBox advance,manualDirections;
        AxisPicker manualOrder,orientation;
        bool fillingNames;
        Label info,report,toolHint,record;
        Button make,doTool;
        Frame custom;
        List<string> frames=new List<string>();
        List<Link> options=new List<Link>();
        Link first;
        int Px(int n){return (int)Math.Round(n*scale);}
        static ComboBox List(params string[] entries){
            var b=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,IntegralHeight=true,MaxDropDownItems=14,DropDownWidth=310};
            if(entries.Length!=0){b.Items.AddRange(entries);b.SelectedIndex=0;}
            b.MouseWheel+=(o,e)=>{var h=e as HandledMouseEventArgs;if(h!=null&&!b.DroppedDown)h.Handled=true;};
            return b;
        }
        static CheckBox Check(string label,bool on=false){return new CheckBox{Text=label,Checked=on,AutoSize=false};}
        static TextBox Field(string value){return new TextBox{Text=value,BorderStyle=BorderStyle.FixedSingle,MaxLength=80};}
        Button ButtonOf(string label,Action action,bool primary=false){
            var b=new Button{Text=label};Theme.ActionStyle(b,primary);
            b.Click+=(o,e)=>Run(action);return b;
        }
        void Notify(string text,bool warning=false){
            status.Text=text;status.ForeColor=warning?Theme.Amber:Theme.Sea;
            status.BackColor=warning?Theme.Sand:Theme.Pale;tips.SetToolTip(status,text);status.Refresh();
        }
        void Run(Action act){
            if(busy||updating)return;
            try{busy=true;Cursor=Cursors.WaitCursor;act();}
            catch(Exception e){Notify(e.Message,true);}
            finally{Cursor=Cursors.Default;busy=false;}
        }
        void Ready(){
            G.Check(c!=null,"请打开装配体后点击右上角的刷新。");c.CheckActive(false);PickReader.RequireIdle(sw);
        }
        public WorkspacePanel(ISldWorks app){
            sw=app;AutoScaleMode=AutoScaleMode.None;
            using(var g=CreateGraphics())scale=g.DpiX/96f;
            Font=Theme.Font(Px(14));BackColor=Theme.White;ForeColor=Theme.Ink;
            header.BackColor=Theme.Ink;header.Height=Px(68);header.Dock=DockStyle.Top;
            nav.Height=Px(40);nav.Dock=DockStyle.Top;body.Dock=DockStyle.Fill;
            var logo=new PictureBox{Image=Theme.Mark(Px(38)),Bounds=new Rectangle(Px(13),Px(15),Px(38),Px(38))};
            var title=new Label{Text="URDF 基准助手",Font=Theme.Font(Px(17),true),ForeColor=Theme.White,AutoSize=true,Location=new Point(Px(60),Px(9))};
            header.Controls.Add(logo);header.Controls.Add(title);
            banner.Text="请刷新装配体";banner.ForeColor=Color.FromArgb(202,223,229);banner.Font=Theme.Font(Px(12));banner.AutoEllipsis=true;
            header.Controls.Add(banner);Theme.ActionStyle(reload,true);reload.Text="刷新";reload.Click+=(o,e)=>Run(Reload);header.Controls.Add(reload);
            header.Resize+=(o,e)=>{
                int w=header.ClientSize.Width;banner.SetBounds(Px(61),Px(37),Math.Max(10,w-Px(74)),Px(22));
                reload.SetBounds(w-Px(72),Px(7),Px(60),Px(28));};
            for(int i=0;i<3;i++){
                int ix=i;var tab=tabs[i]=new Button{Text=new[]{"创建关节","掌根与方向","独立工具"}[i],Font=Theme.Font(Px(14),true)};
                Theme.ActionStyle(tab,false);tab.Click+=(o,e)=>ShowPage(ix);nav.Controls.Add(tab);
                pages[i]=new Sheet(scale);body.Controls.Add(pages[i]);
            }
            nav.Resize+=(o,e)=>{for(int i=0;i<3;i++)tabs[i].SetBounds(i*nav.Width/3,0,(i+1)*nav.Width/3-i*nav.Width/3,nav.Height);};
            status.Padding=new Padding(Px(12),Px(4),Px(12),Px(4));status.AutoEllipsis=true;status.Font=Theme.Font(Px(13));
            status.Dock=DockStyle.Bottom;status.Height=Px(68);status.TextAlign=ContentAlignment.MiddleLeft;
            autoSave=Check("每次创建后保存当前装配体");
            autoSave.Dock=DockStyle.Bottom;autoSave.Height=Px(33);autoSave.Padding=new Padding(Px(14),0,0,0);
            autoSave.Font=Theme.Font(Px(13));autoSave.BackColor=Theme.Paper;
            tips.SetToolTip(autoSave,"本次连接期间，每次成功创建特征后保存整个顶层装配体，含已有修改。刷新即关闭。");
            autoSave.CheckedChanged+=(o,e)=>{if(autoSave.Checked)Notify("已开启保存。创建成功后会保存顶层装配体，含此前的未保存修改。",true);};
            Controls.Add(body);Controls.Add(autoSave);Controls.Add(status);Controls.Add(nav);Controls.Add(header);
            BuildJoint();BuildBase();BuildTools();ShowPage(2);
            Run(Reload);ConnectPicks();
        }
        protected override void Dispose(bool disposing){if(disposing){watch.Stop();DetachSelections();watch.Dispose();reader=null;tips.Dispose();}base.Dispose(disposing);}
        internal void ShowPage(int page){
            activePage=page;
            for(int i=0;i<3;i++){pages[i].Visible=i==page;tabs[i].BackColor=i==page?Theme.Pale:Theme.Paper;tabs[i].ForeColor=i==page?Theme.Sea:Theme.Muted;}
            if(page==2)ShowAutoPoint(null);
        }
        void BuildJoint(){
            var ui=pages[0];
            model=List("通用 · 右手","通用 · 左手","O6I · 右手样本");
            model.DropDownStyle=ComboBoxStyle.DropDown;
            model.MaxLength=40;
            tips.SetToolTip(model,"也可输入型号及左右手，回车后按该名称单独保存规则。");
            ui.Title("01   型号与关节");
            thumbRoll=Check("含拇指横滚");
            tips.SetToolTip(thumbRoll,"手上有 thumb_cmc_roll 时勾选。只调整关节列表，不会增删模型特征。");
            ui.Add(30,model,thumbRoll,0.58f);
            joint=List();ui.Add(30,joint);
            name=Field("");ui.Add(29,name,ButtonOf("检查现有",Inspect),0.67f);
            tips.SetToolTip(name,"选择关节后自动填入名称。特殊关节可手动改名并核对方向。");
            report=ui.TextRow("",30);report.ForeColor=Theme.Sea;
            ui.Title("02   坐标方向与建轴规则");
            src=List();ui.Add(30,src);tips.SetToolTip(src,"选择要复用其两个方向参照的坐标系。自定义参照请到「掌根与方向」。");
            basis=List("相对掌根","相对本关节");sign=List(axes);ui.Add(30,basis,sign,0.59f);
            info=ui.TextRow("",43);
            ui.Add(31,ButtonOf("保存此关节规则",()=>SaveChoice(false)),ButtonOf("恢复默认",()=>SaveChoice(true)),0.59f);
            ui.Title("03   选择两侧圆边");
            ui.TextRow("按住 Ctrl 选两条圆边。需要手动指定中间面时，再选两个平行侧面。",46);
            ui.Add(32,ButtonOf("单圆边找另一侧",Suggest),ButtonOf("清空选择",()=>{Ready();c.Clear();ClearOptions();Notify("已清空几何选择。");}),0.59f);
            choice=List("两条圆边已选时，可直接预览");choice.Enabled=false;ui.Add(30,choice);
            AddPicks(ui,0);
            hide=Check("创建后隐藏 3 个点和中间面",true);ui.Add(27,hide);
            make=ButtonOf("预览并创建关节",CreateJoint,true);ui.Add(42,make);
            thumbRoll.CheckedChanged+=(o,e)=>Run(()=>{
                if(Current!=null&&Current.Name==Standard.ThumbRoll&&!thumbRoll.Checked){
                    ClearOptions();
                    Notify("已从列表隐藏拇指横滚。请重新选择需要的关节和圆边。");
                }
                LoadList();
            });
            name.TextChanged+=(o,e)=>{
                if(updating||c==null)return;
                report.Text="按输入名称创建，重名时保留现有特征";
                make.Text="预览并创建关节";
            };
            name.Validated+=(o,e)=>Run(CheckState);
            src.SelectedIndexChanged+=(o,e)=>Run(Explain);
            model.SelectedIndexChanged+=(o,e)=>Run(LoadList);
            model.KeyDown+=(o,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Run(LoadList);}};
            model.Leave+=(o,e)=>{if(!updating && model.Text.Trim()!=lastModel)Run(LoadList);};
            joint.SelectedIndexChanged+=(o,e)=>Run(ChangeRule);
            choice.SelectedIndexChanged+=(o,e)=>Run(Highlight);
            sign.SelectedIndexChanged+=(o,e)=>Run(Explain);basis.SelectedIndexChanged+=(o,e)=>Run(Explain);
        }
        void BuildBase(){
            var ui=pages[1];
            ui.Title("方向参照");
            ui.TextRow("依次单击两个面或直边。要替换某一轴，先点该行的「清除」，再选新的参照。",47);
            orientation=new AxisPicker(scale,tips);ui.Add(98,orientation);
            takeFace=Check("下次点面取面中心作原点");
            ui.Add(32,takeFace,ButtonOf("只清方向",()=>ClearCoordinate(1,-1)),0.70f);
            AddPicks(ui,1);
            ui.Add(40,ButtonOf("拾取两项作为关节方向",RecordDirections,true));
            record=ui.TextRow("仅保存到本次装配体会话。生成坐标系后，可直接复用该坐标系。",64);
            ui.Title("创建掌根或独立坐标系");
            ui.TextRow("单击基准点或圆边设置原点，换点时保留方向。要用面中心，请先勾选上面的取面选项。",62);
            baseName=Field(Standard.Palm);ui.Add(32,baseName);
            ui.TextRow("名称自动加 .d 和 .zb。首项为已有点时仅创建 .zb。",48);
            ui.Add(41,ButtonOf("创建基准点与坐标系",BuildOrigin,true));
            ui.Title("O6I 右手示例");
            ui.TextRow("掌根选 XY，均不翻转。拇指俯仰和指尖共用两条直边，选 X + Z，翻转 X 轴和 Z 轴。",64);
        }
        void BuildTools(){
            var ui=pages[2];
            var route=new Panel();
            for(int i=0;i<3;i++){
                int step=i;
                steps[i]=ButtonOf(new[]{"1  基准点","2  坐标系","3  基准轴"}[i],()=>{
                    tool.SelectedIndex=step==0?Commands.AutoPoint:step+3;
                });
                route.Controls.Add(steps[i]);
            }
            route.Resize+=(o,e)=>{
                int w=route.ClientSize.Width;
                for(int i=0;i<3;i++)steps[i].SetBounds(i*w/3,0,(i+1)*w/3-i*w/3-Px(2),route.ClientSize.Height);
            };
            ui.Add(36,route);
            tool=List(Commands.Tools);tool.SelectedIndex=Commands.AutoPoint;ui.Add(31,tool);toolHint=ui.TextRow(Commands.Tips[Commands.AutoPoint],43);
            ui.Title("新特征名称");
            other=List();other.DropDownStyle=ComboBoxStyle.DropDown;other.MaxLength=100;
            other.AccessibleName="新特征名称";other.DropDownWidth=Px(300);
            other.IntegralHeight=false;other.DropDownHeight=Px(360);
            tips.SetToolTip(other,"输入 thum 或 dip 自动筛选。用 ↑ ↓ 选择，回车确认。也可输入自定义名称。");
            ui.Add(32,other);
            var kinds=new[]{"基准点 .d","辅助点 .p1","辅助点 .p2"};
            for(int i=0;i<kinds.Length;i++){
                int role=i;
                var option=new RadioButton{Text=kinds[i],Checked=i==0,Font=Theme.Font(Px(13)),AutoSize=false};
                option.CheckedChanged+=(o,e)=>{if(option.Checked){pointRole=role;LoadToolNames();ToolDetails();}};
                pointKinds.Controls.Add(option);
            }
            pointKinds.Resize+=(o,e)=>{
                int w=pointKinds.ClientSize.Width;
                for(int i=0;i<3;i++)pointKinds.Controls[i].SetBounds(w*i/3,0,w*(i+1)/3-w*i/3,pointKinds.ClientSize.Height);
            };
            ui.Add(32,pointKinds);

            toolDirection=ui.TextRow("方向参照",24,true);
            manualDirections=Check("手动选择两个方向",true);ui.Add(29,manualDirections);
            manualOrder=new AxisPicker(scale,tips);ui.Add(98,manualOrder);
            toolSrc=List();toolSign=List("+X","−X","+Y","−Y","+Z","−Z","指向 A（先 A 再 B）","指向 B（先 B 再 A）");toolSign.SelectedIndex=6;
            ui.Add(33,toolSrc);ui.Add(33,toolSign);
            axisHelp=ui.TextRow("",52);
            AddPicks(ui,2);
            advance=Check("创建后进入本关节下一步",true);ui.Add(32,advance);
            doTool=ButtonOf("创建特征",BuildTool,true);ui.Add(42,doTool);
            nextLink=ButtonOf("选择下一个关节",StartNextLink);ui.Add(35,nextLink);
            clearTool=ButtonOf("清空当前选择",ClearCurrentTool);ui.Add(36,clearTool);
            ui.Add(36,ButtonOf("查看使用说明",()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("notepad.exe","\""+Path.Combine(Path.GetDirectoryName(typeof(WorkspacePanel).Assembly.Location),"使用说明.txt")+"\""))));
            manualDirections.CheckedChanged+=(o,e)=>ToolDetails();
            other.TextChanged+=(o,e)=>{if(!fillingNames)ToolDetails();};
            other.TextUpdate+=(o,e)=>FilterToolNames();
            other.DropDownClosed+=(o,e)=>RestoreToolNamesSoon();
            other.Leave+=(o,e)=>RestoreToolNamesSoon();
            other.DropDown+=(o,e)=>{
                if(!fillingNames&&other.Items.Count==0&&allToolNames!=null)
                    other.Items.AddRange(allToolNames);
            };
            other.KeyDown+=ToolNameKeys;
            other.SelectionChangeCommitted+=(o,e)=>{if(tool.SelectedIndex==5)AxisDefault();};
            tool.SelectedIndexChanged+=(o,e)=>ToolMode();ToolMode();
        }
        void ToolMode(){
            int mode=tool.SelectedIndex;
            if(mode==4)RestoreToolDirections();
            else toolPicks.Reset();
            clearTool.Text=mode==4?"清除两个方向，保留原点":"清空当前选择";
            int stage=mode==4?1:mode==5?2:0;
            for(int i=0;i<3;i++)Theme.ActionStyle(steps[i],stage==i);
            var ui=pages[2];
            ui.ShowRow(pointKinds,FeatureNames.IsCenter(mode));
            ui.ShowRow(toolDirection,mode==4||mode==5);
            ui.ShowRow(toolSign,mode==5);ui.ShowRow(axisHelp,mode==5);
            previewPoint=null;
            doTool.Enabled=!showingCommand&&mode!=Commands.AutoPoint;
            Theme.ActionStyle(doTool,doTool.Enabled);
            doTool.Text=showingCommand?"原生命令中 · 暂停创建":"创建"+Commands.Tools[mode];
            ShowAutoPoint(null);
            LoadToolNames();
            if(mode==5)AxisDefault();
            ToolDetails();
        }
        void ToolDetails(){
            int mode=tool.SelectedIndex;
            bool byHand=mode==4&&manualDirections.Checked;
            var ui=pages[2];
            ui.ShowRow(manualDirections,mode==4&&frames.Count!=0);
            ui.ShowRow(toolSrc,(mode==5&&frames.Count>0)||(mode==4&&!byHand));
            ui.ShowRow(manualOrder,mode==4);
            manualOrder.UseTemplate(!byHand);
            string root=FeatureNames.Root(mode,pointRole,other.Text.Trim());
            if(mode!=Commands.AutoPoint)toolHint.Text=Commands.Tips[mode];
            if(mode==3&&root!=null)
                toolHint.Text="直接将本关节的 .p1 投影到 .plane。也可以按 Ctrl 自选一个点和一个基准面。";
            if(mode==4){
                toolDirection.Text=byHand?"选两根轴，自动计算第三轴":"复用坐标系，可调整轴向";
                toolHint.Text=byHand?"单击基准点设原点，再逐个点面或直边。换点只替换原点，改方向先点该轴的「清除」。":
                    "单击基准点可更换原点。下方选择方向参照。";
                if(byHand&&lastDirections!=null&&lastDirections.Template==null)
                    toolHint.Text="换点只改原点。标有「沿用」的方向来自上个坐标系，点该轴的「清除」可重选。";
                if(showingCommand)toolHint.Text="下方可预设助手方向。请先退出 SW 原生命令，再在模型上选择两个方向。";
            }
            if(mode==5){
                toolDirection.Text="基准轴正方向";
                toolHint.Text=root!=null?"默认用本关节的 .p1 和 .p2 建轴。也可按 Ctrl 依次手选两个基准点。":Commands.Tips[mode];
                axisHelp.Text="A、B 对应 .p1、.p2，手选时按选择顺序。先选的参照点为轴正向端。";
            }
            bool end=mode==5||(mode==4&&root==Standard.Palm);
            ui.ShowRow(nextLink,end);
            ui.ShowRow(advance,!end&&root!=null);
            if(root!=null&&!end){
                int next=FeatureNames.NextStep(mode,pointRole,root);
                advance.Text="创建后进入下一步  ·  "+(next==mode?"辅助点 .p2":Commands.Tools[next]);
            }
        }
        void AxisDefault(){
            // Explicit point order works even if the model has no coordinate systems yet.
            toolSign.SelectedIndex=6;
            string root=FeatureNames.Root(5,0,other.Text.Trim());
            var rule=Standard.Joints(false,true).FirstOrDefault(x=>x.Name==root);
            if(rule==null)return;
            bool local=rule.Local||(Sample&&rule.IsThumbLocal);
            string frame=(local?root:Standard.Palm)+".zb";
            string signText=rule.Sign(Sample);
            if(!frames.Contains(frame))frame=root+".zb";
            if(!frames.Contains(frame))return;
            toolSrc.SelectedItem=frame;toolSign.SelectedIndex=Array.IndexOf(signs,signText);
        }
        void ContinueJoint(int mode,int role,string root){
            if(!advance.Checked||root==null)return;
            int next=FeatureNames.NextStep(mode,role,root);
            if(next<0)return;
            if(next==mode)((RadioButton)pointKinds.Controls[2]).Checked=true;
            else {
                tool.SelectedIndex=next;
                if(FeatureNames.IsCenter(mode)&&role==2)((RadioButton)pointKinds.Controls[0]).Checked=true;
            }
        }
        void StartNextLink(){
            if(lastDirections==null)manualOrder.Restore(null);
            ((RadioButton)pointKinds.Controls[0]).Checked=true;
            tool.SelectedIndex=Commands.AutoPoint;other.SelectedIndex=-1;other.Text="";
            other.Focus();other.DroppedDown=true;
        }
        string lastModel="";
        Rule Current {get{return joint.SelectedItem as Rule;}}
        bool Sample {get{return model.Text.Trim()=="O6I · 右手样本";}}
        string Signed {get{return signs[sign.SelectedIndex];}}
        void Reload(){
            DetachSelections();ForgetDirections();
            autoSave.Checked=false;ClearOptions();custom=null;c=null;reader=null;frames.Clear();
            ShowAutoPoint(null);
            foreach(var box in pickBoxes)box.Present("当前参照",new PickRow[0],"等待连接",false);
            record.Text="重新拾取自定义方向，或在关节页选择已有坐标系。";
            banner.Text="未连接装配体";
            var ctx=new Cad(sw);ctx.CheckActive(false);
            c=ctx;reader=new PickReader(c);banner.Text=ctx.Doc.GetTitle()+"  /  "+ctx.Config;
            tips.SetToolTip(banner,ctx.Path);
            bool was=sw.CommandInProgress;
            int runningId;
            bool canSpeedUp=!was&&PickReader.ActiveCommand(sw,out runningId).Length==0;
            try{
                if(canSpeedUp)sw.CommandInProgress=true;
                frames=ctx.Features().Where(f=>f.GetTypeName2()=="CoordSys").Select(f=>f.Name).ToList();
            }finally{if(canSpeedUp)sw.CommandInProgress=was;}
            LoadFrames();LoadList();
            AttachSelections();
            Notify(frames.Count==0?"可以在「独立工具」直接创建基准点，或到「掌根与方向」建立掌根。":"只选这只手上有的关节，其他可以跳过。");
        }
        void LoadFrames(){
            src.Items.Clear();toolSrc.Items.Clear();
            if(custom!=null)src.Items.Add(Temp);
            src.Items.AddRange(frames.ToArray());toolSrc.Items.AddRange(frames.ToArray());
            if(frames.Count>0){int k=frames.IndexOf("hand_base_link.zb");toolSrc.SelectedIndex=Math.Max(0,k);src.SelectedItem=toolSrc.SelectedItem;}
            else if(custom!=null)src.SelectedIndex=0;
            manualDirections.Checked=true;
            if(tool.SelectedIndex==5)AxisDefault();
            ToolDetails();
        }
        void LoadList(){
            lastModel=model.Text.Trim();
            var old=Current;
            updating=true;
            try{
                joint.Items.Clear();
                var list=Standard.Joints(Sample,thumbRoll.Checked);
                joint.Items.AddRange(list.ToArray());
                int index=old==null?-1:list.FindIndex(r=>r.Name==old.Name);
                if(index<0)index=list.FindIndex(x=>x.Name==(old!=null&&old.Name==Standard.ThumbRoll?"thumb_cmc_yaw":"index_dip"));
                joint.SelectedIndex=Math.Max(0,index);
            }finally{updating=false;}
            ChangeRule();
        }
        void ChangeRule(){
            if(Current==null)return;
            updating=true;
            try{
                var rule=Current;name.Text=rule.Name;var opts=Settings.Get(model.Text.Trim(),rule.Name);
                basis.SelectedIndex=rule.Local||Sample&&rule.IsThumbLocal?1:0;
                sign.SelectedIndex=Array.IndexOf(signs,rule.Sign(Sample));
                string want="hand_base_link.zb";
                if(Sample&&rule.IsThumbLocal){
                    want=frames.FirstOrDefault(n=>n=="thumb_ip.zb"||n=="thumb_cmc_pitch.zb")??(custom!=null?Temp:"");
                }
                if(opts!=null){
                    int a=Array.IndexOf(signs,opts[0]);if(a>=0)sign.SelectedIndex=a;
                    basis.SelectedIndex=opts[1]=="palm"?0:1;want=opts[2];
                }
                src.SelectedIndex=src.Items.IndexOf(want);
                if(src.SelectedIndex<0 && custom!=null && want==Temp)src.SelectedItem=Temp;
                Explain();CheckState();
            }finally{updating=false;}
        }
        bool ExceptionRule(){
            return Current!=null&&(Current.DefaultSign!=Signed||Current.Local!=(basis.SelectedIndex==1));
        }
        void Explain(){
            if(Current==null||sign.SelectedIndex<0)return;
            bool diff=ExceptionRule();
            info.ForeColor=diff?Theme.Amber:Theme.Muted;
            info.Text=diff?"方向与通用设置不同，预览时请核对。":"建轴时保留两圆心连线的实际倾角。";
            if(src.SelectedIndex<0){info.ForeColor=Theme.Amber;info.Text="请选择方向模板，或在「掌根与方向」拾取。";}
        }

        void SaveChoice(bool reset){
            Ready();G.Check(Current!=null&&model.Text.Trim()!="","请选择关节和型号。");
            if(!reset)G.Check(src.SelectedIndex>=0&&src.Text!=Temp&&Signed!="AB"&&Signed!="BA","保存规则时请选择已有坐标系和带符号的轴。");
            if(!reset && Theme.Alert(this,"保存到当前用户的「"+model.Text.Trim()+"」？\n"+Current.Name+"  "+src.Text+"  "+basis.Text+"  "+Signed+
               "\n同名型号会复用这条规则。","保存关节方向",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            Settings.Set(model.Text.Trim(),Current.Name,reset?null:Signed,basis.SelectedIndex==0?"palm":"local",src.Text);
            ChangeRule();Notify(reset?"已恢复该型号的默认规则。":"方向规则已保存到本机。");
        }
        void CheckState(){
            if(c==null)return;
            c.CheckActive(false);string n=name.Text.Trim();
            var missing=new[]{n+".d",n+".zb",n}.Where(k=>c.Find(k)==null).ToArray();
            report.Text=missing.Length==0?"已有点、坐标系和轴，可核对":missing.Length==3?"待创建  ·  6 个原生特征":"已存在部分特征，请用独立工具补全";
            make.Text=missing.Length==0?"核对现有关节":"预览并创建关节";
        }
        void Inspect(){
            Ready();CheckState();
            string n=name.Text.Trim();var p=c.Find(n+".d");var m=c.Find(n+".zb");var a=c.Find(n);
            var lines=new List<string>();
            if(p!=null&&p.GetTypeName2()=="RefPoint"){
                lines.Add("基准点   "+p.Name);lines.Add("装配位置 (mm)   "+G.Vector(G.Point(p),1000));
                lines.Add("点参照   "+string.Join("、",(((IRefPointFeatureData)p.GetDefinition()).Selections as object[]??new object[0]).OfType<IFeature>().Select(x=>x.Name)));
            }
            if(m!=null&&m.GetTypeName2()=="CoordSys"){
                var mat=c.Matrix(m.Name);lines.Add("\n坐标系   "+m.Name);
                foreach(int i in new[]{0,1,2})lines.Add("XYZ"[i]+"   "+G.Vector(G.Slice(mat,3*i)));
                if(p!=null&&p.GetTypeName2()=="RefPoint")lines.Add("原点偏差   "+G.Mm(G.Distance(G.Point(p),G.Slice(mat,9)))+" mm");
            }
            if(a!=null&&a.GetTypeName2()=="RefAxis"){
                var ends=G.Axis(a);var v=G.Unit(G.Minus(ends,G.Slice(ends,3)));
                lines.Add("\n轴参照   "+string.Join("、",((a.GetParents() as object[])??new object[0]).OfType<IFeature>().Select(f=>f.Name)));
                lines.Add("间距   "+G.Mm(G.Distance(ends,G.Slice(ends,3)))+" mm");
                if(m!=null&&m.GetTypeName2()=="CoordSys")lines.Add("局部正向   "+G.Vector(G.Local(v,c.Matrix(m.Name))));
            }
            Theme.Alert(this,lines.Count==0?"该名称没有对应的基准特征。":string.Join("\n",lines),"核对现有特征  ·  "+n);
        }
        void ClearOptions(){
            first=null;options.Clear();choice.Enabled=false;choice.Items.Clear();
            choice.Items.Add("两条圆边已选时，可直接预览");choice.SelectedIndex=0;
        }
        void Suggest(){
            Ready();var items=c.Selected();
            G.Check(items.Length==1&&items[0] is IEdge,"先在图形区选一条圆边，再查找另一侧。");
            ClearOptions();var e=new Ring((IEdge)items[0]);
            Notify("正在同一实体查找同轴圆边，分段圆弧会归并。");
            bool was=sw.CommandInProgress;
            try{
                sw.CommandInProgress=true;
                var set=e.Opposites();
                G.Check(set.Count>0,"没有合适的相邻平面组合，请手动选两条圆边。");
                first=c.Save(e.Edge);choice.Items.Clear();
                foreach(var x in set){
                    options.Add(c.Save(x.Edge));
                    var delta=G.Minus(x.Center,e.Center);
                    choice.Items.Add((options.Count==1?"推荐":"候选 "+options.Count)+"  ·  "+x.Label+"  /  间距 "+G.Mm(G.Norm(delta))+" mm");
                }
                choice.Enabled=true;choice.SelectedIndex=0;Highlight();
            }finally{sw.CommandInProgress=was;}
        }
        void Highlight(){
            if(first==null||choice.SelectedIndex<0)return;
            Ready();var otherEdge=options[choice.SelectedIndex].Get();c.Clear();c.Select(first.Get(),0);c.Select(otherEdge,0);
            c.Doc.GraphicsRedraw2();
            Notify("已高亮两条圆边。共 "+options.Count+" 组候选，请核对位置，必要时改选。");
        }
        void CreateJoint(){
            Ready();G.Check(Current!=null,"请选择一个关节。");
            string n=name.Text.Trim();
            if(c.Find(n)!=null&&c.Find(n+".d")!=null&&c.Find(n+".zb")!=null){Inspect();return;}
            G.Check(model.Text.Trim()==lastModel,"请先按回车确认型号。");
            G.Check(src.SelectedIndex>=0,"先在方向下拉框选择已有坐标系，或到「掌根与方向」拾取方向。");
            G.Check(src.Text!=Temp||custom!=null,"请重新拾取方向。");
            G.Check(!Sample||!Current.IsThumbLocal||src.Text!="hand_base_link.zb","O6I 拇指俯仰和指尖请先指定局部方向。");
            bool anchor=basis.SelectedIndex==0 && sign.SelectedIndex<6;
            var plan=c.Plan(c.Selected(),n,src.Text,Signed,src.Text==Temp?custom:null,anchor);
            c.ValidateName(plan.Names);
            bool exception=ExceptionRule()||n!=Current.Name;
            string msg=exception?"通用设置为 "+Current.Name+" / "+(Current.Local?"相对本关节":"相对掌根")+" "+Current.DefaultSign+"。此次为 "+n+" / "+basis.Text+" "+Signed+"，请核对。":
                "将按两侧平面建立中间面，投影第一参照点，创建坐标系与定向轴。已有特征保持不变。";
            Cursor=Cursors.Default;
            using(var review=new Review(plan,msg,false,exception))if(review.ShowDialog(this)!=DialogResult.OK){Notify("已取消，没有创建特征。");return;}
            Notify("正在创建并核对 "+n+"，请保持当前装配体。");
            plan.Make(hide.Checked);
            AfterCreation("完成 "+n+"，点、坐标系和轴端点已核对。",plan.Names);
            AddFrame(n+".zb");ClearOptions();CheckState();
        }
        void AfterCreation(string text,params string[] created){
            if(reader!=null)reader.Invalidate();
            if(autoSave.Checked)SaveCreated(text);
            else Notify(text+"  请记得保存。");
            // Post-commit feedback is deliberately outside Cad.Work: a selection
            // or scrolling failure must never roll back the new features.
            try{
                TreeSelection.Show(c,created);
            }catch(Exception e){
                Notify(status.Text+"  特征树未自动选中。"+e.Message,true);
            }
        }
        void SaveCreated(string text){
            try{
                c.CheckActive();
                G.Check(!String.IsNullOrWhiteSpace(c.Path),"装配体尚无路径，请手动另存。");
                Notify("正在保存 "+c.Doc.GetTitle()+"，请勿切换文件。");
                int errors=0,warnings=0;
                bool ok=c.Doc.Save3(1,ref errors,ref warnings);
                G.Check(ok&&errors==0&&!c.Doc.GetSaveFlag()&&File.Exists(c.Path),
                    "未能确认落盘，请手动检查并保存。错误 "+errors+"，警告 "+warnings);
                Notify(text+" 已保存。"+(warnings!=0?" 警告 "+warnings:""),warnings!=0);
            }catch(Exception e){Notify("特征已生成。"+e.Message,true);}
        }
        void AddFrame(string n){
            if(frames.Contains(n))return;
            frames.Add(n);src.Items.Add(n);toolSrc.Items.Add(n);
            if(toolSrc.SelectedIndex<0)toolSrc.SelectedIndex=0;
            ToolDetails();
        }
        void RecordDirections(){
            Ready();var arr=CoordinateInputs(1,null,true);
            G.Check(arr.Length==2,"请只选两个方向参照。");
            custom=c.Manual(arr[0],arr[1],orientation.Order,orientation.FirstFlip,orientation.SecondFlip);
            if(!src.Items.Contains(Temp))src.Items.Add(Temp);src.SelectedItem=Temp;
            record.Text="已记录  ·  "+custom.Mode+"\n可切换到关节页使用。";
            c.Clear();palmPicks.ClearDirections();ClearOptions();ShowPage(0);Explain();Notify(record.Text);
        }
        void BuildOrigin(){
            Ready();string key=baseName.Text.Trim();
            var selected=CoordinateInputs(1,null);
            Commands.Base(c,key,selected,orientation.Order,orientation.FirstFlip,orientation.SecondFlip,true);
            RememberDirections(1,key+".zb");
            AfterCreation("已创建 "+key+".zb，可在关节页复用。",
                selected[0] is IFeature?new[]{key+".zb"}:new[]{key+".d",key+".zb"});
            AddFrame(key+".zb");src.SelectedItem=key+".zb";ClearOptions();Explain();
        }
        void BuildTool(){
            Ready();string key=other.Text.Trim();
            G.Check(key.Length!=0,"请先下拉选择新特征名称，或输入完整名称。");
            int mode=tool.SelectedIndex,role=pointRole;
            string root=FeatureNames.Root(mode,role,key);
            bool manual=mode==4&&manualDirections.Checked;
            var picks=mode==4?CoordinateInputs(2,root):Commands.ResolveJoint(c,mode,root,c.Selected(mode),manual);
            if(mode==Commands.AutoPoint)ConfirmAutoPoint(picks);
            if((mode==4&&!manual)||(mode==5&&toolSign.SelectedIndex<6))
                G.Check(toolSrc.SelectedIndex>=0,"请选择已有方向，或指定两点的顺序。");
            var msg=Commands.Independent(c,mode,picks,key,toolSrc.Text,signs[toolSign.SelectedIndex],
                manual?manualOrder.Order:null,manualOrder.FirstFlip,manualOrder.SecondFlip,manualOrder.Order);
            if(mode==4)RememberDirections(2,key);
            ShowAutoPoint(null);
            AfterCreation(msg,key);
            if(mode==4)AddFrame(key);
            ClearOptions();ContinueJoint(mode,role,root);CheckState();
        }
    }
}
