using System;
using ParcelCascade.Specifications;

if (args.Length == 1 && args[0] == "--list-tests")
{
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new {
        schema = 1, assembly = "ParcelCascade.Tests", fixture = "ParcelCascade.Specifications.UnityCoreTests",
        tests = Array.ConvertAll(CoreSpecifications.Cases, test => test.Key)
    }));
    return 0;
}

if (args.Length > 0) return ParcelCascade.Diagnostics.SaveInspector.Run(args, Console.Out, Console.Error);

int failed = 0;
foreach (var test in CoreSpecifications.Cases)
{
    try { test.Value(); Console.WriteLine("PASS " + test.Key); }
    catch (Exception error) { failed++; Console.Error.WriteLine("FAIL " + test.Key + ": " + error.Message); }
}
Console.WriteLine($"{CoreSpecifications.Cases.Length - failed}/{CoreSpecifications.Cases.Length} specifications passed");
try { InspectorSpecifications.Run(); Console.WriteLine("PASS .NET JSON save inspector integration scenarios"); }
catch (Exception error) { failed++; Console.Error.WriteLine("FAIL save inspector: " + error.Message); }
return failed == 0 ? 0 : 1;
