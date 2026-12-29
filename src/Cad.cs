using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;

namespace HandDatum {
    // A reference belongs to a single document instance and its active configuration.
    // Resolve it again after rollbacks and feature insertion. Never use screen coordinates.
    public sealed class Link {
        internal byte[] Key;
        internal Cad Owner;
        public object Get(){
            int status;
            object x=Owner.Ext.GetObjectByPersistReference3(Key,out status);
            G.Check(x!=null&&status==0,"参照已失效或被压缩，请重新选择几何。");
            return x;
        }
    }

    public sealed class Frame {
        public string Name;
        public double[] Matrix;
        public Link[] Refs=new Link[3];
        public bool[] Flips=new bool[3];
        public string Mode { get {return string.Join(" / ",Enumerable.Range(0,3).Where(i=>Refs[i]!=null).Select(i=>"XYZ"[i]+(Flips[i]?" 反向":"")));} }
    }

    public sealed class Cad {
        public ISldWorks App;
        public IModelDoc2 Doc;
        public IModelDocExtension Ext;
        public IAssemblyDoc Assembly;
        public ISelectionMgr Sel;
        public string Config,Path;
        public Cad(ISldWorks app){
            App=app;Doc=App.ActiveDoc as IModelDoc2;
            G.Check(Doc!=null&&Doc.GetType()==2,"请先打开并激活一个 SOLIDWORKS 装配体。");
            Assembly=(IAssemblyDoc)Doc; Ext=Doc.Extension;Sel=(ISelectionMgr)Doc.SelectionManager;
            Config=Doc.ConfigurationManager.ActiveConfiguration.Name;
            Path=Doc.GetPathName();
        }
        public void CheckActive(bool write=true){
            G.Check(object.ReferenceEquals(App.ActiveDoc,Doc) && Doc.ConfigurationManager.ActiveConfiguration.Name==Config
                && Path==Doc.GetPathName(),"当前装配体或配置已切换，请刷新后重选。");
            G.Check(object.ReferenceEquals(Assembly.GetEditTarget(),Doc)&&Doc.SketchManager.ActiveSketch==null,
                "请退出零件、子装配体和草图编辑，回到顶层装配体。");
            if(write)G.Check(!Doc.IsOpenedReadOnly(),"装配体是只读状态，无法写入基准。");
        }
        public Link Save(object o){
            G.Check(o!=null,"所选几何无效，请重新选择。");
            var key=Ext.GetPersistReference3(o) as byte[];
            G.Check(key!=null&&key.Length>0,"无法记录这个参照，请使用已解析的原生几何。");
            return new Link{Key=key,Owner=this};
        }
        public IFeature Find(string name){return Assembly.FeatureByName(name) as IFeature;}
        public IFeature Need(string name,string type){
            var f=Find(name);G.Check(f!=null && f.GetTypeName2()==type,"找不到有效的 "+name+"，请刷新方向列表。");return f;
        }
        public IEnumerable<IFeature> Features(){
            for(var f=Doc.FirstFeature() as IFeature; f!=null; f=f.GetNextFeature() as IFeature)yield return f;
        }
        public double[] Matrix(string name){
            var t=Ext.GetCoordinateSystemTransformByName(name);
            G.Check(t!=null,"坐标系已压缩或不可用："+name);return (double[])t.ArrayData;
        }
        public object[] Selected(int mode=-1){
            CheckActive(false);
            int count=Sel.GetSelectedObjectCount2(-1);
            var items=new List<object>();
            foreach(int i in TreeSelection.Inputs(Sel,count,false,mode)){
                var ob=Sel.GetSelectedObject6(i,-1);
                G.Check(ob!=null,"存在无法读取的参照，请重新选择。");
                if(ob is IFeature) {
                    var f=(IFeature)ob;
                    G.Check(Sel.GetSelectedObjectsComponent4(i,-1)==null && Find(f.Name)!=null,
                        "请在装配体顶层选择基准特征。");
                }
                items.Add(ob);
            }
            G.Check(count==Sel.GetSelectedObjectCount2(-1),"选择正在变化，请重新核对。");
            return items.ToArray();
        }
        public void Clear(){ Doc.ClearSelection2(true); }
        public void Select(object o,int mark){
            bool ok;
            if(o is IFeature) ok=((IFeature)o).Select2(true,mark);
            else {
                G.Check(o is IEntity,"对象不是可选的边或面。");
                var data=(ISelectData)Sel.CreateSelectData();data.Mark=mark;
                ok=((IEntity)o).Select4(true,(SelectData)data);
            }
            G.Check(ok,"几何选择失败，请检查零件是否已解析、可见且未压缩。");
        }
        public void ValidateName(params string[] names){
            foreach(string n in names) {
                G.Check(!String.IsNullOrWhiteSpace(n)&&n.Length<=100&&Regex.IsMatch(n,@"^[\p{L}_][\p{L}\p{N}_.-]*$"),
                    "名称需以文字或下划线开头，不能包含空格或特殊符号。");
                G.Check(Find(n)==null,"已存在 "+n+"，未覆盖。请更名或使用独立工具补全缺少的特征。");
            }
        }
        public Frame ReadFrame(string name){
            CheckActive(false);
            var f=Need(name,"CoordSys");
            var data=(ICoordinateSystemFeatureData)f.GetDefinition();
            Frame frame=new Frame{Name=name,Matrix=Matrix(name)};
            G.Check(data.AccessSelections((ModelDoc2)Doc,null),"无法读取坐标系参照，请退出正在编辑的命令。");
            try{
                var axes=new[]{data.XAxisEntities,data.YAxisEntities,data.ZAxisEntities};
                frame.Flips=new[]{data.XFlipped,data.YFlipped,data.ZFlipped};
                for(int i=0;i<3;i++) {
                    if(axes[i]==null)continue;
                    object[] set=axes[i] as object[]??new[]{axes[i]};
                    if(set.Length==0)continue;
                    G.Check(set.Length==1 && (set[0] is IFace2 || set[0] is IEdge),
                        "仅支持每轴一个平面或直边的坐标系。请在独立工具指定方向。");
                    frame.Refs[i]=Save(set[0]);
                }
                G.Check(frame.Refs.Count(x=>x!=null)==2,"该坐标系未使用两个几何方向参照。请创建两轴方向模板。");
            }finally{data.ReleaseSelectionAccess();}
            CheckActive(false);
            return frame;
        }
        public Frame Manual(object dir1,object dir2,string mode,bool rev1,bool rev2){
            var frame=new Frame{Matrix=AxisDirections.Build(mode,Dir(dir1),Dir(dir2),rev1,rev2)};
            int a="XYZ".IndexOf(mode[0]),b="XYZ".IndexOf(mode[1]);
            frame.Refs[a]=Save(dir1);frame.Refs[b]=Save(dir2);
            frame.Flips[a]=rev1;frame.Flips[b]=rev2;
            return frame;
        }
        public double[] DirectMatrix(Frame frame){
            var keys=Enumerable.Range(0,3).Where(i=>frame.Refs[i]!=null).ToArray();
            G.Check(keys.Length==2&&keys.All(i=>frame.Refs[i].Owner==this),"方向来源已经切换，请重新拾取。");
            int a=keys[0],b=keys[1];
            return AxisDirections.Build(new string(new[]{"XYZ"[a],"XYZ"[b]}),
                Dir(frame.Refs[a].Get()),Dir(frame.Refs[b].Get()),frame.Flips[a],frame.Flips[b]);
        }
        public static double[] Dir(object entity){
            if(entity is IFace2) return new Side((IFace2)entity).Normal;
            if(entity is IEdge){
                ICurve c=(ICurve)((IEdge)entity).GetCurve();
                if(c.IsLine())return G.Unit(G.Transform(G.Slice((double[])c.LineParams,3),(IEntity)entity,false));
            }
            throw new InvalidOperationException("定向时请选择平面或直边。");
        }
        public Pair GetPair(object[] selected){
            var edges=selected.OfType<IEdge>().ToArray();var faces=selected.OfType<IFace2>().ToArray();
            G.Check(edges.Length==2 && (faces.Length==0||faces.Length==2) && selected.Length==2+faces.Length,
                "按住 Ctrl 选择两条同轴圆边。需要指定侧面时，再选两个平面。");
            return new Pair(new Ring(edges[0]),new Ring(edges[1]),faces.FirstOrDefault(),faces.LastOrDefault());
        }
        public static void AssertClose(double[] x,double[] y,int count,double tol,string message){
            G.Check(x!=null && y!=null && x.Length>=count && y.Length>=count && Enumerable.Range(0,count).All(i=>Math.Abs(x[i]-y[i])<=tol),message);
        }
        public JointPlan Plan(object[] selection,string name,string source,string sign,Frame custom=null,bool palm=false){
            CheckActive(false);var geo=GetPair(selection);
            var p=new JointPlan{C=this,Name=name,Sign=sign,Source=source,Pair=geo};
            p.A=Save(geo.A.Edge);p.B=Save(geo.B.Edge);p.F1=Save(geo.FA.Face);p.F2=Save(geo.FB.Face);
            p.Custom=custom;p.Palm=palm;
            p.Basis=custom!=null?DirectMatrix(custom):Matrix(source);
            p.Reference=palm?Matrix("hand_base_link.zb"):p.Basis;
            p.Swap=G.Swap(geo.A.Center,geo.B.Center,p.Reference,sign);
            return p;
        }
        public void Work(string label,Action<Writer> action){
            CheckActive();
            bool orig=App.CommandInProgress;
            var w=new Writer(this);
            bool recording=false;
            try {
                App.CommandInProgress=true;
                Ext.StartRecordingUndoObject();recording=true;
                action(w);
                CheckActive();
                Clear();
            }catch(Exception error){
                string extra=w.Revert();
                throw new InvalidOperationException(error.Message+extra,error);
            }finally{
                try{if(recording)Ext.FinishRecordingUndoObject2("URDF · "+label,false);}
                finally{App.CommandInProgress=orig;}
            }
        }
    }

