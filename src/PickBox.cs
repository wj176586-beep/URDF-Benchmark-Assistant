using System;
using System.Drawing;
using System.Windows.Forms;

namespace HandDatum {
    // Updating a snapshot must not move focus or recreate the clear buttons.
    internal sealed class PickBox : Panel {
        const int Header=24,Pitch=31;
        const TextFormatFlags OneLine=TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|
            TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter;
        readonly float scale;
        readonly ToolTip tips;
        readonly Font bodyFont,titleFont,smallFont;
        readonly Label heading,note;
        readonly Slot[] slots=new Slot[6];
        readonly Button[] clearButtons=new Button[3];
        string editableAxes;
        public event Action<int> ClearAxis;
        int count,labelWidth,noteHeight,lastWidth=-1;
        bool warn,ready;

        int Px(int value){return (int)Math.Round(value*scale);}
        public PickBox(float scale,ToolTip tips){
            this.scale=scale;this.tips=tips;
            DoubleBuffered=true;TabStop=false;BackColor=Theme.White;
            bodyFont=Theme.Font(Px(13));titleFont=Theme.Font(Px(14),true);smallFont=Theme.Font(Px(12));
            heading=new Label{Font=titleFont,ForeColor=Theme.Ink,AutoEllipsis=true,
                TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false};
            note=new Label{Font=bodyFont,AutoEllipsis=true,UseMnemonic=false,
                TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(Px(6),0,Px(6),0)};
            Controls.Add(heading);Controls.Add(note);
            for(int i=0;i<slots.Length;i++){
                slots[i]=new Slot(this){Visible=false};
                Controls.Add(slots[i]);
            }
            for(int i=0;i<3;i++){
                int axis=i;
                var b=clearButtons[i]=new Button{Text="清除",AccessibleName="清除 "+"XYZ"[i]+" 轴",
                    Font=smallFont,Visible=false,TabIndex=i,UseMnemonic=false};
                Theme.ActionStyle(b,false);
                b.Click+=(o,e)=>{
                    var handler=ClearAxis;
                    if(handler!=null&&editableAxes!=null&&editableAxes.IndexOf("XYZ"[axis])>=0)handler(axis);
                };
                Controls.Add(b);
            }
            ready=true;
        }

        // Keep independent copies of the displayed strings. A polling caller may reuse rows.
        public int Present(string heading,PickRow[] rows,string note,bool warning,string editableAxes=null,int pending=-1){
            heading=heading??"";note=note??"";
            int n=Math.Min(slots.Length,rows==null?0:rows.Length);
            if(n!=4||string.IsNullOrEmpty(editableAxes))editableAxes=null;
            bool modeChanged=this.editableAxes!=editableAxes;
            bool change=modeChanged||count!=n||warn!=warning||this.heading.Text!=heading||this.note.Text!=note;
            for(int i=0;i<n;i++){
                bool axis=editableAxes!=null&&i>0;
                bool computed=axis&&editableAxes.IndexOf("XYZ"[i-1])<0;
                change|=slots[i].UpdateValue(rows[i],axis&&!computed&&i-1==pending,computed);
            }
            if(change){
                SuspendLayout();
                try{
                    if(modeChanged){
                        this.editableAxes=editableAxes;
                        for(int i=0;i<3;i++){
                            var b=clearButtons[i];
                            bool enabled=editableAxes!=null&&editableAxes.IndexOf("XYZ"[i])>=0;
                            b.Visible=editableAxes!=null;
                            b.Enabled=enabled;
                            b.BackColor=enabled?Theme.Pale:Theme.Paper;
                            b.AccessibleDescription=enabled?"清除后，下个方向参照填入 "+"XYZ"[i]+" 轴。":
                                "此轴自动计算。请更改选轴组合后再手选。";
                            tips.SetToolTip(b,b.AccessibleDescription);
                        }
                    }
                    if(this.heading.Text!=heading){this.heading.Text=heading;tips.SetToolTip(this.heading,heading);}
                    if(this.note.Text!=note){this.note.Text=note;tips.SetToolTip(this.note,note);}
                    this.note.Visible=note.Length!=0;
                    this.note.ForeColor=warning?Theme.Amber:Theme.Ink;
                    this.note.BackColor=warning?Theme.Sand:Theme.Paper;
                    this.heading.ForeColor=warning?Theme.Amber:Theme.Ink;
                    warn=warning;
                    for(int i=Math.Min(count,n);i<Math.Max(count,n);i++)slots[i].Visible=i<n;
                    count=n;
                    labelWidth=Px(42);
                    for(int i=0;i<n;i++)labelWidth=Math.Max(labelWidth,slots[i].LabelWidth+Px(8));
                    lastWidth=-1;
                    Arrange();
                }finally{ResumeLayout(false);}
            }else if(lastWidth!=ClientSize.Width)Arrange();
            return Header+Pitch*count+noteHeight;
        }
        protected override void OnSizeChanged(EventArgs e){
            base.OnSizeChanged(e);
            if(ready&&lastWidth!=ClientSize.Width)Arrange();
        }
        void Arrange(){
            int w=lastWidth=ClientSize.Width;
            heading.SetBounds(0,0,w,Px(Header));
            for(int i=0;i<count;i++){
                int y=Px(Header+i*Pitch),width=w;
                if(editableAxes!=null&&i>0){
                    int buttonWidth=Math.Min(w,Px(46));
                    width=Math.Max(0,w-buttonWidth-Px(4));
                    clearButtons[i-1].SetBounds(w-buttonWidth,y+Px(2),buttonWidth,Px(Pitch)-Px(4));
                }
                slots[i].SetBounds(0,y,width,Px(Pitch));
                slots[i].Invalidate();
            }
            if(note.Text.Length==0){noteHeight=0;return;}
            bool two=note.Text.IndexOf('\n')>=0||
                TextRenderer.MeasureText(note.Text,bodyFont,Size.Empty,OneLine).Width>w-Px(20);
            noteHeight=two?44:32;
            note.SetBounds(0,Px(Header+count*Pitch),w,Px(noteHeight-1));
        }
        protected override void Dispose(bool disposing){
            base.Dispose(disposing);
            if(disposing&&ready){ready=false;bodyFont.Dispose();titleFont.Dispose();smallFont.Dispose();}
        }

