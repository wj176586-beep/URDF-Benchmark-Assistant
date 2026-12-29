using System;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using HandDatum;

class AxisPanelTest {
    static void Check(bool ok, string message){if(!ok)throw new Exception(message);}
    static T Get<T>(object x, string field){
        return (T)x.GetType().GetField(field,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(x);
    }
    static void Exercise(Control editor){
        var choices=Get<Button[]>(editor,"choices");
        var toggle=Get<CheckBox[]>(editor,"reverse");
        var order=editor.GetType().GetProperty("Order");
        Action<int> click=i=>typeof(CheckBox).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic)
            .Invoke(toggle[i],new object[]{EventArgs.Empty});
        choices[1].PerformClick();
        Check((string)order.GetValue(editor,null)=="XZ","XZ button");
        Check(toggle.All(b=>b.Visible&&b.Enabled)&&toggle[2].Text.Contains("Z"),"all 3 buttons");
        click(2);
        Check(!toggle[0].Checked&&toggle[1].Checked&&toggle[2].Checked,"Z changes calculated Y");
        click(0); Check(toggle[0].Checked&&!toggle[1].Checked&&toggle[2].Checked,"XZ both");
        click(2);
        Get<Button>(editor,"swap").PerformClick();
        Check((string)order.GetValue(editor,null)=="ZX"&&toggle[0].Checked&&toggle[1].Checked&&!toggle[2].Checked,"ZX swap");
        click(0);Check(toggle.All(b=>!b.Checked),"restore");
        choices[2].PerformClick();click(2);
        Check(toggle[0].Checked&&!toggle[1].Checked&&toggle[2].Checked,"Z in YZ");
        click(2);choices[0].PerformClick();
        Check(toggle.All(b=>!b.Checked),"switch to XY");
    }
    [STAThread]static int Main(){
        try{
            using(var p=new WorkspacePanel(null)){
                p.Width=390;p.Height=890;p.CreateControl();
                Get<ComboBox>(p,"tool").SelectedIndex=4;
                Exercise(Get<Control>(p,"manualOrder"));
                p.GetType().GetMethod("ShowPage",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(p,new object[]{1});
                Exercise(Get<Control>(p,"orientation"));
            }
            var first=new Pick{Kind="flat",Name="plane A",Vector=new double[]{1,0,0}};
            var second=new Pick{Kind="line",Name="line B",Vector=new double[]{0,0,1}};
            var origin=new Pick{Kind="point",Name="index_mcp_roll.d"};
            foreach(int mode in new[]{4,7}){
                var rows=PickMap.Rows(mode,"XZ",true,"index_mcp_roll","",false,true,new[]{origin,first,second},n=>null);
                Check(rows[1].Text.Contains("plane A")&&rows[3].Text.Contains("line B")&&rows[3].Text.Contains("反向"),"X and Z explicit");
                Check(rows[2].State=="derived"&&rows[2].Text.Contains("-1"),"Y derived negative");
            }
            var frame=new Pick{Kind="frame",Name="template",Vector=new double[]{1,0,0,0,1,0,0,0,1}};
            var auto=PickMap.Rows(4,"XZ",false,"index_mcp_roll","template",false,true,new[]{origin},n=>frame);
            Check(auto[2].State=="derived"&&auto[2].Text.Contains("-1")&&auto[3].Text.Contains("-1"),"template signs");
            Console.WriteLine("PASS both axis panels, XY/XZ/YZ, order swap, X/Z reversals and derived previews");
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
