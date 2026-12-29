using System;
using System.Linq;
using SolidWorks.Interop.sldworks;

namespace HandDatum {
    public sealed partial class WorkspacePanel {
        // The preview owns a persistent reference, never the live COM selection.
        Pick previewPoint;
        static string PointAction(Pick p){
            if(p==null)return null;
            switch(p.Kind){
            case "circle":return "圆弧中心点";
            case "flat":case "face":return "面中心点";
            case "line":return p.Midpoint==null?null:"直边中点";
            default:return null;
            }
        }
        void ShowAutoPoint(Pick[] selected){
            if(tool.SelectedIndex!=Commands.AutoPoint)return;
            previewPoint=null;
            int n=selected==null?0:selected.Length;
            var p=n==1?selected[0]:null;
            string action=PointAction(p);
            string help=Commands.Tips[Commands.AutoPoint],note="",label="参照";
            if(showingCommand){
                help="请先完成或退出 SOLIDWORKS 的原生命令。";
            }else if(n>1){
                help="已选 "+n+" 项。一次只取一个点，请只保留一条边或一个面。";
            }else if(p!=null){
                if(action==null){
                    help=p.Kind=="line"?"无法读取这条直边的端点，请换一条直边。":
                        "无法取点。请改选圆边、圆弧、直边或零件上的面。";
                }else if(string.IsNullOrEmpty(p.Key)){
                    help="未能确认所选参照，请解析组件后重选。";
                }else{
                    previewPoint=p;
                    if(p.Kind=="circle"){
                        label="圆边";help="已识别圆边或圆弧，将在圆心创建基准点。";
                        note="圆心  "+Pick.Position(p.Vector);
                    }else if(p.Kind=="line"){
                        label="直边";help="已识别直边，将在两个端点的中间创建基准点。";
                        note="中点  "+Pick.Position(p.Midpoint);
                    }else{
                        label="面";help="已识别"+(p.Kind=="flat"?"平面":"曲面")+"，将按 SOLIDWORKS 的面中心定义取点。";
                    }
                }
            }
            bool ready=previewPoint!=null;
            if(doTool.Enabled!=ready){doTool.Enabled=ready;Theme.ActionStyle(doTool,ready);}
            string title=showingCommand?"原生命令中 · 暂停创建":ready?"创建"+action:"创建基准点";
            if(doTool.Text!=title)doTool.Text=title;
            if(toolHint.Text!=help)toolHint.Text=help;
            if(showingCommand||activePage!=ToolsPage)return;
            var rows=n==0?new[]{new PickRow("参照","请选择一条边或一个面","empty")}:
                selected.Select((item,i)=>new PickRow(n>1?"选择 "+(i+1):label,item.Name,
                    ready?"manual":"error",item.Detail,item)).ToArray();
            Present(ToolsPage,ready?"当前参照  ·  "+action:"当前参照  ·  手选 "+n+" 项",rows,n>0&&!ready?help:note,n>0&&!ready);
        }
        void ConfirmAutoPoint(object[] picks){
            var preview=previewPoint;
            const string changed="选择已改变，请核对最新的取点提示，再点创建。";
            G.Check(preview!=null&&picks.Length==1&&(picks[0] is IFace2||picks[0] is IEdge),changed);
            byte[] id=c.Save(picks[0]).Key;
            var prior=Convert.FromBase64String(preview.Key);
            G.Check(prior.SequenceEqual(id)||c.Ext.IsSamePersistentID(prior,id)==1,changed);
            if(picks[0] is IFace2)G.Check(preview.Kind=="flat"||preview.Kind=="face",changed);
            else{
                var edge=(IEdge)picks[0];
                var curve=edge.GetCurve() as ICurve;
                G.Check(curve!=null&&((preview.Kind=="circle"&&curve.IsCircle())||
                    (preview.Kind=="line"&&curve.IsLine())),changed);
                if(preview.Kind=="line")Cad.AssertClose(preview.Midpoint,G.EdgeMidpoint(edge),3,G.Tol,changed);
                else Cad.AssertClose(preview.Vector,new Ring(edge).Center,3,G.Tol,changed);
            }
        }
    }
}
