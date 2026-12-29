using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Xml.Linq;
using SolidWorks.Interop.sldworks;
namespace HandDatum {
    public static class Commands {
        public const int AutoPoint=6;
        public static string[] Tools={"圆弧中心点","面中心点","中间基准面","投影基准点","坐标系","两点定向轴","自动识别取点 · 圆边 / 直边 / 面"};
        public static string[] Tips={
            "选一条圆边或圆弧。生成原生圆弧中心点。",
            "选一个面。使用 SOLIDWORKS 的面中心定义。",
            "按住 Ctrl 选两个平行的侧面。建立等距中间面。",
            "按住 Ctrl 选顶层基准点和基准面，顺序不限。",
            "选择一个已有基准点作为原点，再指定两个方向或复用方向。",
            "按 Ctrl 依次选两个顶层基准点。正向指向第一参照点。",
            "选一条圆边、直边或一个面，自动取圆心、直边中点或面中心。"
        };
        public static IFeature Take(object[] items,string type){
            var set=items.OfType<IFeature>().Where(o=>o.GetTypeName2()==type).ToList();
            G.Check(set.Count==1,type=="RefPoint"?"请选择一个顶层基准点。":"请选择一个顶层基准面。");return set[0];
        }
        static IFeature JointReference(Cad c,string name,string type){
            var f=c.Find(name);
            G.Check(f!=null&&f.GetTypeName2()==type,"找不到 "+name+"。请先建立它，或在模型中手动选择参照。");
            return f;
        }

        // A selection made by the user always takes precedence. No partial guessing.
        public static object[] ResolveJoint(Cad c,int mode,string root,object[] picks,bool manual){
            if(root==null)return picks;
            if(mode==3&&picks.Length==0)
                return new object[]{JointReference(c,root+".p1","RefPoint"),JointReference(c,root+".plane","RefPlane")};
            if(mode==4&&picks.Length==(manual?2:0)){
                if(manual&&picks.Any(p=>p is IFeature))return picks;
                return new object[]{JointReference(c,root+".d","RefPoint")}.Concat(picks).ToArray();
            }
            if(mode==5&&picks.Length==0)
                return new object[]{JointReference(c,root+".p1","RefPoint"),JointReference(c,root+".p2","RefPoint")};
            return picks;
        }

        public static string Independent(Cad c,int tool,object[] items,string label,string source,string sign,string manualAxes=null,bool rev1=false,bool rev2=false,string templateAxes="XY"){
            c.ValidateName(label);
            if(tool==4&&manualAxes!=null){
                G.Check(items.Length==3&&items[0] is IFeature&&((IFeature)items[0]).GetTypeName2()=="RefPoint",
                    "请选原点和两个方向。有同名 .d 时只需选两个方向参照。");
                var origin=(IFeature)items[0];
                var directions=c.Manual(items[1],items[2],manualAxes,rev1,rev2);
                c.Work(label,w=>w.Coordinate(label,origin,directions));
                return "已创建 "+label;
            }
            int count=(tool==2||tool==3||tool==5)?2:1;
            G.Check(items.Length==count,Tips[tool]);
            switch(tool){
            case AutoPoint:
                var edge=items[0] as IEdge;
                var curve=edge==null?null:edge.GetCurve() as ICurve;
                if(curve!=null&&curve.IsLine()){
                    var mid=G.EdgeMidpoint(edge);
                    c.Work(label,w=>w.Midpoint(label,edge,mid));
                }else{
                    G.Check(items[0] is IFace2||(curve!=null&&curve.IsCircle()),Tips[tool]);
                    c.Work(label,w=>w.Point(label,items[0]));
                }
                break;
            case 0:case 1:
                G.Check(tool==0?items[0] is IEdge&&((ICurve)((IEdge)items[0]).GetCurve()).IsCircle():items[0] is IFace2,Tips[tool]);
                c.Work(label,w=>w.Point(label,items[0]));break;
            case 2:
                G.Check(items.All(z=>z is IFace2),Tips[2]);c.Work(label,w=>w.Plane(label,(IFace2)items[0],(IFace2)items[1]));break;
            case 3:
                var p=Take(items,"RefPoint");var plane=Take(items,"RefPlane");
                c.Work(label,w=>w.Project(label,p,plane));break;
            case 4:
                var refName=Take(items,"RefPoint").Name;
                var frame=c.ReadFrame(source);
                if(rev1||rev2)AxisDirections.Apply(frame,templateAxes,rev1,rev2);
                c.Work(label,w=>w.Coordinate(label,c.Need(refName,"RefPoint"),frame));break;
            case 5:
                var pts=items.OfType<IFeature>().Where(f=>f.GetTypeName2()=="RefPoint").ToArray();
                G.Check(pts.Length==2,Tips[5]);
                bool flip=G.Swap(G.Point(pts[0]),G.Point(pts[1]),sign=="AB"||sign=="BA"?null:c.Matrix(source),sign);
                c.Work(label,w=>w.Axis(label,pts[flip?1:0],pts[flip?0:1]));
                return "已创建 "+label+"。正向指向 "+pts[flip?1:0].Name;
            default:throw new InvalidOperationException("请选择工具。");
            }
            return "已创建 "+label;
        }
        public static void Base(Cad c,string name,object[] picks,string mode,bool flip1,bool flip2, bool baseOnly){
            G.Check(picks.Length==3,"依次选原点参照、第一方向、第二方向。");
            var dir=c.Manual(picks[1],picks[2],mode,flip1,flip2);
            var p=picks[0] as IFeature;
            if(p!=null) G.Check(p.GetTypeName2()=="RefPoint","请选择圆边、面或已有基准点作为原点参照。");
            else G.Check(baseOnly,"独立坐标系的第一项需选已有基准点。");
            c.ValidateName(name+".zb");
            if(p==null)c.ValidateName(name+".d");
            c.Work(name,w=>{
                if(p==null)p=w.Point(name+".d",picks[0]);
                w.Coordinate(name+".zb",p,dir);
            });
        }
    }

    // Overrides are explicit and scoped. Never copy a right-hand exception to a left hand.
    public static class Settings {
        public static string Root {get{return Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),"HandDatum");}}
        static string FileName {get{return Path.Combine(Root,"rules.xml");}}
        static XElement RootNode(){return File.Exists(FileName)?XElement.Load(FileName):new XElement("preferences");}
        public static string[] Get(string model,string name){
            var x=RootNode().Elements("joint").FirstOrDefault(v=>(string)v.Attribute("model")==model&&(string)v.Attribute("name")==name);
            if(x==null)return null;
            return new[]{(string)x.Attribute("axis"),(string)x.Attribute("basis"),(string)x.Attribute("template")};
        }
        public static void Set(string model,string name,string axis,string basis,string template){
            var root=RootNode();
            root.Elements("joint").Where(x=>(string)x.Attribute("model")==model&&(string)x.Attribute("name")==name).Remove();
            if(axis!=null)root.Add(new XElement("joint",new XAttribute("model",model),new XAttribute("name",name),
                new XAttribute("axis",axis),new XAttribute("basis",basis),new XAttribute("template",template)));
            Directory.CreateDirectory(Root);root.Save(FileName);
        }
    }
}
