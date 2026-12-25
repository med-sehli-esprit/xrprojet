using System;

namespace ChemLab
{
    /// <summary>Calcule le pH d'un titrage acide fort-base forte.</summary>
    public static class ChemistryModel
    {
        public static double CalculatePh(double acidConcentration, double acidVolumeMl, double baseConcentration, double baseVolumeMl)
        {
            if (acidConcentration < 0 || acidVolumeMl < 0 || baseConcentration < 0 || baseVolumeMl < 0)
                throw new ArgumentOutOfRangeException("Les concentrations et volumes doivent etre positifs.");
            double acidMoles = acidConcentration * acidVolumeMl / 1000.0;
            double baseMoles = baseConcentration * baseVolumeMl / 1000.0;
            double totalLitres = (acidVolumeMl + baseVolumeMl) / 1000.0;
            if (totalLitres <= 0) return 7.0;
            double difference = acidMoles - baseMoles;
            if (Math.Abs(difference) <= 1e-9) return 7.0;
            double excessConcentration = Math.Abs(difference) / totalLitres;
            if (excessConcentration <= 0) return 7.0;
            double ph = difference > 0 ? -Math.Log10(excessConcentration) : 14.0 + Math.Log10(excessConcentration);
            return Math.Max(0.0, Math.Min(14.0, ph));
        }

        public static double EquivalentVolumeMl(double acidConcentration, double acidVolumeMl, double baseConcentration)
        {
            if (baseConcentration <= 0) throw new ArgumentOutOfRangeException(nameof(baseConcentration));
            return acidConcentration * acidVolumeMl / baseConcentration;
        }

        public static double CalculateAcidConcentration(double baseConcentration, double measuredEquivalentVolumeMl, double acidVolumeMl)
        {
            if (acidVolumeMl <= 0) throw new ArgumentOutOfRangeException(nameof(acidVolumeMl));
            return baseConcentration * measuredEquivalentVolumeMl / acidVolumeMl;
        }

        public static double RelativeErrorPercent(double calculated, double actual)
        {
            return Math.Abs(actual) < 1e-12 ? 0.0 : Math.Abs(calculated - actual) / Math.Abs(actual) * 100.0;
        }
    }
}
