using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using HandDatum;
using SolidWorks.Interop.sldworks;
using Button=System.Windows.Forms.Button;
using ComboBox=System.Windows.Forms.ComboBox;
using TextBox=System.Windows.Forms.TextBox;
class PanelTest{
    [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
    static WorkspacePanel ui;
    static T Field<T>(string member){
        return (T)typeof(WorkspacePanel).GetField(member,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(ui);
    }
    static void ClickPage(int i){Field<Button[]>("tabs")[i].PerformClick();Application.DoEvents();}
    static void Capture(Control c,string name){
        Application.DoEvents();
        using(var b=new Bitmap(c.Width,c.Height)){
            c.DrawToBitmap(b,new Rectangle(0,0,c.Width,c.Height));
            b.Save(Path.GetFullPath(name+".png"),ImageFormat.Png);
        }
    }
    [STAThread]static int Main(string[] args){
        SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        try{
            var sw=Session.Connect(int.Parse(File.ReadAllText("test.pid")));var c=new Cad(sw);
            G.Check(c.Path==Path.GetFullPath("O6I_Verify.SLDASM"),"copy only");
            using(var frm=new Form{ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new Point(-5000,0),AutoScaleMode=AutoScaleMode.None}){
                ui=new WorkspacePanel(sw);
                float ratio;using(var g=frm.CreateGraphics())ratio=g.DpiX/96f;
                Console.WriteLine("ratio "+ratio);
                frm.ClientSize=new Size((int)(390*ratio),(int)(895*ratio));ui.Dock=DockStyle.Fill;frm.Controls.Add(ui);frm.Show();Application.DoEvents();
                var label=Field<Label>("status");Console.WriteLine("status "+label.Text);
                ClickPage(0);Capture(ui,"panel");
                ClickPage(1);Capture(ui,"base");
                ClickPage(2);Capture(ui,"independent");
                ClickPage(0);
                var jt=Field<ComboBox>("joint");
                var roll=Field<CheckBox>("thumbRoll");
                G.Check(!roll.Checked&&jt.Items.Count==20,"generic default");
                var before=((Rule)jt.SelectedItem).Name;
                roll.Checked=true;
                G.Check(jt.Items.Count==21&&((Rule)jt.Items[0]).Name==Standard.ThumbRoll&&((Rule)jt.SelectedItem).Name==before,"optional roll");
                jt.SelectedIndex=0;roll.Checked=false;
                G.Check(jt.Items.Count==20&&Field<TextBox>("name").Text=="thumb_cmc_yaw","remove selected roll");
                Field<ComboBox>("model").SelectedIndex=2;
                G.Check(jt.Items.Count==11,"O6I list");
                jt.SelectedIndex=Array.IndexOf(jt.Items.Cast<Rule>().Select(x=>x.Name).ToArray(),"thumb_ip");
                Capture(ui,"thumb");
                jt.SelectedIndex=Array.IndexOf(jt.Items.Cast<Rule>().Select(x=>x.Name).ToArray(),"middle_dip");
                var n=Field<TextBox>("name");
                n.Text=args.Contains("save")?"CheckSave_middle_dip":"Demo_middle_dip";
                if(args.Contains("save"))Field<CheckBox>("autoSave").Checked=true;
                c.Clear();
                var edges=new[]{"点17","点18"}.Select(p=>(IEdge)((object[])((IRefPointFeatureData)c.Find(p).GetDefinition()).Selections)[0]).ToArray();
                if(args.Contains("single")){
                    c.Select(edges[0],0);
                    typeof(WorkspacePanel).GetMethod("Suggest",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(ui,null);
                    Console.WriteLine("suggest "+label.Text);
                    Capture(ui,"suggest");
                }else foreach(var edge in edges)c.Select(edge,0);
                Console.WriteLine("selections "+c.Selected().Length+" after find "+(c.Find(n.Text)==null)+" "+c.Selected().Length);
                bool write=args.Contains("write");bool shown=false;
                using(var timer=new Timer{Interval=250}){
                    int ticks=0;timer.Tick+=(o,e)=>{
                        if(++ticks>20){timer.Stop();throw new Exception("No review opened");}
                        var a=Application.OpenForms.Cast<Form>().FirstOrDefault(v=>v.Text.Contains("核对方向"));
                        if(a!=null){
                            timer.Stop();shown=true;Capture(a,"review");
                            var b=a.Controls.OfType<Button>().Single(bu=>bu.DialogResult==(write?DialogResult.OK:DialogResult.Cancel));
                            b.PerformClick();
                        }
                    };
                    timer.Start();
                    Field<Button>("make").PerformClick();
                    Console.WriteLine("button "+label.Text);
                    G.Check(shown,"missing preview");
                    G.Check(write==(c.Find(n.Text)!=null),"write or cancel failed");
                    if(write)Cad.AssertClose(G.Axis(c.Find(n.Text)),G.Axis(c.Find("middle_dip")),6,1e-7,"demo axis mismatch");
                    if(args.Contains("save"))G.Check(!c.Doc.GetSaveFlag()&&label.Text.Contains("已保存"),"automatic save");
                }
                frm.ClientSize=new Size((int)(308*ratio),(int)(653*ratio));Capture(ui,"narrow");
                Console.WriteLine("UI pass");frm.Close();
            }return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
