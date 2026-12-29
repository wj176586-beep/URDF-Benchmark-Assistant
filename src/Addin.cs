using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Reflection;
using System.IO;
using Microsoft.Win32;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swpublished;
[assembly: ComVisible(false)]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.8.0.0")]
[assembly: AssemblyTitle("URDF 基准助手")]
[assembly: Guid("B34A7F0A-7374-43C1-B490-BEC01E1E1DD9")]
namespace HandDatum {
    [ComVisible(true),Guid("976AD53E-D3DF-4B38-A1F9-2403C5C2D29D"),ProgId("HandDatum.SolidWorksAddin"),ClassInterface(ClassInterfaceType.AutoDispatch)]
    public sealed class Addin:ISwAddin {
        const string Key=@"SOFTWARE\SOLIDWORKS\Addins\{976AD53E-D3DF-4B38-A1F9-2403C5C2D29D}";
        const string Startup=@"Software\SOLIDWORKS\AddInsStartup\{976AD53E-D3DF-4B38-A1F9-2403C5C2D29D}";
        const int GroupID=19671102;
        ISldWorks sw;
        ICommandManager manager;
        ICommandGroup group;
        ITaskpaneView pane;
        WorkspacePanel ui;
        [ComRegisterFunction]
        public static void Register(Type t){
            using(var key=Registry.LocalMachine.CreateSubKey(Key)){
                key.SetValue(null,0,RegistryValueKind.DWord);
                key.SetValue("Title","URDF 基准助手");
                key.SetValue("Description","灵巧手装配体 · 基准点、中间面、坐标系及两点定向轴");
            }
            using(var k=Registry.CurrentUser.CreateSubKey(Startup))k.SetValue(null,1,RegistryValueKind.DWord);
        }
        [ComUnregisterFunction]
        public static void Remove(Type t){
            Registry.LocalMachine.DeleteSubKeyTree(Key,false);Registry.CurrentUser.DeleteSubKeyTree(Startup,false);
        }
        static void Note(string text){
            try{Directory.CreateDirectory(Settings.Root);File.AppendAllText(Path.Combine(Settings.Root,"addin.log"),
                DateTime.Now.ToString("s")+" "+text+System.Environment.NewLine);}catch{}
        }
        string IconFile(int size,bool strip,bool task){
            string dir=Path.Combine(Settings.Root,"icons");
            Directory.CreateDirectory(dir);
            string path=Path.Combine(dir,(strip?"tools":"logo")+size+(task?".bmp":".png"));
            using(var bmp=new Bitmap(size*(strip?2:1),size)){
                using(var g=Graphics.FromImage(bmp)){
                    using(var a=Theme.Mark(size))g.DrawImageUnscaled(a,0,0);
                    if(strip)using(var b=Theme.Mark(size,true))g.DrawImageUnscaled(b,size,0);
                }
                bmp.Save(path,task?ImageFormat.Bmp:ImageFormat.Png);
            }
            return path;
        }
        public bool ConnectToSW(object thisSW,int cookie){
            try{
                sw=(ISldWorks)thisSW;
                G.Check(sw.SetAddinCallbackInfo2(0,this,cookie),"回调注册失败");
                manager=sw.GetCommandManager(cookie);int e=0;
                group=manager.CreateCommandGroup2(GroupID,"URDF 基准助手","灵巧手参考几何","URDF 基准",-1,true,ref e);
                G.Check(e==0&&group!=null,"命令组创建失败 "+e);
                int[] sizes={20,32,40,64,96,128};
                group.MainIconList=Array.ConvertAll(sizes,s=>IconFile(s,false,false));
                group.IconList=Array.ConvertAll(sizes,s=>IconFile(s,true,false));
                group.HasToolbar=true;group.HasMenu=true;
                group.AddCommandItem2("创建关节",-1,"创建和核对 URDF 关节","创建关节",0,"OpenJoints","",1,3);
                group.AddCommandItem2("独立工具",-1,"创建点、面、坐标系或定向轴","独立工具",1,"OpenTools","",2,3);
                G.Check(group.Activate(),"激活命令失败");
                pane=sw.CreateTaskpaneView2(IconFile(20,false,true),"URDF 基准助手");
                G.Check(pane!=null,"无法创建任务窗格");
                ui=new WorkspacePanel(sw);ui.CreateControl();
                G.Check(pane.DisplayWindowFromHandlex64(ui.Handle.ToInt64()),"任务窗格句柄无效");
                Note("connected PID="+sw.GetProcessID()+" SW="+sw.RevisionNumber()+" callback=True commands=True taskpane=True");
                return true;
            }catch(Exception ex){Note(ex.ToString());DisconnectFromSW();return false;}
        }
        void Open(int index){try{ui.ShowPage(index);pane.ShowView();}catch(Exception ex){Note(ex.ToString());}}
        public void OpenJoints(){Open(WorkspacePanel.JointPage);}
        public void OpenTools(){Open(WorkspacePanel.ToolsPage);}
        public bool DisconnectFromSW(){
            try{if(pane!=null)pane.DeleteView();}catch(Exception ex){Note(ex.Message);}
            try{if(manager!=null&&group!=null)manager.RemoveCommandGroup2(GroupID,true);}catch(Exception ex){Note(ex.Message);}
            if(ui!=null)ui.Dispose();pane=null;ui=null;group=null;manager=null;sw=null;Note("disconnected");return true;
        }
    }
}
