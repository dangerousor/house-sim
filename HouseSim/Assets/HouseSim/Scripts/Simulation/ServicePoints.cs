namespace HouseSim.Simulation
{
    public static class ServicePoints
    {
        private static FixtureDefinition Stub(string id, int east, int north, int diameterMm)
        {
            int radius = diameterMm / 2;
            return new FixtureDefinition(id, new PlanRect(east - radius, north - radius, east + radius, north + radius));
        }

        public static readonly FixtureDefinition[] Outlets =
        {
            Stub("BathroomBWaste", 640, 6930, 110),
            Stub("BathroomBDrain", 1020, 7360, 70),
            Stub("BathroomAWaste", 5920, 8140, 110),
            Stub("BathroomADrain", 5190, 8820, 70),
            Stub("BathroomABasin", 6130, 6920, 50),
            Stub("KitchenDrain", 7260, 9660, 50),
            Stub("BalconyDrain", 9440, 490, 70)
        };
    }
}
