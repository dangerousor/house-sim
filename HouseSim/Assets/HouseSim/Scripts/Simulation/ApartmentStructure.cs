using System;
using System.Collections.Generic;
using static HouseSim.Simulation.ApartmentLayout;

namespace HouseSim.Simulation
{
    public enum StructureKind
    {
        ExteriorLoadBearing,
        ShearWall,
        PartitionWall,
        MainBeam,
        SecondaryBeam,
        CouplingBeam,
        PipeShaft,
        Flue,
        Riser
    }

    public enum WallAction
    {
        Demolish,
        Chase,
        Drill,
        OpenDoor,
        WidenOpening
    }

    public readonly struct WallPermissions
    {
        public readonly bool CanDemolish, CanChase, CanDrill, CanOpenDoor, CanWidenOpening, IsDraft;
        public readonly string MaterialLabel, Summary;

        public WallPermissions(
            bool canDemolish,
            bool canChase,
            bool canDrill,
            bool canOpenDoor,
            bool canWidenOpening,
            bool isDraft,
            string materialLabel,
            string summary)
        {
            CanDemolish = canDemolish;
            CanChase = canChase;
            CanDrill = canDrill;
            CanOpenDoor = canOpenDoor;
            CanWidenOpening = canWidenOpening;
            IsDraft = isDraft;
            MaterialLabel = materialLabel ?? string.Empty;
            Summary = summary ?? string.Empty;
        }
    }

    public readonly struct WallStructureDefinition
    {
        public readonly string WallId, DisplayName, Note;
        public readonly StructureKind Kind;
        public readonly int ThicknessMm;
        public readonly WallPermissions Permissions;

        public WallStructureDefinition(
            string wallId,
            string displayName,
            StructureKind kind,
            int thicknessMm,
            WallPermissions permissions,
            string note)
        {
            WallId = wallId;
            DisplayName = displayName;
            Kind = kind;
            ThicknessMm = thicknessMm;
            Permissions = permissions;
            Note = note ?? string.Empty;
        }
    }

    public readonly struct BeamSegment
    {
        public readonly string Id, Name, Note;
        public readonly StructureKind Kind;
        public readonly PlanRect Bounds;
        public readonly int BottomMm, TopMm, SupportZoneMm, TopCoverMm, BottomCoverMm, MaxHoleDiameterMm, MinHoleSpacingMultiplier;
        public readonly bool IsDraft;

        public int HeightMm => TopMm - BottomMm;
        public bool AlongX => Bounds.WidthMm >= Bounds.DepthMm;
        public int SpanMm => AlongX ? Bounds.WidthMm : Bounds.DepthMm;
        public int WidthMm => AlongX ? Bounds.DepthMm : Bounds.WidthMm;
        public int AllowedZoneStartMm => SupportZoneMm;
        public int AllowedZoneEndMm => SpanMm - SupportZoneMm;
        public int AllowedZoneBottomMm => BottomMm + BottomCoverMm;
        public int AllowedZoneTopMm => TopMm - TopCoverMm;
        public int GetAllowedCenterMinYMm(int diameterMm) => AllowedZoneBottomMm + (diameterMm + 1) / 2;
        public int GetAllowedCenterMaxYMm(int diameterMm) => AllowedZoneTopMm - (diameterMm + 1) / 2;

        public BeamSegment(
            string id,
            string name,
            StructureKind kind,
            PlanRect bounds,
            int bottomMm,
            int topMm,
            int supportZoneMm,
            int topCoverMm,
            int bottomCoverMm,
            int maxHoleDiameterMm,
            int minHoleSpacingMultiplier,
            bool isDraft,
            string note)
        {
            if (bottomMm >= topMm)
                throw new ArgumentException("Beam BottomMm must be less than TopMm");

            Id = id;
            Name = name;
            Kind = kind;
            Bounds = bounds;
            BottomMm = bottomMm;
            TopMm = topMm;
            SupportZoneMm = supportZoneMm;
            TopCoverMm = topCoverMm;
            BottomCoverMm = bottomCoverMm;
            MaxHoleDiameterMm = maxHoleDiameterMm;
            MinHoleSpacingMultiplier = minHoleSpacingMultiplier;
            IsDraft = isDraft;
            Note = note ?? string.Empty;
        }
    }

