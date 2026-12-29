using System;
using System.Linq;
using HandDatum;

class FixedListTest {
    static void Verify(bool sample, bool roll) {
        string names = sample
            ? "thumb_cmc_yaw thumb_cmc_pitch thumb_ip index_mcp_pitch index_dip middle_mcp_pitch middle_dip ring_mcp_pitch ring_dip pinky_mcp_pitch pinky_dip"
            : "thumb_cmc_yaw thumb_cmc_pitch thumb_mcp thumb_ip index_mcp_roll index_mcp_pitch index_pip index_dip middle_mcp_roll middle_mcp_pitch middle_pip middle_dip ring_mcp_roll ring_mcp_pitch ring_pip ring_dip pinky_mcp_roll pinky_mcp_pitch pinky_pip pinky_dip";
        if (roll) names = "thumb_cmc_roll " + names;
        var actual = Standard.Joints(sample, roll);
        if (!actual.Select(r => r.Name).SequenceEqual(names.Split(' ')))
            throw new Exception("Unexpected joint names/order: " + string.Join(" ", actual.Select(r => r.Name)));
        foreach (var r in actual) {
            var n = r.Name;
            var sign = n.EndsWith("_roll", StringComparison.Ordinal) ? "+X" : n == "thumb_cmc_yaw" ? "+Z" : "+Y";
            bool local = n == "thumb_mcp" || n == "thumb_ip";
            if (r.DefaultSign != sign || r.Local != local || r.Sign(false) != sign)
                throw new Exception("Incorrect default direction for " + n);
            if (sample && (n == "thumb_cmc_pitch" || n == "thumb_ip")) sign = "+X";
            if (sample && n == "thumb_cmc_yaw") sign = "-Z";
            if (r.Sign(sample) != sign) throw new Exception("Incorrect direction for " + n);
        }
        Console.WriteLine("PASS sample={0} roll={1} count={2}", sample, roll, actual.Count);
    }

    static int Main() {
        try {
            if (!string.Equals(Standard.Palm, "hand_base_link", StringComparison.Ordinal))
                throw new Exception("Unexpected palm name");
            Verify(false, false);
            Verify(false, true);
            Verify(true, false);
            Verify(true, true);
            return 0;
        } catch (Exception e) { Console.Error.WriteLine(e.Message); return 1; }
    }
}
