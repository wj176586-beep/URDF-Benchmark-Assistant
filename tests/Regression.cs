using System;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using HandDatum;
class Regression {
    static Cad c;
    static string[] joints=("thumb_cmc_yaw thumb_ip index_mcp_pitch index_dip middle_mcp_pitch middle_dip ring_mcp_pitch ring_dip pinky_mcp_pitch pinky_dip thumb_cmc_pitch").Split(' ');
    static IEdge Edge(string name){return (IEdge)((object[])((IRefPointFeatureData)c.Find(name).GetDefinition()).Selections)[0];}
    static void Compare(string n,string prefix){
        var a=G.Axis(c.Need(n,"RefAxis"));var b=G.Axis(c.Need(prefix+n,"RefAxis"));
        var m=c.Matrix(n+".zb");var m2=c.Matrix(prefix+n+".zb");
        var p=G.Point(c.Need(n+".d","RefPoint"));var p2=G.Point(c.Need(prefix+n+".d","RefPoint"));
        Cad.AssertClose(m,m2,12,1e-7,"coordinate "+n);
        Cad.AssertClose(p,p2,3,1e-7,"origin "+n);
        Cad.AssertClose(a,b,6,1e-7,"axis "+n);
        var local=G.Local(G.Unit(G.Minus(b,G.Slice(b,3))),m2);
        Console.WriteLine("PASS "+n+"    error_mm="+(1000*G.Distance(p,p2)).ToString("G4")+"  endpoints_mm="+(1000*a.Zip(b,(x,y)=>Math.Abs(x-y)).Max()).ToString("G4")+"  local="+G.Vector(local));
    }
    static void Trial(string n,int i){
        string k="QA_"+n;
        if(c.Find(k)==null){
            var items=new object[]{Edge("点"+(3*i+2)),Edge("点"+(3*i+3))};
            if(i%2==0)Array.Reverse(items);
            c.Clear();foreach(var x in items)c.Select(x,0);
            bool thumb=n=="thumb_ip"||n=="thumb_cmc_pitch";
            var plan=c.Plan(c.Selected(),k,thumb?"thumb_ip.zb":"hand_base_link.zb",thumb?"+X":i==0?"-Z":"+Y");
            Console.WriteLine("CREATE "+n+" flip="+plan.Swap);
            plan.Make(true);
        }
        Compare(n,"QA_");
    }
    [STAThread]static int Main(){
        Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        ISldWorks sw=null;bool orig=false;
        try{
            sw=Session.Connect(int.Parse(File.ReadAllText("test.pid")));orig=sw.CommandInProgress;
            c=new Cad(sw);G.Check(c.Path==Path.GetFullPath("O6I_Verify.SLDASM"),"copy only");
            sw.CommandInProgress=true;
            var cp=(File.Exists("check.only"));
            if(!cp)foreach(int i in new[]{5,1,0,10,2,3,4,6,7,8,9})Trial(joints[i],i);
            if(!cp)Console.WriteLine("ForceRebuild3 returned "+c.Doc.ForceRebuild3(false));
            foreach(var n in joints)Compare(n,"QA_");
            int e=0,w=0;if(!cp){bool saved=c.Doc.Save3(1,ref e,ref w);Console.WriteLine("saved "+saved+" "+e+" "+w);G.Check(saved&&e==0,"save error");}
            Console.WriteLine("OK 11/11 "+(cp?"reopened":"generated"));return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
        finally{if(sw!=null)sw.CommandInProgress=orig;}
    }
}
