using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Mastermind.Tests;

// The same MSTest methods can run in-process on desktops where the VSTest loopback transport is unavailable.
internal static class Program
{
    static async Task<int> Main()
    {
        var failed=0;var count=0;
        foreach(var type in typeof(Program).Assembly.GetTypes().Where(t=>t.GetCustomAttribute<TestClassAttribute>()!=null))
            foreach(var method in type.GetMethods().Where(m=>m.GetCustomAttribute<TestMethodAttribute>()!=null))
            {
                count++;
                try
                {
                    var instance=Activator.CreateInstance(type);
                    if(method.Invoke(instance,null) is Task task)await task;
                    Console.WriteLine("PASS "+method.Name);
                }
                catch(Exception e){failed++;Console.Error.WriteLine("FAIL "+method.Name+"  "+(e.InnerException??e));}
            }
        Console.WriteLine($"{count-failed}/{count} tests passed.");return failed==0&&count>0?0:1;
    }
}
