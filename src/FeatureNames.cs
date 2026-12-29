using System;
using System.Linq;

namespace HandDatum {
    // Keep the same index for a link in every tool. These are complete feature names.
    public static class FeatureNames {
        static readonly string[] Roots=new[]{Standard.Palm}
            .Concat(Standard.Joints(false,true).Select(r=>r.Name)).ToArray();
        static readonly string[] Points={".d",".p1",".p2"};
        static readonly string[] Other={".plane",".d",".zb",""};
        public static bool IsCenter(int tool){return tool==0||tool==1||tool==Commands.AutoPoint;}

        public static string Root(int tool,int pointRole,string actualName){
            int i=Array.IndexOf(Options(tool,pointRole),actualName);
            return i<0?null:Roots[i];
        }
        public static int NextStep(int tool,int pointRole,string root){
            if(Array.IndexOf(Roots,root)<0)return -1;
            switch(tool){
            case 0:case 1:case Commands.AutoPoint:return pointRole==1?tool:pointRole==2?2:4;
            case 2:return 3;
            case 3:return 4;
            case 4:return root==Standard.Palm?-1:5;
            default:return -1;
            }
        }
        public static string[] Options(int tool,int pointRole){
            if(tool<0||tool>=Commands.Tools.Length)throw new ArgumentOutOfRangeException("tool");
            bool center=IsCenter(tool);
            if(center&&(pointRole<0||pointRole>=Points.Length))throw new ArgumentOutOfRangeException("pointRole");
            string suffix=center?Points[pointRole]:Other[tool-2];
            return Roots.Select(n=>n+suffix).ToArray();
        }
    }
}
