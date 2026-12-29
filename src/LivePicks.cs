using System;
using System.Linq;
using System.Windows.Forms;

namespace HandDatum {
    public sealed partial class WorkspacePanel {
        readonly Timer watch=new Timer{Interval=450};
        readonly PickBox[] pickBoxes=new PickBox[3];
        PickReader reader;
        int activePage;
        bool reading,initialPicks=true,showingCommand;
        Button clearTool;
        void AddPicks(Sheet sheet,int page){
            var box=pickBoxes[page]=new PickBox(scale,tips);
            if(page>0)box.ClearAxis+=axis=>Run(()=>ClearCoordinate(page,axis));
            sheet.Add(box.Present("当前参照",new PickRow[0],"等待模型选择",false),box);
        }
        void Present(int page,string caption,PickRow[] rows,string note,bool warning,CoordinatePicks capture=null){
            if(IsDisposed||Disposing||activePage!=page)return;
            var box=pickBoxes[page];
            int h=box.Present(caption,rows,note,warning,capture==null?null:capture.Order,capture==null?-1:capture.Pending);
            pages[page].RowHeight(box,h);
        }
        void ConnectPicks(){
            watch.Tick+=(o,e)=>RefreshPicks();
            if(sw!=null)watch.Start();
            manualOrder.Changed+=RefreshPicks;
            orientation.Changed+=RefreshPicks;
        }
        void FollowOpenCoordinate(Pick[] selected){
            var origin=selected.FirstOrDefault(p=>p.Mark==1&&p.Kind=="point");
            if(origin==null)return;
            var root=FeatureNames.Root(0,0,origin.Name);
            if(root==null)return;
            tool.SelectedIndex=4;
            other.SelectedItem=root+".zb";
        }
        void RefreshPicks(){
            if(c==null||reader==null||busy||reading||updating||fillingNames||IsDisposed||Disposing||!Visible||!IsHandleCreated)return;
            Form form=FindForm();
            if(form!=null&&form.WindowState==FormWindowState.Minimized)return;
            var ctx=reader;int page=activePage;
            try{
                reading=true;
                var selected=ctx.Read(page==2?tool.SelectedIndex:-1);
                if(ctx!=reader||page!=activePage||IsDisposed||Disposing)return;
                if(initialPicks){
                    initialPicks=false;
                    if(ctx.Native&&page==2)FollowOpenCoordinate(selected);
                }
                bool locked=ctx.Command.Length>0;
                if(locked!=showingCommand){
                    showingCommand=locked;
                    clearTool.Enabled=doTool.Enabled=make.Enabled=!locked;
                    Theme.ActionStyle(doTool,!locked);
                    doTool.Text=locked?"原生命令中 · 暂停创建":"创建"+Commands.Tools[tool.SelectedIndex];
                    ToolDetails();
                    if(locked)Notify("当前为 SW「"+ctx.Command+"」命令。选轴与翻转仅预设给助手。请先退出原生命令，再选参照并创建。",true);
                    else Notify("已回到助手。请核对下方参照。");
                }
                if(page==2&&tool.SelectedIndex==Commands.AutoPoint){
                    ShowAutoPoint(locked?null:selected);
                    if(!locked){watch.Interval=450;return;}
                }
                string title=locked?"SOLIDWORKS · "+ctx.Command+"（只读）":"当前参照  ·  手选 "+selected.Length+" 项";
                int mode=page==2?tool.SelectedIndex:page==0?6:7;
                if(mode<0)return;
                string root=page==2?FeatureNames.Root(mode,pointRole,other.Text.Trim()):null;
                var picker=page==1?orientation:manualOrder;
                string axes=picker.Order;
                CoordinatePicks capture=null;
                PickRow[] rows;
                if(!locked&&(mode==4||mode==7)){
                    var saved=CaptureCoordinates(page,selected);
                    if(page==1||manualDirections.Checked){
                        capture=saved;
                        rows=PickMap.Assigned(saved,page==1,root,picker.FirstFlip,picker.SecondFlip,ctx.Find);
                        title=saved.Pending<0?"当前参照  ·  方向已选":"当前参照  ·  下一项 "+"XYZ"[saved.Pending]+" 轴";
                        if(page==1&&takeFace.Checked)title="当前参照  ·  请选择原点所在的面";
                    }else{
                        rows=PickMap.Rows(4,axes,false,root,toolSrc.Text,picker.FirstFlip,picker.SecondFlip,
                            saved.Origin==null?new Pick[0]:new[]{saved.Origin},ctx.Find);
                        title="当前参照  ·  复用坐标系";
                    }
                }else rows=ctx.Native?PickMap.Native(selected):
                    PickMap.Rows(locked?8:mode,axes,manualDirections.Checked,root,toolSrc.Text,
                        picker.FirstFlip,picker.SecondFlip,selected,ctx.Find);
                bool error=rows.Any(r=>r.State=="error");
                string note="";
                if(rows.Length==0)note="在模型中选择点、面或边。";
                var pos=rows.FirstOrDefault(r=>r.Item!=null&&r.Item.Kind=="point"&&(r.Label=="原点"||rows.Length==1));
                if(pos!=null)note=Pick.Position(pos.Item.Vector);
                if(!locked&&(mode==4||mode==7)&&rows.Length>=4&&rows[1].Label=="X 轴"){
                    var flipped=string.Join("、",Enumerable.Range(0,3).Where(picker.Flipped).Select(i=>"XYZ"[i].ToString()));
                    if(flipped.Length>0)title+="  ·  反向 "+flipped;
                }
                if(!locked&&mode==0&&rows.Length==1&&rows[0].State=="manual")note="圆心  "+Pick.Position(rows[0].Item.Vector);
                if(!locked&&mode==5&&rows.Length==2&&rows.All(r=>r.Item!=null&&r.Item.Kind=="point")){
                    string signed=signs[toolSign.SelectedIndex];
                    try{
                        var m=signed=="AB"||signed=="BA"?null:c.Matrix(toolSrc.Text);
                        bool swap=G.Swap(rows[0].Item.Vector,rows[1].Item.Vector,m,signed);
                        note="正向端  "+rows[swap?1:0].Text;
                    }catch(InvalidOperationException ex){note=ex.Message;error=true;}
                }
                if(error&&rows.Any(r=>r.State=="error")){
                    var first=rows.First(r=>r.State=="error");
                    note=first.Label+"  "+first.Text;
                }
                if(ctx==reader&&page==activePage)Present(page,title,rows,note,error,capture);
                watch.Interval=capture!=null?(selectionEvents==null?120:260):450;
            }catch(Exception ex){
                if(IsDisposed||Disposing||ctx!=reader)return;
                if(page==2)ShowAutoPoint(null);
                string explain=ex is InvalidOperationException?ex.Message:"SOLIDWORKS 正忙，稍后自动更新。";
                Present(page,"暂时无法读取选择",new PickRow[0],explain,true);
                watch.Interval=950;
            }finally{reading=false;}
        }
    }
}