        sealed class Slot : Control {
            readonly PickBox box;
            string label,value,detail,state,tag;
            Color border,chip,ink;
            bool pending;
            public int LabelWidth {get; private set;}
            public Slot(PickBox box){
                this.box=box;TabStop=false;AccessibleRole=AccessibleRole.StaticText;
                SetStyle(ControlStyles.Selectable,false);
                SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|
                    ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
            }
            public bool UpdateValue(PickRow row,bool next,bool computed){
                string l=row==null?"":row.Label??"", t=row==null?"":row.Text??"";
                string d=row==null?"":row.Detail??"", s=row==null?"empty":row.State??"empty";
                if(computed)d+="\n此轴自动计算。要手选此轴，请更改选轴组合。";
                if(l==label&&t==value&&d==detail&&s==state&&pending==next)return false;
                if(l!=label)LabelWidth=TextRenderer.MeasureText(l,box.bodyFont,Size.Empty,OneLine).Width;
                label=l;value=t;detail=d;state=s;pending=next;
                BackColor=next?Color.FromArgb(224,242,255):Theme.White;
                switch(s){
                case "manual":
                    tag="已选";ink=Theme.Sea;chip=Theme.Pale;border=Color.FromArgb(115,182,170);break;
                case "reused":
                case "auto":
                    tag=s=="reused"?"沿用":"自动";ink=Color.FromArgb(34,91,152);chip=Color.FromArgb(230,242,255);
                    border=Color.FromArgb(145,182,220);break;
                case "derived":
                    tag="推算";ink=Color.FromArgb(88,75,139);chip=Color.FromArgb(241,238,253);
                    border=Color.FromArgb(194,184,221);break;
                case "error":
                    tag="错误";ink=Theme.Amber;chip=Theme.Sand;border=Color.FromArgb(214,142,65);break;
                default:
                    tag="待选";ink=Theme.Muted;chip=Theme.Paper;border=Color.FromArgb(186,201,210);break;
                }
                if(pending){
                    tag="请选";ink=Theme.White;chip=Color.FromArgb(0,95,155);border=chip;
                }
                AccessibleName=label+"  "+tag+"  "+value;AccessibleDescription=d;
                box.tips.SetToolTip(this,AccessibleName+(d.Length>0&&d!=value?"\n"+d:""));
                Invalidate();return true;
            }
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;
                int x=box.labelWidth,gap=box.Px(6),badge=box.Px(37);
                TextRenderer.DrawText(g,label,box.bodyFont,new Rectangle(0,0,x,Height),pending?chip:Theme.Ink,OneLine);
                if(Width-x<=badge+2*gap||Height<5)return;
                var rect=new Rectangle(x,box.Px(2),Width-x-1,Height-box.Px(4)-1);
                using(var pen=new Pen(border))g.DrawRectangle(pen,rect);
                var status=new Rectangle(rect.Right-badge,rect.Top+1,badge-1,rect.Height-1);
                using(var fill=new SolidBrush(chip))g.FillRectangle(fill,status);
                TextRenderer.DrawText(g,tag,box.smallFont,status,ink,OneLine|TextFormatFlags.HorizontalCenter);
                var text=new Rectangle(x+gap,0,status.Left-x-2*gap,Height);
                TextRenderer.DrawText(g,value,box.bodyFont,text,
                    pending?Theme.Ink:state=="error"?Theme.Amber:state=="empty"?Theme.Muted:Theme.Ink,
                    OneLine|TextFormatFlags.EndEllipsis);
            }
        }
    }
}
