using System;
using HandDatum;

// Only value objects. No SOLIDWORKS session, UI, or document is needed.
class SelectionMapTest {
    const string Root = "index_mcp_roll";
    static Pick Item(string kind, string name, double x, double y, double z) {
        return new Pick { Kind = kind, Name = name, Detail = name, Vector = new[] { x, y, z } };
    }

    static Pick Find(string name) {
        switch (name) {
        case Root + ".d":  return Item("point", name, 0.0, 0.0, 0.0);
        case Root + ".p1": return Item("point", name, 0.0, 0.004, 0.0);
        case Root + ".p2": return Item("point", name, 0.0, -0.004, 0.0);
        case Root + ".plane": return Item("plane", name, 0, 1, 0);
        default: return null;
        }
    }

    static PickRow[] Rows(int mode, params Pick[] picks) {
        return PickMap.Rows(mode, "XY", mode == 4, Root, "", false, false, picks, Find);
    }

    static void Expect(string test, PickRow[] rows, int at, string state, Pick selected = null) {
        if (rows == null || rows.Length <= at || rows[at] == null)
            throw new Exception(test + ": missing row " + at);
        var row = rows[at];
        if (row.State != state)
            throw new Exception(test + ": row " + at + " expected " + state + ", got " + row.State);
        if (selected != null && !(row.Text ?? "").Contains(selected.Name))
            throw new Exception(test + ": row " + at + " did not show " + selected.Name + " in " + row.Text);
    }

    static int Main() {
        try {
            var point = Item("point", "other_origin", 0.001, 0.002, 0.003);
            var plane = Item("plane", "other_plane", 1, 0, 0);
            var face = Item("flat", "face_A", 1, 0, 0);
            var replacement = Item("flat", "face_B", 1, 0, 0);
            var line = Item("line", "edge_C", 0, 1, 0);

            var rows = Rows(4, point, face);
            Expect("explicit origin", rows, 0, "manual", point);
            Expect("explicit X", rows, 1, "manual", face);
            Expect("waiting for Y", rows, 2, "empty");
            rows = Rows(4, face);
            Expect("implicit origin", rows, 0, "auto");
            Expect("first face", rows, 1, "manual", face);
            Expect("still waiting for Y", rows, 2, "empty");
            Expect("changed face, same count", Rows(4, replacement), 1, "manual", replacement);

            foreach (var order in new[] { "XY", "XZ", "YZ" }) {
                rows = PickMap.Rows(4, order, true, Root, "", true, false, new[] { face, line }, Find);
                Expect(order, rows, 0, "auto");
                for (int i = 0; i < 3; i++) {
                    int slot = order.IndexOf("XYZ"[i]);
                    if (slot < 0) Expect(order, rows, i + 1, "derived");
                    else Expect(order, rows, i + 1, "manual", slot == 0 ? face : line);
                }
            }

            rows = PickMap.Rows(4, "XY", true, Root, "", false, false, new[] { face, line }, n => null);
            Expect("missing origin", rows, 0, "error");
            rows = Rows(3, plane, point);
            Expect("reversed projection point", rows, 0, "manual", point);
            Expect("reversed projection plane", rows, 1, "manual", plane);
            rows = Rows(5);
            Expect("implicit A", rows, 0, "auto");
            Expect("implicit B", rows, 1, "auto");
            rows = Rows(5, point);
            Expect("explicit A", rows, 0, "manual", point);
            if (rows.Length < 2 || rows[1] == null || (rows[1].State != "empty" && rows[1].State != "error"))
                throw new Exception("A single manual point must not cause the second point to be filled");
            Expect("face instead of arc", Rows(0, face), 0, "error");
            point.Mark=1;face.Mark=2;line.Mark=8;
            rows=PickMap.Native(new[]{face,point});
            Expect("native position",rows,0,"manual",point);
            Expect("native face",rows,1,"manual",face);
            Expect("native empty",rows,2,"empty");
            rows=PickMap.Native(new[]{line,point,face});
            Expect("native derived Y",rows,2,"derived");
            Expect("native Z",rows,3,"manual",line);
            Expect("invalid axes",Rows(4,face,replacement),3,"error");
            Expect("single projection plane",Rows(3,plane),0,"empty");
            Expect("extra object",Rows(4,point,face,line,replacement),4,"error",replacement);
            Console.WriteLine("PASS marked native selections, nonorthogonal and excess picks");
            Console.WriteLine("PASS origin and axis slots, same-count replacement, projection, two-point axis and invalid picks");
            return 0;
        } catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
    }
}
