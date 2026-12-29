using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using SolidWorks.Interop.swpublished;
public class ExportNotify:ITypeLibExporterNotifySink{
    [DllImport("oleaut32.dll",PreserveSig=false)]
    static extern void LoadRegTypeLib(ref Guid guid,ushort major,ushort minor,int lcid,out ITypeLib library);
    public void ReportEvent(ExporterEventKind kind,int code,string text){Console.WriteLine(kind+" "+text);}
    public object ResolveRef(Assembly a){
        ITypeLib lib;Guid guid=Marshal.GetTypeLibGuidForAssembly(a);int major,minor;
        Marshal.GetTypeLibVersionForAssembly(a,out major,out minor);
        LoadRegTypeLib(ref guid,(ushort)major,(ushort)minor,0,out lib);
        return lib;
    }
}
class ComSmoke {
    [STAThread]public static int Main(){
        try{
            var a=Assembly.LoadFrom("HandDatum.dll");
            var lib=(ITypeLib)new TypeLibConverter().ConvertAssemblyToTypeLib(a,"HandDatum.test.tlb",TypeLibExporterFlags.ExportAs64Bit,new ExportNotify());
            Console.WriteLine("TypeLib "+Marshal.GetTypeLibGuid(lib)+" types="+lib.GetTypeInfoCount());
            Guid id=new Guid("976AD53E-D3DF-4B38-A1F9-2403C5C2D29D");
            var instance=Activator.CreateInstance(Type.GetTypeFromCLSID(id,true));
            Console.WriteLine("COM "+instance.GetType().FullName+" supports ISwAddin "+(instance is ISwAddin));
            return (instance is ISwAddin && lib.GetTypeInfoCount()>0)?0:1;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
}
