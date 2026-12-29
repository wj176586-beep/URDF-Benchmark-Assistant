using System;
using System.Linq;
using HandDatum;

class FeatureNamesTest {
    // Independent expected order, including the optional thumb roll.
    static readonly string[] Prefixes = {
        "hand_base_link",
        "thumb_cmc_roll", "thumb_cmc_yaw", "thumb_cmc_pitch", "thumb_mcp", "thumb_ip",
        "index_mcp_roll", "index_mcp_pitch", "index_pip", "index_dip",
        "middle_mcp_roll", "middle_mcp_pitch", "middle_pip", "middle_dip",
        "ring_mcp_roll", "ring_mcp_pitch", "ring_pip", "ring_dip",
        "pinky_mcp_roll", "pinky_mcp_pitch", "pinky_pip", "pinky_dip"
    };

    static void Verify(int tool, int role, string suffix, int next) {
        var names = FeatureNames.Options(tool, role);
        string context = "tool=" + tool + ", role=" + role;
        if (names == null || names.Length != 22)
            throw new Exception(context + ": expected 22 options.");
        if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Length)
            throw new Exception(context + ": duplicate feature names.");
        for (int i = 0; i < Prefixes.Length; ++i) {
            string expected = Prefixes[i] + suffix;
            if (names[i] != expected)
                throw new Exception(context + ", option=" + i + ": expected " + expected + ", got " + names[i]);
            string root = FeatureNames.Root(tool, role, names[i]);
            if (root != Prefixes[i])
                throw new Exception(context + ": wrong root for " + names[i] + ": " + root);
            int expectedNext = tool == 4 && root == "hand_base_link" ? -1 : next;
            int actualNext = FeatureNames.NextStep(tool, role, root);
            if (actualNext != expectedNext)
                throw new Exception(context + ", " + root + ": expected next " + expectedNext + ", got " + actualNext);
        }
        foreach (string invalid in new[] { null, "", "  ", "custom_joint", "index_dip.d", "index_dip_extra" }) {
            if (FeatureNames.NextStep(tool, role, invalid) != -1)
                throw new Exception(context + ": advanced from invalid root " + invalid);
        }
        foreach (string invalid in new[] { null, "", "  ", "custom_joint" + suffix, names[1] + ".d",
                                          "index_dip" + (suffix == ".zb" ? ".d" : ".zb") }) {
            if (FeatureNames.Root(tool, role, invalid) != null)
                throw new Exception(context + ": recognized invalid feature " + invalid);
        }
    }

    static int Main() {
        try {
            string[] pointSuffixes = { ".d", ".p1", ".p2" };
            int[] circleNext = { 4, 0, 2 };
            int[] faceNext = { 4, 1, 2 };
            for (int role = 0; role < pointSuffixes.Length; ++role) {
                Verify(0, role, pointSuffixes[role], circleNext[role]);
                Verify(1, role, pointSuffixes[role], faceNext[role]);
                Verify(2, role, ".plane", 3);
                Verify(3, role, ".d", 4);
                Verify(4, role, ".zb", 5);
                Verify(5, role, "", -1);
                Verify(6, role, pointSuffixes[role], new[]{4,6,2}[role]);
            }
            Console.WriteLine("PASS 21 tool/role combinations, 22 names, roots and transitions each, plus invalid inputs.");
            return 0;
        } catch (Exception e) { Console.Error.WriteLine(e.Message); return 1; }
    }
}
