using System;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// The city's monuments. Built in place of the family builders, and never finished by the dresser.
    /// Same local frame as every building: x across the front, the front toward -z, y up. Each builder keeps within
    /// <see cref="MaxOverhang"/> of its footprint and below the spec's height; lod 0 is the street view, anything else
    /// is the silhouette that also serves as the far view. The builders live in the Monument*.cs files.
    /// </summary>
    public static partial class Arch
    {
        public const int MonumentBudget = 12000, MonumentSkylineBudget = 1500;

        /// <summary>The nine monument families and the five older landmarks rebuilt to the same standard.</summary>
        public static bool IsMonument(Family family) =>
            family >= Family.MarketHall || family == Family.Cathedral || family == Family.TownHall
            || family == Family.RailwayStation || family == Family.OperaHouse || family == Family.TowerNeedle;

        static bool Monuments(MeshData m, BuildingSpec s, float w, float d, int lod, ref CityRandom random)
        {
            if (!IsMonument(s.Family)) return false;
            float h = (float)s.Height;
            bool near = lod == 0;
            switch (s.Family)
            {
                case Family.Cathedral: MoCathedral(m, s, w, d, h, near); break;
                case Family.TownHall: MoTownHall(m, s, w, d, h, near); break;
                case Family.RailwayStation: MoStation(m, s, w, d, h, near); break;
                case Family.OperaHouse: MoOpera(m, s, w, d, h, near); break;
                case Family.TowerNeedle: MoNeedle(m, s, w, d, h, near); break;
                case Family.MarketHall: MoMarketHall(m, s, w, d, h, near); break;
                case Family.Museum: MoMuseum(m, s, w, d, h, near); break;
                case Family.Library: MoLibrary(m, s, w, d, h, near); break;
                case Family.Stadium: MoStadium(m, s, w, d, h, near); break;
                case Family.University: MoUniversity(m, s, w, d, h, near); break;
                case Family.Conservatory: MoConservatory(m, s, w, d, h, near); break;
                case Family.WaterTower: MoWaterTower(m, s, w, d, h, near); break;
                case Family.Fountain: MoFountain(m, s, w, d, h, near); break;
                case Family.ExhibitionCentre: MoExhibition(m, s, w, d, h, near); break;
            }
            return true;
        }
    }
}
