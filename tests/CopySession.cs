using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using HandDatum;
class CopySession {
    [STAThread]static int Main(string[] args) {
        Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        try {
            int id=int.Parse(args[0]); string op=args[1];
            var sw=Session.Connect(id);
            string path=Path.GetFullPath("O6I_Verify.SLDASM");
            if(!File.Exists(path)|| !File.Exists("test.pid")||int.Parse(File.ReadAllText("test.pid").Trim())!=id)throw new Exception("Bad test session");
            var d=sw.ActiveDoc as IModelDoc2;
            if(op=="open") {
                if(d!=null) throw new Exception("Test session already in use");
                int e=0,w=0;d=sw.OpenDoc6(path,2,1,"",ref e,ref w) as IModelDoc2;
                Console.WriteLine("open "+e+" warnings "+w);
            }
            if(d!=null && !String.Equals(d.GetPathName(),path,StringComparison.OrdinalIgnoreCase)) throw new Exception("Not our copy");
            if(op=="close"){
                if(d!=null) sw.CloseDoc(d.GetTitle());
                return 0;
            }
            if(d==null)throw new Exception("No copy loaded");
            Console.WriteLine(d.GetPathName()+" | dirty "+d.GetSaveFlag()+" | count "+((IAssemblyDoc)d).GetComponentCount(false));
            for(var f=d.FirstFeature() as IFeature;f!=null;f=f.GetNextFeature() as IFeature) {
                string t=f.GetTypeName2();
                if(t=="RefAxis"||t=="CoordSys"||t=="RefPoint"||t=="RefPlane"||t=="Reference")Console.WriteLine(t+" "+f.Name);
            }
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
