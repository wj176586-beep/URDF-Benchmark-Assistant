using System;
using System.Globalization;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using SolidWorks.Interop.sldworks;

namespace HandDatum {
    // All calls stay on the creating STA. Poll the real selection list, never
    // ClearSelection, AccessSelections, or select an entity to discover its name.
    internal sealed class PickReader {
        readonly Cad c;
        readonly Dictionary<string,int> serials=new Dictionary<string,int>();
        readonly Dictionary<string,Pick> recent=new Dictionary<string,Pick>();
        DateTime expiry;
        int faces,edges;
        public bool Native {get;private set;}
        public string Command {get;private set;}
        public PickReader(Cad context){c=context;}
        public void Invalidate(){recent.Clear();}
        public static string ActiveCommand(ISldWorks sw,out int id){
            bool active;string title;
            sw.GetRunningCommandInfo(out id,out title,out active);
            return active?(string.IsNullOrWhiteSpace(title)?"当前命令":title):"";
        }
        public static void RequireIdle(ISldWorks sw){
            int id;string cmd=ActiveCommand(sw,out id);
            G.Check(cmd.Length==0,"请先完成或退出 SOLIDWORKS 中的「"+cmd+"」，再用助手操作。");
        }
        public Pick[] Read(int mode=-1){
            c.CheckActive(false);
            int id;
            Command=ActiveCommand(c.App,out id);
            Native=Command.Length>0&&(id==154||Command=="坐标系"||Command.Equals("Coordinate System",StringComparison.OrdinalIgnoreCase));
            if(DateTime.UtcNow>=expiry){Invalidate();expiry=DateTime.UtcNow.AddSeconds(2);}
            int n=c.Sel.GetSelectedObjectCount2(-1);
            var inputs=TreeSelection.Inputs(c.Sel,n,Command.Length!=0,mode);
            var result=new Pick[inputs.Length];
            int index=0;
            foreach(int i in inputs){
                var obj=c.Sel.GetSelectedObject6(i,-1);
                G.Check(obj!=null,"选择正在变化，等待读取。");
                int mark=Native?c.Sel.GetSelectedObjectMark(i):0;
                Pick p;
                if(obj is IFeature){
                    var f=(IFeature)obj;
                    if(!Native&&c.Sel.GetSelectedObjectsComponent4(i,-1)!=null)
                        p=new Pick{Kind="other",Name=f.Name,Detail="请使用装配体顶层基准。"};
                    else p=Feature(f);
                }else if(obj is IFace2||obj is IEdge)p=Entity(obj);
                else p=new Pick{Kind="other",Name="其他对象（类型 "+c.Sel.GetSelectedObjectType3(i,-1)+"）"};
                result[index++]=new Pick{Name=p.Name,Detail=p.Detail,Kind=p.Kind,Vector=p.Vector,Mark=mark,Key=p.Key,Midpoint=p.Midpoint,FeatureId=p.FeatureId};
            }
            G.Check(n==c.Sel.GetSelectedObjectCount2(-1),"选择正在变化，等待读取。");
            return result;
        }
        public Pick Find(string key){
            Pick result;
            if(recent.TryGetValue("name:"+key,out result))return result;
            var f=c.Find(key);
            if(f==null)return null;
            var suppressed=f.IsSuppressed2(1,null) as bool[];
            if(suppressed!=null&&suppressed.Length>0&&suppressed[0])return null;
            result=Feature(f);
            if(result.Kind=="frame")result.Vector=c.Matrix(key);
            recent["name:"+key]=result;
            return result;
        }
        static Pick Feature(IFeature f){
            var p=new Pick{Name=f.Name,Kind="other"};
            switch(f.GetTypeName2()){
            case "RefPoint":
                p.Kind="point";p.Vector=G.Point(f);p.FeatureId=f.GetID();
                p.Detail="基准点  "+p.Name+"\n"+Pick.Position(p.Vector);break;
            case "RefPlane":p.Kind="plane";p.Detail="基准面  "+p.Name;break;
            case "CoordSys":p.Kind="frame";p.Detail="坐标系  "+p.Name;break;
            case "RefAxis":p.Kind="axis";p.Detail="基准轴  "+p.Name;break;
            default:p.Detail=f.GetTypeName2()+"  "+p.Name;break;
            }
            return p;
        }
        static string ShortName(string path){
            string leaf=Regex.Replace(path.Split('/').Last(),"_+","…");
            return leaf.Length<=19?leaf:leaf.Substring(0,8)+"…"+leaf.Substring(leaf.Length-9);
        }
        Pick Entity(object o){
            bool face=o is IFace2;
            var reference=c.Ext.GetPersistReference3(o) as byte[];
            string key=reference!=null&&reference.Length>0?(face?"F":"E")+Convert.ToBase64String(reference):null;
            Pick p;
            if(key!=null&&recent.TryGetValue(key,out p))return p;
            var owner=((IEntity)o).GetComponent() as IComponent2;
            string path=owner==null?"装配体":owner.Name2;
            int serial=0;
            if(key!=null&&!serials.TryGetValue(key,out serial)){
                if(serials.Count>=1024)serials.Clear();
                serials[key]=serial=face?++faces:++edges;
            }
            string number=serial==0?"":" "+serial;
            string info;
            p=new Pick{Key=key==null?null:key.Substring(1)};
            if(face){
                var f=(IFace2)o;
                bool flat=((ISurface)f.GetSurface()).IsPlane();
                p.Kind=flat?"flat":"face";
                info=(flat?"平面":"曲面")+number+" · "+(f.GetArea()*1e6).ToString("0.###",CultureInfo.InvariantCulture)+" mm²";
                if(flat&&owner!=null)p.Vector=Cad.Dir(f);
            }else{
                var edge=(IEdge)o;var curve=(ICurve)edge.GetCurve();
                if(curve!=null&&curve.IsCircle()&&owner!=null){
                    var ring=new Ring(edge);p.Kind="circle";p.Vector=ring.Center;
                    info="圆边"+number+" · "+ring.Label;
                }else if(curve!=null&&curve.IsLine()){
                    p.Kind="line";info="直边"+number;
                    if(owner!=null){
                        p.Vector=Cad.Dir(edge);
                        // References for directions remain usable even if the endpoints cannot be read.
                        try{p.Midpoint=G.EdgeMidpoint(edge);}
                        catch(InvalidOperationException){}
                        catch(System.Runtime.InteropServices.COMException){}
                    }
                }else{p.Kind="edge";info="其他边"+number;}
            }
            p.Name=info+" · "+ShortName(path);
            p.Detail=info+"\n"+path;
            if(p.Vector!=null)p.Detail+="\n"+(p.Kind=="circle"?"圆心  "+Pick.Position(p.Vector):
                (face?"面法向  ":"边方向  ")+G.Vector(p.Vector));
            if(serial!=0)p.Detail+="\n编号仅用于本次连接中区分对象。";
            if(owner==null)p.Kind="other";
            if(key!=null)recent[key]=p;
            return p;
        }
    }
}