    public readonly struct ShaftDefinition
    {
        public readonly string Id, Name, RoomId, Note;
        public readonly StructureKind Kind;
        public readonly PlanRect Bounds;
        public readonly int BottomMm, TopMm;

        public ShaftDefinition(
            string id,
            string name,
            string roomId,
            StructureKind kind,
            PlanRect bounds,
            int bottomMm,
            int topMm,
            string note)
        {
            if (bottomMm >= topMm)
                throw new ArgumentException("Shaft BottomMm must be less than TopMm");

            Id = id;
            Name = name;
            RoomId = roomId;
            Kind = kind;
            Bounds = bounds;
            BottomMm = bottomMm;
            TopMm = topMm;
            Note = note ?? string.Empty;
        }
    }

    public readonly struct PreReservedHole
    {
        public readonly string Id, Name, HostId, Purpose;
        public readonly int CenterXMm, CenterYMm, CenterZMm, DiameterMm;
        public readonly bool BoreAlongX;

        public PreReservedHole(
            string id,
            string name,
            string hostId,
            int centerXMm,
            int centerYMm,
            int centerZMm,
            int diameterMm,
            bool boreAlongX,
            string purpose)
        {
            if (diameterMm <= 0)
                throw new ArgumentException("Hole DiameterMm must be positive");

            Id = id;
            Name = name;
            HostId = hostId;
            CenterXMm = centerXMm;
            CenterYMm = centerYMm;
            CenterZMm = centerZMm;
            DiameterMm = diameterMm;
            BoreAlongX = boreAlongX;
            Purpose = purpose ?? string.Empty;
        }
    }

    public static class ApartmentStructure
    {
        private static readonly WallPermissions exteriorLoadBearingPermissions = new WallPermissions(
            canDemolish: false,
            canChase: false,
            canDrill: true,
            canOpenDoor: false,
            canWidenOpening: false,
            isDraft: true,
            materialLabel: "钢筋混凝土外墙/剪力墙",
            summary: "外围承重/剪力墙与分户墙，禁拆、禁开槽、禁新开或扩大门洞；仅允许必要规范打孔或复用外墙预留孔。");

        private static readonly WallPermissions shearWallPermissions = new WallPermissions(
            canDemolish: false,
            canChase: false,
            canDrill: false,
            canOpenDoor: false,
            canWidenOpening: false,
            isDraft: true,
            materialLabel: "钢筋混凝土剪力墙（待核对）",
            summary: "疑似室内核心承重/剪力墙主轴，禁拆、禁开槽、禁打孔、禁改门洞；管线穿越应优先复用预留套管或绕行。");

        private static readonly WallPermissions partitionWallPermissions = new WallPermissions(
            canDemolish: true,
            canChase: true,
            canDrill: true,
            canOpenDoor: true,
            canWidenOpening: true,
            isDraft: true,
            materialLabel: "砌体/轻质隔墙（可拆改）",
            summary: "非承重室内隔墙，允许拆改、开槽、打孔、新开门洞及扩大门洞。");

        private readonly struct WallCatalogEntry
        {
            public readonly string DisplayName;
            public readonly StructureKind Kind;
            public readonly string Note;

            public WallCatalogEntry(string displayName, StructureKind kind, string note)
            {
                DisplayName = displayName;
                Kind = kind;
                Note = note;
            }
        }

