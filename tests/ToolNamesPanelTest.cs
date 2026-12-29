using System;
using System.Reflection;
using System.Windows.Forms;
using HandDatum;

// Exercise our controls in memory. There is no SOLIDWORKS connection or feature creation.
class ToolNamesPanelTest {
    static T Get<T>(WorkspacePanel panel,string name){
        return (T)typeof(WorkspacePanel).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(panel);
    }
    static void Check(bool ok,string message){
        if(!ok)throw new Exception(message);
    }
    static void CheckNavigation(WorkspacePanel p){
        var tabs=Get<Button[]>(p,"tabs");
        var pages=Get<Control[]>(p,"pages");
        var picks=Get<Control[]>(p,"pickBoxes");
        Check(tabs.Length==2&&pages.Length==2&&picks.Length==2,"two tabs, pages and selection displays");
        Check(tabs[0].Text=="创建关节"&&tabs[1].Text=="独立工具","tab labels and order");
        Check(tabs[0].Left==0&&tabs[0].Right==tabs[1].Left&&tabs[1].Right==tabs[1].Parent.ClientSize.Width,
            "tabs fill navigation width");
        Check(pages[1].Visible&&!pages[0].Visible&&picks[1].Visible,"start in independent tools");
        tabs[0].PerformClick();
        Check(pages[0].Visible&&!pages[1].Visible&&picks[0].Visible&&!picks[1].Visible,"open joint page");
        tabs[1].PerformClick();
        Check(pages[1].Visible&&!pages[0].Visible&&picks[1].Visible&&!picks[0].Visible,"return to independent tools");
        Console.WriteLine("PASS two-tab navigation, default page and selection displays");
    }
    [STAThread] static int Main(){
        Application.EnableVisualStyles();
        using(var p=new WorkspacePanel(null)){
            p.Width=388;p.Height=890;
            p.CreateControl();
            CheckNavigation(p);
            var tool=Get<ComboBox>(p,"tool");
            var box=Get<ComboBox>(p,"other");
            var kinds=Get<Panel>(p,"pointKinds");
            var direction=Get<ComboBox>(p,"toolSrc");
            var sign=Get<ComboBox>(p,"toolSign");
            var create=Get<Button>(p,"doTool");
            Check(box.DropDownStyle==ComboBoxStyle.DropDown && box.Items.Count==22,"editable list");
            Check(box.Text=="hand_base_link.d","first item "+box.Text);
            Check(!direction.Visible&&!sign.Visible&&kinds.Visible,"point controls");
            box.SelectedItem="index_mcp_pitch.d";
            ((RadioButton)kinds.Controls[1]).Checked=true;
            Check(box.Text=="index_mcp_pitch.p1","p1 "+box.Text);
            ((RadioButton)kinds.Controls[2]).Checked=true;
            Check(box.Text=="index_mcp_pitch.p2","p2 "+box.Text);
            string[] ends={".p2",".p2",".plane",".d",".zb",""};
            foreach(int mode in new[]{1,2,3,4,5,0,3,5,4,1,0}){
                tool.SelectedIndex=mode;
                Check(box.Text=="index_mcp_pitch"+ends[mode],"mode "+mode+" "+box.Text);
                Check(kinds.Visible==(mode<2)&&!direction.Visible&&sign.Visible==(mode==5),"mode "+mode+" fields");
                Check(Get<Control>(p,"manualOrder").Visible==(mode==4),"manual startup");
                Check(create.Top>box.Bottom&&(!sign.Visible||create.Top>sign.Bottom),"overlap");
            }
            box.Text="extra_joint_pivot";
            tool.SelectedIndex=3;
            Check(box.Text=="extra_joint_pivot","custom "+box.Text);
            box.SelectedItem="middle_dip.d";
            tool.SelectedIndex=4;
            Check(box.Text=="middle_dip.zb","reselect");
            tool.SelectedIndex=0;
            ((RadioButton)kinds.Controls[0]).Checked=true;
            Check(box.Text=="middle_dip.d","return to point");
            var next=typeof(WorkspacePanel).GetMethod("ContinueJoint",BindingFlags.NonPublic|BindingFlags.Instance);
            Action go=()=>next.Invoke(p,new object[]{tool.SelectedIndex,Get<int>(p,"pointRole"),FeatureNames.Root(tool.SelectedIndex,Get<int>(p,"pointRole"),box.Text)});
            go();Check(box.Text=="middle_dip.zb","point to frame");go();Check(box.Text=="middle_dip","frame to axis");go();Check(tool.SelectedIndex==5,"stay on axis");
            tool.SelectedIndex=0;box.SelectedIndex=0;go();go();
            Check(tool.SelectedIndex==4&&box.Text=="hand_base_link.zb","palm has no axis step");
            tool.SelectedIndex=0;box.SelectedItem="index_mcp_pitch.d";((RadioButton)kinds.Controls[1]).Checked=true;
            foreach(string ending in new[]{".p2",".plane",".d",".zb",""}){
                go();Check(box.Text=="index_mcp_pitch"+ending,"flow "+box.Text+" expected "+ending);
            }
            tool.SelectedIndex=0;Get<CheckBox>(p,"advance").Checked=false;go();Check(tool.SelectedIndex==0,"optional");
            Console.WriteLine("PASS single joint order, both paths and palm");
            Console.WriteLine("PASS independent picker, 6 modes, auxiliary points, visible controls, custom names");
        }
        return 0;
    }
}
