using System;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using HandDatum;

// In-memory controls only. No application connection, feature writes or keyboard automation.
class NameSearchTest {
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static T Get<T>(WorkspacePanel panel,string field) {
        return (T)typeof(WorkspacePanel).GetField(field,Private).GetValue(panel);
    }
    static void Check(bool ok,string msg) {
        if(!ok)throw new Exception(msg);
    }
    [STAThread] static int Main() {
        try {
            Application.EnableVisualStyles();
            using(var p=new WorkspacePanel(null)) {
                p.Width=388; p.Height=890; p.CreateControl();
                var tool=Get<ComboBox>(p,"tool");
                var names=Get<ComboBox>(p,"other");
                var roles=Get<Panel>(p,"pointKinds");
                var filter=typeof(WorkspacePanel).GetMethod("FilterToolNames",Private);
                Check(filter!=null,"FilterToolNames missing");
                Action<string,int> search=(query,count)=>{
                    names.Text=query;
                    names.SelectionStart=query.Length;
                    names.SelectionLength=0;
                    filter.Invoke(p,null);
                    Check(names.Text==query,"input replaced for "+query+" with "+names.Text);
                    var actual=names.Items.Cast<string>().ToArray();
                    var expected=FeatureNames.Options(tool.SelectedIndex,Get<int>(p,"pointRole"))
                        .Where(n=>n.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
                    Check(actual.Length==count&&expected.Length==count&&
                        actual.OrderBy(n=>n).SequenceEqual(expected.OrderBy(n=>n)),
                        "wrong matches for "+query+" / "+string.Join(", ",actual));
                };
                Check(names.Items.Count==22,"initial list");
                search("thum",5);
                search("THUM",5);
                search("dip",4);
                search("_mcp_",8);
                search("",22);
                search("custom_hinge",0);
                tool.SelectedIndex=4;
                Check(names.Text=="custom_hinge","no matches lost custom name on mode change");
                tool.SelectedIndex=6;
                search("dip",4);
                names.SelectedItem="middle_dip.d";
                Check(names.Text=="middle_dip.d","filtered item not selected");
                ((RadioButton)roles.Controls[1]).Checked=true;
                Check(names.Text=="middle_dip.p1","wrong root after filtered choice");
                search("middle_dip",1);
                names.SelectedItem="middle_dip.p1";
                ((RadioButton)roles.Controls[2]).Checked=true;
                Check(names.Text=="middle_dip.p2","wrong second auxiliary point");
                tool.SelectedIndex=4;
                Check(names.Text=="middle_dip.zb","wrong coordinate system");
                search("THUM",5);
                names.SelectedItem="thumb_ip.zb";
                tool.SelectedIndex=5;
                Check(names.Text=="thumb_ip","filtered coordinate did not retain joint on axis");
                search("dip",4);
                names.SelectedItem="ring_dip";
                tool.SelectedIndex=4;
                Check(names.Text=="ring_dip.zb","filtered axis did not retain joint on return");
                tool.SelectedIndex=5;
                Check(names.Text=="ring_dip","axis round trip");
                search("",22);
            }
            Console.WriteLine("PASS case-insensitive name search, substring, no matches, reset and joint suffixes");
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
