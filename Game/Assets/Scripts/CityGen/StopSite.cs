namespace TerribleTransit.CityGen
{
    /// <summary>A bus stop on the route: a point on the road's centre line and the direction of travel (degrees).</summary>
    public readonly struct StopSite
    {
        public readonly P2 At; public readonly double Yaw;
        public StopSite(P2 at, double yaw) { At = at; Yaw = yaw; }
    }
}
