using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;
using HandDatum;
class Probe {
    [STAThread]static void Main(){
        Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        var sw=Session.Connect(int.Parse(File.ReadAllText("test.pid")));
        var d=(IModelDoc2)sw.ActiveDoc;var asm=(IAssemblyDoc)d;
        G.Check(d.GetPathName()==Path.GetFullPath("O6I_Verify.SLDASM"),"copy only");
        Console.WriteLine("Edit "+object.ReferenceEquals(asm.GetEditTarget(),d)+" "+((IModelDoc2)asm.GetEditTarget()).GetPathName());
        var ext=d.Extension; bool was=sw.CommandInProgress;
        sw.CommandInProgress=true;
        try{
            for(int i=2;i<=32;i+=3){
                Func<int,IEdge> get=n=>(IEdge)((object[])((IRefPointFeatureData)((IFeature)asm.FeatureByName("点"+n)).GetDefinition()).Selections)[0];
                try{
                    var a=new Ring(get(i));var b=new Ring(get(i+1));
                    var p=new Pair(a,b,null,null);
                    var f=(IFeature)asm.FeatureByName("基准面"+((i+1)/3));
                    Console.Write("点"+i+"  "+G.Mm(p.Span)+"mm error "+G.Mm(G.Distance(p.Origin,G.Project(a.Center,G.Plane(f))))+"   ");
                    foreach(var e in new[]{a,b}){
                        var best=e==a?b:a;
                        var others=e.Opposites();
                        Func<Ring,bool> eq=o=>G.Distance(o.Center,best.Center)<1e-8&&Math.Abs(o.Diameter-best.Diameter)<1e-8&&ext.IsSamePersistentID(ext.GetPersistReference3(o.Adjacent()),ext.GetPersistReference3(best.Adjacent()))==1;
                        Console.Write(others.Count+" candidates, rank="+(others.FindIndex(o=>eq(o))+1)+"; ");
                    }
                    Console.WriteLine();
                }catch(Exception ex){Console.WriteLine(ex);break;}
            }
        }finally{sw.CommandInProgress=was;}
    }
}
