using System;
using ParcelCascade.Specifications;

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
