using System;
using System.Drawing;
using System.Windows.Forms;

namespace HandDatum {
    internal sealed class AxisPicker : Panel {
        const string Axes="XYZ";
        static readonly string[] Pairs={"XY","XZ","YZ"};
        readonly float scale;
        readonly Button[] choices=new Button[3];
        readonly Button swap;
        readonly CheckBox[] reverse=new CheckBox[3];
        readonly ContextMenuStrip linked=new ContextMenuStrip();
        readonly ToolTip hints;
        readonly Label hint;
        readonly Font pairFont,bodyFont;
        readonly bool[] flips=new bool[3];
        string order="XY";
        bool editable=true,template;
        public void UseTemplate(bool value){
            if(template==value)return;
            template=value;swap.Visible=!value;Restyle();Arrange();
        }
        public event Action Changed;

        int Px(int n){return (int)Math.Round(n*scale);}
        public AxisPicker(float scale,ToolTip tips){
            this.scale=scale;hints=tips;
            DoubleBuffered=true;BackColor=Theme.White;TabStop=false;
            pairFont=Theme.Font(Px(14),true);bodyFont=Theme.Font(Px(13));
            for(int i=0;i<Pairs.Length;i++){
                string pair=Pairs[i];
                var button=choices[i]=new Button{Text=pair[0]+" + "+pair[1],Font=pairFont,TabIndex=i};
                button.Click+=(o,e)=>{if(!Uses(pair))Order=pair;};
                if(tips!=null)tips.SetToolTip(button,"指定 "+pair[0]+"、"+pair[1]+" 轴，自动计算 "+Remaining(pair)+" 轴");
                Controls.Add(button);
            }
            hint=new Label{Font=bodyFont,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
            swap=new Button{Text="交换顺序",Font=bodyFont,TabIndex=3};
            swap.Click+=(o,e)=>Order=new string(new[]{order[1],order[0]});
            if(tips!=null)tips.SetToolTip(swap,"交换两个方向的选择顺序，保留各轴的翻转设置。");
            Controls.Add(hint);Controls.Add(swap);
            for(int i=0;i<3;i++){
                int axis=i;
                var button=reverse[i]=new CheckBox{Text="翻转 "+Axes[i]+" 轴",TabIndex=4+i,
                    AccessibleName="翻转 "+Axes[i]+" 轴",AutoSize=false,AutoCheck=false,Font=bodyFont,
                    Cursor=Cursors.Hand,UseVisualStyleBackColor=false,BackColor=Theme.White};
                button.Click+=(o,e)=>RequestFlip(axis);
                Controls.Add(button);
            }
            Resize+=(o,e)=>Arrange();
            Arrange();Restyle();
        }
        static char Remaining(string pair){
            return Axes[3-Axes.IndexOf(pair[0])-Axes.IndexOf(pair[1])];
        }
        bool Uses(string pair){return Remaining(order)==Remaining(pair);}
        public string Order {
            get{return order;}
            set{
                if(value==null||value.Length!=2||value[0]==value[1]||
                    Axes.IndexOf(value[0])<0||Axes.IndexOf(value[1])<0)
                    throw new ArgumentException("请指定两个不同的坐标轴。","value");
                if(value==order)return;
                // Keep only explicitly defined axes common to both choices.
                for(int i=0;i<3;i++)
                    if(order.IndexOf(Axes[i])<0||value.IndexOf(Axes[i])<0)flips[i]=false;
                order=value;Restyle();NotifyChanged();
            }
        }
        public bool FirstFlip{get{return flips[Axes.IndexOf(order[0])];}}
        public bool SecondFlip{get{return flips[Axes.IndexOf(order[1])];}}
        public bool Flipped(int axis){
            if(axis<0||axis>2)throw new ArgumentOutOfRangeException("axis");
            return order.IndexOf(Axes[axis])<0?(FirstFlip^SecondFlip):flips[axis];
        }
        public void Toggle(int axis){
            if(axis<0||axis>2)throw new ArgumentOutOfRangeException("axis");
            if(!editable||order.IndexOf(Axes[axis])<0)return;
            flips[axis]=!flips[axis];NotifyChanged();
        }
        // Restore in one step. Changing the order and toggling the boxes one
        // by one would cause selection reads while the tool is still switching.
        public void Restore(DirectionPreset preset){
            order=preset==null?"XY":preset.Order;
            Array.Clear(flips,0,flips.Length);
            if(preset!=null){
                flips[Axes.IndexOf(order[0])]=preset.FirstFlip;
                flips[Axes.IndexOf(order[1])]=preset.SecondFlip;
            }
            Restyle();
        }
        void RequestFlip(int axis){
            if(!editable)return;
            if(order.IndexOf(Axes[axis])>=0){Toggle(axis);return;}
            // Changing the calculated axis requires changing one independent direction.
            string pair=order;
            while(linked.Items.Count>0){var old=linked.Items[0];linked.Items.RemoveAt(0);old.Dispose();}
            foreach(char member in pair){
                int partner=Axes.IndexOf(member);
                var entry=linked.Items.Add("同时翻转 "+Axes[axis]+" 轴与 "+member+" 轴");
                entry.Click+=(o,e)=>{if(pair==order)Toggle(partner);};
            }
            linked.Show(reverse[axis],new Point(0,reverse[axis].Height));
        }
        void UpdateFlips(){
            for(int axis=0;axis<3;axis++){
                var check=reverse[axis];
                bool derived=order.IndexOf(Axes[axis])<0;
                check.Enabled=editable;
                check.Checked=Flipped(axis);
                check.ForeColor=check.Checked?Theme.Sea:Theme.Ink;
                check.BackColor=check.Checked?Theme.Pale:Theme.White;
                if(hints!=null)hints.SetToolTip(check,derived?
                    "此轴自动计算。点这里选择另一根一起翻转的轴，保持右手坐标系。":
                    "翻转 "+Axes[axis]+" 轴，自动重算 "+Remaining(order)+" 轴。再次点击可还原。");
            }
        }
        void NotifyChanged(){UpdateFlips();var handler=Changed;if(handler!=null)handler();}
        public void SetEditable(bool enabled){
            if(editable==enabled)return;
            editable=enabled;Restyle();
        }
        void Restyle(){
            UpdateFlips();
            for(int i=0;i<choices.Length;i++){
                var b=choices[i];bool active=Uses(Pairs[i]);
                b.Enabled=editable;Theme.ActionStyle(b,active&&editable);
                b.AccessibleName=b.Text+(active?"，已选择":"");
                if(!editable){
                    b.BackColor=active?Theme.Pale:Theme.Paper;
                    b.FlatAppearance.BorderColor=Theme.Muted;
                    b.FlatAppearance.BorderSize=active?1:0;
                }
            }
            swap.Enabled=editable;Theme.ActionStyle(swap,false);
            if(!editable)swap.BackColor=Theme.Paper;
            hint.ForeColor=editable?Theme.Ink:Theme.Muted;
            hint.Text=template?"沿用模板方向，翻转 "+order[0]+" 或 "+order[1]+" 时联动 "+Remaining(order):
                "先选 "+order[0]+"，再选 "+order[1]+"，自动算 "+Remaining(order);
        }
        void Arrange(){
            int width=ClientSize.Width,gap=Px(4),top=Px(32),y=top+gap;
            int h=Math.Max(0,Math.Min(Px(30),ClientSize.Height-y));
            for(int i=0;i<3;i++){
                int x=i*(width+gap)/3,right=(i+1)*(width+gap)/3-gap;
                choices[i].SetBounds(x,0,Math.Max(0,right-x),top);
                reverse[i].SetBounds(x,Px(68),Math.Max(0,right-x),Px(29));
            }
            int w=Math.Min(width,Px(82));
            hint.SetBounds(0,y,Math.Max(0,template?width:width-w-gap),h);
            swap.SetBounds(width-w,y,w,h);
        }
        protected override void Dispose(bool disposing){
            base.Dispose(disposing);
            if(disposing){linked.Dispose();pairFont.Dispose();bodyFont.Dispose();}
        }
    }
}
