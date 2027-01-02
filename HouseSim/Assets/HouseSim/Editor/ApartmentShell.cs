using HouseSim.Simulation;
using UnityEngine;
using static HouseSim.EditorTools.ApartmentKit;

namespace HouseSim.EditorTools
{
    public static class ApartmentShell
    {
        private const int SlabThicknessMm = 120;
        private const int CoplanarOffsetMm = 2;

        public static void Build(Transform root)
        {
            if (root.Find(nameof(ApartmentShell)) != null)
                return;

            var shell = Group(root, nameof(ApartmentShell));
            var slabs = Group(shell, "Slabs");
            int slabIndex = 0;
            foreach (var slab in ApartmentLayout.Slabs)
            {
                Fill(slabs, $"Slab_{slabIndex}", "Concrete", slab,
                    -ApartmentLayout.OriginalFloorMm - SlabThicknessMm, SlabThicknessMm);
                Fill(slabs, $"Ceiling_{slabIndex}", "Ceiling", slab, ApartmentLayout.HeightMm, SlabThicknessMm);
                slabIndex++;
            }
            foreach (var room in ApartmentLayout.Rooms)
                for (int i = 0; i < room.Parts.Length; i++)
                    BuildFloor(slabs, $"{room.Id}_{i}", room.Parts[i], room.Floor);
            foreach (var opening in ApartmentLayout.Openings)
                if (opening.Kind is OpeningKind.Door or OpeningKind.BalconyDoor or OpeningKind.Entrance)
                    BuildFloor(slabs, opening.Id, opening.Bounds, ApartmentLayout.FloorFor(opening.RoomId));

            var walls = Group(shell, "Walls");
            foreach (var wall in ApartmentLayout.Walls)
                Fill(walls, wall.Id, "Concrete", wall.Bounds, 0, ApartmentLayout.HeightMm);

            var openings = Group(shell, "Openings");
            foreach (var opening in ApartmentLayout.Openings)
                BuildOpening(Group(openings, opening.Id), opening);

            var bays = Group(shell, "WindowBays");
            foreach (var bay in ApartmentLayout.Bays)
            {
                var frame = Group(bays, bay.WindowId);
                Fill(frame, "Base", "Concrete", bay.Bounds, 0, bay.SillMm - 20);
                Fill(frame, "Sill", "Screed", bay.Bounds, bay.SillMm - 20, 20);
                Fill(frame, "Head", "Reveal", bay.Bounds, bay.HeadMm, ApartmentLayout.HeightMm - bay.HeadMm);
            }
            var soffits = Group(shell, "Soffits");
            foreach (var drop in ApartmentStructure.Soffits)
                Fill(soffits, drop.Id, "Reveal", drop.Bounds, ApartmentStructure.SoffitBottomMm,
                    ApartmentLayout.HeightMm - ApartmentStructure.SoffitBottomMm);
            BuildBeams(Group(shell, "Beams"));
            BuildShafts(Group(shell, "Shafts"));
        }

        private static void BuildFloor(Transform slabs, string id, PlanRect bounds, FloorLayers layers)
        {
            if (layers.InsulationMm > 0)
                Fill(slabs, $"Insulation_{id}", "Insulation", bounds, -layers.ThicknessMm, layers.InsulationMm);
            Fill(slabs, $"Floor_{id}", "Screed", bounds, -layers.ScreedMm, layers.ScreedMm);
        }

        public static void BuildSample(Transform sample)
        {
            foreach (var opening in ApartmentLayout.Openings)
                if (opening.Id == "BathroomBDoor")
                    BathroomDoor(sample, opening);
            BuildPreReservedHoles(Group(sample, "PreReservedHoles"));
        }

