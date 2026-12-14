using System;
using System.Collections.Generic;
using System.Reflection;

namespace Cytocoon.Sim.Tests
{
    /// <summary>Marks a public static void method of a class in Cytocoon.Sim.Tests as a test.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestAttribute : Attribute { }

    public sealed class AssertFailed : Exception { public AssertFailed(string m) : base(m) { } }

    public static class Assert
    {
        public static void True(bool cond, string what) { if (!cond) throw new AssertFailed(what); }
        public static void Equal<T>(T expected, T actual, string what)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new AssertFailed(what + ": expected " + expected + ", got " + actual);
        }
        public static void Throws<TE>(Action a, string what) where TE : Exception
        {
            try { a(); }
            catch (TE) { return; }
            catch (Exception e) { throw new AssertFailed(what + ": threw " + e.GetType().Name + " instead of " + typeof(TE).Name); }
            throw new AssertFailed(what + ": did not throw " + typeof(TE).Name);
        }
    }

    /// <summary>A small test runner (no NuGet test framework is needed, so nothing is downloaded).</summary>
    public static class TestRunner
    {
        public static string Root;

        public static int RunAll(string root)
        {
            Root = root;
            int passed = 0, failed = 0;
            var types = new List<Type>(typeof(TestRunner).Assembly.GetTypes());
            types.Sort((x, y) => string.CompareOrdinal(x.FullName, y.FullName));
            foreach (Type t in types)
            {
                if (t.Namespace != "Cytocoon.Sim.Tests") continue;
                var methods = new List<MethodInfo>(t.GetMethods(BindingFlags.Public | BindingFlags.Static));
                methods.Sort((x, y) => string.CompareOrdinal(x.Name, y.Name));
                foreach (MethodInfo m in methods)
                {
                    if (m.GetCustomAttribute<TestAttribute>() == null) continue;
                    string name = t.Name + "." + m.Name;
                    try
                    {
                        m.Invoke(null, null);
                        passed++;
                        Console.WriteLine("ok   " + name);
                    }
                    catch (TargetInvocationException e)
                    {
                        failed++;
                        Console.WriteLine("FAIL " + name + ": " + e.InnerException.GetType().Name + ": " + e.InnerException.Message);
                    }
                }
            }
            Console.WriteLine(passed + " passed, " + failed + " failed");
            return failed == 0 && passed > 0 ? 0 : 1;
        }
    }
}
