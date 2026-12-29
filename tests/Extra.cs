using System;
using System.Linq;
using System.IO;
using SolidWorks.Interop.sldworks;
using HandDatum;
class Extra {
    static Cad c;
    static IEdge Edge(string n){return (IEdge)((object[])((IRefPointFeatureData)c.Find(n).GetDefinition()).Selections)[0];}
    static void Block(Action a,string msg){
        try{a();}catch(InvalidOperationException ex){Console.WriteLine("BLOCK "+msg+"  "+ex.Message);return;}
        throw new Exception("not blocked "+msg);
    }
    [STAThread]static int Main(){
        Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        var sw=Session.Connect(int.Parse(File.ReadAllText("test.pid")));bool orig=sw.CommandInProgress;
        try{
            c=new Cad(sw);G.Check(c.Path==Path.GetFullPath("O6I_Verify.SLDASM"),"copy only");
            sw.CommandInProgress=true;
            var rules=Standard.Joints(false,true);
            G.Check(rules.Count==21 && rules.Single(x=>x.Name=="middle_dip").DefaultSign=="+Y"&&rules.Single(x=>x.Name=="thumb_ip").Local,"rules");
            Console.WriteLine("rules OK "+rules.Count);
            foreach(string n in new[]{"QA_middle_dip.p1","QA_middle_dip.p2","QA_middle_dip.plane","QA_middle_dip.d","QA_middle_dip.zb","QA_middle_dip"}){
                var f=c.Find(n);Console.WriteLine(n+" visible "+f.Visible+" id="+f.GetID());c.Clear();c.Select(f,0);
                Console.WriteLine(c.Sel.GetSelectedObjectType3(1,-1)+" feature "+(c.Selected()[0] is IFeature));
            }
            c.Clear();
            Block(()=>c.ValidateName("middle_dip"),"duplicate");
            Block(()=>c.GetPair(new object[]{Edge("点17"),Edge("点15")}),"non coaxial");
            Block(()=>c.GetPair(new object[]{Edge("点17"),Edge("点17")}),"duplicate edge");
            Block(()=>c.Plan(new object[]{Edge("点17"),Edge("点18")},"QA_invalid","hand_base_link.zb","+X"),"transverse direction");
            Block(()=>c.Work("rollback",w=>{w.Point("QA_rollback",Edge("点17"));throw new InvalidOperationException("intentional");}),"cleanup");
            G.Check(c.Find("QA_rollback")==null,"rollback failed");
            var palm=c.ReadFrame("hand_base_link.zb");
            var frame=c.Manual(palm.Refs[0].Get(),palm.Refs[1].Get(),"XY",false,false);
            Console.WriteLine("palm vectors "+G.Vector(frame.Matrix)+" "+G.Vector(palm.Matrix));
            Cad.AssertClose(frame.Matrix,palm.Matrix,9,1e-6,"palm direct matrix");
            if(c.Find("QA_base.d")==null)c.Work("base",w=>{
                var p=w.Point("QA_base.d",Edge("hand_base_link.d"));
                w.Coordinate("QA_base.zb",p,frame);
            });
            Console.WriteLine("palm OK");
            if(c.Find("QA_face.d")==null)c.Work("face",w=>{
                var p=w.Point("QA_face.d",new Ring(Edge("点18")).Adjacent());
                Console.WriteLine("face OK "+G.Vector(G.Point(p),1000));});
            var thumb=c.ReadFrame("thumb_ip.zb");
            var manual=c.Manual(thumb.Refs[0].Get(),thumb.Refs[2].Get(),"XZ",true,true);
            Console.WriteLine("thumb vectors "+G.Vector(manual.Matrix)+" "+G.Vector(thumb.Matrix));
            Cad.AssertClose(manual.Matrix,thumb.Matrix,9,1e-6,"thumb direct matrix");
            var ea=Edge("点5");var eb=Edge("点6");
            if(c.Find("QA_custom")==null)c.Plan(new object[]{ea,new Ring(ea).Adjacent(),eb,new Ring(eb).Adjacent()},"QA_custom","","+X",manual).Make(false);
            Cad.AssertClose(c.Matrix("QA_custom.zb"),thumb.Matrix,12,1e-6,"thumb custom");
            Console.WriteLine("custom + explicit planes OK");return 0;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
        finally{sw.CommandInProgress=orig;}
    }
}
