using System;

namespace HouseSim.Simulation
{
    public static class ApartmentLayout
    {
        // 交付地面为零。铲地后的参考面及原层厚度是两个独立估值。
        public const int SurveyClearanceMm = 2740;
        public const int InsulationMm = 30;
        public const int ScreedMm = 40;
        public const int OriginalFloorMm = InsulationMm + ScreedMm;
        public const int HeightMm = SurveyClearanceMm - OriginalFloorMm;
        public const int KitchenDropMm = 280;
        public const int BalconyDropMm = 300;

        // 同一交付标高下，厨卫和阳台的原层构造可分别替换，暂按室内估值。
        private static readonly FloorLayers interior = new(InsulationMm, ScreedMm);
        private static readonly FloorLayers wetRooms = new(InsulationMm, ScreedMm);
        private static readonly FloorLayers balcony = new(InsulationMm, ScreedMm);

        public static FloorLayers FloorFor(string roomId) => roomId switch
        {
            "BathroomA" or "BathroomB" or "Kitchen" => wetRooms,
            "Balcony" => balcony,
            _ => interior
        };

        // 旧户型图像素仅用于对照，不再作为生成坐标。
        public static int X(int pixel) => (int)Math.Round((pixel - 305) * 1000.0 / 72);
        public static int Z(int pixel) => (int)Math.Round((903 - pixel) * 1000.0 / 72);

        // 平面按西、南、东、北四个面定位，单位 mm。净区扣除交付隔断、深窗台和管台。
        public static readonly PlanRect BasinPartition = new PlanRect(5580, 7220, 6280, 7340);
        public static readonly PlanRect BathroomAPlinth = new PlanRect(6100, 8250, 6280, 9020);

        public static readonly RoomDefinition[] Rooms =
        {
            new RoomDefinition("Living", "客厅", 281,
                new PlanRect(6410, 7490, 9890, 7850), new PlanRect(6410, 6370, 11090, 7490),
                new PlanRect(2400, 5300, 3410, 6370),
                new PlanRect(3410, 5340, 6410, 6370), new PlanRect(6410, 1920, 9820, 6370),
                new PlanRect(9820, 5660, 11090, 6370)),
            new RoomDefinition("BedroomA", "卧室A", 85, new PlanRect(2040, 6600, 4610, 9050)),
            new RoomDefinition("BedroomB", "卧室B", 119, new PlanRect(250, 1920, 3410, 5090)),
            new RoomDefinition("BedroomC", "卧室C", 99, new PlanRect(3530, 1920, 6280, 5220)),
            new RoomDefinition("Kitchen", "厨房", 59,
                new PlanRect(6410, 9420, 9300, 9890), new PlanRect(6410, 8020, 9890, 9420)),
            new RoomDefinition("BathroomA", "卫生间A", 39,
                new PlanRect(4740, 6550, 6280, BasinPartition.South),
                new PlanRect(4740, BasinPartition.South, BasinPartition.West, BasinPartition.North),
                new PlanRect(4740, BasinPartition.North, 6280, BathroomAPlinth.South),
                new PlanRect(4740, BathroomAPlinth.South, BathroomAPlinth.West, BathroomAPlinth.North)),
            new RoomDefinition("BathroomB", "卫生间B", 52,
                new PlanRect(250, 6370, 1820, 7560), new PlanRect(250, 5300, 2280, 6370)),
            new RoomDefinition("Balcony", "阳台", 86, new PlanRect(4170, 160, 9820, 1750))
        };

        private static readonly WallSegment bathroomBWest = new("BathroomBWest", new PlanRect(0, 5300, 250, 7560));
        private static readonly WallSegment bathroomBEast = new("BathroomBEast", new PlanRect(1820, 6600, 2040, 8510));

