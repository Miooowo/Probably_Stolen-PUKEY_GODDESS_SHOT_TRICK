using System;
partial class Program
{
    // One deterministic generator per property. Failures report the replay seed.
    static void ForAll(string name, Action<int,Random> verify,int cases=180)
    {
        for(int i=0;i<cases;i++)
        {
            try { verify(i,new Random(i)); }
            catch(Exception e){throw new Exception($"{name} seed={i}",e);}
        }
        Console.WriteLine($"PROPERTY {name}: {cases} cases");
    }

}
