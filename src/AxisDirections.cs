using System;
using System.Linq;

namespace HandDatum {
    // SW stores X, Y and Z in three consecutive triples. Only two are independent.
    public static class AxisDirections {
        public static int Free(string order){
            G.Check(order!=null&&order.Length==2&&order[0]!=order[1]&&
                "XYZ".IndexOf(order[0])>=0&&"XYZ".IndexOf(order[1])>=0,"请选择两个不同的坐标轴。");
            return 3-"XYZ".IndexOf(order[0])-"XYZ".IndexOf(order[1]);
        }
        public static bool[] Changes(string order,bool first,bool second){
            int derived=Free(order);
            var flips=new bool[3];
            flips["XYZ".IndexOf(order[0])]=first;
            flips["XYZ".IndexOf(order[1])]=second;
            flips[derived]=first^second;
            return flips;
        }
        static double[] Normal(double[] v){
            G.Check(v!=null&&v.Length>=3&&v.Take(3).All(x=>!double.IsNaN(x)&&!double.IsInfinity(x))
                &&G.Norm(v)>1e-10,"坐标方向无效，请重新选择平面或直边。");
            return G.Unit(v);
        }
        public static double[] Build(string order,double[] first,double[] second,bool flipFirst,bool flipSecond){
            int derived=Free(order);
            int a="XYZ".IndexOf(order[0]),b="XYZ".IndexOf(order[1]);
            var v=new double[3][];
            v[a]=G.Mul(Normal(first),flipFirst?-1:1);
            v[b]=G.Mul(Normal(second),flipSecond?-1:1);
            G.Check(Math.Abs(G.Dot(v[a],v[b]))<0.0001,"两个方向不垂直，请重选。");
            // X = Y cross Z, Y = Z cross X, Z = X cross Y, independent of pick order.
            v[derived]=G.Unit(G.Cross(v[(derived+1)%3],v[(derived+2)%3]));
            return v.SelectMany(t=>t).ToArray();
        }
        public static double[] Orient(double[] matrix,string order,bool flipFirst,bool flipSecond){
            var changed=Changes(order,flipFirst,flipSecond);
            G.Check(matrix!=null&&matrix.Length>=9,"坐标系方向无效。");
            var result=(double[])matrix.Clone();
            for(int i=0;i<9;i++)if(changed[i/3])result[i]=-result[i];
            return result;
        }
        public static void Apply(Frame f,string order,bool first,bool second){
            // A reused frame may have been built with a different pair of references.
            // Toggle only its original physical references. SW derives its third axis.
            var changed=Changes(order,first,second);
            f.Matrix=Orient(f.Matrix,order,first,second);
            for(int i=0;i<3;i++)if(f.Refs[i]!=null&&changed[i])f.Flips[i]=!f.Flips[i];
        }
    }
}
