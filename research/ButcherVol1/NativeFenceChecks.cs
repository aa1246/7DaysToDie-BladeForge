using System;
internal static class FenceChecks
{
    static int n;
    static void E(bool got,bool want,string name){if(got!=want)throw new Exception(name);n++;}
    public static void Main()
    {
        var f=new NativeInstanceFence<object>(2);
        var a=new object(); var b=new object(); var c=new object();
        E(f.IsObserved(7,a),false,"unseen");
        E(f.TryRecord(7,null),false,"null"); E(f.TryRecord(0,a),false,"invalid");
        E(f.TryRecord(7,a),true,"observe"); E(f.IsObserved(7,a),true,"exact");
        E(f.TryRecord(7,a),false,"duplicate"); E(f.TryRecord(7,b),false,"replacement");
        E(f.IsObserved(7,b),false,"reload is not exact");
        f.MarkRemoved(7,b); E(f.IsObserved(7,a),true,"stale remove");
        f.MarkRemoved(7,a); E(f.IsObserved(7,a),false,"unload retires reference");
        E(f.TryRecord(7,a),false,"cannot reopen same reference"); E(f.TryRecord(7,b),false,"cannot reopen replacement ref");
        E(f.TryRecord(8,b),true,"room"); E(f.TryRecord(9,c),false,"full");
        E(f.IsObserved(8,b),true,"never expire while observed"); E(f.IsObserved(9,c),false,"not recorded");
        f.MarkRemoved(8,b); E(f.TryRecord(9,c),false,"no capacity recycling without runtime retirement proof");
        Console.WriteLine($"{n} reference, reload and fence assertions passed.");
    }
}