        private static readonly Dictionary<string, WallCatalogEntry> wallCatalog = new Dictionary<string, WallCatalogEntry>(StringComparer.Ordinal)
        {
            { "BedroomANorthWest", new WallCatalogEntry("卧室A北外墙（西段）", StructureKind.ExteriorLoadBearing, "北侧外围护与承重外墙草案。") },
            { "BedroomANorthEast", new WallCatalogEntry("卧室A北外墙（东段）", StructureKind.ExteriorLoadBearing, "北侧外围护与承重外墙草案。") },
            { "BathroomANorthEast", new WallCatalogEntry("卫生间A北外墙（东段）", StructureKind.ExteriorLoadBearing, "北侧外围护与承重外墙草案。") },
            { "KitchenNorthEast", new WallCatalogEntry("厨房北外墙（东段）", StructureKind.ExteriorLoadBearing, "北侧外围护与承重外墙草案。") },
            { "BedroomAWestUpper", new WallCatalogEntry("卧室A西外墙（北段）", StructureKind.ExteriorLoadBearing, "西侧外围承重/分户墙草案。") },
            { "BedroomAWestReturn", new WallCatalogEntry("卧室A西外墙转角", StructureKind.ExteriorLoadBearing, "西侧外围转角承重墙草案。") },
            { "BedroomAWestLower", new WallCatalogEntry("卧室A西外墙（南段）", StructureKind.ExteriorLoadBearing, "西侧外围承重/分户墙草案。") },
            { "BedroomAEast", new WallCatalogEntry("卧室A东隔墙", StructureKind.PartitionWall, "卧室A与卫生间A间非承重隔墙草案。") },
            { "BedroomASouthWest", new WallCatalogEntry("卧室A南隔墙（西段）", StructureKind.PartitionWall, "卧室A门洞西侧隔墙草案。") },
            { "BedroomASouthEast", new WallCatalogEntry("卧室A南隔墙（东段）", StructureKind.PartitionWall, "卧室A门洞东侧隔墙草案。") },

            { "BathroomAEast", new WallCatalogEntry("卫生间A东剪力墙", StructureKind.ShearWall, "南北核心主轴剪力墙（草案待现场核对）。") },
            { "BathroomASouthWest", new WallCatalogEntry("卫生间A南隔墙（西段）", StructureKind.PartitionWall, "卫生间A门洞西侧门垛隔墙草案。") },
            { "BathroomASouthEast", new WallCatalogEntry("卫生间A南隔墙（东段）", StructureKind.PartitionWall, "卫生间A门洞东侧隔墙草案。") },
            { "BathroomABasinPartition", new WallCatalogEntry("卫 A · 洗手池隔断", StructureKind.PartitionWall, "交房时分隔洗手池与马桶。位置和高度为推定。") },
            { "BathroomBNorthWest", new WallCatalogEntry("卫生间B北外墙（西段）", StructureKind.ExteriorLoadBearing, "北侧外围承重墙草案。") },
            { "BathroomBNorthEast", new WallCatalogEntry("卫生间B北外墙（东段）", StructureKind.ExteriorLoadBearing, "北侧外围承重墙草案。") },
            { "BathroomBWestUpper", new WallCatalogEntry("卫生间B西外墙（北段）", StructureKind.ExteriorLoadBearing, "西侧外围承重/分户墙草案。") },
            { "BathroomBWestReturn", new WallCatalogEntry("卫生间B西外墙转角", StructureKind.ExteriorLoadBearing, "西侧外围转角承重墙草案。") },
            { "BathroomBWest", new WallCatalogEntry("卫生间B西外墙", StructureKind.ExteriorLoadBearing, "西侧外围承重/分户墙草案。") },
            { "BathroomBEast", new WallCatalogEntry("卫生间B东隔墙", StructureKind.PartitionWall, "卫生间B与卧室A间非承重隔墙草案。") },
            { "BathroomBDoorJamb", new WallCatalogEntry("卫生间B门垛隔墙", StructureKind.PartitionWall, "卫生间B入口北侧门垛隔墙草案。") },
            { "BathroomBSouth", new WallCatalogEntry("卫生间B南隔墙", StructureKind.PartitionWall, "卫生间B与卧室B间非承重隔墙草案。") },

            { "KitchenEastUpper", new WallCatalogEntry("厨房东外墙（北段）", StructureKind.ExteriorLoadBearing, "东侧分户/承重外墙草案。") },
            { "KitchenEastReturn", new WallCatalogEntry("厨房东外墙转角", StructureKind.ExteriorLoadBearing, "东侧分户/承重外墙转角草案。") },
            { "KitchenEast", new WallCatalogEntry("厨房东外墙", StructureKind.ExteriorLoadBearing, "东侧分户/承重外墙草案。") },
            { "KitchenSouthWest", new WallCatalogEntry("厨房南隔墙（西段）", StructureKind.PartitionWall, "厨房推拉门西侧隔墙草案。") },
            { "KitchenSouthEast", new WallCatalogEntry("厨房南隔墙（东段）", StructureKind.PartitionWall, "靠入户侧已拆，按交付图补回，宽度待核。") },
            { "EntranceWest", new WallCatalogEntry("入户门北外墙（西段）", StructureKind.ExteriorLoadBearing, "入户分户承重墙草案。") },
            { "EntranceEast", new WallCatalogEntry("入户门北外墙（东段）", StructureKind.ExteriorLoadBearing, "入户分户承重墙草案。") },
            { "EntryEast", new WallCatalogEntry("玄关东外墙", StructureKind.ExteriorLoadBearing, "东侧分户承重墙草案。") },
            { "EntrySouth", new WallCatalogEntry("玄关南承重墙", StructureKind.ExteriorLoadBearing, "玄关南侧外围承重墙草案。") },
            { "LivingEast", new WallCatalogEntry("客厅东分户墙", StructureKind.ExteriorLoadBearing, "东侧通长分户/剪力墙草案。") },

            { "BedroomBWest", new WallCatalogEntry("卧室B西外墙", StructureKind.ExteriorLoadBearing, "西侧外围承重/分户墙草案。") },
            { "BedroomBDoorJamb", new WallCatalogEntry("卧室B门垛隔墙", StructureKind.PartitionWall, "卧室B门洞东侧门垛隔墙草案。") },
            { "BedroomBEast", new WallCatalogEntry("卧室B东隔墙", StructureKind.PartitionWall, "卧室B与卧室C间非承重隔墙草案。") },
            { "BedroomCNorthWest", new WallCatalogEntry("卧室C北隔墙（西段）", StructureKind.PartitionWall, "卧室C北侧主隔墙草案。") },
            { "BedroomCNorthEast", new WallCatalogEntry("卧室C北隔墙（东段）", StructureKind.PartitionWall, "卧室C门洞东侧隔墙草案。") },
            { "BedroomCEast", new WallCatalogEntry("卧室C东剪力墙", StructureKind.ShearWall, "南北核心主轴剪力墙（草案待现场核对）。") },
            { "BedroomBWestReturn", new WallCatalogEntry("卧室B南外墙西转角", StructureKind.ExteriorLoadBearing, "南侧飘窗外围承重墙草案。") },
            { "BedroomBEastReturn", new WallCatalogEntry("卧室B南外墙东转角", StructureKind.ExteriorLoadBearing, "南侧外围承重墙草案。") },
            { "BedroomBBayWest", new WallCatalogEntry("卧室B飘窗西侧墙", StructureKind.ExteriorLoadBearing, "飘窗外围承重墙草案。") },
            { "BedroomBBayEast", new WallCatalogEntry("卧室B飘窗东侧墙", StructureKind.ExteriorLoadBearing, "飘窗外围承重墙草案。") },
            { "BedroomBSouthWest", new WallCatalogEntry("卧室B南外墙（西段）", StructureKind.ExteriorLoadBearing, "南侧外围护承重墙草案。") },
            { "BedroomBSouthEast", new WallCatalogEntry("卧室B南外墙（东段）", StructureKind.ExteriorLoadBearing, "南侧外围护承重墙草案。") },
            { "BedroomCSouthWest", new WallCatalogEntry("卧室C南隔墙（西段）", StructureKind.PartitionWall, "卧室C南侧窗垛隔墙草案。") },
            { "BedroomCSouthEast", new WallCatalogEntry("卧室C南隔墙（东段）", StructureKind.PartitionWall, "卧室C至阳台门西侧隔墙草案。") },
            { "LivingSouthEast", new WallCatalogEntry("客厅南隔墙（东段）", StructureKind.PartitionWall, "客厅至阳台推拉门东侧隔墙草案。") },
            { "BalconyWestPier", new WallCatalogEntry("阳台西侧柱垛", StructureKind.ExteriorLoadBearing, "阳台外围承重柱垛草案。") },
            { "BalconyWestReturn", new WallCatalogEntry("阳台西南转角墙", StructureKind.ExteriorLoadBearing, "阳台外围承重转角草案。") },
            { "BalconySouthWest", new WallCatalogEntry("阳台西端南外墙", StructureKind.ExteriorLoadBearing, "阳台外围承重墙草案。") },
            { "BalconySouthEast", new WallCatalogEntry("阳台东端南外墙", StructureKind.ExteriorLoadBearing, "阳台外围承重墙草案。") }
        };