        private static void BuildBeams(Transform beams)
        {
            var definitions = ApartmentStructure.Beams;
            var placedBounds = new PlanRect[definitions.Length];
            var placedBottomsMm = new int[definitions.Length];
            for (int index = 0; index < definitions.Length; index++)
            {
                var beam = definitions[index];
                var adjustedBounds = ExpandCoplanarWallFaces(beam.Bounds);
                int bottomMm = beam.BottomMm;
                bool shifted;
                do
                {
                    shifted = false;
                    for (int prior = 0; prior < index; prior++)
                    {
                        if (placedBottomsMm[prior] == bottomMm && Overlaps(adjustedBounds, placedBounds[prior]))
                        {
                            bottomMm += CoplanarOffsetMm;
                            shifted = true;
                            break;
                        }
                    }
                } while (shifted && bottomMm < beam.TopMm);

                placedBounds[index] = adjustedBounds;
                placedBottomsMm[index] = bottomMm;
                Fill(beams, beam.Id, "Reveal", adjustedBounds, bottomMm, beam.TopMm - bottomMm);
            }
        }

        private static PlanRect ExpandCoplanarWallFaces(PlanRect bounds)
        {
            bool expandWest = false;
            bool expandEast = false;
            bool expandSouth = false;
            bool expandNorth = false;
            foreach (var wall in ApartmentLayout.Walls)
            {
                if (!Overlaps(bounds, wall.Bounds))
                    continue;
                if (wall.Bounds.West == bounds.West)
                    expandWest = true;
                if (wall.Bounds.East == bounds.East)
                    expandEast = true;
                if (wall.Bounds.South == bounds.South)
                    expandSouth = true;
                if (wall.Bounds.North == bounds.North)
                    expandNorth = true;
            }

            return new PlanRect(
                bounds.West - (expandWest ? CoplanarOffsetMm : 0),
                bounds.South - (expandSouth ? CoplanarOffsetMm : 0),
                bounds.East + (expandEast ? CoplanarOffsetMm : 0),
                bounds.North + (expandNorth ? CoplanarOffsetMm : 0));
        }

        private static bool Overlaps(PlanRect a, PlanRect b)
        {
            return a.West < b.East && a.East > b.West && a.South < b.North && a.North > b.South;
        }

        private static void BuildShafts(Transform shafts)
        {
            foreach (var shaft in ApartmentStructure.Shafts)
            {
                int heightMm = shaft.TopMm - shaft.BottomMm;
                if (shaft.Kind != StructureKind.Riser)
                {
                    Fill(shafts, shaft.Id, "Concrete", shaft.Bounds, shaft.BottomMm, heightMm);
                    continue;
                }
                var pipe = Group(shafts, shaft.Id);
                var bounds = shaft.Bounds;
                pipe.localPosition = new Vector3(bounds.CenterX, (shaft.BottomMm + shaft.TopMm) * .5f, bounds.CenterZ) / 1000f;
                SleeveCylinder(pipe, "Pipe", "Pipe", bounds.WidthMm, heightMm);
                var collider = pipe.gameObject.AddComponent<BoxCollider>();
                collider.size = new Vector3(bounds.WidthMm, heightMm, bounds.DepthMm) / 1000f;
            }
        }

        private static void BuildPreReservedHoles(Transform holes)
        {
            foreach (var hole in ApartmentStructure.PreReservedHoles)
            {
                int lengthMm = ApartmentStructure.TryGetBeam(hole.HostId, out var beam)
                    ? beam.WidthMm + 16
                    : ApartmentStructure.TryGetShaft(hole.HostId, out _)
                        ? 32
                        : 40;
                var anchor = Group(holes, hole.Id);
                anchor.localPosition = new Vector3(hole.CenterXMm, hole.CenterYMm, hole.CenterZMm) / 1000f;
                anchor.localRotation = hole.BoreAlongX ? Quaternion.Euler(0, 0, 90) : Quaternion.Euler(90, 0, 0);
                SleeveCylinder(anchor, "OuterSleeve", "Steel", hole.DiameterMm + 16, lengthMm);
                SleeveCylinder(anchor, "Rim", "Cap", hole.DiameterMm + 8, lengthMm + 2);
                SleeveCylinder(anchor, "Bore", "Graphite", Mathf.Max(4, hole.DiameterMm - 6), lengthMm + 4);
            }
        }

