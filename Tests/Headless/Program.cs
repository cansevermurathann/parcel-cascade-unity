using System;
using ParcelCascade.Specifications;

int failed = 0;
foreach (var test in CoreSpecifications.Cases)
{
    try { test.Value(); Console.WriteLine("PASS " + test.Key); }
    catch (Exception error) { failed++; Console.Error.WriteLine("FAIL " + test.Key + ": " + error.Message); }
}
Console.WriteLine($"{CoreSpecifications.Cases.Length - failed}/{CoreSpecifications.Cases.Length} specifications passed");
return failed == 0 ? 0 : 1;
