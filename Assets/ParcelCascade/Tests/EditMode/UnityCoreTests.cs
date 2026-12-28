using System.Collections;
using NUnit.Framework;

namespace ParcelCascade.Specifications
{
    public class UnityCoreTests
    {
        public static IEnumerable Cases
        {
            get
            {
                foreach (var specification in CoreSpecifications.Cases)
                    yield return new TestCaseData(specification.Key).SetName(specification.Key);
            }
        }
        [TestCaseSource(nameof(Cases))]
        public void RunSpecification(string name)
        {
            foreach (var specification in CoreSpecifications.Cases)
                if (specification.Key == name) { specification.Value(); return; }
            Assert.Fail("Unknown specification");
        }
    }
}