        private static void SleeveCylinder(Transform parent, string name, string finish, int diameterMm, int lengthMm)
        {
            var cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cylinder.name = name;
            cylinder.transform.SetParent(parent, false);
            cylinder.transform.localScale = new Vector3(diameterMm / 1000f, lengthMm / 2000f, diameterMm / 1000f);
            Object.DestroyImmediate(cylinder.GetComponent<Collider>());
            var renderer = cylinder.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = Finish(finish);
            SetStatic(renderer);
        }

        private static void Fill(Transform parent, string name, string finish, PlanRect bounds, int bottomMm, int heightMm)
        {
            Box(parent, name, finish, bounds.West, bottomMm, bounds.South, bounds.WidthMm, heightMm, bounds.DepthMm);
        }

        private static void BuildOpening(Transform parent, OpeningDefinition opening)
        {
            // 厨房与阳台门洞上沿就是梁底，不叠加共面的过梁。
            if (opening.Kind != OpeningKind.Railing && opening.TopMm < ApartmentLayout.HeightMm &&
                opening.Id != "KitchenDoor" && opening.Id != "BalconyDoor")
                Fill(parent, "Lintel", "Concrete", opening.Bounds, opening.TopMm, ApartmentLayout.HeightMm - opening.TopMm);

            switch (opening.Kind)
            {
                case OpeningKind.Window:
                case OpeningKind.Frosted:
                    if (opening.BottomMm > 0)
                        Fill(parent, "Parapet", "Concrete", opening.Bounds, 0, opening.BottomMm);
                    Window(ExteriorFrame(parent, "Window", opening), opening);
                    break;
                case OpeningKind.Railing:
                    if (opening.BottomMm > 0)
                        Fill(parent, "Curb", "Concrete", opening.Bounds, 0, opening.BottomMm);
                    Railing(ExteriorFrame(parent, "Railing", opening), opening);
                    break;
                case OpeningKind.Entrance:
                    Entrance(ExteriorFrame(parent, "Entrance", opening), opening);
                    break;
                case OpeningKind.BalconyDoor:
                    var passage = ExteriorFrame(parent, "BalconyPassage", opening);
                    Box(passage, "HeadTrack", "Frame", 0, opening.HeightMm - 24, -38, opening.WidthMm, 24, 76, false);
                    Box(passage, "FloorTrack", "Steel", 0, 0, -38, opening.WidthMm, 5, 76, false);
                    break;
            }
        }

        private static Transform ExteriorFrame(Transform parent, string name, OpeningDefinition opening)
        {
            var frame = Group(parent, name);
            var bounds = opening.Bounds;
            if (!opening.AlongX)
            {
                frame.localPosition = new Vector3(bounds.CenterX, opening.BottomMm, bounds.South) / 1000f;
                frame.localRotation = Quaternion.Euler(0, -90, 0);
            }
            else if (opening.Kind == OpeningKind.Railing || opening.Kind == OpeningKind.BalconyDoor ||
                opening.Id == "BedroomBWindow" || opening.Id == "BedroomCWindow")
            {
                frame.localPosition = new Vector3(bounds.East, opening.BottomMm, bounds.CenterZ) / 1000f;
                frame.localRotation = Quaternion.Euler(0, 180, 0);
            }
            else
                frame.localPosition = new Vector3(bounds.West, opening.BottomMm, bounds.CenterZ) / 1000f;
            return frame;
        }

        private static void Barrier(Transform parent, string name, int widthMm, int heightMm, int depthMm)
        {
            var collider = Group(parent, name).gameObject.AddComponent<BoxCollider>();
            collider.size = new Vector3(widthMm, heightMm, depthMm) / 1000f;
            collider.center = new Vector3(widthMm, heightMm, 0) / 2000f;
        }

