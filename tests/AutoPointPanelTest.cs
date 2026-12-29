using System;
using System.Reflection;
using System.Windows.Forms;
using HandDatum;

// In-memory WinForms only. Simulate snapshots and successful step transitions.
class AutoPointPanelTest {
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    const int Auto = 6;
    static T Get<T>(WorkspacePanel panel, string field) {
        return (T)typeof(WorkspacePanel).GetField(field, Private).GetValue(panel);
    }
    static void Check(bool ok, string message) {
        if (!ok) throw new Exception(message);
    }
    static Pick Item(string kind) {
        return new Pick { Kind=kind, Name=kind+" 1", Key="entity-"+kind, Vector=new double[]{1,0,0},
            Midpoint=kind=="line"?new double[]{0.012,0.024,0.062}:null };
    }
    [STAThread] static int Main() {
        try {
            Application.EnableVisualStyles();
            using (var p = new WorkspacePanel(null)) {
                p.Width=388; p.Height=890; p.CreateControl();
                var tool=Get<ComboBox>(p,"tool");
                var name=Get<ComboBox>(p,"other");
                var kinds=Get<Panel>(p,"pointKinds");
                var create=Get<Button>(p,"doTool");
                var hint=Get<Label>(p,"toolHint");
                var show=typeof(WorkspacePanel).GetMethod("ShowAutoPoint",Private);
                var next=typeof(WorkspacePanel).GetMethod("ContinueJoint",Private);
                Action go=()=>{
                    int role=Get<int>(p,"pointRole");
                    var root=FeatureNames.Root(tool.SelectedIndex,role,name.Text);
                    next.Invoke(p,new object[]{tool.SelectedIndex,role,root});
                };
                Action<string,Pick[]> preview=(expected,picks)=>{
                    string oldName=name.Text;
                    int role=Get<int>(p,"pointRole");
                    show.Invoke(p,new object[]{picks});
                    Check(tool.SelectedIndex==Auto && name.Text==oldName && Get<int>(p,"pointRole")==role,
                        "selection changed name, mode or point role");
                    Check(create.Enabled==(expected!=null),"unexpected button state for "+(expected??"invalid pick"));
                    if (expected!=null) Check(create.Text==expected,"expected "+expected+", got "+create.Text);
                    Check(!String.IsNullOrWhiteSpace(hint.Text),"missing selection hint");
                };
                var circle=Item("circle"); var flat=Item("flat");
                Check(tool.SelectedIndex==Auto && kinds.Visible && name.Text=="hand_base_link.d","default auto mode");
                preview(null,new Pick[0]);
                name.SelectedItem="middle_dip.d";
                preview("创建圆弧中心点",new[]{circle});
                preview("创建面中心点",new[]{flat});
                preview("创建直边中点",new[]{Item("line")});
                preview("创建面中心点",new[]{Item("face")});
                preview(null,new[]{Item("edge")});
                preview(null,new[]{Item("point")});
                preview(null,new[]{new Pick{Kind="flat",Name="missing key"}});
                preview(null,new[]{new Pick{Kind="line",Key="missing endpoints",Name="line"}});
                preview(null,new[]{circle,flat});
                preview(null,new Pick[0]);
                preview("创建圆弧中心点",new[]{circle});
                go();
                Check(tool.SelectedIndex==4 && name.Text=="middle_dip.zb","point to coordinate system");
                Get<Button[]>(p,"steps")[0].PerformClick();
                Check(tool.SelectedIndex==Auto && name.Text=="middle_dip.d","return to automatic point");
                ((RadioButton)kinds.Controls[1]).Checked=true;
                Check(name.Text=="middle_dip.p1","first auxiliary point");
                preview("创建面中心点",new[]{flat});
                go();
                Check(tool.SelectedIndex==Auto && name.Text=="middle_dip.p2","second auxiliary point");
                preview("创建圆弧中心点",new[]{circle});
                go();
                Check(tool.SelectedIndex==2 && name.Text=="middle_dip.plane","auxiliary points to midplane");
                go(); go(); go();
                Check(tool.SelectedIndex==5 && name.Text=="middle_dip","projection to frame to axis");
                tool.SelectedIndex=Auto;
                Check(name.Text=="middle_dip.d","point role reset");
                name.Text="special_pivot";
                preview("创建面中心点",new[]{flat});
                preview("创建圆弧中心点",new[]{circle});
                preview(null,new Pick[0]);
                foreach (int mode in new[]{0,1}) {
                    tool.SelectedIndex=mode;
                    Check(create.Enabled && create.Text==(mode==0?"创建圆弧中心点":"创建面中心点"),
                        "manual mode "+mode);
                    Check(name.Text=="special_pivot","custom name lost");
                }
            }
            Console.WriteLine("PASS automatic point detection, invalidation, names, manual fallback and joint steps");
            return 0;
        } catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
