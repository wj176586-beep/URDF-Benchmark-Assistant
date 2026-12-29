using System;
using System.Linq;
using SolidWorks.Interop.sldworks;

namespace HandDatum {
    // A marked result is visible in the tree, but is not a new manual input.
    // Clicking the same feature again normally gives it mark 0 and uses it as input.
    internal static class TreeSelection {
        internal const int ResultMark=16384;
        const int EnsureVisible=64; // swFeatureManagerEnsureVisible

        public static int[] Inputs(ISelectionMgr sel,int count,bool command,int mode){
            G.Check(count<=12,"选中项过多，请清空后重选。");
            var all=Enumerable.Range(1,count).ToArray();
            var input=command?all:all.Where(i=>sel.GetSelectedObjectMark(i)!=ResultMark).ToArray();
            G.Check(input.Length<=6,"已选 "+input.Length+" 项，请减少到所需的参照。");
            // Ctrl-selecting a replacement source point while the new midplane
            // is still highlighted is an explicit request to use that pair.
            if(mode==3&&count==2&&input.Length==1){
                var plane=sel.GetSelectedObject6(3-input[0],-1) as IFeature;
                var point=sel.GetSelectedObject6(input[0],-1) as IFeature;
                if(plane!=null&&point!=null&&plane.GetTypeName2()=="RefPlane"&&point.GetTypeName2()=="RefPoint")
                    return all;
            }
            return input;
        }
        public static void Show(Cad c,string[] names){
            c.CheckActive(false);
            var features=names.Select(c.Find).ToArray();
            G.Check(features.Length>0&&features.All(f=>f!=null),"未能定位新特征。");
            PickReader.RequireIdle(c.App);
            G.Check(c.Sel.GetSelectedObjectCount2(-1)==0,"已保留你刚才的选择。");
            Select(c.App,c.Sel,features);
        }
        internal static void Select(ISldWorks app,ISelectionMgr sel,IFeature[] features){
            bool restore=!app.GetUserPreferenceToggle(EnsureVisible);
            try{
                if(restore)app.SetUserPreferenceToggle(EnsureVisible,true);
                for(int i=0;i<features.Length;i++){
                    G.Check(sel.GetSelectedObjectCount2(-1)==i,"已保留你刚才的选择。");
                    G.Check(features[i].Select2(true,ResultMark),"未能选中 "+features[i].Name+"。");
                }
                G.Check(sel.GetSelectedObjectCount2(ResultMark)==features.Length,"未能确认特征树中的选择。");
            }finally{
                if(restore)app.SetUserPreferenceToggle(EnsureVisible,false);
            }
        }
    }
}
