using System;
using System.Linq;
using HandDatum;

// Pure matrix tests. No SOLIDWORKS session or document is required.
class AxisDirectionTest {
    static readonly string[] Orders = { "XY", "XZ", "YX", "YZ", "ZX", "ZY" };

    static void Close(double actual, double expected, string label) {
        if (!(Math.Abs(actual - expected) < 1e-10))
            throw new Exception(label + " expected " + expected + ", got " + actual);
    }

    static double[] Axis(double[] basis, int index) {
        return new[] { basis[3*index], basis[3*index+1], basis[3*index+2] };
    }

    static void Verify(double[] basis, string order, bool flipFirst, bool flipSecond) {
        int first = "XYZ".IndexOf(order[0]), second = "XYZ".IndexOf(order[1]);
        string test = order + " flips " + flipFirst + ", " + flipSecond;
        var actual = AxisDirections.Build(order, Axis(basis, first), Axis(basis, second), flipFirst, flipSecond);
        if (actual.Length != 9) throw new Exception(test + " Build length");

        // Flipping one input reverses the computed axis. Flipping both preserves it.
        for (int axis = 0; axis < 3; ++axis) {
            bool reverse = axis == first ? flipFirst : axis == second ? flipSecond : flipFirst != flipSecond;
            for (int i = 3*axis; i < 3*axis+3; ++i)
                Close(actual[i], reverse ? -basis[i] : basis[i], test + " Build[" + i + "]");
        }
        // Y = Z cross X for every right-handed frame, including both XZ and ZX.
        Close(actual[3], actual[7]*actual[2] - actual[8]*actual[1], test + " Y.x");
        Close(actual[4], actual[8]*actual[0] - actual[6]*actual[2], test + " Y.y");
        Close(actual[5], actual[6]*actual[1] - actual[7]*actual[0], test + " Y.z");

        foreach (int free in new[]{0,1,2}) {
            var frame=new Frame{Matrix=(double[])basis.Clone()};
            for(int i=0;i<3;i++)if(i!=free){frame.Refs[i]=new Link();frame.Flips[i]=i!=1;}
            AxisDirections.Apply(frame,order,flipFirst,flipSecond);
            for(int i=0;i<3;i++){
                bool reverse=i==first?flipFirst:i==second?flipSecond:flipFirst!=flipSecond;
                bool expected=i!=free&&((i!=1)^reverse);
                if(frame.Flips[i]!=expected)throw new Exception(test+" template flip "+i);
            }
            for(int i=0;i<9;i++)Close(frame.Matrix[i],actual[i],test+" frame["+i+"]");
        }
        foreach (int length in new[] { 9, 16 }) {
            double[] original = length == 9 ? basis :
                basis.Concat(new[] { -0.1, 0.2, -0.3, 1.0, 2.0, 3.0, 4.0 }).ToArray();
            var input = (double[])original.Clone();
            var oriented = AxisDirections.Orient(input, order, flipFirst, flipSecond);
            if (!input.SequenceEqual(original)) throw new Exception(test + " mutated input");
            if (oriented.Length != length) throw new Exception(test + " Orient length");
            for (int i = 0; i < 9; ++i)
                Close(oriented[i], actual[i], test + " Orient[" + i + "]");
            if (!oriented.Skip(9).SequenceEqual(original.Skip(9)))
                throw new Exception(test + " changed translation, scale or reserved values");
        }
    }

    static void Reject(string label, Action action) {
        try { action(); }
        catch (InvalidOperationException) { return; }
        throw new Exception("Expected rejection for " + label);
    }

    static int Main() {
        try {
            double[] standard = { 1,0,0, 0,1,0, 0,0,1 };
            double[] rotated = { 1.0/3,2.0/3,2.0/3, 2.0/3,1.0/3,-2.0/3, -2.0/3,2.0/3,-1.0/3 };
            foreach (var basis in new[] { standard, rotated })
                foreach (string order in Orders)
                    for (int bits = 0; bits < 4; ++bits)
                        Verify(basis, order, (bits & 1) != 0, (bits & 2) != 0);
            var x = Axis(standard, 0);
            var z = Axis(standard, 2);
            foreach (string bad in new[] { null, "", "X", "XX", "XQ", "XYZ" }) {
                Reject("Build order " + bad, () => AxisDirections.Build(bad, x, z, false, false));
                Reject("Orient order " + bad, () => AxisDirections.Orient(standard, bad, false, false));
            }
            Reject("parallel", () => AxisDirections.Build("XZ", x, x, false, true));
            Reject("oblique", () => AxisDirections.Build("ZX", z, Axis(rotated, 1), true, false));
            Console.WriteLine("PASS 48 axis cases, 96 template cases, right-handed Y and invalid inputs");
            return 0;
        } catch (Exception e) { Console.Error.WriteLine(e.Message); return 1; }
    }
}