        public static readonly WallStructureDefinition[] WallStructures = BuildWallStructures();

        // 按局部顶面落差建模。结构类型和风险参数仅用于游戏样例。
        private static BeamSegment Beam(string id, string name, StructureKind kind, PlanRect bounds, int dropMm) =>
            new BeamSegment(id, name, kind, bounds, HeightMm - dropMm, HeightMm,
                Math.Min(400, Math.Max(bounds.WidthMm, bounds.DepthMm) / 4), 50, 50,
                Math.Min(110, dropMm / 3), 3, true, "扫描可见下挂，类型为游戏推定。");

        private static readonly BeamSegment mainBeamNS = Beam("MainBeamNS", "过道东口梁", StructureKind.MainBeam,
            new PlanRect(6320, 5340, 6540, 6370), 320);
        private static readonly BeamSegment couplingBeamBalcony = Beam("CouplingBeamBalcony", "客厅阳台连梁",
            StructureKind.CouplingBeam, new PlanRect(6910, 1740, 8940, 1970), BalconyDropMm);

        public static readonly BeamSegment[] Beams =
        {
            mainBeamNS,
            Beam("MainBeamLivingEW", "走廊南侧梁", StructureKind.MainBeam, new PlanRect(3530, 5340, 6320, 5500), 210),
            Beam("LivingWestBeam", "客厅西沿梁", StructureKind.SecondaryBeam, new PlanRect(6410, 1920, 6630, 5340), 220),
            Beam("EntryBeam", "玄关西口梁", StructureKind.MainBeam, new PlanRect(9820, 5660, 10000, 7490), 370),
            couplingBeamBalcony,
            Beam("BedroomCBalconyBeam", "卧 C 南侧梁", StructureKind.CouplingBeam, new PlanRect(4320, 1720, 6280, 1940), 280),
            Beam("BalconyCrossBeam", "阳台纵梁", StructureKind.SecondaryBeam, new PlanRect(6320, 160, 6540, 1750), 290),
            Beam("CouplingBeamKitchen", "厨房南侧梁", StructureKind.CouplingBeam, new PlanRect(6950, 7810, 9650, 8100), KitchenDropMm),
            Beam("KitchenEastBeam", "厨房东沿梁", StructureKind.SecondaryBeam, new PlanRect(9640, 8100, 9890, 9420), 310),
            Beam("SecondaryBeamCorridor", "走廊北侧梁", StructureKind.SecondaryBeam, new PlanRect(3340, 6340, 5750, 6600), 320),
            Beam("SecondaryBeamBedBC", "卧 B 东侧梁", StructureKind.SecondaryBeam, new PlanRect(3300, 3530, 3410, 5090), 260)
        };

