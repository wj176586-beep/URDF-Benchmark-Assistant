using System;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using HandDatum;

class CoordinatePanelTest {
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static T Field<T>(object obj,string name){return (T)obj.GetType().GetField(name,Hidden).GetValue(obj);}
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static Pick Face(string key,int axis){
        var v=new double[3];v[axis]=1;
        return new Pick{Kind="flat",Name="plane "+key,Key=key,Vector=v};
    }
    [STAThread] static int Main(){
        try{
            using(var p=new WorkspacePanel(null)){
                p.Width=384;p.Height=900;p.CreateControl();
                var tool=Field<ComboBox>(p,"tool");tool.SelectedIndex=4;
                var point=new Pick{Kind="point",Name="thumb_cmc_pitch.d"};
                var x=Face("X",0);var y=Face("Y",1);
                foreach(var page in new[]{2,1}){
                    typeof(WorkspacePanel).GetMethod("ShowPage",Hidden).Invoke(p,new object[]{page});
                    var picker=Field<Control>(p,page==2?"manualOrder":"orientation");
                    var saved=Field<CoordinatePicks>(p,page==2?"toolPicks":"palmPicks");
                    var box=Field<Control[]>(p,"pickBoxes")[page];
                    var buttons=Field<Button[]>(box,"clearButtons");
                    Action<Pick> click=item=>typeof(WorkspacePanel).GetMethod("CaptureCoordinates",Hidden)
                        .Invoke(p,new object[]{page,item==null?new Pick[0]:new[]{item}});
                    Func<PickRow[]> draw=()=>{
                        var rows=PickMap.Assigned(saved,page==1,null,false,false,s=>null);
                        typeof(WorkspacePanel).GetMethod("Present",Hidden).Invoke(p,
                            new object[]{page,"test",rows,"",false,saved});
                        return rows;
                    };
                    click(point);click(x);click(y);
                    var before=draw();
                    Check(before[0].Text==point.Name&&before[1].Text==x.Name&&before[2].Text==y.Name,"initial references");
                    Check(buttons.All(b=>b.Visible)&&buttons[0].Enabled&&buttons[1].Enabled&&!buttons[2].Enabled,"XY buttons");
                    buttons[0].PerformClick();click(y);
                    var after=draw();
                    Check(after[0].Text==point.Name&&after[1].State=="empty"&&after[2].Text==y.Name&&saved.Pending==0,"clear X");
                    Check(Field<Control[]>(box,"slots")[1].AccessibleName.Contains("请选"),"highlight X");
                    click(Face("newX",0));click(null);
                    Check(draw()[1].Text.Contains("newX")&&saved.Axis(1)==y,"replace X");
                    Field<Button[]>(picker,"choices")[1].PerformClick();click(null);draw();
                    Check(saved.Pending==2&&buttons[2].Enabled&&!buttons[1].Enabled,"XZ buttons");
                    click(Face("Z",2));buttons[2].PerformClick();click(null);
                    Check(saved.Pending==2&&saved.Axis(0)!=null,"target Z");
                    if(page==2)Field<Button>(p,"clearTool").PerformClick();
                    else typeof(WorkspacePanel).GetMethod("ClearCoordinate",Hidden).Invoke(p,new object[]{1,-1});
                    Check(saved.Origin==point&&saved.Axis(0)==null&&saved.Pending==0,"keep origin");
                    if(page==1){
                        Field<CheckBox>(p,"takeFace").Checked=true;click(y);click(x);
                        Check(saved.Origin==y&&saved.Axis(0)==x&&!Field<CheckBox>(p,"takeFace").Checked,"palm face origin");
                    }
                    typeof(WorkspacePanel).GetMethod("Present",Hidden).Invoke(p,
                        new object[]{page,"native",before,"",false,null});
                    Check(buttons.All(b=>!b.Visible),"native command is read-only");
                }
            }
            Console.WriteLine("PASS single-click coordinate UI, actual X and Z clear buttons, XY/XZ, point retention, palm and native modes");
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