        private static void Window(Transform window, OpeningDefinition opening)
        {
            const int sillMm = 24;
            const int rimMm = 44;
            const int sashMm = 40;
            int widthMm = opening.WidthMm;
            int depthMm = opening.AlongX ? opening.Bounds.DepthMm : opening.Bounds.WidthMm;
            string glass = opening.Kind == OpeningKind.Frosted ? "Frosted" : "Glass";
            Barrier(window, "GlassBarrier", widthMm, opening.HeightMm, 24);
            Box(window, "StoneSill", "Sill", 0, 0, -depthMm / 2 - 30, widthMm, sillMm, depthMm + 42, false);
            Box(window, "SillApron", "Reveal", 0, -12, -depthMm / 2 - 22, widthMm, 12, 18, false);
            Border(window, "Frame", "Frame", 0, sillMm, -34, widthMm, opening.HeightMm - sillMm, rimMm, 68);

            int leftMm = rimMm;
            int bottomMm = sillMm + rimMm;
            int clearWidthMm = widthMm - 2 * rimMm;
            int clearHeightMm = opening.HeightMm - sillMm - 2 * rimMm;
            if (opening.Kind == OpeningKind.Window && clearWidthMm > 900)
            {
                const int mullionMm = 56;
                int ventMm = Mathf.Min(640, (clearWidthMm - mullionMm) / 2);
                int fixedMm = clearWidthMm - mullionMm - ventMm;
                Pane(window, "Fixed", glass, leftMm, bottomMm, fixedMm, clearHeightMm);
                Box(window, "Mullion", "Frame", leftMm + fixedMm, bottomMm, -34, mullionMm, clearHeightMm, 68, false);
                leftMm += fixedMm + mullionMm;
                clearWidthMm = ventMm;
            }

            Border(window, "Sash", "Frame", leftMm, bottomMm, -52, clearWidthMm, clearHeightMm, sashMm, 72);
            Pane(window, "Casement", glass, leftMm + sashMm, bottomMm + sashMm,
                clearWidthMm - 2 * sashMm, clearHeightMm - 2 * sashMm);
            int handleMm = Mathf.Clamp(1350 - opening.BottomMm, bottomMm + 180, bottomMm + clearHeightMm - 120);
            Box(window, "HandlePlate", "Graphite", leftMm + 7, handleMm - 34, -60, 26, 68, 8, false);
            Box(window, "HandleStem", "Steel", leftMm + 12, handleMm - 8, -94, 16, 16, 34, false);
            Box(window, "HandleGrip", "Steel", leftMm + 10, handleMm - 112, -112, 20, 124, 18, false);
            Box(window, "LowerHinge", "Steel", widthMm - rimMm - 14, bottomMm + 90, -64, 14, 80, 12, false);
            Box(window, "UpperHinge", "Steel", widthMm - rimMm - 14, bottomMm + clearHeightMm - 170, -64, 14, 80, 12, false);
        }

        private static void Pane(Transform parent, string name, string finish, int leftMm, int bottomMm, int widthMm, int heightMm)
        {
            const int sealMm = 9;
            Border(parent, name + "Seal", "Gasket", leftMm, bottomMm, -14, widthMm, heightMm, sealMm, 28);
            Box(parent, name + "Glass", finish, leftMm + sealMm, bottomMm + sealMm, -8,
                widthMm - 2 * sealMm, heightMm - 2 * sealMm, 16, false);
        }

        private static void Border(Transform parent, string name, string finish, int leftMm, int bottomMm, int frontMm,
            int widthMm, int heightMm, int trimMm, int depthMm)
        {
            Box(parent, name + "Bottom", finish, leftMm, bottomMm, frontMm, widthMm, trimMm, depthMm, false);
            Box(parent, name + "Top", finish, leftMm, bottomMm + heightMm - trimMm, frontMm, widthMm, trimMm, depthMm, false);
            Box(parent, name + "Left", finish, leftMm, bottomMm + trimMm, frontMm,
                trimMm, heightMm - 2 * trimMm, depthMm, false);
            Box(parent, name + "Right", finish, leftMm + widthMm - trimMm, bottomMm + trimMm, frontMm,
                trimMm, heightMm - 2 * trimMm, depthMm, false);
        }

