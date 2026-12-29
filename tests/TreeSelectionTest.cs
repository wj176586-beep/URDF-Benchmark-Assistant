using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using HandDatum;
using SolidWorks.Interop.sldworks;

// Managed stand-ins for the small set of COM methods used for result highlighting.
class TreeSelectionTest {
    sealed class Stub : RealProxy {
        readonly Func<string,object[],object> call;
        public Stub(Type type,Func<string,object[],object> call):base(type){this.call=call;}
        public override IMessage Invoke(IMessage msg){
            var m=(IMethodCallMessage)msg;
            try{return new ReturnMessage(call(m.MethodName,m.Args),null,0,m.LogicalCallContext,m);}
            catch(Exception ex){return new ReturnMessage(ex,m);}
        }
        public static T Of<T>(Func<string,object[],object> call){
            return (T)new Stub(typeof(T),call).GetTransparentProxy();
        }
    }
    static readonly Type tree=typeof(Cad).Assembly.GetType("HandDatum.TreeSelection");
    static readonly List<int> marks=new List<int>();
    static readonly List<IFeature> features=new List<IFeature>();
    static bool scroll;
    static int changes;
    static IFeature Feature(string type,bool fail=false){
        IFeature f=null;
        f=Stub.Of<IFeature>((method,args)=>{
            if(method=="get_Name"||method=="GetTypeName2")return type;
            Check(method=="Select2"&&(bool)args[0]&&scroll,"selection must append while visible");
            if(fail)return false;
            marks.Add((int)args[1]);features.Add(f);
            return true;
        });
        return f;
    }
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    static void Reset(){features.Clear();marks.Clear();}
    static int Main(){
        try{
            var app=Stub.Of<ISldWorks>((method,args)=>{
                Check((int)args[0]==64,"unexpected preference");
                if(method=="GetUserPreferenceToggle")return scroll;
                Check(method=="SetUserPreferenceToggle","unexpected app method");
                scroll=(bool)args[1];changes++;return null;
            });
            var sel=Stub.Of<ISelectionMgr>((method,args)=>{
                int index=(int)args[0];
                if(method=="GetSelectedObjectCount2")return index==-1?marks.Count:marks.Count(n=>n==index);
                if(method=="GetSelectedObjectMark")return marks[index-1];
                if(method=="GetSelectedObject6")return features[index-1];
                throw new Exception(method);
            });
            var pick=tree.GetMethod("Select",BindingFlags.NonPublic|BindingFlags.Static);
            Action<IFeature[]> show=items=>pick.Invoke(null,new object[]{app,sel,items});
            Func<bool,int,int[]> inputs=(cmd,mode)=>(int[])tree.GetMethod("Inputs").Invoke(null,new object[]{sel,marks.Count,cmd,mode});
            var point=Feature("RefPoint");var plane=Feature("RefPlane");var frame=Feature("CoordSys");var axis=Feature("RefAxis");
            foreach(var f in new[]{point,plane,frame,axis}){
                Reset();show(new[]{f});
                Check(!scroll&&marks.Count==1&&marks[0]==16384&&features[0]==f,"single result");
                Check(inputs(false,6).Length==0&&inputs(true,6).SequenceEqual(new[]{1}),"native mark");
                marks.Add(0);features.Add(point);
                Check(inputs(false,4).SequenceEqual(new[]{2}),"Ctrl manual input");
                Check(inputs(false,3).SequenceEqual(f==plane?new[]{1,2}:new[]{2}),"projection source");
                marks[0]=0;
                Check(inputs(false,5).SequenceEqual(new[]{1,2}),"same feature reselected");
            }
            Reset();changes=0;scroll=true;show(new[]{point,point,plane,point,frame,axis});
            Check(scroll&&changes==0&&inputs(false,-1).Length==0&&marks.Count==6,"batch with option already on");
            marks.Add(0);marks.Add(0);
            Check(inputs(false,2).SequenceEqual(new[]{7,8}),"new side faces");
            Reset();scroll=false;bool failed=false;
            try{show(new[]{Feature("RefPoint",true)});}catch(TargetInvocationException ex){failed=ex.InnerException is InvalidOperationException;}
            Check(failed&&!scroll&&changes==2,"restore on failure");
            features.Add(point);marks.Add(0);failed=false;
            try{show(new[]{frame});}catch(TargetInvocationException ex){failed=ex.InnerException is InvalidOperationException;}
            Check(failed&&!scroll&&marks.SequenceEqual(new[]{0}),"preserve concurrent selection");
            Console.WriteLine("PASS result selection, manual references, projection, batch, native marks and restoration (simulated COM)");
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