        public static readonly FixtureDefinition[] Soffits =
        {
            new("BathroomAEastDrop", new PlanRect(5580, 6550, 6280, 9020)),
            new("BathroomATransverseDrop", new PlanRect(4740, BasinPartition.South, 5580, BasinPartition.North)),
            new("BathroomBWestDrop", new PlanRect(250, 6570, 990, 7560)),
            new("BathroomBSouthDrop", new PlanRect(250, 5300, 2280, 6570))
        };

        public const int SoffitBottomMm = HeightMm - 270;
        private const int PlinthHeightMm = 950 - OriginalFloorMm;

        public static readonly ShaftDefinition[] Shafts =
        {
            new("BathroomAShaft", "卫 A · 立管低台", "BathroomA", StructureKind.PipeShaft, BathroomAPlinth,
                0, PlinthHeightMm, "东北角为低台上方两根明管，未按整高管井封闭。"),
            new("BathroomANorthRiser", "卫 A · 北立管", "BathroomA", StructureKind.Riser,
                new PlanRect(6130, 8830, 6240, 8940), PlinthHeightMm, SoffitBottomMm, "管径和用途待核。"),
            new("BathroomASouthRiser", "卫 A · 南立管", "BathroomA", StructureKind.Riser,
                new PlanRect(6130, 8650, 6240, 8760), PlinthHeightMm, SoffitBottomMm, "管径和用途待核。"),
            new("KitchenRiser", "厨房 · 东北立管", "Kitchen", StructureKind.Riser,
                new PlanRect(9160, 9500, 9270, 9610), 0, HeightMm, "扫描可见竖管轮廓，位置、管径推定，不认定为烟道。")
        };

