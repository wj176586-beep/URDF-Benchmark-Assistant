using System;
using HandDatum;

// Every read returns fresh objects, just like the selection monitor.
// Only names and persistent geometry keys identify the same selection.
class CoordinatePicksTest {
    const string A="thumb_cmc_pitch.d", B="hand_base_link.d";
    static Pick Point(string name){
        return new Pick{Kind="point",Name=name,Vector=new[]{0.0,0.0,0.0}};
    }
    static Pick Ref(string id,int axis,string kind="flat"){
        var v=new double[3];v[axis]=1;
        return new Pick{Kind=kind,Key=id,Name=kind+" "+id,Vector=kind=="face"?null:v};
    }
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static string Key(CoordinatePicks p,int i){return p.Axis(i)==null?null:p.Axis(i).Key;}
    static void Expect(CoordinatePicks p,string origin,string x,string y,string z,int next,string stage){
        Check(origin==null?p.Origin==null:p.Origin!=null&&p.Origin.Name==origin,stage+" origin");
        Check(Key(p,0)==x&&Key(p,1)==y&&Key(p,2)==z,stage+" assignments");
        Check(p.Pending==next,stage+" expected pending "+next+" got "+p.Pending);
    }
    static void SingleClicks(){
        var p=new CoordinatePicks();
        Check(p.Order=="XY","default pair");
        p.Read(new[]{Point(A)});
        Expect(p,A,null,null,null,0,"point");
        p.Read(new[]{Ref("bad",0,"face")});
        Expect(p,A,"bad",null,null,1,"keep mistaken curved face");
        p.Read(new[]{Ref("bad",0,"face")});
        Expect(p,A,"bad",null,null,1,"poll does not fill Y twice");
        p.Clear(0);
        p.Read(new[]{Ref("bad",0,"face")});
        Expect(p,A,null,null,null,0,"clear X before Y and ignore stale face");
        p.Read(new[]{Ref("x",0)});
        Expect(p,A,"x",null,null,1,"corrected X");
        p.Read(new Pick[0]);
        p.Read(new[]{Ref("y",1)});
        Expect(p,A,"x","y",null,-1,"ordinary single clicks");
        p.Read(new[]{Point(B)});
        p.Read(new Pick[0]);
        Expect(p,B,"x","y",null,-1,"replace point only");
        p.Clear(0);
        Expect(p,B,null,"y",null,0,"clear X keeps Y");
        p.Read(new[]{Ref("newX",0,"line")});
        Expect(p,B,"newX","y",null,-1,"refill X from edge");
        p.ClearDirections();
        p.Read(new[]{Ref("newX",0,"line")});
        Expect(p,B,null,null,null,0,"clear both preserves point, ignores old edge");
        p.Read(new Pick[0]);
        p.Read(new[]{Ref("newX",0,"line")});
        Expect(p,B,"newX",null,null,1,"same edge after user deselects and reselects");
        p.Reset();
        Expect(p,null,null,null,null,0,"reset removes origin");
    }
    static void MultiSelect(){
        var p=new CoordinatePicks();
        p.Read(new[]{Point(A),Ref("x",0),Ref("y",1)});
        Expect(p,A,"x","y",null,-1,"initial Ctrl selection");
        p.Clear(1);
        p.Read(new[]{Point(A),Ref("x",0),Ref("y",1)});
        Expect(p,A,"x",null,null,1,"stale Ctrl selection");
        p.Read(new[]{Point(A),Ref("x",0),Ref("other",1)});
        Expect(p,A,"x","other",null,-1,"same count but new reference");
        p.Order="XZ";
        Expect(p,A,"x",null,null,2,"retain X across pair change");
        p.Read(new[]{Ref("z",2)});
        p.Order="YZ";
        Expect(p,A,null,null,"z",1,"retain Z across pair change");
    }
    static void Orders(){
        foreach(string order in new[]{"XY","YX","XZ","ZX","YZ","ZY"}){
            int a="XYZ".IndexOf(order[0]),b="XYZ".IndexOf(order[1]);
            var p=new CoordinatePicks{Order=order};
            Check(p.Pending==a,order+" first");
            p.Read(new[]{Ref("a",a)});
            Check(p.Pending==b&&Key(p,a)=="a",order+" second");
            p.Read(new[]{Ref("b",b)});
            Check(p.Origin==null&&p.Pending==-1&&Key(p,b)=="b"&&p.Axis(3-a-b)==null,order+" no explicit point");
            p.Read(new[]{Point(A)});
            p.Clear(b);
            Check(p.Pending==b&&Key(p,a)=="a"&&p.Axis(b)==null,order+" clear second");
            p.Read(new[]{Ref("replacement",b)});
            Check(p.Pending==-1&&Key(p,b)=="replacement"&&p.Origin.Name==A,order+" refill second");
            p.ClearDirections();
            Check(p.Pending==a&&p.Origin.Name==A&&p.Axis(a)==null&&p.Axis(b)==null,order+" clear directions");
        }
    }
    static int Main(){
        try{
            SingleClicks();MultiSelect();Orders();
            Console.WriteLine("PASS sequential picks, origin replacement, targeted clears, stale snapshots, Ctrl selection and six orders");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
