using System;
using System.IO;
using System.Linq;
using System.Reflection;
using HandDatum;
using SolidWorks.Interop.sldworks;
class Exporter {
    [STAThread]static int Main(string[] args){
        Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        try{
            G.Check(args.Length==1&&File.Exists(args[0]),"用法：Exporter.exe <SW2URDF.dll 路径>");
            var sw=Session.Connect(int.Parse(File.ReadAllText("test.pid")));
            var c=new Cad(sw);G.Check(c.Path==Path.GetFullPath("O6I_Verify.SLDASM"),"copy only");
            var a=Assembly.LoadFrom(Path.GetFullPath(args[0]));
            Console.WriteLine(a.FullName);
            var t=a.GetType("SW2URDF.URDFExport.ExportHelper",true);
            var tool=t.GetConstructors().Single(x=>x.GetParameters().Length==1).Invoke(new object[]{(SldWorks)sw});
            var axis=t.GetMethod("EstimateAxis",new Type[]{typeof(string)});
            var local=t.GetMethod("LocalizeAxis",new Type[]{typeof(double[]),typeof(string)});
            Func<string,double[]> get=n=>{
                var global=axis.Invoke(tool,new object[]{n});
                return (double[])local.Invoke(tool,new object[]{global,n+".zb"});
            };
            int ok=0;
            foreach(string n in "middle_dip thumb_ip thumb_cmc_pitch thumb_cmc_yaw index_mcp_pitch index_dip middle_mcp_pitch ring_mcp_pitch ring_dip pinky_mcp_pitch pinky_dip".Split(' ')){
                var a1=get(n);var a2=get("QA_"+n);
                Console.WriteLine(n+"  manual "+G.Vector(a1)+"  auto "+G.Vector(a2));
                Cad.AssertClose(a1,a2,3,1e-6,"export mismatch");
                var raw=G.Axis(c.Find("QA_"+n));
                Cad.AssertClose(a2,G.Local(G.Unit(G.Minus(raw,G.Slice(raw,3))),c.Matrix("QA_"+n+".zb")),3,1e-5,"raw axis mismatch");ok++;
            }
            Console.WriteLine("Exporter OK "+ok);return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