        public static readonly PreReservedHole[] PreReservedHoles =
        {
            new PreReservedHole(
                id: "HoleNSBeamAC",
                name: "过道主梁空调套管",
                hostId: mainBeamNS.Id,
                centerXMm: mainBeamNS.Bounds.CenterX,
                centerYMm: mainBeamNS.BottomMm + mainBeamNS.HeightMm / 2,
                centerZMm: mainBeamNS.Bounds.CenterZ,
                diameterMm: 100,
                boreAlongX: true,
                purpose: "过道中央空调管路预留套管"),
            new PreReservedHole(
                id: "HoleBalconyBeamFreshAir",
                name: "阳台连梁新风套管",
                hostId: couplingBeamBalcony.Id,
                centerXMm: couplingBeamBalcony.Bounds.CenterX,
                centerYMm: couplingBeamBalcony.BottomMm + couplingBeamBalcony.HeightMm / 2,
                centerZMm: couplingBeamBalcony.Bounds.CenterZ,
                diameterMm: 100,
                boreAlongX: false,
                purpose: "阳台新风主机引入预留套管")
        };

        private static readonly Dictionary<string, WallStructureDefinition> wallsById = IndexWalls();
        private static readonly Dictionary<string, BeamSegment> beamsById = IndexBeams();
        private static readonly Dictionary<string, ShaftDefinition> shaftsById = IndexShafts();
        private static readonly Dictionary<string, PreReservedHole> holesById = IndexHoles();

        private static WallStructureDefinition[] BuildWallStructures()
        {
            var result = new WallStructureDefinition[Walls.Length];
            for (int i = 0; i < Walls.Length; i++)
            {
                WallSegment wall = Walls[i];
                if (!wallCatalog.TryGetValue(wall.Id, out WallCatalogEntry entry))
                    throw new InvalidOperationException($"Missing structure classification for wall '{wall.Id}'.");

                int thicknessMm = Math.Min(wall.Bounds.WidthMm, wall.Bounds.DepthMm);
                result[i] = new WallStructureDefinition(
                    wall.Id,
                    entry.DisplayName,
                    entry.Kind,
                    thicknessMm,
                    GetPermissionsForKind(entry.Kind),
                    entry.Note);
            }

            if (result.Length != wallCatalog.Count)
                throw new InvalidOperationException("Wall structure catalog contains entries not present in ApartmentLayout.Walls.");

            return result;
        }

