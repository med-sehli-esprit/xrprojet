using System;
using System.Collections.Generic;

namespace ChemLab
{
    /// <summary>
    /// Calculs de la preparation des solutions (pesee, dilution, burette, pH-metre)
    /// et des mesures qui en dependent (calorimetrie, courbe pH-metrique).
    /// Aucune dependance Unity : teste en EditMode.
    /// </summary>
    public static class PreparationChemistry
    {
        public const double NaOHMolarMass = 40.0;               // g/mol
        public const double NeutralisationEnthalpy = -57.1;     // kJ/mol (acide fort + base forte)
        public const double WaterHeatCapacity = 4.18;           // J/(g.K)
        public const double ParallaxMlPerMetre = 0.6;           // ecart de lecture par metre d'ecart oeil / menisque
        public const double UnrinsedBuretteFactor = 0.97;       // eau residuelle qui dilue la premiere charge
        public const double BubbleErrorMl = 0.30;               // bulle sous le robinet chassee pendant le titrage

        /// <summary>Masse de NaOH a peser pour un volume et une concentration donnes.</summary>
        public static double TargetMassG(double concentration, double volumeMl)
        {
            if (concentration <= 0 || volumeMl <= 0) throw new ArgumentOutOfRangeException();
            return concentration * volumeMl / 1000.0 * NaOHMolarMass;
        }

        /// <summary>Concentration d'une solution de NaOH obtenue par dissolution.</summary>
        public static double ConcentrationFromMass(double massG, double volumeMl)
        {
            if (massG < 0 || volumeMl <= 0) throw new ArgumentOutOfRangeException();
            return massG / NaOHMolarMass / (volumeMl / 1000.0);
        }

        /// <summary>Lecture apparente d'une graduation selon la hauteur de l'oeil (erreur de parallaxe).</summary>
        public static double ApparentReadingMl(double trueReadingMl, double eyeHeight, double meniscusHeight)
        {
            return trueReadingMl + ParallaxMlPerMetre * (eyeHeight - meniscusHeight);
        }

        /// <summary>Concentration reellement delivree par la burette selon son rincage.</summary>
        public static double BuretteConcentration(double solutionConcentration, bool rinsedWithSolution)
        {
            return rinsedWithSolution ? solutionConcentration : solutionConcentration * UnrinsedBuretteFactor;
        }

        /// <summary>pH affiche par un pH-metre (decalage + pente) autour de pH 7.</summary>
        public static double MeasuredPh(double truePh, double offset, double slope)
        {
            double value = 7.0 + (truePh - 7.0) * slope + offset;
            return Math.Max(0.0, Math.Min(14.0, value));
        }

        /// <summary>Elevation de temperature lors du melange acide fort + base forte (calorimetre ideal).</summary>
        public static double TemperatureRiseK(double acidConcentration, double acidVolumeMl, double baseConcentration, double baseVolumeMl)
        {
            if (acidVolumeMl + baseVolumeMl <= 0) return 0;
            double moles = Math.Min(acidConcentration * acidVolumeMl, baseConcentration * baseVolumeMl) / 1000.0;
            double heatJ = moles * -NeutralisationEnthalpy * 1000.0;
            double massG = acidVolumeMl + baseVolumeMl;                 // masse volumique ~ 1 g/mL
            return heatJ / (massG * WaterHeatCapacity);
        }

        /// <summary>Enthalpie de reaction (kJ/mol) calculee a partir d'une elevation de temperature mesuree.</summary>
        public static double EnthalpyFromRise(double temperatureRiseK, double totalVolumeMl, double reactingMoles)
        {
            if (reactingMoles <= 0) throw new ArgumentOutOfRangeException(nameof(reactingMoles));
            return -temperatureRiseK * totalVolumeMl * WaterHeatCapacity / reactingMoles / 1000.0;
        }

        /// <summary>Volume equivalent par la methode de la derivee : maximum de dpH/dV.</summary>
        public static double EquivalenceFromCurve(IList<double> volumesMl, IList<double> phValues)
        {
            if (volumesMl == null || phValues == null || volumesMl.Count != phValues.Count || volumesMl.Count < 2)
                throw new ArgumentException("Courbe pH = f(V) insuffisante.");
            double best = double.MinValue;
            double equivalent = volumesMl[0];
            for (int i = 1; i < volumesMl.Count; i++)
            {
                double dv = volumesMl[i] - volumesMl[i - 1];
                if (dv <= 1e-9) continue;
                double slope = (phValues[i] - phValues[i - 1]) / dv;
                if (slope > best) { best = slope; equivalent = (volumesMl[i] + volumesMl[i - 1]) / 2.0; }
            }
            return equivalent;
        }
    }
}
