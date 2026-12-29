using System;
using System.Linq;
using System.Windows.Forms;

namespace HandDatum {
    public sealed partial class WorkspacePanel {
        string[] allToolNames;
        int nameRevision;
        void LoadToolNames(){
            // Use the full list's index, never the position in a filtered popup.
            string typed=other.Text;
            int keep=allToolNames==null?0:Array.IndexOf(allToolNames,typed);
            allToolNames=FeatureNames.Options(tool.SelectedIndex,pointRole);
            ReplaceNames(allToolNames,keep<0?typed:allToolNames[keep],false);
        }
        void FilterToolNames(){
            if(fillingNames||allToolNames==null)return;
            string typed=other.Text,query=typed.Trim();
            var matches=query.Length==0?allToolNames:
                allToolNames.Where(n=>n.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
            ReplaceNames(matches,typed,matches.Length>0&&other.ContainsFocus);
            ToolDetails();
        }
        void ReplaceNames(string[] values,string text,bool open){
            int start=other.SelectionStart,length=other.SelectionLength;
            nameRevision++;
            fillingNames=true;
            other.BeginUpdate();
            try{
                if(other.DroppedDown)other.DroppedDown=false;
                other.Items.Clear();
                if(values.Length>0)other.Items.AddRange(values);
                other.DropDownHeight=values.Length==0?Px(360):Math.Max(Px(24),Math.Min(Px(360),values.Length*other.ItemHeight+Px(5)));
                if(open)other.DroppedDown=true;
                other.SelectedIndex=Array.IndexOf(values,text);
                if(other.SelectedIndex<0)other.Text=text;
                if(other.ContainsFocus){
                    start=Math.Min(text.Length,start);
                    other.Select(start,Math.Min(length,text.Length-start));
                }
            }finally{other.EndUpdate();fillingNames=false;}
        }
        void RestoreToolNamesSoon(){
            if(fillingNames||!other.IsHandleCreated||other.IsDisposed)return;
            int revision=nameRevision;
            // Native selection commit finishes after the popup closes.
            other.BeginInvoke((Action)(()=>{
                if(other.IsDisposed||IsDisposed||revision!=nameRevision||other.DroppedDown)return;
                if(other.Items.Count!=allToolNames.Length)ReplaceNames(allToolNames,other.Text,false);
            }));
        }
        void ToolNameKeys(object sender,KeyEventArgs e){
            if(!other.DroppedDown||other.Items.Count==0||e.KeyCode!=Keys.Enter)return;
            e.SuppressKeyPress=true;
            int index=Math.Max(0,other.SelectedIndex);
            string selected=(string)other.Items[index];
            ReplaceNames(allToolNames,selected,false);
            other.SelectAll();ToolDetails();
            if(tool.SelectedIndex==5)AxisDefault();
        }
    }
}