        private static WallPermissions GetPermissionsForKind(StructureKind kind)
        {
            switch (kind)
            {
                case StructureKind.ExteriorLoadBearing:
                    return exteriorLoadBearingPermissions;
                case StructureKind.ShearWall:
                    return shearWallPermissions;
                case StructureKind.PartitionWall:
                    return partitionWallPermissions;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, "StructureKind is not a wall classification.");
            }
        }

        private static Dictionary<string, WallStructureDefinition> IndexWalls()
        {
            var map = new Dictionary<string, WallStructureDefinition>(WallStructures.Length, StringComparer.Ordinal);
            foreach (WallStructureDefinition wall in WallStructures)
                map.Add(wall.WallId, wall);
            return map;
        }

        private static Dictionary<string, BeamSegment> IndexBeams()
        {
            var map = new Dictionary<string, BeamSegment>(Beams.Length, StringComparer.Ordinal);
            foreach (BeamSegment beam in Beams)
                map.Add(beam.Id, beam);
            return map;
        }

        private static Dictionary<string, ShaftDefinition> IndexShafts()
        {
            var map = new Dictionary<string, ShaftDefinition>(Shafts.Length, StringComparer.Ordinal);
            foreach (ShaftDefinition shaft in Shafts)
                map.Add(shaft.Id, shaft);
            return map;
        }

        private static Dictionary<string, PreReservedHole> IndexHoles()
        {
            var map = new Dictionary<string, PreReservedHole>(PreReservedHoles.Length, StringComparer.Ordinal);
            foreach (PreReservedHole hole in PreReservedHoles)
                map.Add(hole.Id, hole);
            return map;
        }

        public static bool TryGetWall(string wallId, out WallStructureDefinition definition)
        {
            if (string.IsNullOrEmpty(wallId))
            {
                definition = default;
                return false;
            }

            return wallsById.TryGetValue(wallId, out definition);
        }

        public static WallStructureDefinition GetWall(string wallId)
        {
            if (!TryGetWall(wallId, out WallStructureDefinition definition))
                throw new KeyNotFoundException($"Unknown wall structure id: '{wallId}'.");
            return definition;
        }

        public static bool TryGetBeam(string beamId, out BeamSegment beam)
        {
            if (string.IsNullOrEmpty(beamId))
            {
                beam = default;
                return false;
            }

            return beamsById.TryGetValue(beamId, out beam);
        }

        public static bool TryGetShaft(string shaftId, out ShaftDefinition shaft)
        {
            if (string.IsNullOrEmpty(shaftId))
            {
                shaft = default;
                return false;
            }

            return shaftsById.TryGetValue(shaftId, out shaft);
        }

        public static bool TryGetHole(string holeId, out PreReservedHole hole)
        {
            if (string.IsNullOrEmpty(holeId))
            {
                hole = default;
                return false;
            }

            return holesById.TryGetValue(holeId, out hole);
        }

        public static PreReservedHole[] GetHolesForHost(string hostId)
        {
            if (string.IsNullOrEmpty(hostId))
                return Array.Empty<PreReservedHole>();

            var matches = new List<PreReservedHole>();
            foreach (PreReservedHole hole in PreReservedHoles)
            {
                if (string.Equals(hole.HostId, hostId, StringComparison.Ordinal))
                    matches.Add(hole);
            }

            return matches.ToArray();
        }

        public static string GetKindLabel(StructureKind kind)
        {
            switch (kind)
            {
                case StructureKind.ExteriorLoadBearing:
                    return "外围承重/剪力墙";
                case StructureKind.ShearWall:
                    return "室内剪力墙";
                case StructureKind.PartitionWall:
                    return "可拆改隔墙";
                case StructureKind.MainBeam:
                    return "主梁";
                case StructureKind.SecondaryBeam:
                    return "次梁";
                case StructureKind.CouplingBeam:
                    return "连梁";
                case StructureKind.PipeShaft:
                    return "立管低台";
                case StructureKind.Riser:
                    return "明立管";
                case StructureKind.Flue:
                    return "公共烟道";
                default:
                    return kind.ToString();
            }
        }
    }
}
