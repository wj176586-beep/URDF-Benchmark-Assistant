using System;
using System.Linq;
using System.Windows.Forms;
using SolidWorks.Interop.sldworks;

namespace HandDatum {
    public sealed partial class WorkspacePanel {
        readonly CoordinatePicks toolPicks=new CoordinatePicks(),palmPicks=new CoordinatePicks();
        DirectionPreset lastDirections;
        CheckBox takeFace;
        DAssemblyDocEvents_Event selectionEvents;
        bool selectionQueued;

        // Called only after the writer has checked the new coordinate system.
        // The two-point axis tool uses the same combo box for a different purpose.
        void RememberDirections(int page,string name){
            bool palm=page==1;
            var picks=palm?palmPicks:toolPicks;
            var picker=palm?orientation:manualOrder;
            string template=palm||manualDirections.Checked?null:toolSrc.Text;
            lastDirections=new DirectionPreset(name,picker.Order,picker.FirstFlip,picker.SecondFlip,picks,template);
            picks.Restore(lastDirections);
            if(palm){
                takeFace.Checked=false;
                if(tool.SelectedIndex==4&&manualDirections.Checked&&toolPicks.Origin==null&&
                    toolPicks.Ordered().All(p=>p==null))RestoreToolDirections();
            }
        }
        void RestoreToolDirections(){
            if(lastDirections==null)return;
            toolPicks.Restore(lastDirections);
            manualOrder.Restore(lastDirections);
            // Use the original template, not the new (already flipped) frame.
            if(lastDirections.Template!=null)
                toolSrc.SelectedIndex=toolSrc.Items.IndexOf(lastDirections.Template);
            manualDirections.Checked=lastDirections.Template==null;
        }
        void ForgetDirections(){
            lastDirections=null;
            toolPicks.Reset();palmPicks.Reset();takeFace.Checked=false;
            manualOrder.Restore(null);orientation.Restore(null);
            manualDirections.Checked=true;
        }

        void DetachSelections(){
            var old=selectionEvents;selectionEvents=null;
            if(old==null)return;
            try{old.NewSelectionNotify-=OnSelectionChanged;}catch(Exception){}
        }
        void AttachSelections(){
            try{
                selectionEvents=(DAssemblyDocEvents_Event)c.Doc;
                selectionEvents.NewSelectionNotify+=OnSelectionChanged;
            }catch(Exception){selectionEvents=null;} // Timer fallback for hosts without events.
        }
        int OnSelectionChanged(){
            // Never call into SW from inside a SW notification.
            if(!IsHandleCreated||Disposing||IsDisposed||busy||selectionQueued)return 0;
            try{
                selectionQueued=true;
                BeginInvoke((Action)(()=>{
                    selectionQueued=false;
                    if(!IsDisposed&&(activePage==1||(activePage==2&&tool.SelectedIndex==4)))RefreshPicks();
                }));
            }catch(InvalidOperationException){selectionQueued=false;}
            return 0;
        }
        CoordinatePicks CaptureCoordinates(int page,Pick[] selected){
            bool palm=page==1;
            var saved=palm?palmPicks:toolPicks;
            saved.Order=(palm?orientation:manualOrder).Order;
            if(saved.Read(selected,palm||manualDirections.Checked,palm,palm&&takeFace.Checked)&&palm)
                takeFace.Checked=false;
            return saved;
        }
        void ClearCoordinate(int page,int axis){
            if(activePage!=page||showingCommand||(page==2&&tool.SelectedIndex!=4))return;
            var saved=page==1?palmPicks:toolPicks;
            saved.Order=(page==1?orientation:manualOrder).Order;
            var prior=axis<0?saved.Ordered():new[]{saved.Axis(axis)};
            if(c!=null){
                Ready();
                var selected=reader.Read();
                G.Check(reader.Command.Length==0,"请先退出 SOLIDWORKS 原生命令。");
                // Only release matching directions. Never clear a point or an
                // unrelated model selection when the user clears one row.
                var indexes=TreeSelection.Inputs(c.Sel,c.Sel.GetSelectedObjectCount2(-1),false,-1);
                if(indexes.Length==selected.Length){
                    for(int j=indexes.Length-1;j>=0;j--){
                        if(!prior.Any(p=>CoordinatePicks.Same(p,selected[j])))continue;
                        int index=indexes[j];
                        var obj=c.Sel.GetSelectedObject6(index,-1);
                        if((obj is IFace2||obj is IEdge)&&selected[j].Key!=null&&
                            Convert.ToBase64String(c.Save(obj).Key)==selected[j].Key)
                            c.Sel.DeSelect2(index,-1);
                    }
                }
            }
            if(axis<0)saved.ClearDirections();else saved.Clear(axis);
            if(page==1)takeFace.Checked=false;
            if(page==2&&!manualDirections.Checked)manualDirections.Checked=true;
            string next=saved.Pending<0?"":"下一次点面或直边填入 "+"XYZ"[saved.Pending]+" 轴。";
            Notify((axis<0?"已清除方向，保留原点。":"已清除 "+"XYZ"[axis]+" 轴。")+next);
            if(reader!=null&&IsHandleCreated)BeginInvoke((Action)RefreshPicks);
        }
        void ClearCurrentTool(){
            if(tool.SelectedIndex==4){ClearCoordinate(2,-1);return;}
            Ready();c.Clear();ClearOptions();ShowAutoPoint(null);Notify("已清空几何选择。");
        }
        object ResolvePick(Pick p,string slot){
            G.Check(p!=null,"请先选择"+slot+"。");
            if(p.Kind=="point"){
                var f=c.Need(p.Name,"RefPoint");
                G.Check(f.GetID()==p.FeatureId,"原点已变化，请重新点选基准点。");
                return f;
            }
            G.Check(!string.IsNullOrEmpty(p.Key),slot+"参照无法定位，请清除该项后重选。");
            var entity=new Link{Owner=c,Key=Convert.FromBase64String(p.Key)}.Get();
            G.Check(entity is IFace2||entity is IEdge,slot+"参照已失效，请重新选择。");
            return entity;
        }
        object[] CoordinateInputs(int page,string root,bool directionsOnly=false){
            var selected=reader.Read(4);
            G.Check(reader.Command.Length==0,"请先退出 SOLIDWORKS 原生命令。");
            var saved=CaptureCoordinates(page,selected);
            bool manual=page==1||manualDirections.Checked;
            object origin=null;
            if(!directionsOnly){
                if(saved.Origin!=null)origin=ResolvePick(saved.Origin,"原点");
                else if(page==2&&root!=null)origin=c.Need(root+".d","RefPoint");
                else throw new InvalidOperationException("请先单击一个基准点作为原点。");
            }
            if(!manual)return new[]{origin};
            if(saved.Pending>=0)throw new InvalidOperationException("请单击一个面或直边指定 "+"XYZ"[saved.Pending]+" 轴。");
            var refs=saved.Ordered();
            var dirs=new object[2];
            for(int k=0;k<2;k++){
                string slot=saved.Order[k]+" 轴";
                G.Check(refs[k].Kind=="flat"||refs[k].Kind=="line",slot+"需要平面或直边。请点该行的「清除」后重选。");
                dirs[k]=ResolvePick(refs[k],slot);
                Cad.AssertClose(Cad.Dir(dirs[k]),refs[k].Vector,3,1e-6,slot+"方向已变化，请清除该项后重选。");
            }
            return directionsOnly?dirs:new[]{origin,dirs[0],dirs[1]};
        }
    }
}