    public sealed class JointPlan {
        internal Cad C;
        public string Name,Source,Sign;
        public Link A,B,F1,F2;
        public Pair Pair;
        public double[] Basis,Reference;
        public Frame Custom;
        public bool Swap,Palm;
        public string[] Names {get{return new[]{Name+".p1",Name+".p2",Name+".plane",Name+".d",Name+".zb",Name};}}
        public string Preview {get{return Pair.Summary(Swap,Basis);}}
        public void Make(bool hide){
            C.CheckActive();C.ValidateName(Names);
            Cad.AssertClose(Basis,Custom!=null?C.DirectMatrix(Custom):C.Matrix(Source),9,1e-8,"方向模板已经变化，请重新预览。");
            if(Palm)Cad.AssertClose(Reference,C.Matrix("hand_base_link.zb"),9,1e-8,"掌根方向变动，请重新预览。");
            bool orig=C.App.CommandInProgress;
            try{
                C.App.CommandInProgress=true;
                var src=Custom??C.ReadFrame(Source);
                Cad.AssertClose(Basis,src.Matrix,9,1e-7,"方向参照发生变化，请重新拾取。");
                var pair=new Pair(new Ring((IEdge)A.Get()),new Ring((IEdge)B.Get()),(IFace2)F1.Get(),(IFace2)F2.Get());
                Cad.AssertClose(pair.A.Center,Pair.A.Center,3,1e-8,"圆边 A 已移动，请重新选择。");
                Cad.AssertClose(pair.B.Center,Pair.B.Center,3,1e-8,"圆边 B 已移动，请重新选择。");
                Cad.AssertClose(pair.Origin,Pair.Origin,3,1e-8,"侧面已移动，请重新预览。");
                C.Work(Name,w=>{
                    var names=Names;
                    var a=w.Point(names[0],A.Get());var b=w.Point(names[1],B.Get());
                    var plane=w.Plane(names[2],(IFace2)F1.Get(),(IFace2)F2.Get());
                    var first=Swap?b:a;var last=Swap?a:b;
                    var point=w.Project(names[3],first,plane);
                    Cad.AssertClose(G.Point(point),pair.Origin,3,G.Tol,"投影位置偏差超出 0.002 mm。");
                    w.Coordinate(names[4],point,src);
                    w.Axis(names[5],first,last);
                    if(hide)w.Hide(a,b,plane,point);
                });
            }finally{C.App.CommandInProgress=orig;}
        }
    }
}
