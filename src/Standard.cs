using System.Collections.Generic;

namespace HandDatum {
    public sealed class Rule {
        public readonly string Name,Label,DefaultSign;
        public readonly bool Local;
        public Rule(string name,string label,string sign,bool local=false){
            Name=name;Label=label;DefaultSign=sign;Local=local;
        }
        public bool IsThumbLocal{get{return Name=="thumb_ip"||Name=="thumb_cmc_pitch";}}
        public string Sign(bool sample){return sample&&IsThumbLocal?"+X":sample&&Name=="thumb_cmc_yaw"?"-Z":DefaultSign;}
        public override string ToString(){return Label+"  ·  "+Name;}
    }

    public static class Standard {
        // The palm has an origin and coordinate system only. It is not a revolute joint.
        public const string Palm="hand_base_link";
        public const string ThumbRoll="thumb_cmc_roll";
        public static List<Rule> Joints(bool sample,bool includeThumbRoll){
            var list=new List<Rule>(21);
            if(includeThumbRoll)list.Add(new Rule(ThumbRoll,"拇指掌指关节横滚","+X"));
            list.Add(new Rule("thumb_cmc_yaw","拇指掌指关节偏航","+Z"));
            list.Add(new Rule("thumb_cmc_pitch","拇指掌指关节俯仰","+Y"));
            if(!sample)list.Add(new Rule("thumb_mcp","拇指第2指节转动","+Y",true));
            list.Add(new Rule("thumb_ip","拇指指尖转动","+Y",true));
            AddFinger(list,"index","食指",sample);
            AddFinger(list,"middle","中指",sample);
            AddFinger(list,"ring","无名指",sample);
            AddFinger(list,"pinky","小指",sample);
            return list;
        }
        static void AddFinger(List<Rule> list,string key,string label,bool sample){
            if(!sample)list.Add(new Rule(key+"_mcp_roll",label+"掌指关节横滚","+X"));
            list.Add(new Rule(key+"_mcp_pitch",label+"掌指关节俯仰","+Y"));
            if(!sample)list.Add(new Rule(key+"_pip",label+"第2指节转动","+Y"));
            list.Add(new Rule(key+"_dip",label+"指尖转动","+Y"));
        }
    }
}