        public static readonly WallSegment[] Walls =
        {
            new("BedroomANorthWest", new PlanRect(1990, 9890, 2510, 10140)),
            new("BedroomANorthEast", new PlanRect(4170, 9890, 4890, 10140)),
            new("BathroomANorthEast", new PlanRect(5990, 9890, 6410, 10140)),
            new("KitchenNorthEast", new PlanRect(7440, 9890, 9550, 10140)),
            new("BedroomAWestUpper", new PlanRect(1990, 9050, 2240, 9890)),
            new("BedroomAWestReturn", new PlanRect(1790, 8900, 2040, 9050)),
            new("BedroomAWestLower", new PlanRect(1790, 8760, 2040, 8900)),
            new("BedroomAEast", new PlanRect(4610, 6600, 4740, 9890)),
            new("BedroomASouthWest", new PlanRect(1820, 6370, 3640, 6600)),
            new("BedroomASouthEast", new PlanRect(4510, 6370, 4740, 6600)),

            new("BathroomAEast", new PlanRect(6280, 6370, 6410, 9890)),
            new("BathroomASouthWest", new PlanRect(4740, 6370, 4780, 6550)),
            new("BathroomASouthEast", new PlanRect(5700, 6370, 6280, 6550)),
            new("BathroomABasinPartition", BasinPartition),
            new("BathroomBNorthWest", new PlanRect(210, 8510, 790, 8760)),
            new("BathroomBNorthEast", new PlanRect(1590, 8510, 2040, 8760)),
            new("BathroomBWestUpper", new PlanRect(210, 7780, 460, 8510)),
            new("BathroomBWestReturn", new PlanRect(0, 7560, 460, 7780)),
            bathroomBWest, bathroomBEast,
            new("BathroomBDoorJamb", new PlanRect(2280, 6080, 2400, 6370)),
            new("BathroomBSouth", new PlanRect(0, 5090, 2400, 5300)),

            new("KitchenEastUpper", new PlanRect(9300, 9670, 9550, 9890)),
            new("KitchenEastReturn", new PlanRect(9300, 9420, 10140, 9670)),
            new("KitchenEast", new PlanRect(9890, 7740, 10140, 9420)),
            new("KitchenSouthWest", new PlanRect(6410, 7850, 7000, 8020)),
            new("KitchenSouthEast", new PlanRect(9170, 7850, 9890, 8020)),
            new("EntranceWest", new PlanRect(9890, 7490, 10040, 7740)),
            new("EntranceEast", new PlanRect(11000, 7490, 11340, 7740)),
            new("EntryEast", new PlanRect(11090, 5660, 11340, 7490)),
            new("EntrySouth", new PlanRect(9820, 5410, 11340, 5660)),
            new("LivingEast", new PlanRect(9820, 160, 10070, 5410)),

            new("BedroomBWest", new PlanRect(0, 1920, 250, 5090)),
            new("BedroomBDoorJamb", new PlanRect(3350, 5090, 3410, 5300)),
            new("BedroomBEast", new PlanRect(3410, 1920, 3530, 5220)),
            new("BedroomCNorthWest", new PlanRect(3410, 5220, 5420, 5340)),
            new("BedroomCNorthEast", new PlanRect(6250, 5220, 6410, 5340)),
            new("BedroomCEast", new PlanRect(6280, 1920, 6410, 5220)),
            new("BedroomBWestReturn", new PlanRect(0, 1670, 420, 1920)),
            new("BedroomBEastReturn", new PlanRect(2700, 1670, 3180, 1920)),
            new("BedroomBBayWest", new PlanRect(170, 1000, 420, 1670)),
            new("BedroomBBayEast", new PlanRect(2700, 1000, 2950, 1670)),
            new("BedroomBSouthWest", new PlanRect(170, 750, 690, 1000)),
            new("BedroomBSouthEast", new PlanRect(2360, 750, 2950, 1000)),
            new("BedroomCSouthWest", new PlanRect(3180, 1750, 4370, 1920)),
            new("BedroomCSouthEast", new PlanRect(5740, 1750, 6910, 1920)),
            new("LivingSouthEast", new PlanRect(8940, 1750, 9820, 1920)),
            new("BalconyWestPier", new PlanRect(3940, 760, 4170, 1000)),
            new("BalconyWestReturn", new PlanRect(3940, 160, 4170, 240)),
            new("BalconySouthWest", new PlanRect(3940, -90, 4450, 160)),
            new("BalconySouthEast", new PlanRect(8920, -90, 10070, 160))
        };

