namespace TerribleTransit.Crew
{
    /// <summary>
    /// Plain copy of the parts of Assets/Layout/city_bus_layout.json that walking needs.
    /// Bus-local metres: x right (kerb and doors), y up, z forward. Field names match the JSON.
    /// </summary>
    public sealed class CrewLayout
    {
        public sealed class Solid { public string id; public float x, y, z, w, h, l; }
        public sealed class Station { public string id; public float x, y, z; public float eye; /* eye height above the feet; 0 = JSON gives none */ }
        public sealed class Door { public string id; public float z, width; }
        public sealed class Spot { public float x, z; }
        public sealed class Hatch { public float x, z, size; }
        public sealed class Walk { public float x0, x1, z0, z1; }
        public sealed class Work { public float x, z; }
        /// <summary>Optional stairs in every door zone: from the ground at the outer wall face, <see cref="run"/> metres inward up to the floor in <see cref="risers"/> risers. Null = flat (city bus, minibus, party bus).</summary>
        public sealed class StepWell { public float run; public int risers; }
        /// <summary>An upright grab pole from y0 to y1 (bus-local), radius r.</summary>
        public sealed class Pole { public float x, z, y0, y1, r; }
        /// <summary>A grab rail along the bus at height y from z0 to z1, radius r.</summary>
        public sealed class Rail { public float x, y, z0, z1, r; }

        public float halfWidth, halfLength, floorY, roofY, crewRadius, crewHeight, crewEye, zoneRadius, seatWidth, seatLength;
        /// <summary>Inner ceiling height, door opening height (above the floor) and top of a seat back (above the floor); 0 = the JSON gives none.</summary>
        public float ceilingY, doorHeight, seatHeight;
        /// <summary>Things to hold. Empty when the JSON has none.</summary>
        public Pole[] poles = new Pole[0];
        public Rail[] rails = new Rail[0];
        public Door[] doors;
        public Hatch hatch;
        public Walk roofWalk;
        public Work roofWork;
        public StepWell stepWell;
        public Solid[] solids, roofSolids;
        public Station[] stations;
        public Spot[] seats;

        /// <summary>Eye height above the feet for a crew member at this station (JSON station id), or the walking eye height when the station is null, unknown or gives none.</summary>
        public float EyeOf(string stationId)
        {
            if (stationId != null && stations != null)
                foreach (var st in stations) if (st.id == stationId && st.eye > 0f) return st.eye;
            return crewEye;
        }
    }
}
