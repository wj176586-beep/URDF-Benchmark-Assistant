using System;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using HandDatum;

// Simulate successful writes at the panel boundary. No SOLIDWORKS session is used.
class DirectionReuseTest {
    const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    static T Field<T>(object obj,string name){return (T)obj.GetType().GetField(name,Hidden).GetValue(obj);}
    static object Call(WorkspacePanel p,string method,params object[] args){
        return typeof(WorkspacePanel).GetMethod(method,Hidden).Invoke(p,args);
    }
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static Pick Point(string root){return new Pick{Kind="point",Name=root+".d"};}
    static Pick Ref(string key,int axis){
        var v=new double[3];v[axis]=1;
        return new Pick{Kind=axis==2?"line":"flat",Key=key,Name=key,Vector=v};
    }
    static CoordinatePicks Read(WorkspacePanel p,int page,params Pick[] selected){
        return (CoordinatePicks)Call(p,"CaptureCoordinates",page,selected);
    }
    static void Toggle(Control picker,int axis){
        picker.GetType().GetMethod("Toggle").Invoke(picker,new object[]{axis});
    }
    static void Expect(WorkspacePanel p,string order,string first,string second,string reversed){
        var state=Read(p,2);
        Check(state.Order==order&&state.Pending==-1&&state.Origin==null,order+" order, directions and fresh origin");
        Check(state.Axis("XYZ".IndexOf(order[0])).Key==first&&state.Axis("XYZ".IndexOf(order[1])).Key==second,
            order+" expected "+first+" and "+second);
        var boxes=Field<CheckBox[]>(Field<Control>(p,"manualOrder"),"reverse");
        for(int i=0;i<3;i++)Check(boxes[i].Checked==reversed.Contains("XYZ"[i]),order+" flip "+"XYZ"[i]);
    }
    static void Next(WorkspacePanel p,string root,string next){
        Call(p,"RememberDirections",2,root+".zb");
        Check(Read(p,2).Origin==null,"release previous point even when staying on this step");
        Call(p,"AddFrame",root+".zb");
        Call(p,"ContinueJoint",4,0,root);
        Check(Field<ComboBox>(p,"tool").SelectedIndex==5,"advance to axis");
        Field<Button>(p,"nextLink").PerformClick();
        var name=Field<ComboBox>(p,"other");name.DroppedDown=false;
        name.SelectedItem=next+".d";
        Call(p,"ContinueJoint",Commands.AutoPoint,0,next);
        Check(name.Text==next+".zb","advance to "+next);
    }
    static void Manual(WorkspacePanel p){
        var tool=Field<ComboBox>(p,"tool");tool.SelectedIndex=4;
        Field<ComboBox>(p,"other").SelectedItem="index_dip.zb";
        var picker=Field<Control>(p,"manualOrder");
        Field<Button[]>(picker,"choices")[1].PerformClick();
        Field<Button>(picker,"swap").PerformClick();
        Toggle(picker,2);
        Read(p,2,Point("index_dip"),Ref("edge",2),Ref("plane",0));
        Next(p,"index_dip","middle_dip");
        Expect(p,"ZX","edge","plane","YZ");
        var origin=Point("middle_dip");
        var rows=PickMap.Assigned(Read(p,2),false,"middle_dip",true,false,n=>n==origin.Name?origin:null);
        Check(rows[0].State=="auto"&&rows[0].Text==origin.Name,"use next joint's point");
        Check(rows[1].State=="reused"&&rows[1].Detail.Contains("index_dip.zb")&&
              rows[2].State=="derived"&&rows[2].Text.Contains("-1")&&
              rows[3].State=="reused"&&rows[3].Text.Contains("反向"),"previous references, Y and flipped Z");
        Call(p,"Present",2,"test",rows,"",false,Read(p,2));
        var box=Field<Control[]>(p,"pickBoxes")[2];
        Check(Field<Control[]>(box,"slots")[1].AccessibleName.Contains("沿用"),"reuse badge");
        Read(p,2,origin);
        Field<Button[]>(box,"clearButtons")[0].PerformClick();
        var saved=Read(p,2);
        Check(saved.Pending==0&&saved.Axis(0)==null&&saved.Axis(2).Key=="edge"&&saved.Origin==origin,"clear inherited X");
        Read(p,2,Ref("updated",0));Toggle(picker,0);
        rows=PickMap.Assigned(Read(p,2),false,"middle_dip",true,true,n=>null);
        Check(rows[1].State=="manual"&&rows[3].State=="reused","only edited axis loses reuse badge");
        Next(p,"middle_dip","ring_dip");
        Expect(p,"ZX","edge","updated","XZ");

        Read(p,2,Point("ring_dip"));
        Field<Button>(p,"clearTool").PerformClick();
        saved=Read(p,2);
        Check(saved.Pending==2&&saved.Axis(0)==null&&saved.Axis(2)==null&&saved.Origin.Name=="ring_dip.d","clear both");
        Field<Button[]>(picker,"choices")[0].PerformClick();
        Read(p,2,Ref("unused",0),Ref("unusedY",1));
        tool.SelectedIndex=0;tool.SelectedIndex=4;
        Expect(p,"ZX","edge","updated","XZ");
        Field<Button>(p,"reload").PerformClick(); // A null host prevents reconnection after reset.
        tool.SelectedIndex=0;tool.SelectedIndex=4;
        saved=Read(p,2);
        Check(saved.Pending>=0&&Enumerable.Range(0,3).All(i=>saved.Axis(i)==null),"refresh clears references");
        Check(Field<CheckBox[]>(picker,"reverse").All(b=>!b.Checked),"refresh clears flips");
    }
    static void PalmAndTemplate(WorkspacePanel p){
        Call(p,"ShowPage",1);
        Toggle(Field<Control>(p,"orientation"),0);
        Read(p,1,Point("hand_base_link"),Ref("x",0),Ref("y",1));
        Call(p,"RememberDirections",1,"hand_base_link.zb");
        Call(p,"AddFrame","hand_base_link.zb");
        Check(Read(p,1).Origin==null,"palm origin released");
        Call(p,"ShowPage",2);
        Field<ComboBox>(p,"tool").SelectedIndex=4;
        Expect(p,"XY","x","y","XZ");
        Call(p,"AddFrame","source.zb");
        Field<ComboBox>(p,"other").SelectedItem="index_dip.zb";
        var manual=Field<CheckBox>(p,"manualDirections");manual.Checked=false;
        var source=Field<ComboBox>(p,"toolSrc");source.SelectedItem="source.zb";
        var flips=Field<CheckBox[]>(Field<Control>(p,"manualOrder"),"reverse");
        if(!flips[1].Checked)Toggle(Field<Control>(p,"manualOrder"),1);
        var before=flips.Select(f=>f.Checked).ToArray();
        Read(p,2,Point("index_dip"));
        Next(p,"index_dip","middle_dip");
        Check(Read(p,2).Origin==null&&!manual.Checked&&source.Text=="source.zb","restore template after axis default");
        Check(before.SequenceEqual(flips.Select(f=>f.Checked)),"template flips applied once");
    }
    static void Combinations(WorkspacePanel p){
        var tool=Field<ComboBox>(p,"tool");tool.SelectedIndex=4;
        var picker=Field<Control>(p,"manualOrder");
        var prop=picker.GetType().GetProperty("Order");
        var flips=Field<CheckBox[]>(picker,"reverse");
        foreach(string order in new[]{"XY","YX","XZ","ZX","YZ","ZY"}){
            int a="XYZ".IndexOf(order[0]),b="XYZ".IndexOf(order[1]);
            for(int mask=0;mask<4;mask++){
                prop.SetValue(picker,order,null);
                bool first=(mask&1)!=0,second=(mask&2)!=0;
                if(flips[a].Checked!=first)Toggle(picker,a);
                if(flips[b].Checked!=second)Toggle(picker,b);
                Read(p,2).Reset();
                Read(p,2,Point("old"),Ref("a",a),Ref("b",b));
                Call(p,"RememberDirections",2,"old.zb");
                tool.SelectedIndex=Commands.AutoPoint;
                Toggle(picker,a);Toggle(picker,b);
                tool.SelectedIndex=4;
                string reversed=(first?order.Substring(0,1):"")+(second?order.Substring(1):"")+
                    (first!=second?"XYZ".Substring(3-a-b,1):"");
                Expect(p,order,"a","b",reversed);
            }
        }
        Console.WriteLine("PASS all 24 pick-order and flip combinations across tool changes");
    }
    [STAThread] static int Main(){
        try{
            foreach(Action<WorkspacePanel> run in new Action<WorkspacePanel>[]{Manual,PalmAndTemplate,Combinations})
                using(var p=new WorkspacePanel(null)){p.Width=390;p.Height=920;p.CreateControl();run(p);}
            Console.WriteLine("PASS direction reuse, joint changes, origin isolation, edits, flips, refresh, palm and template");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
