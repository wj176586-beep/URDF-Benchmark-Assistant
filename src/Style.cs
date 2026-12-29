using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Linq;

namespace HandDatum {
    public static class Theme {
        public static Color Ink=Color.FromArgb(25,46,60), Muted=Color.FromArgb(77,99,113),
            Sea=Color.FromArgb(0,105,99), Pale=Color.FromArgb(226,244,240), Paper=Color.FromArgb(245,248,249),
            White=Color.White, Amber=Color.FromArgb(147,70,11), Sand=Color.FromArgb(255,241,218);
        public static Font Font(float px,bool bold=false){return new Font("Microsoft YaHei UI",px,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
        public static Bitmap Mark(int size,bool second=false){
            var b=new Bitmap(size,size);
            using(var g=Graphics.FromImage(b)){
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.Clear(second?Ink:Sea);
                g.ScaleTransform(size/32f,size/32f);
                using(var p=new Pen(Color.White,2)){
                    g.DrawLine(p,14,19,14,5);g.DrawLine(p,14,19,27,22);g.DrawLine(p,14,19,6,26);
                    g.DrawLines(p,new Point[]{new Point(10,10),new Point(14,5),new Point(18,10)});
                    g.DrawLines(p,new Point[]{new Point(23,17),new Point(28,22),new Point(22,25)});
                    g.FillEllipse(Brushes.Gold,10,15,8,8);
                }
            }
            return b;
        }
        public static void ActionStyle(Button b,bool primary){
            b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
            b.UseVisualStyleBackColor=false;b.ForeColor=primary?White:Sea;
            b.BackColor=primary?Sea:Pale;b.Cursor=Cursors.Hand;
        }
        public static DialogResult Alert(Control parent,string msg,string title,MessageBoxButtons b=MessageBoxButtons.OK){
            return MessageBox.Show(parent,msg,title,b,b==MessageBoxButtons.OK?MessageBoxIcon.Information:MessageBoxIcon.Question,
                b==MessageBoxButtons.YesNo?MessageBoxDefaultButton.Button2:MessageBoxDefaultButton.Button1);
        }
    }
    // Responsive rows with vertical scroll for a narrow task pane.
    internal sealed class Sheet:Panel{
        sealed class Row { public int Y,H; public bool Hidden; public Control[] Items; public float Split; }
        readonly System.Collections.Generic.List<Row> rows=new System.Collections.Generic.List<Row>();
        int y=5;
        float scale;
        public Sheet(float ratio){
            scale=ratio;BackColor=Theme.White;AutoScroll=true;Font=Theme.Font(Px(14));ForeColor=Theme.Ink;Dock=DockStyle.Fill;
        }
        int Px(int n){return (int)Math.Round(n*scale);}
        public void Add(int height,Control c,Control d=null,float split=0.5f){
            var row=new Row{Y=y,H=height,Items=d==null?new[]{c}:new[]{c,d},Split=split};
            foreach(var k in row.Items){if(k is Button)k.Font=Theme.Font(Px(13),true);Controls.Add(k);}
            rows.Add(row);y+=height+4;AutoScrollMinSize=new Size(0,Px(y+8));Arrange();
        }
        public Label TextRow(string text,int height=23,bool strong=false){
            var label=new Label{Text=text,ForeColor=strong?Theme.Ink:Theme.Muted,
                Font=Theme.Font(Px(strong?14:13),strong),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
            Add(height,label);return label;
        }
        public void Title(string text){y+=4;TextRow(text,24,true);}
        public void RowHeight(Control control,int height){
            var row=rows.First(r=>r.Items[0]==control);
            int delta=height-row.H;
            if(delta==0)return;
            foreach(var later in rows.Where(r=>r.Y>row.Y))later.Y+=delta;
            row.H=height;y+=delta;
            AutoScrollMinSize=new Size(0,Px(y+8-rows.Where(r=>r.Hidden).Sum(r=>r.H+4)));
            Arrange();
        }
        public void ShowRow(Control control,bool show){
            var row=rows.First(r=>r.Items[0]==control);
            if(row.Hidden==!show)return;
            row.Hidden=!show;
            foreach(var item in row.Items)item.Visible=show;
            AutoScrollMinSize=new Size(0,Px(y+8-rows.Where(r=>r.Hidden).Sum(r=>r.H+4)));
            Arrange();
        }
        protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);Arrange();}
        void Arrange(){
            if(rows==null||scale==0)return;
            int w=ClientSize.Width-Px(28);if(w<60)return;int top=AutoScrollPosition.Y;
            int skipped=0;
            foreach(var r in rows){
                if(r.Hidden){skipped+=r.H+4;continue;}
                int mid=(int)((w-Px(8))*r.Split);
                r.Items[0].SetBounds(Px(14),top+Px(r.Y-skipped),r.Items.Length==1?w:mid,Px(r.H));
                if(r.Items.Length>1)r.Items[1].SetBounds(Px(22)+mid,top+Px(r.Y-skipped),w-mid-Px(8),Px(r.H));
            }
        }
    }
    internal sealed class Review : Form{
        public Review(JointPlan plan,string message,bool blocked,bool exceptional){
            AutoScaleMode=AutoScaleMode.None;
            float sc;using(var g=CreateGraphics()){sc=g.DpiX/96f;}
            Func<int,int> px=n=>(int)Math.Round(n*sc);
            ClientSize=new Size(px(476),px(478));Text="URDF 基准助手  ·  核对方向";StartPosition=FormStartPosition.CenterParent;
            BackColor=Theme.White;ForeColor=Theme.Ink;ShowInTaskbar=false;MaximizeBox=false;MinimizeBox=false;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            Action<string,int,int,int,Color,bool> label=(s,y,h,sz,color,bold)=>{
                Controls.Add(new Label{Text=s,Font=Theme.Font(px(sz),bold),Bounds=new Rectangle(px(22),px(y),px(432),px(h)),
                  TextAlign=ContentAlignment.MiddleLeft,ForeColor=color,AutoEllipsis=true});};
            label(plan.Name,12,36,20,Theme.Ink,true);
            label("坐标方向  "+plan.Source+"     /     "+(plan.Palm?"掌根":"本关节")+" "+plan.Sign,47,29,13,Theme.Muted,false);
            var preview=new Panel{Bounds=new Rectangle(px(22),px(82),px(432),px(112)),BackColor=Theme.Paper};
            preview.Paint+=(o,e)=>{
                var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(sc,sc);
                using(var pen=new Pen(Theme.Muted,1.5f))
                using(var arrow=new Pen(Theme.Sea,3))
                using(var font=Theme.Font(13,true))
                using(var brush=new SolidBrush(Theme.Ink))
                using(var teal=new SolidBrush(Theme.Sea)){
                    float ratio=(float)(G.Distance(plan.Pair.A.Center,plan.Pair.Origin)/plan.Pair.Span);
                    float x=55+322*ratio;
                    g.DrawLine(pen,55,52,377,52);pen.DashStyle=DashStyle.Dash;g.DrawLine(pen,x,27,x,71);
                    g.DrawString("A",font,brush,48,70);g.DrawString("B",font,brush,370,70);
                    g.DrawString("投影原点",font,brush,Math.Max(84,Math.Min(288,x-27)),74);
                    float dest=plan.Swap?377:55;
                    arrow.EndCap=LineCap.ArrowAnchor;g.DrawLine(arrow,216,22,dest,22);
                    g.DrawString("轴正向",font,teal,plan.Swap?157:222,11);
                    g.FillEllipse(brush,50,47,10,10);g.FillEllipse(brush,372,47,10,10);
                    g.FillEllipse(teal,x-6,46,12,12);
                }
            };
            Controls.Add(preview);
            label(plan.Preview,198,98,14,Theme.Ink,false);
            label(message,297,87,13,blocked||exceptional?Theme.Amber:Theme.Sea,false);
            label("示意图按选取次序排列，模型视角不影响方向。",378,24,12,Theme.Muted,false);
            var ok=new Button{Text=blocked?"仅供核对":exceptional?"确认例外并创建":"创建 6 个特征",DialogResult=DialogResult.OK,
              Enabled=!blocked,Font=Theme.Font(px(14),true),Bounds=new Rectangle(px(228),px(415),px(226),px(42))};
            var cancel=new Button{Text="返回",DialogResult=DialogResult.Cancel,Font=Theme.Font(px(14),true),
                Bounds=new Rectangle(px(22),px(415),px(188),px(42))};
            Theme.ActionStyle(ok,true);Theme.ActionStyle(cancel,false);
            Controls.Add(ok);Controls.Add(cancel);CancelButton=cancel;ActiveControl=cancel;
        }
    }
}
