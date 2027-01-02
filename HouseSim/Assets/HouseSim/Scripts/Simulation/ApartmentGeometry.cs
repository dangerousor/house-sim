using System;

namespace HouseSim.Simulation
{
    public readonly struct PlanRect
    {
        public readonly int West, South, East, North;
        public int WidthMm => East - West;
        public int DepthMm => North - South;
        public int CenterX => (West + East) / 2;
        public int CenterZ => (South + North) / 2;

        public PlanRect(int west, int south, int east, int north)
        {
            if (west >= east || south >= north)
                throw new ArgumentException("Invalid plan extents");
            West = west;
            South = south;
            East = east;
            North = north;
        }

        public bool Contains(int eastMm, int northMm) =>
            eastMm >= West && eastMm < East && northMm >= South && northMm < North;
    }

    public readonly struct FloorLayers
    {
        public readonly int InsulationMm, ScreedMm;
        public int ThicknessMm => InsulationMm + ScreedMm;

        public FloorLayers(int insulationMm, int screedMm)
        {
            if (insulationMm < 0)
                throw new ArgumentOutOfRangeException(nameof(insulationMm));
            if (screedMm <= 0)
                throw new ArgumentOutOfRangeException(nameof(screedMm));
            InsulationMm = insulationMm;
            ScreedMm = screedMm;
        }
    }

    public sealed class RoomDefinition
    {
        public readonly string Id, Name;
        public readonly int ReferenceTenths;
        public readonly PlanRect[] Parts;
        public readonly PlanRect Bounds;
        public readonly long AreaMm2;
        public FloorLayers Floor => ApartmentLayout.FloorFor(Id);

        public RoomDefinition(string id, string name, int referenceTenths, params PlanRect[] parts)
        {
            Id = id;
            Name = name;
            ReferenceTenths = referenceTenths;
            Parts = parts;
            Bounds = parts[0];
            foreach (var part in parts)
            {
                AreaMm2 += (long)part.WidthMm * part.DepthMm;
                Bounds = new PlanRect(Math.Min(Bounds.West, part.West), Math.Min(Bounds.South, part.South),
                    Math.Max(Bounds.East, part.East), Math.Max(Bounds.North, part.North));
            }
        }

        public bool Contains(int eastMm, int northMm)
        {
            foreach (var part in Parts)
                if (part.Contains(eastMm, northMm))
                    return true;
            return false;
        }
    }

    public readonly struct WallSegment
    {
        public readonly string Id;
        public readonly PlanRect Bounds;

        public WallSegment(string id, PlanRect bounds)
        {
            Id = id;
            Bounds = bounds;
        }
    }

    public enum OpeningKind { Door, Entrance, Window, Frosted, BalconyDoor, Railing }

    public readonly struct OpeningDefinition
    {
        public readonly string Id, RoomId;
        public readonly PlanRect Bounds;
        public readonly OpeningKind Kind;
        public readonly int BottomMm, HeightMm;
        public int TopMm => BottomMm + HeightMm;
        public bool AlongX => Bounds.WidthMm > Bounds.DepthMm;
        public int WidthMm => Math.Max(Bounds.WidthMm, Bounds.DepthMm);

        public OpeningDefinition(string id, string roomId, PlanRect bounds, OpeningKind kind, int bottomMm, int heightMm)
        {
            Id = id;
            RoomId = roomId;
            Bounds = bounds;
            Kind = kind;
            BottomMm = bottomMm;
            HeightMm = heightMm;
        }
    }

    public readonly struct WindowBay
    {
        public readonly string WindowId;
        public readonly PlanRect Bounds;
        public readonly int SillMm, HeadMm;

        public WindowBay(string windowId, PlanRect bounds, int sillMm, int headMm)
        {
            WindowId = windowId;
            Bounds = bounds;
            SillMm = sillMm - ApartmentLayout.OriginalFloorMm;
            HeadMm = headMm - ApartmentLayout.OriginalFloorMm;
        }
    }

    public readonly struct FixtureDefinition
    {
        public readonly string Id;
        public readonly PlanRect Bounds;

        public FixtureDefinition(string id, PlanRect bounds)
        {
            Id = id;
            Bounds = bounds;
        }
    }

    public readonly struct TileGridDefinition
    {
        public readonly string WallId;
        public readonly int WestMm, SouthMm, BottomMm;
        public const int Rows = 2;
        public const int Columns = 3;
        public const int SizeMm = 300;

        public TileGridDefinition(string wallId, int westMm, int southMm, int bottomMm)
        {
            WallId = wallId;
            WestMm = westMm;
            SouthMm = southMm;
            BottomMm = bottomMm;
        }
    }
}
