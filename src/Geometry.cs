using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using SolidWorks.Interop.sldworks;

namespace HandDatum {
    // Lengths stay in SOLIDWORKS API metres until display. A tolerance of
    // 0.002 mm permits the small STEP fitting residuals in the sample hand.
    public static class G {
        public const double Tol=2e-6;
        public static void Check(bool valid,string msg){ if(!valid)throw new InvalidOperationException(msg); }
        public static double[] Slice(double[] a,int i){return new[]{a[i],a[i+1],a[i+2]};}
        public static double[] Minus(double[] x,double[] y){return new[]{x[0]-y[0],x[1]-y[1],x[2]-y[2]};}
        public static double[] Mul(double[] a,double k){return new[]{a[0]*k,a[1]*k,a[2]*k};}
        public static double Dot(double[] a,double[] b){return a[0]*b[0]+a[1]*b[1]+a[2]*b[2];}
        public static double Norm(double[] a){return Math.Sqrt(Dot(a,a));}
        public static double Distance(double[] a,double[] b){return Norm(Minus(a,b));}
        public static double[] Unit(double[] a){double n=Norm(a); Check(n>1e-10,"两点重合或方向无效。");return Mul(a,1/n);}
        public static double[] Cross(double[] a,double[] b){return new[]{a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]};}
        public static double[] Local(double[] v,double[] m){return new[]{Dot(v,m),Dot(v,Slice(m,3)),Dot(v,Slice(m,6))};}
        public static string Vector(double[] v,double scale=1){return string.Join("   ",v.Take(3).Select(x=>(Math.Abs(x*scale)<0.000005?0:x*scale).ToString("0.#####",CultureInfo.InvariantCulture)));}
        public static string Mm(double d){return (d*1000).ToString("0.####",CultureInfo.InvariantCulture);}
        public static double[] Transform(double[] q,IEntity e,bool position){
            var c=e.GetComponent() as IComponent2;
            Check(c!=null && c.Transform2!=null,"请选择顶层装配体中已解析组件上的几何。");
            var m=(double[])c.Transform2.ArrayData;
            var result=new double[3];
            for(int i=0;i<3;i++)result[i]=(q[0]*m[i]+q[1]*m[i+3]+q[2]*m[i+6])*m[12]+(position?m[i+9]:0);
            return result;
        }
        public static double[] Point(IFeature f){
            var o=f.GetSpecificFeature2() as IRefPoint;
            Check(o!=null,"需要原生基准点。");return (double[])((IMathPoint)o.GetRefPoint()).ArrayData;
        }
        public static double[] EdgeMidpoint(IEdge edge){
            var a=edge.GetStartVertex() as IVertex;
            var b=edge.GetEndVertex() as IVertex;
            Check(a!=null&&b!=null,"无法读取直边的两个端点，请换一条有限直边。");
            var p=(double[])a.GetPoint();var q=(double[])b.GetPoint();
            Check(p!=null&&q!=null&&Distance(p,q)>Tol,"直边过短或无效，请重新选择。");
            return Transform(Minus(p,Mul(Minus(p,q),0.5)),(IEntity)edge,true);
        }
        public static double[] Axis(IFeature f){return (double[])((IRefAxis)f.GetSpecificFeature2()).GetRefAxisParams();}
        public static double[] Plane(IFeature f){return (double[])((IRefPlane)f.GetSpecificFeature2()).Transform.ArrayData;}
        public static double[] Project(double[] p,double[] m){
            var n=Unit(Slice(m,6));return Minus(p,Mul(n,Dot(Minus(p,Slice(m,9)),n)));
        }
        public static double[] Positive(double[] m,string sign){
            int i="XYZ".IndexOf(sign.Last());Check(i>=0 && sign.Length==2 && "+-".Contains(sign[0]),"旋转轴无效。");
            return Mul(Slice(m,3*i),sign[0]=='-'?-1:1);
        }
        public static bool Swap(double[] a,double[] b,double[] m,string sign){
            double[] u=Unit(Minus(a,b));if(sign=="AB")return false;if(sign=="BA")return true;
            double dot=Dot(u,Positive(m,sign));
            Check(Math.Abs(dot)>=Math.Cos(15*Math.PI/180),
                "两点连线与目标轴偏差超过 15°。检查方向来源、局部轴和选边。若确需斜轴，请显式指定端点顺序。");
            return dot<0;
        }
    }

    public sealed class Side {
        public IFace2 Face;
        public double[] Normal, P;
        public Side(IFace2 f){
            Face=f;
            CheckFace(f);
            var a=(double[])((ISurface)f.GetSurface()).PlaneParams;
            P=G.Transform(G.Slice(a,3),(IEntity)f,true);
            Normal=G.Unit(G.Transform((double[])f.Normal,(IEntity)f,false));
        }
        public static void CheckFace(IFace2 f){
            G.Check(f!=null && ((ISurface)f.GetSurface()).IsPlane(),"中间面必须选择两个平面。");
        }
        public static double[] Mid(Side a,Side b){
            G.Check(Math.Abs(G.Dot(a.Normal,b.Normal))>1-1e-9,"两个侧面不平行，请重新选择。");
            double h=G.Dot(a.Normal,G.Minus(b.P,a.P));
            G.Check(Math.Abs(h)>G.Tol,"两个侧面重合，请分别选关节两侧。");
            return G.Minus(a.P,G.Mul(a.Normal,-h/2));
        }
    }
    public sealed class Ring {
        public IEdge Edge;
        public double[] Center,Normal;
        public double Diameter;
        public string Label {get{return "Ø"+G.Mm(Diameter)+" mm";}}
        public Ring(IEdge e){
            Edge=e;
            var curve=e.GetCurve() as ICurve;
            G.Check(curve!=null && curve.IsCircle(),"请选圆边或圆弧边，不支持椭圆、样条和直线。");
            var a=(double[])curve.CircleParams;
            Center=G.Transform(a,(IEntity)e,true);
            Normal=G.Unit(G.Transform(G.Slice(a,3),(IEntity)e,false));
            Diameter=2*a[6];
        }
        public IFace2 Adjacent(){
            var faces=(Edge.GetTwoAdjacentFaces2() as object[] ?? new object[0]).OfType<IFace2>()
                .Where(f=>((ISurface)f.GetSurface()).IsPlane()).ToList();
            G.Check(faces.Count==1,"圆边没有唯一的相邻平面。请同时选两条圆边和两个侧面。");
            return faces[0];
        }
        public bool Matches(Ring b){
            var delta=G.Minus(Center,b.Center);
            if(G.Norm(delta)<=G.Tol || Math.Abs(G.Dot(Normal,b.Normal))<1-1e-8)return false;
            return G.Norm(G.Minus(delta,G.Mul(Normal,G.Dot(delta,Normal))))<=G.Tol;
        }
        public List<Ring> Opposites(){
            var body=Edge.GetBody() as IBody2;
            G.Check(body!=null,"找不到圆边对应的实体。");
            var edges=body.GetEdges() as object[];
            G.Check(edges!=null && edges.Length<=12000,"该实体边数过多或尚未解析，请手动选两条圆边。");
            var a=(double[])((ICurve)Edge.GetCurve()).CircleParams;
            var normal=G.Unit(G.Slice(a,3));
            var list=new List<Ring>();
            var all=new List<double[]>();
            var scores=new Dictionary<Ring,double>();
            Adjacent();
            foreach(IEdge e in edges){
                var c=e.GetCurve() as ICurve;
                if(c==null||!c.IsCircle())continue;
                // All candidates here belong to the same body. Filter in part space
                // before making the much slower assembly-context calls.
                var b=(double[])c.CircleParams;var delta=G.Minus(b,a);
                if(G.Norm(delta)<=G.Tol || Math.Abs(G.Dot(normal,G.Slice(b,3)))<1-1e-8 ||
                   G.Norm(G.Cross(delta,normal))>G.Tol)continue;
                if(all.Any(x=>G.Distance(x,b)<1e-8 && Math.Abs(x[6]-b[6])<1e-8))continue;
                var other=new Ring(e);
                if(!Matches(other))continue;
                try{
                    var pair=new Pair(this,other,null,null);
                    var along=G.Minus(other.Center,Center);
                    var cost=Math.Abs(Math.Log(other.Diameter/Diameter));
                    if(G.Dot(pair.FA.Normal,pair.FB.Normal)>0)cost+=4;
                    if(G.Dot(along,pair.FA.Normal)<0)cost+=2;
                    scores[other]=cost;
                    list.Add(other);all.Add(b);
                }catch(InvalidOperationException){continue;}
            }
            return list.OrderBy(x=>scores[x]).ThenBy(x=>G.Distance(Center,x.Center)).ToList();
        }
    }

    public sealed class Pair {
        public Ring A,B; public Side FA,FB; public double[] Origin;
        public double Span {get{return G.Distance(A.Center,B.Center);}}
        public Pair(Ring a,Ring b,IFace2 f1,IFace2 f2){
            G.Check(a.Matches(b),"两圆边不同轴或圆心重合，请检查是否点中了同侧、倒角或其他孔。");
            G.Check((f1==null)==(f2==null),"侧面需要成对选择。");
            A=a;B=b;
            FA=new Side(f1??a.Adjacent());FB=new Side(f2??b.Adjacent());
            var mid=Side.Mid(FA,FB);
            G.Check(Math.Abs(G.Dot(FA.Normal,a.Normal))>1-1e-8,"侧面与圆边轴线不垂直。");
            Origin=G.Minus(a.Center,G.Mul(FA.Normal,G.Dot(G.Minus(a.Center,mid),FA.Normal)));
            G.Check(G.Dot(G.Minus(Origin,a.Center),G.Minus(Origin,b.Center))<=G.Tol*G.Tol,"中间面不在两个圆心之间，请检查选面。");
            var alt=G.Minus(b.Center,G.Mul(FA.Normal,G.Dot(G.Minus(b.Center,mid),FA.Normal)));
            G.Check(G.Distance(alt,Origin)<=G.Tol,"从两侧投影结果不一致，请核对几何。");
        }
        public string Summary(bool swap,double[] basis){
            var delta=G.Mul(G.Unit(G.Minus(A.Center,B.Center)),swap?-1:1);
            return "A  "+A.Label+"    B  "+B.Label+"    间距 "+G.Mm(Span)+" mm\n投影点 (mm)   "+G.Vector(Origin,1000)+
                "\n轴参照  "+(swap?"B、A":"A、B")+"    正向指向 "+(swap?"B":"A")+" 侧\n局部轴向   "+G.Vector(G.Local(delta,basis));
        }
    }
}
