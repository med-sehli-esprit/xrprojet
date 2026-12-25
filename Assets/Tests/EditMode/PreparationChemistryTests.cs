using System.Collections.Generic;
using NUnit.Framework;

namespace ChemLab.Tests
{
    public sealed class PreparationChemistryTests
    {
        [Test]
        public void TargetMass_For100mLAt0_10_Is0_400g()
        {
            Assert.That(PreparationChemistry.TargetMassG(0.10, 100.0), Is.EqualTo(0.400).Within(1e-9));
        }

        [Test]
        public void ConcentrationFromMass_IsInverseOfTargetMass()
        {
            Assert.That(PreparationChemistry.ConcentrationFromMass(0.400, 100.0), Is.EqualTo(0.10).Within(1e-9));
            Assert.That(PreparationChemistry.ConcentrationFromMass(0.380, 100.0), Is.EqualTo(0.095).Within(1e-9));
        }

        [Test]
        public void Parallax_EyeAboveMeniscus_ReadsTooHigh()
        {
            Assert.That(PreparationChemistry.ApparentReadingMl(0.0, 1.2, 1.0), Is.EqualTo(0.12).Within(1e-9));
            Assert.That(PreparationChemistry.ApparentReadingMl(0.0, 1.0, 1.0), Is.EqualTo(0.0).Within(1e-9));
        }

        [Test]
        public void UnrinsedBurette_DilutesSolution()
        {
            Assert.That(PreparationChemistry.BuretteConcentration(0.10, true), Is.EqualTo(0.10).Within(1e-9));
            Assert.That(PreparationChemistry.BuretteConcentration(0.10, false), Is.LessThan(0.10));
        }

        [Test]
        public void MeasuredPh_PerfectCalibration_IsTruePh()
        {
            Assert.That(PreparationChemistry.MeasuredPh(4.0, 0.0, 1.0), Is.EqualTo(4.0).Within(1e-9));
            Assert.That(PreparationChemistry.MeasuredPh(4.0, 0.3, 1.0), Is.EqualTo(4.3).Within(1e-9));
        }

        [Test]
        public void Calorimetry_RiseAndEnthalpy_AreConsistent()
        {
            double rise = PreparationChemistry.TemperatureRiseK(0.10, 50.0, 0.10, 50.0);
            Assert.That(rise, Is.EqualTo(0.683).Within(0.005));
            double enthalpy = PreparationChemistry.EnthalpyFromRise(rise, 100.0, 0.005);
            Assert.That(enthalpy, Is.EqualTo(-57.1).Within(0.01));
        }

        [Test]
        public void EquivalenceFromCurve_FindsSteepestJump()
        {
            var volumes = new List<double>();
            var phs = new List<double>();
            for (double v = 0; v <= 30.0; v += 0.5)
            {
                volumes.Add(v);
                phs.Add(ChemistryModel.CalculatePh(0.10, 20.0, 0.10, v));
            }
            Assert.That(PreparationChemistry.EquivalenceFromCurve(volumes, phs), Is.EqualTo(20.0).Within(0.5));
        }
    }
}
