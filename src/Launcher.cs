using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Reflection;
[assembly: AssemblyTitle("URDF 基准助手 · 免安装")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.6.0.0")]
namespace HandDatum {
    internal static class Launcher {
        [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr w,out int pid);
        [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
        static int Choose(Process[] list){
            if(list.Length==0)throw new InvalidOperationException("请先启动 SOLIDWORKS 并打开要处理的装配体。");
            if(list.Length==1)return list[0].Id;
            using(var dialog=new Form{Text="选择要连接的 SOLIDWORKS 窗口",Width=680,Height=220,StartPosition=FormStartPosition.CenterScreen,TopMost=true})
            using(var items=new ListBox{Dock=DockStyle.Fill,Font=Theme.Font(16)})
            using(var ok=new Button{Dock=DockStyle.Bottom,Height=44,Text="连接所选窗口",DialogResult=DialogResult.OK}){
                foreach(var p in list)items.Items.Add("PID "+p.Id+"    "+p.MainWindowTitle);
                dialog.Controls.Add(items);dialog.Controls.Add(ok);
                if(dialog.ShowDialog()==DialogResult.OK&&items.SelectedIndex>=0)return list[items.SelectedIndex].Id;
            }
            return 0;
        }
        [STAThread]static void Main(){
            SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            try{
                var candidates=Process.GetProcessesByName("SLDWORKS").Where(p=>{
                    try{
                        if(p.HasExited||p.MainWindowHandle==IntPtr.Zero)return false;
                        return Session.Connect(p.Id)!=null;
                    }catch{return false;}
                }).ToArray();
                int pid=Choose(candidates);
                if(pid==0)return;
                using(var lockObj=new System.Threading.Mutex(false,@"Local\HandDatum.Standalone."+pid)){
                    bool own;
                    try{own=lockObj.WaitOne(0);}catch(System.Threading.AbandonedMutexException){own=true;}
                    if(!own)throw new InvalidOperationException("此窗口已连接免安装助手。请从任务栏打开。");
                    var app=Session.Connect(pid);
                    using(var form=new Form{Text="URDF 基准助手 1.6   ·   SW "+pid,AutoScaleMode=AutoScaleMode.None,StartPosition=FormStartPosition.Manual})
                    using(var panel=new WorkspacePanel(app))
                    using(var timer=new Timer{Interval=500}){
                        float s;using(var g=form.CreateGraphics())s=g.DpiX/96f;
                        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
                        form.MinimumSize=new Size((int)(326*s),(int)(465*s));
                        form.Size=new Size((int)(404*s),Math.Min(area.Height-32,(int)(944*s)));
                        form.Location=new Point(area.Right-form.Width-12,area.Top+14);
                        using(var mark=Theme.Mark(32)){var h=mark.GetHicon();form.Icon=(Icon)Icon.FromHandle(h).Clone();DestroyIcon(h);}
                        panel.Dock=DockStyle.Fill;form.Controls.Add(panel);
                        var proc=Process.GetProcessById(pid);int owner;
                        using(var process=Process.GetCurrentProcess())owner=process.Id;
                        timer.Tick+=(o,e)=>{
                            if(proc.HasExited){timer.Stop();form.Close();return;}
                            int active;GetWindowThreadProcessId(GetForegroundWindow(),out active);
                            bool stay=active==pid||active==owner;
                            if(stay!=form.TopMost)form.TopMost=stay;
                        };
                        timer.Start();Application.Run(form);
                    }
                    lockObj.ReleaseMutex();
                }
            }catch(Exception ex){MessageBox.Show(ex.Message,"URDF 基准助手",MessageBoxButtons.OK,MessageBoxIcon.Information);}
        }
    }
}
