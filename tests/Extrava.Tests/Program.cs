using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Extrava.Tests;

// Self-contained test harness: discovers [AvaloniaFact] tests and runs each of them on
// the headless UI thread via HeadlessUnitTestSession. (The xunit.v3 out-of-process test
// runner is not usable in every environment; this keeps the suite runnable with a plain
// `dotnet run` / `dotnet test`-free workflow.)
public static class Program
{
    public static int Main()
    {
        var assembly = typeof(Program).Assembly;
        using var session = HeadlessUnitTestSession.GetOrStartForAssembly(assembly);

        int passed = 0, failed = 0;
        foreach (var group in TestGroups(assembly))
        {
            object? instance = null;
            foreach (var method in group.Methods)
            {
                var name = $"{group.Type.Name}.{method.Name}";
                try
                {
                    instance ??= Activator.CreateInstance(group.Type)!;
                    Run(session, method, instance);
                    passed++;
                    Console.WriteLine($"PASS {name}");
                }
                catch (Exception ex)
                {
                    failed++;
                    var error = ex is TargetInvocationException tie ? tie.InnerException! : ex;
                    Console.WriteLine($"FAIL {name}: {error.Message}");
                    var frame = (error.StackTrace ?? string.Empty)
                        .Split('\n')
                        .FirstOrDefault(l => l.Contains("Extrava"))?
                        .Trim();
                    if (frame is not null)
                        Console.WriteLine($"     {frame}");
                }
            }
        }

        Console.WriteLine($"\n{passed} passed, {failed} failed, {passed + failed} total");
        return failed == 0 ? 0 : 1;
    }

    private static void Run(HeadlessUnitTestSession session, MethodInfo method, object instance) =>
        session.Dispatch(() => method.Invoke(instance, null), default).GetAwaiter().GetResult();

    private static IEnumerable<(Type Type, MethodInfo[] Methods)> TestGroups(Assembly assembly)
    {
        foreach (var type in assembly.GetTypes().Where(t => t.IsClass && t.GetConstructor(Type.EmptyTypes) is not null))
        {
            var methods = type
                .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(m => m.GetCustomAttribute<AvaloniaFactAttribute>() is not null)
                .ToArray();

            if (methods.Length > 0)
                yield return (type, methods);
        }
    }
}
