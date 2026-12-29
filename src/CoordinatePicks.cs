using System;
using System.Linq;

namespace HandDatum {
    // Last successful definition in this document. Store unflipped geometry
    // snapshots OR the original template. Never copy the origin or live COM objects.
    internal sealed class DirectionPreset {
        public readonly string Name,Order,Template;
        public readonly bool FirstFlip,SecondFlip;
        readonly Pick[] axes=new Pick[3];
        public DirectionPreset(string name,string order,bool first,bool second,CoordinatePicks picks,string template){
            Name=name;Order=order;FirstFlip=first;SecondFlip=second;Template=template;
            if(template==null)
                for(int i=0;i<3;i++)axes[i]=picks.Axis(i);
        }
        public Pick Axis(int i){return axes[i];}
    }

    // SW may replace the entire selection on each click. Keep the assignments
    // independently of that list. No COM object is retained between clicks.
    public sealed class CoordinatePicks {
        readonly Pick[] directions=new Pick[3];
        DirectionPreset inherited;
        Pick[] last=new Pick[0];
        string order="XY";
        int target=-1;
        public Pick Origin {get;private set;}
        public Pick Axis(int axis){return directions[axis];}
        public string Order {
            get{return order;}
            set{
                if(order==value)return;
                directions[AxisDirections.Free(value)]=null;
                order=value;target=-1;
            }
        }
        public int Pending {
            get{
                if(target>=0)return target;
                foreach(char axis in order){
                    int i="XYZ".IndexOf(axis);
                    if(directions[i]==null)return i;
                }
                return -1;
            }
        }
        public void Clear(int axis){
            if(axis<0||axis>2||axis==AxisDirections.Free(order))return;
            directions[axis]=null;target=axis;
        }
        public void ClearDirections(){Array.Clear(directions,0,3);target=-1;}
        public void Reset(){ClearDirections();Origin=null;last=new Pick[0];inherited=null;}
        internal void Restore(DirectionPreset preset){
            Reset();
            Order=preset.Order;
            inherited=preset;
            for(int i=0;i<3;i++)directions[i]=preset.Axis(i);
        }
        internal string ReusedFrom(int axis){
            return inherited!=null&&directions[axis]!=null&&directions[axis]==inherited.Axis(axis)
                ?inherited.Name:null;
        }
        internal static bool Same(Pick a,Pick b){
            return a!=null&&b!=null&&a.Kind==b.Kind&&
                (a.Kind=="point"?a.Name==b.Name:(a.Key??a.Name)==(b.Key??b.Name));
        }
        public void Read(Pick[] selected){Read(selected,true,false,false);}
        internal bool Read(Pick[] selected,bool manual,bool palm,bool faceOrigin){
            bool consumed=false;
            for(int i=0;i<selected.Length;i++){
                Pick p=selected[i];
                if(last.Any(old=>Same(p,old)))continue;
                bool face=p.Kind=="flat"||p.Kind=="face";
                bool surfaceOrigin=palm&&face&&(faceOrigin&&!consumed||
                    (i==0&&selected.Length==3&&Origin==null));
                if(p.Kind=="point"||surfaceOrigin||(palm&&p.Kind=="circle")){
                    Origin=p;consumed=true;
                }else if(manual&&(face||p.Kind=="line")){
                    int axis=Pending;
                    if(axis>=0){directions[axis]=p;target=-1;}
                }
            }
            // Clearing a row deliberately leaves this baseline intact. A poll
            // with the same SW selection must not re-fill the cleared row.
            last=selected;
            return consumed;
        }
        internal Pick[] Ordered(){
            return order.Select(a=>directions["XYZ".IndexOf(a)]).ToArray();
        }
    }
}