        private static void Entrance(Transform entry, OpeningDefinition opening)
        {
            int widthMm = opening.WidthMm;
            int heightMm = opening.HeightMm;
            Box(entry, "ClosedDoor", "Door", 0, 0, -30, widthMm, heightMm, 60);
            Box(entry, "LeftJamb", "Graphite", 0, 0, -56, 48, heightMm, 26, false);
            Box(entry, "RightJamb", "Graphite", widthMm - 48, 0, -56, 48, heightMm, 26, false);
            Box(entry, "Head", "Graphite", 48, heightMm - 48, -56, widthMm - 96, 48, 26, false);
            Box(entry, "Threshold", "Steel", 48, 0, -72, widthMm - 96, 12, 42, false);
            Box(entry, "InnerPanel", "Oak", 56, 20, -38, widthMm - 112, heightMm - 76, 8, false);
            Box(entry, "Viewer", "Steel", widthMm / 2 - 11, 1490, -44, 22, 22, 6, false);
            Box(entry, "LockPlate", "Graphite", 100, 870, -53, 56, 260, 15, false);
            Box(entry, "LeverStem", "Steel", 116, 988, -98, 24, 24, 45, false);
            Box(entry, "Lever", "Steel", 116, 988, -118, 138, 24, 20, false);
        }

        private static void BathroomDoor(Transform parent, OpeningDefinition opening)
        {
            const int wallGapMm = 4;
            const int thicknessMm = 34;
            const int faceMm = wallGapMm + thicknessMm;
            var hinge = Group(parent, "BathroomBHinge");
            hinge.localPosition = new Vector3(opening.Bounds.West, opening.BottomMm, opening.Bounds.South) / 1000f;
            hinge.localRotation = Quaternion.Euler(0, -90, 0);
            int widthMm = opening.WidthMm;
            Box(hinge, "OpenDoor", "Door", wallGapMm, 0, 0, thicknessMm, opening.HeightMm, widthMm);
            Box(hinge, "LowerHinge", "Steel", 0, 150, -14, faceMm + 6, 100, 14, false);
            Box(hinge, "UpperHinge", "Steel", 0, opening.HeightMm - 250, -14, faceMm + 6, 100, 14, false);
            Box(hinge, "LockPlate", "Graphite", faceMm, 890, widthMm - 96, 7, 120, 48, false);
            Box(hinge, "LeverStem", "Steel", faceMm + 7, 940, widthMm - 82, 40, 20, 20, false);
            Box(hinge, "Lever", "Steel", faceMm + 47, 940, widthMm - 196, 18, 20, 134, false);
        }

        private static void Railing(Transform rail, OpeningDefinition opening)
        {
            const int postMm = 44;
            int widthMm = opening.WidthMm;
            int postHeightMm = opening.HeightMm - 48;
            Barrier(rail, "BalconyBoundary", widthMm, ApartmentLayout.HeightMm - opening.BottomMm, 72);
            Box(rail, "Handrail", "Rail", 0, postHeightMm, -36, widthMm, 48, 72, false);
            int bays = (widthMm + 1199) / 1200;
            for (int bay = 0; bay <= bays; bay++)
            {
                int postStartMm = (widthMm - postMm) * bay / bays;
                Box(rail, $"Post_{bay}", "Rail", postStartMm, 0, -22, postMm, postHeightMm, 44, false);
                if (bay == bays)
                    break;

                int startMm = postStartMm + postMm;
                int spanMm = (widthMm - postMm) * (bay + 1) / bays - startMm;
                Box(rail, $"BaseRail_{bay}", "Rail", startMm, 86, -16, spanMm, 32, 32, false);
                int intervals = (spanMm + 119) / 120;
                for (int bar = 1; bar < intervals; bar++)
                {
                    int centerMm = startMm + spanMm * bar / intervals;
                    Box(rail, $"Picket_{bay}_{bar}", "Rail", centerMm - 9, 118, -12, 18, postHeightMm - 118, 24, false);
                }
            }
        }
    }
}