        public static readonly OpeningDefinition[] Openings =
        {
            new("Entrance", "Living", new PlanRect(10040, 7490, 11000, 7740), OpeningKind.Entrance, 0, 2230),
            new("BathroomBDoor", "BathroomB", new PlanRect(2280, 5300, 2400, 6080), OpeningKind.Door, 50, 2120 - OriginalFloorMm),
            new("BathroomADoor", "BathroomA", new PlanRect(4780, 6370, 5700, 6550), OpeningKind.Door, 0, 2420 - OriginalFloorMm),
            new("KitchenDoor", "Kitchen", new PlanRect(7000, 7850, 9170, 8020), OpeningKind.Door, 0, HeightMm - KitchenDropMm),
            new("BedroomADoor", "BedroomA", new PlanRect(3640, 6370, 4510, 6600), OpeningKind.Door, 0, 2130 - OriginalFloorMm),
            new("BedroomBDoor", "BedroomB", new PlanRect(2400, 5090, 3350, 5300), OpeningKind.Door, 0, 2470 - OriginalFloorMm),
            new("BedroomCDoor", "BedroomC", new PlanRect(5420, 5220, 6250, 5340), OpeningKind.Door, 0, 2150 - OriginalFloorMm),
            new("BalconyDoor", "Balcony", new PlanRect(6910, 1750, 8940, 1920), OpeningKind.BalconyDoor, 0, HeightMm - BalconyDropMm),

            new("BathroomBWindow", "BathroomB", new PlanRect(790, 8510, 1590, 8760), OpeningKind.Frosted, 720 - OriginalFloorMm, 1600),
            new("BathroomAWindow", "BathroomA", new PlanRect(4890, 9890, 5990, 10140), OpeningKind.Frosted, 730 - OriginalFloorMm, 1580),
            new("KitchenWindow", "Kitchen", new PlanRect(6410, 9890, 7440, 10140), OpeningKind.Window, 1050 - OriginalFloorMm, 1330),
            new("BedroomAWindow", "BedroomA", new PlanRect(2510, 9890, 4170, 10140), OpeningKind.Window, 630 - OriginalFloorMm, 1680),
            new("BedroomBWindow", "BedroomB", new PlanRect(690, 750, 2360, 1000), OpeningKind.Window, 700 - OriginalFloorMm, 1620),
            new("BedroomCWindow", "BedroomC", new PlanRect(4370, 1750, 5740, 1920), OpeningKind.Window, 900, 1250),
            new("BalconyWestWindow", "Balcony", new PlanRect(3940, 1000, 4170, 1750), OpeningKind.Window, 900, 1250),
            new("BalconyWestRailing", "Balcony", new PlanRect(3940, 240, 4170, 760), OpeningKind.Railing, 0, 1100),
            new("BalconySouthRailing", "Balcony", new PlanRect(4450, -90, 8920, 160), OpeningKind.Railing, 0, 1100)
        };

        public static readonly WindowBay[] Bays =
        {
            new("BedroomAWindow", new PlanRect(2240, 9050, 4610, 9890), 540, 2460),
            new("BedroomBWindow", new PlanRect(420, 1000, 2700, 1920), 580, 2460),
            new("BathroomAWindow", new PlanRect(4740, 9020, 6280, 9890), 540, 2350),
            new("BathroomBWindow", new PlanRect(460, 7560, 1820, 8510), 650, 2350)
        };

        public static readonly PlanRect[] Slabs =
        {
            new(1990, 9670, 9550, 10140), new(1990, 9050, 10070, 9670),
            new(1790, 8760, 10070, 9050), new(210, 7780, 10070, 8760),
            new(10070, 7740, 10140, 9670), new(10070, 5410, 11340, 7740),
            new(0, 1750, 10070, 7780), new(0, 1670, 3180, 1750),
            new(170, 750, 2950, 1670), new(3940, -90, 10070, 1750)
        };

        public static readonly FixtureDefinition Vanity = new("Vanity",
            new PlanRect(bathroomBEast.Bounds.West - 500, 6660, bathroomBEast.Bounds.West, 7460));
        public static readonly TileGridDefinition Tiles = new(
            bathroomBWest.Id, bathroomBWest.Bounds.East, bathroomBWest.Bounds.South + 170, 900);
    }
}
