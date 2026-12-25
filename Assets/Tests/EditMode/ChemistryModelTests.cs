using NUnit.Framework;

namespace ChemLab.Tests
{
    public sealed class ChemistryModelTests
    {
        [TestCase(0.0, 1.00)]
        [TestCase(10.0, 1.48)]
        [TestCase(20.0, 7.00)]
        [TestCase(20.5, 11.09)]
        [TestCase(25.0, 12.05)]
        public void CalculatePh_MatchesStrongAcidStrongBaseCases(double baseVolumeMl, double expectedPh)
        {
            Assert.That(ChemistryModel.CalculatePh(0.10, 20.0, 0.10, baseVolumeMl), Is.EqualTo(expectedPh).Within(0.02));
        }

        [Test]
        public void EquivalentVolumeAndConcentration_AreConsistent()
        {
            double equivalent = ChemistryModel.EquivalentVolumeMl(0.10, 20.0, 0.10);
            Assert.That(equivalent, Is.EqualTo(20.0).Within(0.0001));
            Assert.That(ChemistryModel.CalculateAcidConcentration(0.10, equivalent, 20.0), Is.EqualTo(0.10).Within(0.0001));
        }
    }
}
