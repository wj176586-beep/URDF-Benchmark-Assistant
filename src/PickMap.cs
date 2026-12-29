using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;

namespace HandDatum {
    // Plain snapshots only. Never retain a selected COM entity in the panel.
    public sealed class Pick {
        public string Kind,Name,Detail,Key;
        public double[] Vector,Midpoint;
        public int Mark,FeatureId;
        public static string Position(double[] v){
            if(v==null||v.Length<3)return "";
            return string.Format(CultureInfo.InvariantCulture,"X {0:0.###}     Y {1:0.###}     Z {2:0.###} mm",v[0]*1000,v[1]*1000,v[2]*1000);
        }
    }
    public sealed class PickRow {
        public string Label,Text,Detail,State;
        internal Pick Item;
        public PickRow(string label,string text,string state,string detail="",Pick item=null){
            Label=label;Text=text;State=state;Detail=string.IsNullOrEmpty(detail)?text:detail;Item=item;
        }
    }
    public static class PickMap {
        static PickRow Slot(string caption,Pick item,string accepts,string prompt,bool automatic=false){
            if(item==null)return new PickRow(caption,prompt,"empty");
            if(accepts!="*"&&!accepts.Split('|').Contains(item.Kind))
                return new PickRow(caption,item.Name+" · "+prompt,"error",item.Detail+"\n"+prompt,item);
            return new PickRow(caption,item.Name,automatic?"auto":"manual",item.Detail,item);
        }
        static PickRow Named(string label,string root,string suffix,string kind,string hint,Func<string,Pick> find){
            if(string.IsNullOrEmpty(root))return new PickRow(label,hint,"empty");
            string key=root+suffix;
            var p=find(key);
            if(p==null)return new PickRow(label,"找不到 "+key,"error");
            return Slot(label,p,kind,hint,true);
        }
        static Pick At(Pick[] p,int index){return index>=0&&index<p.Length?p[index]:null;}
        static PickRow[] Extra(IEnumerable<PickRow> planned,Pick[] picks,int allowed){
            return planned.Concat(picks.Skip(allowed).Select(x=>new PickRow("多选",x.Name,"error",x.Detail,x))).ToArray();
        }
        static PickRow Direction(int axis,Pick p,bool flip,bool capture=false){
            var row=Slot("XYZ"[axis]+" 轴",p,capture?"flat|line|face":"flat|line","请选择平面或直边");
            if(flip&&p!=null){
                row.Text="反向 · "+row.Text;
                row.Detail+="\n已翻转此方向";
            }
            return row;
        }
        public static PickRow[] Assigned(CoordinatePicks saved,bool palm,string root,bool first,bool second,Func<string,Pick> find){
            var origin=saved.Origin;
            PickRow o;
            if(origin!=null)o=Slot("原点",origin,"*","");
            else if(palm)o=new PickRow("原点","仅拾取方向时可留空","empty");
            else{
                var p=string.IsNullOrEmpty(root)?null:find(root+".d");
                o=Slot("原点",p,"point","请单击基准点",true);
            }
            var rows=new PickRow[4];rows[0]=o;
            for(int k=0;k<2;k++){
                int axis="XYZ".IndexOf(saved.Order[k]);
                var row=Direction(axis,saved.Axis(axis),k==0?first:second,true);
                if(row.State=="empty")row.Text=row.Detail=axis==saved.Pending?"下一次点面或直边填入此轴":"等待选择";
                rows[1+axis]=row;
            }
            CheckDirections(rows,saved.Order,first,second);
            for(int axis=0;axis<3;axis++){
                string source=saved.ReusedFrom(axis);
                if(source==null)continue;
                var row=rows[axis+1];
                row.State="reused";
                row.Detail+="\n沿用 "+source+" 的方向参照";
            }
            return rows;
        }
        static void CheckDirections(PickRow[] rows,string axes,bool firstFlip,bool secondFlip){
            int a="XYZ".IndexOf(axes[0]),b="XYZ".IndexOf(axes[1]),free=3-a-b;
            var x=rows[a+1];var y=rows[b+1];
            var d=new PickRow("XYZ"[free]+" 轴","由 "+axes[0]+"、"+axes[1]+" 轴自动确定","derived");
            rows[free+1]=d;
            if(x.State!="manual"||y.State!="manual"||x.Item.Vector==null||y.Item.Vector==null)return;
            try{
                var matrix=AxisDirections.Build(axes,x.Item.Vector,y.Item.Vector,firstFlip,secondFlip);
                var u=G.Slice(matrix,free*3);
                d.Text="自动  "+G.Vector(u);
                d.Detail="装配体中的方向  "+G.Vector(u);
                x.Detail+="\n最终 "+"XYZ"[a]+" 轴  "+G.Vector(G.Slice(matrix,a*3));
                y.Detail+="\n最终 "+"XYZ"[b]+" 轴  "+G.Vector(G.Slice(matrix,b*3));
            }catch(InvalidOperationException ex){
                d.Text=d.Detail=ex.Message;d.State="error";
            }
        }
        static PickRow[] Directions(PickRow origin,string axes,bool first,bool second,Pick[] picks,int from){
            var rows=new PickRow[4];rows[0]=origin;
            for(int i=0;i<2;i++){
                int pos="XYZ".IndexOf(axes[i]);
                rows[pos+1]=Direction(pos,At(picks,from+i),i==0?first:second);
                if(rows[pos+1].State=="empty")rows[pos+1].Text="第 "+(i+1)+" 项 · 平面或直边";
            }
            CheckDirections(rows,axes,first,second);
            return Extra(rows,picks,from+2);
        }
        // SOLIDWORKS marks 1, 2, 4, 8 identify the property-page slots even
        // when the user fills them in a different order.
        public static PickRow[] Native(Pick[] picks){
            var rows=new PickRow[4];var extras=new List<Pick>();
            for(int i=0;i<4;i++){
                var slot=picks.Where(p=>p.Mark==(1<<i)).ToArray();
                var item=slot.FirstOrDefault();
                rows[i]=Slot(i==0?"原点":"XYZ"[i-1]+" 轴",item,"*","未选择");
                extras.AddRange(slot.Skip(1));
            }
            extras.AddRange(picks.Where(p=>p.Mark!=1&&p.Mark!=2&&p.Mark!=4&&p.Mark!=8));
            if(rows.Skip(1).Count(r=>r.Item!=null)==2){
                var d=rows.Skip(1).First(r=>r.Item==null);
                d.State="derived";d.Detail=d.Text="由 SOLIDWORKS 确定";
            }
            return rows.Concat(extras.Select(p=>Slot("已选",p,"*",""))).ToArray();
        }
        public static PickRow[] Rows(int mode,string axes,bool manual,string root,string source,bool flip1,bool flip2,Pick[] picks,Func<string,Pick> find){
            var a=At(picks,0);var b=At(picks,1);
            if(mode==0||mode==1)
                return Extra(new[]{mode==0?Slot("圆边",a,"circle","请选择圆边或圆弧"):Slot("面",a,"flat|face","请选择一个面")},picks,1);
            if(mode==2){
                var r=Slot("侧面 A",a,"flat","请选择平面");
                var s=Slot("侧面 B",b,"flat","请选择另一侧平面");
                if(r.State=="manual"&&s.State=="manual"&&a.Vector!=null&&b.Vector!=null&&Math.Abs(G.Dot(a.Vector,b.Vector))<=1-1e-9){
                    s.State="error";s.Text="不平行 · "+s.Text;s.Detail+="\n两个面不平行";
                }
                return Extra(new[]{r,s},picks,2);
            }
            if(mode==3||mode==5){
                bool projection=mode==3;
                string left=projection?"源点":"点 A",right=projection?"基准面":"点 B";
                string want=projection?"plane":"point",prompt=projection?"请选择基准面":"请选择第二个点";
                if(a==null)return new[]{Named(left,root,".p1","point","请选择基准点",find),
                    Named(right,root,projection?".plane":".p2",want,prompt,find)};
                if(projection && (a.Kind=="plane"||(b!=null&&b.Kind=="point"&&a.Kind!="point"))){var tmp=a;a=b;b=tmp;}
                return Extra(new[]{Slot(left,a,"point","请选择基准点"),Slot(right,b,want,prompt)},picks,2);
            }
            if(mode==4){
                bool explicitPoint=a!=null&&(!manual||a.Kind=="point"||picks.Length>=3);
                int from=explicitPoint?1:0;
                var point=explicitPoint?Slot("原点",a,"point","请选择基准点"):Named("原点",root,".d","point","请选择基准点",find);
                if(!manual){
                    var frame=Named("方向",source,"","frame","请选择已有坐标系",find);
                    if(frame.Item==null||frame.Item.Vector==null||frame.Item.Vector.Length<9)
                        return Extra(new[]{point,frame},picks,1);
                    var matrix=AxisDirections.Orient(frame.Item.Vector,axes,flip1,flip2);
                    var template=new List<PickRow>{point};
                    var reversed=AxisDirections.Changes(axes,flip1,flip2);
                    for(int i=0;i<3;i++){
                        var value=(reversed[i]?"反向  ":"")+G.Vector(G.Slice(matrix,3*i));
                        template.Add(new PickRow("XYZ"[i]+" 轴",value,i==AxisDirections.Free(axes)?"derived":"auto",
                            "复用 "+source+"\n最终方向  "+value));
                    }
                    return Extra(template,picks,1);
                }
                return Directions(point,axes,flip1,flip2,picks,from);
            }
            if(mode==7){
                bool withOrigin=picks.Length>=3||(a!=null&&(a.Kind=="point"||a.Kind=="circle"||a.Kind=="face"));
                var origin=Slot("原点",withOrigin?a:null,"point|flat|circle|face","仅拾取方向时可留空");
                return Directions(origin,axes,flip1,flip2,picks,withOrigin?1:0);
            }
            // Other two pages use the same read-only snapshot.
            if(mode==6){
                var edges=picks.Where(p=>p.Kind=="circle"||p.Kind=="line"||p.Kind=="edge").ToArray();
                var faces=picks.Except(edges).ToArray();
                var r=new List<PickRow>{Slot("圆边 A",At(edges,0),"circle","请选择第一条圆边"),Slot("圆边 B",At(edges,1),"circle","请选择第二条圆边")};
                if(faces.Length>0||edges.Length>2){
                    r.Add(Slot("侧面 A",At(faces,0),"flat","请选择平面"));
                    r.Add(Slot("侧面 B",At(faces,1),"flat","请选择另一侧平面"));
                }
                return Extra(r,edges.Skip(2).Concat(faces.Skip(2)).ToArray(),0);
            }
            return picks.Select((p,i)=>Slot("选择 "+(i+1),p,"*","")).ToArray();
        }
    }
}
