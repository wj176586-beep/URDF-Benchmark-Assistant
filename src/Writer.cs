using System;
using System.Linq;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;

namespace HandDatum {
    // Only Writer appends geometry. No delete/replace path for existing features.
    public sealed class Writer {
        readonly Cad c;
        readonly IFeatureManager fm;
        readonly List<IFeature> created=new List<IFeature>();
        IFeature before;
        internal Writer(Cad context){c=context;fm=c.Doc.FeatureManager;}
        void Begin(string name){
            c.CheckActive();c.ValidateName(name);
            before=(IFeature)c.Doc.FeatureByPositionReverse(0);
            G.Check(before!=null,"找不到装配体末端特征。");
            c.Clear();
        }
        IFeature Finish(string name,string type,bool ok){
            IFeature feature=(IFeature)before.GetNextFeature();
            if(feature==null)feature=(IFeature)c.Doc.FeatureByPositionReverse(0);
            G.Check(feature!=null && feature.GetTypeName2()==type && feature.GetID()!=before.GetID() && feature.GetNextFeature()==null,
                "未能确认新特征 "+name+"。请检查选择和特征树。");
            created.Add(feature);
            G.Check(ok,"SOLIDWORKS 未能创建 "+name+"。");
            c.Clear();
            if(feature.Name!=name)feature.Name=name;
            G.Check(feature.Name==name,"命名失败："+name);
            bool warn;int error=feature.GetErrorCode2(out warn);
            G.Check(error==0,"特征 "+name+" 有建模错误 "+error+"。");
            return feature;
        }
        public IFeature Point(string name,object item){
            bool circle=item is IEdge;
            G.Check(circle||item is IFace2,"请选择一条圆边或一个面。");
            var ring=circle?new Ring((IEdge)item):null;
            Begin(name);c.Select(item,0);
            var f=Finish(name,"RefPoint",fm.InsertReferencePoint(circle?3:4,0,0,1)!=null);
            if(circle)Cad.AssertClose(G.Point(f),ring.Center,3,G.Tol,"基准点偏离所选圆心。");
            var def=(IRefPointFeatureData)f.GetDefinition();
            G.Check(def.Type==(circle?3:4),"创建的基准点类型不符。");
            return f;
        }
        internal IFeature Midpoint(string name,IEdge edge,double[] expected){
            Begin(name);c.Select(edge,0);
            // Along curve, evenly distributed, one interior point. Keeps the midpoint associative.
            var f=Finish(name,"RefPoint",fm.InsertReferencePoint(2,2,0,1)!=null);
            G.Check(((IRefPointFeatureData)f.GetDefinition()).Type==2,"新点没有沿直边定义。");
            Cad.AssertClose(G.Point(f),expected,3,G.Tol,"新点偏离直边中点。");
            return f;
        }
        public IFeature Plane(string name,IFace2 a,IFace2 b){
            var s=new Side(a); var p=Side.Mid(s,new Side(b));
            Begin(name);c.Select(a,0);c.Select(b,1);
            var f=Finish(name,"RefPlane",fm.InsertRefPlane(128,0,128,0,0,0)!=null);
            var m=G.Plane(f);
            G.Check(G.Distance(p,G.Project(p,m))<G.Tol&&Math.Abs(G.Dot(s.Normal,G.Slice(m,6)))>0.999999,"新基准面未通过等距检查。");
            return f;
        }
        public IFeature Project(string name,IFeature point,IFeature plane){
            var goal=G.Project(G.Point(point),G.Plane(plane));
            Begin(name);c.Select(point,0);c.Select(plane,0);
            var f=Finish(name,"RefPoint",fm.InsertReferencePoint(5,0,0,1)!=null);
            Cad.AssertClose(G.Point(f),goal,3,G.Tol,"投影点未落在预期位置。");
            G.Check(((IRefPointFeatureData)f.GetDefinition()).Type==5,"投影点的引用类型不符。");
            return f;
        }
        public IFeature Coordinate(string name,IFeature origin,Frame basis){
            var goal=G.Point(origin);Begin(name);
            c.Select(origin,1);
            for(int i=0;i<3;i++)if(basis.Refs[i]!=null)c.Select(basis.Refs[i].Get(),2<<i);
            G.Check(c.Sel.GetSelectedObjectCount2(-1)==3,"需要一个原点和两个方向参照。");
            var r=basis.Flips;
            var f=Finish(name,"CoordSys",fm.InsertCoordinateSystem(r[0],r[1],r[2])!=null);
            var mat=c.Matrix(name);
            Cad.AssertClose(G.Slice(mat,9),goal,3,G.Tol,"坐标原点与基准点不重合。");
            if(basis.Matrix!=null)Cad.AssertClose(mat,basis.Matrix,9,1e-6,"创建的方向与模板不同，请核对所选参照和翻转状态。");
            return f;
        }
        public IFeature Axis(string name,IFeature first,IFeature second){
            var a=G.Point(first);var b=G.Point(second);
            G.Check(G.Distance(a,b)>G.Tol,"两个基准点距离太近，无法建轴。");
            Begin(name);c.Select(first,0);c.Select(second,0);
            var f=Finish(name,"RefAxis",c.Doc.InsertAxis2(true));
            Cad.AssertClose(G.Axis(f),a.Concat(b).ToArray(),6,G.Tol,"基准轴端点顺序未通过回读检查。");
            return f;
        }
        public void Hide(params IFeature[] features){
            foreach(var f in features){
                if(!created.Contains(f))continue;
                c.Clear();c.Select(f,0);c.Doc.BlankRefGeom();
            }
            c.Clear();
        }
        internal string Revert(){
            var skipped=new List<string>();
            try{
                c.CheckActive();
                for(int i=created.Count-1;i>=0;i--){
                    var f=created[i];string n="?";
                    try{
                        n=f.Name;
                        c.Clear();
                        if(c.Find(n)==null||c.Find(n).GetID()!=f.GetID()){skipped.Add(n);continue;}
                        // Never cascade-delete dependent or absorbed items.
                        c.Select(f,0);
                        if(c.Sel.GetSelectedObjectCount2(-1)!=1 || !c.Ext.DeleteSelection2(0) || c.Find(n)!=null)skipped.Add(n);
                    }catch{skipped.Add(n);}
                }
                c.Clear();
            }catch{ return "\n文档已切换，停止清理。请检查原装配体。"; }
            if(skipped.Count>0)return "\n请检查本次残留："+string.Join("、",skipped);
            return created.Count>0?"\n已清理本次创建的特征。":"";
        }
    }
}
