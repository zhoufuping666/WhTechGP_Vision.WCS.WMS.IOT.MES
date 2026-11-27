using System;
using System.Collections.Generic;
using VM.OpenCv.Config;

[Serializable]
public class FakeOldModule
{
    public string Name = "模板匹配1";
    public int ProjectID = 7;
    public double[] RowCol = { 100.5, 200.25 };
    public List<VarData> Vars = new List<VarData> { new VarData() };
}

[Serializable]
public class VarData
{
    public string Name = "状态";
    public string DataType = "bool";
    public object Value = true;
}

class Program
{
    static int Main()
    {
        try
        {
            var sh = new SerializeHelper();
            var m = new FakeOldModule();
            string hex = sh.ToBinary(m);
            var back = sh.FromBinary<FakeOldModule>(hex);
            Console.WriteLine("roundtrip ok: " + back.Name + " / " + back.ProjectID + " / " + back.RowCol[1] + " / " + back.Vars[0].Name);
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("FAIL: " + ex.ToString());
            return 1;
        }
    }
}
