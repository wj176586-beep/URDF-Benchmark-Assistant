using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using SolidWorks.Interop.sldworks;
namespace HandDatum {
    public static class Session {
        [DllImport("ole32.dll")] static extern int GetRunningObjectTable(int reserved,out IRunningObjectTable table);
        [DllImport("ole32.dll")] static extern int CreateBindCtx(int reserved,out IBindCtx context);
        // Never start an application, and never fall back to another process.
        public static ISldWorks Connect(int pid) {
            IRunningObjectTable rot; IBindCtx ctx; IEnumMoniker list;
            GetRunningObjectTable(0,out rot); CreateBindCtx(0,out ctx);
            rot.EnumRunning(out list); var item=new IMoniker[1];
            while(list.Next(1,item,IntPtr.Zero)==0) {
                string name;
                try { item[0].GetDisplayName(ctx,null,out name); } catch(COMException) {continue;}
                if(!name.Equals("SolidWorks_PID_"+pid,StringComparison.OrdinalIgnoreCase)) continue;
                object app; rot.GetObject(item[0],out app);
                var sw=app as ISldWorks;
                if(sw!=null && sw.GetProcessID()==pid) return sw;
            }
            throw new InvalidOperationException("未连接到指定的 SOLIDWORKS。请先打开装配体，并以相同权限运行助手。");
        }
    }
}
