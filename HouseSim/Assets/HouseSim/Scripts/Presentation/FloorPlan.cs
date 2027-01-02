using UnityEngine;
using HouseSim.Simulation;
using static HouseSim.Simulation.ApartmentLayout;
using static HouseSim.Simulation.TileGridDefinition;

namespace HouseSim.Presentation
{
    public sealed class FloorPlan : MonoBehaviour
    {
        private static readonly Color paper = new Color32(245, 247, 247, 255);
        private static readonly Color ink = new Color32(31, 49, 59, 255);
        private static readonly Color muted = new Color32(80, 102, 115, 255);
        private static readonly Color guide = new Color32(153, 173, 183, 255);
        private static readonly Color rule = new Color32(219, 227, 230, 255);
        private static readonly Color accent = new Color32(0, 107, 101, 255);
        private static readonly Color tint = new Color32(206, 239, 232, 255);
        private static readonly Color glass = new Color32(62, 125, 153, 255);
        private static readonly Color marker = new Color32(213, 82, 30, 255);
        private static readonly Color structureRoomFill = new Color32(250, 251, 251, 255);
        private static readonly Color shearWallColor = new Color32(126, 45, 42, 255);
        private static readonly Color partitionWallColor = new Color32(194, 203, 208, 255);
        private static readonly Color shaftFill = new Color32(236, 146, 62, 255);
        private static readonly Color shaftStroke = new Color32(168, 86, 22, 255);
        private static readonly Color beamFill = new Color32(43, 118, 178, 52);
        private static readonly Color beamActiveFill = new Color32(43, 118, 178, 88);
        private static readonly Color beamStroke = new Color32(34, 98, 152, 220);
        private static readonly Color beamCompliantFill = new Color32(28, 158, 125, 120);
        private static readonly Color holeRingColor = new Color32(14, 126, 148, 255);
        private static readonly PlanRect extents = Extents();
        private static Font chineseFont;
        private readonly GUIContent content = new GUIContent();
        private GUIStyle style, wrapStyle;
        private float unit, fitScale, zoom = 1;
        private Rect sheet, panel, home, layerButton, sampleButton;
        [SerializeField] private GameObject sample;
        private SiteRuntime site;
        private bool sampleBlocked;
        private Vector2 focus, dragStart, dragFocus;
        private int dragButton = -1;
        private bool dragging;
        private string previousId, hoverId;

        public static Font ChineseFont
        {
            get
            {
                if (!chineseFont)
                {
                    chineseFont = Font.CreateDynamicFontFromOSFont(new[]
                    {
                        "Microsoft YaHei", "Microsoft YaHei UI", "PingFang SC", "Hiragino Sans GB", "SimHei", "Arial Unicode MS"
                    }, 18);
                }
                return chineseFont;
            }
        }

        public bool IsOpen { get; private set; }
        public bool ShowStructureLayer { get; private set; }
        public bool ShowingSample => sample && sample.activeSelf;
        public string SelectedId { get; private set; }
        public string SelectedRoomId => Room(SelectedId)?.Id;
        public string SelectedWallId => ApartmentStructure.TryGetWall(SelectedId, out _) ? SelectedId : null;
        public string SelectedBeamId => ApartmentStructure.TryGetBeam(SelectedId, out _) ? SelectedId : null;
        public string SelectedShaftId => ApartmentStructure.TryGetShaft(SelectedId, out _) ? SelectedId : null;
        public string SelectedHoleId => ApartmentStructure.TryGetHole(SelectedId, out _) ? SelectedId : null;
        public bool DoorSelected => Opening(SelectedId)?.Kind is OpeningKind.Door or OpeningKind.Entrance or OpeningKind.BalconyDoor;

        private float Scale => fitScale * zoom;
        private bool InspectingBath => SelectedId == "BathroomB" || SelectedId == Vanity.Id ||
            Opening(SelectedId)?.RoomId == "BathroomB";
        private bool InspectingStructure => SelectedWallId != null || SelectedBeamId != null ||
            SelectedShaftId != null || SelectedHoleId != null;

        private static RoomDefinition Room(string id)
        {
            foreach (var room in Rooms)
                if (room.Id == id)
                    return room;
            return null;
        }

        private static OpeningDefinition? Opening(string id)
        {
            foreach (var opening in Openings)
                if (opening.Id == id)
                    return opening;
            return null;
        }

        private static WallSegment? Wall(string id)
        {
            foreach (var wall in Walls)
                if (wall.Id == id)
                    return wall;
            return null;
        }

        private static PlanRect Extents()
        {
            PlanRect bounds = Rooms[0].Bounds;
            void Include(PlanRect part)
            {
                bounds = new PlanRect(Mathf.Min(bounds.West, part.West), Mathf.Min(bounds.South, part.South),
                    Mathf.Max(bounds.East, part.East), Mathf.Max(bounds.North, part.North));
            }
            foreach (var room in Rooms)
                Include(room.Bounds);
            foreach (var wall in Walls)
                Include(wall.Bounds);
            foreach (var opening in Openings)
                Include(opening.Bounds);
            return bounds;
        }

        private void Awake() => site = GetComponent<SiteRuntime>();

        public void SetOpen(bool open)
        {
            IsOpen = open;
            sampleBlocked = false;
            ShowStructureLayer = false;
            ResetView();
        }

        public void BindSample(GameObject preview) => sample = preview;

        private bool BlocksPreview(BoxCollider box)
        {
            // 未激活时 Collider.bounds 为空，按样板盒在世界坐标中的最近点判断。
            var player = GetComponent<CharacterController>();
            var center = player.bounds.center;
            var local = box.transform.InverseTransformPoint(center);
            var closest = new Bounds(box.center, box.size).ClosestPoint(local);
            var delta = box.transform.TransformPoint(closest) - center;
            return Mathf.Abs(delta.y) <= player.height * .5f &&
                new Vector2(delta.x, delta.z).magnitude < player.radius + player.skinWidth;
        }

        private void ToggleSample()
        {
            bool enable = !ShowingSample;
            sampleBlocked = enable && (System.Array.Exists(sample.GetComponentsInChildren<BoxCollider>(true), BlocksPreview) ||
                site.WouldBlockPreview(BlocksPreview));
            if (sampleBlocked)
                return;
            sample.SetActive(enable);
            site.RefreshTiles();
            if (!enable && (SelectedId == Vanity.Id || SelectedHoleId != null))
                SelectedId = null;
            dragButton = -1;
        }

        public void SetStructureLayer(bool enabled)
        {
            ShowStructureLayer = enabled;
            dragButton = -1;
            if (!enabled && InspectingStructure)
                SelectedId = null;
        }

        private void ResetView()
        {
            SelectedId = null;
            focus = new Vector2(extents.CenterX, extents.CenterZ);
            zoom = 1;
            dragButton = -1;
        }

        private void Layout()
        {
            float width = Screen.width;
            float height = Screen.height;
            unit = Mathf.Clamp(Mathf.Min(width / 1120, height / 700), .8f, 2.5f);
            float header = 60 * unit;
            bool stacked = width < 1.16f * height;
            float side = stacked ? 0 : Mathf.Min(308 * unit, width * .43f);
            float bottom = stacked ? 280 * unit : 0;
            sheet = new Rect(0, header, width - side, height - header - bottom - 40 * unit);
            panel = stacked ? new Rect(0, height - bottom, width, bottom) : new Rect(sheet.xMax, header, side, height - header);
            home = new Rect(width - 236 * unit, 12 * unit, 116 * unit, 36 * unit);
            layerButton = new Rect(home.x - 126 * unit, 12 * unit, 116 * unit, 36 * unit);
            sampleButton = new Rect(layerButton.x - 140 * unit, 12 * unit, 130 * unit, 36 * unit);
            fitScale = Mathf.Max(.0001f, Mathf.Min((sheet.width - 106 * unit) / extents.WidthMm,
                (sheet.height - 82 * unit) / extents.DepthMm));
        }

        private Vector2 Project(float eastMm, float northMm) =>
            sheet.size * .5f + new Vector2(eastMm - focus.x, focus.y - northMm) * Scale;

        public Vector2 PlanToGui(float eastMm, float northMm)
        {
            Layout();
            return sheet.position + Project(eastMm, northMm);
        }

        private Rect Project(PlanRect bounds) => new Rect(Project(bounds.West, bounds.North),
            new Vector2(bounds.WidthMm, bounds.DepthMm) * Scale);

        private void MoveFocus(Vector2 center)
        {
            focus.x = Mathf.Clamp(center.x, extents.West, extents.East);
            focus.y = Mathf.Clamp(center.y, extents.South, extents.North);
        }

        private bool TryGetSelectedBounds(out PlanRect bounds)
        {
            if (InspectingBath)
            {
                bounds = Room("BathroomB").Bounds;
                return true;
            }
            if (ApartmentStructure.TryGetHole(SelectedId, out PreReservedHole hole))
            {
                bounds = new PlanRect(hole.CenterXMm - 600, hole.CenterZMm - 600,
                    hole.CenterXMm + 600, hole.CenterZMm + 600);
                return true;
            }
            if (ApartmentStructure.TryGetShaft(SelectedId, out ShaftDefinition shaft))
            {
                bounds = shaft.Bounds;
                return true;
            }
            if (ApartmentStructure.TryGetBeam(SelectedId, out BeamSegment beam))
            {
                bounds = beam.Bounds;
                return true;
            }
            if (Wall(SelectedId) is WallSegment wall)
            {
                bounds = wall.Bounds;
                return true;
            }
            if (Room(SelectedId) is RoomDefinition room)
            {
                bounds = room.Bounds;
                return true;
            }
            if (Opening(SelectedId) is OpeningDefinition opening)
            {
                bounds = opening.Bounds;
                return true;
            }
            bounds = extents;
            return false;
        }

        private void ZoomToSelection()
        {
            if (!TryGetSelectedBounds(out PlanRect bounds))
                return;
            focus = new Vector2(bounds.CenterX, bounds.CenterZ);
            float targetWidth = Mathf.Max(900, bounds.WidthMm);
            float targetDepth = Mathf.Max(900, bounds.DepthMm);
            zoom = Mathf.Clamp(.76f * Mathf.Min(sheet.width / targetWidth, sheet.height / targetDepth) / fitScale, 1, 12);
        }

        public bool HandleSelection(Event input)
        {
            if (!IsOpen || input == null)
                return false;
            Layout();
            if (input.type == EventType.KeyDown)
            {
                if (input.keyCode == KeyCode.Home)
                    ResetView();
                else if (input.keyCode == KeyCode.S)
                    SetStructureLayer(!ShowStructureLayer);
                else if (input.keyCode == KeyCode.B && sample)
                    ToggleSample();
                else if (input.keyCode == KeyCode.Return || input.keyCode == KeyCode.KeypadEnter)
                    SelectedId = "BathroomBDoor";
                else
                    return false;
                return true;
            }

            Vector2 mouse = input.mousePosition;
            if (input.type == EventType.ScrollWheel && sheet.Contains(mouse))
            {
                float previousScale = Scale;
                zoom = Mathf.Clamp(zoom * Mathf.Pow(1.12f, -input.delta.y), 1, 12);
                Vector2 offset = mouse - sheet.center;
                MoveFocus(zoom == 1 ? new Vector2(extents.CenterX, extents.CenterZ) :
                    focus + new Vector2(offset.x, -offset.y) * (1 / previousScale - 1 / Scale));
                dragButton = -1;
                return true;
            }
            if (input.type == EventType.Ignore || (input.type == EventType.MouseUp && input.button == dragButton))
            {
                bool captured = dragButton >= 0;
                dragButton = -1;
                return captured && input.type == EventType.MouseUp;
            }
            if (input.type == EventType.MouseDrag && input.button == dragButton)
            {
                Vector2 offset = mouse - dragStart;
                if (dragging || offset.magnitude >= 4 * unit)
                {
                    dragging = true;
                    SelectedId = previousId;
                    MoveFocus(dragFocus + new Vector2(-offset.x, offset.y) / Scale);
                }
                return true;
            }
            if (input.type != EventType.MouseDown || input.button > 2)
                return false;
            dragButton = -1;
            if (input.button == 0 && sample && sampleButton.Contains(mouse))
            {
                ToggleSample();
                return true;
            }
            if (input.button == 0 && layerButton.Contains(mouse))
            {
                SetStructureLayer(!ShowStructureLayer);
                return true;
            }
            if (input.button == 0 && home.Contains(mouse))
            {
                ResetView();
                return true;
            }
            if (panel.Contains(mouse))
                return input.button == 0 && SelectDetail(mouse);
            if (!sheet.Contains(mouse))
                return false;

            dragButton = input.button;
            dragging = false;
            dragStart = mouse;
            dragFocus = focus;
            previousId = SelectedId;
            if (input.button != 0)
                return true;
            string hit = HitTest(mouse - sheet.position);
            if (hit == null)
                return false;
            SelectedId = hit;
            return true;
        }

        private static bool Hinged(OpeningDefinition opening) =>
            opening.Kind == OpeningKind.Entrance || (opening.Kind == OpeningKind.Door && opening.Id != "KitchenDoor");

        private static Vector2 SwingCorner(OpeningDefinition opening) => opening.Id switch
        {
            "BathroomBDoor" => new Vector2(-1, -1),
            "BathroomADoor" => new Vector2(1, -1),
            "BedroomADoor" => new Vector2(-1, -1),
            _ => new Vector2(-1, 1)
        };

        private static Vector2 Hinge(Rect bounds, OpeningDefinition opening, Vector2 corner)
        {
            if (opening.AlongX)
                return new Vector2(corner.x > 0 ? bounds.x : bounds.xMax, bounds.center.y);
            return new Vector2(bounds.center.x, corner.y > 0 ? bounds.y : bounds.yMax);
        }

        private string HitTest(Vector2 point)
        {
            if (ShowStructureLayer)
            {
                PreReservedHole? bestHole = null;
                float bestDistSq = float.MaxValue;
                foreach (var hole in SampleHoles)
                {
                    Vector2 center = Project(hole.CenterXMm, hole.CenterZMm);
                    float radius = Mathf.Max(6.5f * unit, hole.DiameterMm * .5f * Scale);
                    float distSq = (point - center).sqrMagnitude;
                    if (distSq <= radius * radius && distSq < bestDistSq)
                    {
                        bestDistSq = distSq;
                        bestHole = hole;
                    }
                }
                if (bestHole.HasValue)
                    return bestHole.Value.Id;

                float structureMargin = 3 * unit;
                foreach (var shaft in ApartmentStructure.Shafts)
                    if (shaft.Kind == StructureKind.Riser && Project(shaft.Bounds).Contains(point))
                        return shaft.Id;
                foreach (var shaft in ApartmentStructure.Shafts)
                    if (Project(shaft.Bounds).Contains(point))
                        return shaft.Id;

                foreach (var wall in Walls)
                    if (Project(wall.Bounds).Contains(point))
                        return wall.Id;
                foreach (var beam in ApartmentStructure.Beams)
                    if (Project(beam.Bounds).Contains(point))
                        return beam.Id;
                foreach (var shaft in ApartmentStructure.Shafts)
                    if (Expanded(Project(shaft.Bounds), structureMargin).Contains(point))
                        return shaft.Id;
                foreach (var wall in Walls)
                    if (Expanded(Project(wall.Bounds), structureMargin).Contains(point))
                        return wall.Id;
                foreach (var beam in ApartmentStructure.Beams)
                    if (Expanded(Project(beam.Bounds), structureMargin).Contains(point))
                        return beam.Id;
            }

            float margin = 6 * unit;
            if (ShowingSample && Project(Vanity.Bounds).Contains(point))
                return Vanity.Id;
            foreach (var bay in Bays)
                if (Project(bay.Bounds).Contains(point))
                    return bay.WindowId;
            foreach (var opening in Openings)
            {
                Rect bounds = Project(opening.Bounds);
                if (bounds.Contains(point))
                    return opening.Id;
            }
            foreach (var opening in Openings)
            {
                Rect bounds = Project(opening.Bounds);
                if (Expanded(bounds, margin).Contains(point))
                    return opening.Id;
                if (!Hinged(opening))
                    continue;
                Vector2 corner = SwingCorner(opening);
                Vector2 offset = point - Hinge(bounds, opening, corner);
                if (offset.x * corner.x >= -margin && offset.y * corner.y >= -margin &&
                    offset.magnitude <= opening.WidthMm * Scale + margin)
                    return opening.Id;
            }
            Vector2 delta = (point - sheet.size * .5f) / Scale;
            foreach (var room in Rooms)
                if (room.Contains(Mathf.FloorToInt(focus.x + delta.x), Mathf.FloorToInt(focus.y - delta.y)))
                    return room.Id;
            return null;
        }

        private void OnGUI()
        {
            if (!IsOpen || Screen.width <= 0 || Screen.height <= 0)
                return;
            Event input = Event.current;
            if (HandleSelection(input))
                input.Use();
            if (input.type != EventType.Repaint)
                return;

            Vector2 mouse = input.mousePosition;
            hoverId = sheet.Contains(mouse) && dragButton < 0 ? HitTest(mouse - sheet.position) : null;
            Box(new Rect(0, 0, Screen.width, Screen.height), Color.white);
            Box(sheet, paper);
            GUI.BeginGroup(sheet);
            DrawPlan();
            GUI.EndGroup();
            DrawFrame(mouse);
            DrawPanel(mouse);
        }

        private void DrawPlan()
        {
            float spacing = Scale * (Scale > .16f * unit ? 250 : 1000);
            Vector2 origin = Project(0, 0);
            Color grid = new Color32(234, 238, 239, 255);
            for (float left = Mathf.Repeat(origin.x, spacing); left < sheet.width; left += spacing)
                Box(new Rect(left, 0, 1, sheet.height), grid);
            for (float top = Mathf.Repeat(origin.y, spacing); top < sheet.height; top += spacing)
                Box(new Rect(0, top, sheet.width, 1), grid);

            foreach (var room in Rooms)
            {
                Color fill = SelectedId == room.Id ? tint
                    : hoverId == room.Id ? new Color32(225, 244, 240, 255)
                    : ShowStructureLayer ? structureRoomFill
                    : room.Id switch
                    {
                        "Kitchen" or "BathroomA" or "BathroomB" => new Color32(228, 239, 243, 255),
                        "BedroomA" or "BedroomB" or "BedroomC" => new Color32(249, 244, 234, 255),
                        "Balcony" => new Color32(231, 240, 230, 255),
                        _ => Color.white
                    };
                foreach (var part in room.Parts)
                    Box(Expanded(Project(part), .45f), fill);
            }
            foreach (var bay in Bays)
            {
                Rect sill = Project(bay.Bounds);
                Box(sill, SelectedId == bay.WindowId || hoverId == bay.WindowId ? tint : rule);
                Box(sill, guide, 1);
                if (sill.width > 64 * unit)
                    Label(sill.x, sill.center.y, sill.width, $"台 +{bay.SillMm}", muted, 12);
            }
            if (ShowStructureLayer)
                DrawStructureWalls();
            else
                foreach (var wall in Walls)
                    Box(Expanded(Project(wall.Bounds), .35f), ink);
            foreach (var opening in Openings)
                DrawOpening(opening);
            if (ShowingSample)
                DrawBathroom();
            DrawWestWall();

            if (ShowStructureLayer)
                DrawStructureOverlays();

            Vector3 position = transform.position;
            Vector2 player = Project(position.x * 1000, position.z * 1000);
            foreach (var room in Rooms)
                DrawRoomLabel(room, player);
            DrawPlayer(player);
            DrawDimensions();
            if (ShowStructureLayer && sheet.height > 260 * unit)
                DrawStructureLegend();
        }

        private void DrawStructureWalls()
        {
            foreach (var wall in Walls)
            {
                Rect rect = Expanded(Project(wall.Bounds), .35f);
                WallStructureDefinition info = ApartmentStructure.GetWall(wall.Id);
                if (info.Kind == StructureKind.PartitionWall)
                {
                    Box(rect, partitionWallColor);
                    DrawDiagonalHatch(rect, muted, .85f, Mathf.Max(5.5f * unit, 6f));
                    Box(rect, muted, 1f);
                }
                else
                {
                    Color wallColor = info.Kind == StructureKind.ShearWall ? shearWallColor : ink;
                    Box(rect, wallColor);
                }
            }
            foreach (var wall in Walls)
            {
                if (SelectedId == wall.Id || hoverId == wall.Id)
                    Box(Expanded(Project(wall.Bounds), 2 * unit), accent, 2f);
            }
        }

        private PreReservedHole[] SampleHoles => ShowingSample
            ? ApartmentStructure.PreReservedHoles : System.Array.Empty<PreReservedHole>();

        private void DrawStructureOverlays()
        {
            foreach (var drop in ApartmentStructure.Soffits)
            {
                Rect rect = Project(drop.Bounds);
                Box(rect, new Color32(96, 125, 156, 38));
                DashedRect(rect, guide, 1, 4 * unit, 3 * unit);
            }
            foreach (var shaft in ApartmentStructure.Shafts)
            {
                Rect rect = Project(shaft.Bounds);
                bool active = SelectedId == shaft.Id || hoverId == shaft.Id;
                if (shaft.Kind == StructureKind.Riser)
                {
                    float radius = Mathf.Max(3, rect.width * .5f / unit);
                    Dot(rect.center, radius, active ? accent : shaftStroke);
                    Dot(rect.center, radius * .55f, Color.white);
                    continue;
                }
                Box(rect, shaftFill);
                Box(rect, shaftStroke, 1.5f);
                Line(new Vector2(rect.x, rect.y), new Vector2(rect.xMax, rect.yMax), shaftStroke, 1.2f);
                Line(new Vector2(rect.xMax, rect.y), new Vector2(rect.x, rect.yMax), shaftStroke, 1.2f);
                if (active)
                    Box(Expanded(rect, 2 * unit), accent, 2f);
            }

            foreach (var beam in ApartmentStructure.Beams)
            {
                Rect rect = Project(beam.Bounds);
                bool active = SelectedId == beam.Id || hoverId == beam.Id;
                Box(rect, active ? beamActiveFill : beamFill);

                if (beam.AllowedZoneEndMm > beam.AllowedZoneStartMm)
                {
                    PlanRect zone = beam.AlongX
                        ? new PlanRect(beam.Bounds.West + beam.AllowedZoneStartMm, beam.Bounds.South,
                            beam.Bounds.West + beam.AllowedZoneEndMm, beam.Bounds.North)
                        : new PlanRect(beam.Bounds.West, beam.Bounds.South + beam.AllowedZoneStartMm,
                            beam.Bounds.East, beam.Bounds.South + beam.AllowedZoneEndMm);
                    Rect zoneRect = Project(zone);
                    float inset = beam.AlongX
                        ? Mathf.Min(zoneRect.height * .2f, Mathf.Max(0, (zoneRect.height - 2 * unit) * .5f))
                        : Mathf.Min(zoneRect.width * .2f, Mathf.Max(0, (zoneRect.width - 2 * unit) * .5f));
                    Rect strip = beam.AlongX
                        ? new Rect(zoneRect.x, zoneRect.y + inset, zoneRect.width, Mathf.Max(2, zoneRect.height - inset * 2))
                        : new Rect(zoneRect.x + inset, zoneRect.y, Mathf.Max(2, zoneRect.width - inset * 2), zoneRect.height);
                    Box(strip, beamCompliantFill);
                }

                DashedRect(rect, active ? accent : beamStroke, active ? 2f : 1.3f, 6 * unit, 4 * unit);

                if (Scale >= 0.085f * unit || active)
                {
                    string tag = $"{ApartmentStructure.GetKindLabel(beam.Kind)} +{beam.BottomMm}";
                    float tagW = 84 * unit;
                    float tagH = 19 * unit;
                    Rect badge = new Rect(rect.center.x - tagW * .5f, rect.center.y - tagH * .5f, tagW, tagH);
                    Box(badge, new Color32(255, 255, 255, 232), 0, 3 * unit);
                    Box(badge, active ? accent : beamStroke, 1f, 3 * unit);
                    Label(badge.x + 2 * unit, badge.center.y, badge.width - 4 * unit, tag, active ? accent : beamStroke, 12.5f, bold: true);
                }
            }

            foreach (var hole in SampleHoles)
            {
                Vector2 center = Project(hole.CenterXMm, hole.CenterZMm);
                bool active = SelectedId == hole.Id || hoverId == hole.Id;
                float radius = Mathf.Clamp(hole.DiameterMm * .5f * Scale / unit, active ? 7f : 5.5f, 12f);
                if (active)
                    Dot(center, radius + 3.5f, new Color32(0, 107, 101, 64));
                Dot(center, radius, active ? accent : holeRingColor);
                Dot(center, radius * .52f, Color.white);
                if (active)
                {
                    float tagW = 60 * unit;
                    float tagH = 18 * unit;
                    Rect badge = new Rect(center.x + (radius + 4) * unit, center.y - tagH * .5f, tagW, tagH);
                    Box(badge, new Color32(255, 255, 255, 235), 0, 3 * unit);
                    Box(badge, accent, 1f, 3 * unit);
                    Label(badge.x + 2 * unit, badge.center.y, badge.width - 4 * unit, $"Φ{hole.DiameterMm}", accent, 12f, bold: true);
                }
            }
        }

        private void DrawStructureLegend()
        {
            if (sheet.width < 180 * unit)
                return;
            float cardW = Mathf.Min(206 * unit, sheet.width - 28 * unit);
            float rowH = 21 * unit;
            float headerH = 22 * unit;
            float pad = 10 * unit;
            float cardH = pad * 2 + headerH + rowH * 6;
            Rect card = new Rect(14 * unit, sheet.height - cardH - 14 * unit, cardW, cardH);
            Box(card, new Color32(255, 255, 255, 238), 0, 6 * unit);
            Box(card, rule, 1f, 6 * unit);
            Label(card.x + pad, card.y + pad + headerH * .45f, card.width - pad * 2,
                "建筑结构图例（草案）", ink, 13, TextAnchor.MiddleLeft, true);

            string[] labels =
            {
                "外围承重 / 剪力墙",
                "疑似室内剪力墙",
                "可拆改非承重隔墙",
                "立管低台 / 明立管",
                "结构梁 · 绿为游戏示意",
                ShowingSample ? "样板预留套管" : $"灰蓝低顶 +{ApartmentStructure.SoffitBottomMm}"
            };
            float swatchW = 24 * unit;
            float swatchH = 11 * unit;
            for (int i = 0; i < labels.Length; i++)
            {
                float cy = card.y + pad + headerH + (i + .5f) * rowH;
                Rect swatch = new Rect(card.x + pad, cy - swatchH * .5f, swatchW, swatchH);
                switch (i)
                {
                    case 0:
                        Box(swatch, ink);
                        break;
                    case 1:
                        Box(swatch, shearWallColor);
                        break;
                    case 2:
                        Box(swatch, partitionWallColor);
                        DrawDiagonalHatch(swatch, muted, .8f, Mathf.Max(4.5f * unit, 5f));
                        Box(swatch, muted, 1f);
                        break;
                    case 3:
                        Box(swatch, shaftFill);
                        Box(swatch, shaftStroke, 1.1f);
                        Line(new Vector2(swatch.x, swatch.y), new Vector2(swatch.xMax, swatch.yMax), shaftStroke, 1f);
                        Line(new Vector2(swatch.xMax, swatch.y), new Vector2(swatch.x, swatch.yMax), shaftStroke, 1f);
                        break;
                    case 4:
                        Box(swatch, beamFill);
                        Box(new Rect(swatch.x + swatch.width * .22f, swatch.y + swatch.height * .24f,
                            swatch.width * .56f, swatch.height * .52f), beamCompliantFill);
                        DashedRect(swatch, beamStroke, 1f, 4 * unit, 2.5f * unit);
                        break;
                    case 5:
                        if (ShowingSample)
                        {
                            Dot(swatch.center, 4.6f, holeRingColor);
                            Dot(swatch.center, 2.3f, Color.white);
                        }
                        else
                        {
                            Box(swatch, new Color32(96, 125, 156, 38));
                            DashedRect(swatch, guide, 1, 4 * unit, 3 * unit);
                        }
                        break;
                }
                Label(swatch.xMax + 8 * unit, cy, card.xMax - swatch.xMax - pad - 8 * unit,
                    labels[i], ink, 12.5f, TextAnchor.MiddleLeft);
            }
        }

        private void DrawDiagonalHatch(Rect rect, Color color, float weight, float step)
        {
            Rect visible = Rect.MinMaxRect(
                Mathf.Max(0, rect.x), Mathf.Max(0, rect.y),
                Mathf.Min(sheet.width, rect.xMax), Mathf.Min(sheet.height, rect.yMax));
            if (visible.width < 2 || visible.height < 2)
                return;
            float w = visible.width;
            float h = visible.height;
            float maxC = w + h;
            for (float c = step * .5f; c < maxC; c += step)
            {
                float x0 = Mathf.Max(0f, c - h);
                float x1 = Mathf.Min(w, c);
                if (x1 - x0 < .5f)
                    continue;
                Line(new Vector2(visible.x + x0, visible.y + (c - x0)),
                    new Vector2(visible.x + x1, visible.y + (c - x1)), color, weight);
            }
        }

        private void DashedRect(Rect rect, Color color, float weight, float dash, float gap)
        {
            Vector2 tl = new Vector2(rect.x, rect.y);
            Vector2 tr = new Vector2(rect.xMax, rect.y);
            Vector2 br = new Vector2(rect.xMax, rect.yMax);
            Vector2 bl = new Vector2(rect.x, rect.yMax);
            DashedLine(tl, tr, color, weight, dash, gap);
            DashedLine(tr, br, color, weight, dash, gap);
            DashedLine(br, bl, color, weight, dash, gap);
            DashedLine(bl, tl, color, weight, dash, gap);
        }

        private void DashedLine(Vector2 start, Vector2 end, Color color, float weight, float dash, float gap)
        {
            Vector2 delta = end - start;
            float total = delta.magnitude;
            if (total <= .5f)
                return;
            Vector2 dir = delta / total;
            float stride = Mathf.Max(1f, dash + gap);
            for (float d = 0; d < total; d += stride)
                Line(start + dir * d, start + dir * Mathf.Min(total, d + dash), color, weight);
        }

        private void DrawRoomLabel(RoomDefinition room, Vector2 player)
        {
            Rect bounds = Project(room.Bounds);
            Vector2 center = room.Id switch
            {
                "Living" => Project(8100, 4520),
                "BathroomA" => Project(5410, 8050),
                "BathroomB" => Project(940, 6950),
                "Balcony" => Project(8050, 950),
                _ => bounds.center
            };
            float width = Mathf.Min(138 * unit, bounds.width * (room.Id == "BathroomB" ? .76f : .94f));
            float size = Mathf.Clamp(width / unit / 4.6f, 14, 20);
            float gap = Mathf.Min(size * .64f * unit, bounds.height * .23f);
            if (Mathf.Abs(center.x - player.x) < 38 * unit && Mathf.Abs(center.y - player.y) < gap * 2 + 10 * unit)
            {
                float shift = gap * 2 + 15 * unit;
                center.y = center.y - shift > bounds.y + gap * 2 ? center.y - shift : center.y + shift;
            }
            Color color = SelectedId == room.Id || hoverId == room.Id ? accent : ink;
            Label(center.x - width / 2, center.y - gap, width, room.Name, color, size, bold: true);
            Label(center.x - width / 2, center.y + gap, width, $"{room.ReferenceTenths / 10f:0.0} m²", muted, size - 2);
        }

        private void DrawOpening(OpeningDefinition opening)
        {
            Rect bounds = Project(opening.Bounds);
            bool active = SelectedId == opening.Id || hoverId == opening.Id;
            Color stroke = active ? accent : muted;
            Box(bounds, active ? tint : Color.white);
            if (active)
                Box(Expanded(bounds, 2 * unit), accent, 2);
            if (Hinged(opening))
            {
                Vector2 corner = SwingCorner(opening);
                Vector2 pivot = Hinge(bounds, opening, corner);
                float radius = opening.WidthMm * Scale;
                Vector2 minimum = Vector2.Min(pivot, pivot + corner * radius);
                GUI.BeginClip(new Rect(minimum, Vector2.one * radius));
                Rect circle = new Rect(pivot - minimum - Vector2.one * radius, Vector2.one * (radius * 2));
                if (active)
                    Box(circle, tint, 0, radius);
                Box(circle, stroke, active ? 2.5f : 1.25f, radius);
                GUI.EndClip();
                Vector2 leaf = opening.AlongX ? Vector2.up * corner.y : Vector2.right * corner.x;
                Vector2 closed = corner - leaf;
                Line(pivot, pivot + closed * radius, stroke);
                Line(pivot, pivot + leaf * radius, stroke, Mathf.Max(2.5f, Scale * 38 / unit));
                Dot(pivot, 2.5f, stroke);
                if (ShowingSample && opening.Id == "BathroomBDoor" && radius >= 75 * unit)
                    Label(pivot.x - radius * .84f, pivot.y - radius * .4f, radius * .8f, $"门底 +{opening.BottomMm}", accent, 15);
                return;
            }

            Vector2 axis = opening.AlongX ? Vector2.right : Vector2.up;
            float length = opening.WidthMm * Scale;
            Vector2 start = bounds.center - axis * (length / 2);
            if (opening.Kind == OpeningKind.Railing)
            {
                for (float step = 0; step < length; step += 12 * unit)
                    Line(start + axis * step, start + axis * Mathf.Min(length, step + 7 * unit), stroke, 1.5f);
                return;
            }
            if (opening.Kind == OpeningKind.BalconyDoor || opening.Id == "KitchenDoor")
            {
                Box(bounds, stroke, 1);
                Line(start, start + axis * (length * .29f), stroke, 3);
                Line(start + axis * (length * .71f), start + axis * length, stroke, 3);
                return;
            }
            if (!active)
                stroke = glass;
            if (opening.Kind == OpeningKind.Frosted)
                Box(bounds, new Color32(185, 218, 229, 255));
            Box(bounds, stroke, 1.4f);
            Line(start, start + axis * length, stroke);
            Vector2 half = (bounds.size - axis * length) * .5f;
            Line(bounds.center - half, bounds.center + half, stroke);
            if (opening.Id == "BathroomBWindow" && length > 60 * unit)
                Label(bounds.center.x - 66 * unit, bounds.y - 16 * unit, 132 * unit, $"磨砂窗  {opening.WidthMm}", accent, 15);
        }

        private void DrawBathroom()
        {
            Rect cabinet = Project(Vanity.Bounds);
            bool active = SelectedId == Vanity.Id || hoverId == Vanity.Id;
            Color stroke = active ? accent : muted;
            Box(cabinet, active ? tint : Color.white);
            Box(cabinet, stroke, active ? 2 : 1.3f);
            Rect basin = new Rect(cabinet.x + cabinet.width * .13f, cabinet.y + cabinet.height * .18f,
                cabinet.width * .62f, cabinet.height * .64f);
            Box(basin, stroke, 1, basin.width * .24f);
            Line(basin.center + Vector2.right * cabinet.width * .12f,
                basin.center + Vector2.right * cabinet.width * .42f, stroke, 2);
            Dot(basin.center, 1.5f, stroke);
        }

        private void DrawWestWall()
        {
            var order = site.State.Order;
            Vector2 bottom = Project(Tiles.WestMm, Tiles.SouthMm);
            float cell = SizeMm * Scale;
            for (int column = 0; column < Columns; column++)
            {
                var rect = new Rect(bottom.x, bottom.y - (column + 1) * cell, Mathf.Max(3 * unit, cell * .17f),
                    Mathf.Max(1, cell - unit));
                if (ShowingSample || order.IsPlaced(column, 0))
                    Box(rect, ShowingSample ? glass : accent);
                else if (InspectingBath)
                    Box(rect, guide, 1);
            }
            if (cell > 26 * unit)
                Label(bottom.x + 8 * unit, bottom.y - cell * Columns * .5f, 100 * unit,
                    ShowingSample ? "西墙 · 样板" : $"西墙 · {order.CompletedCount}/{Columns * Rows}", accent, 15);
        }

        private void DrawPlayer(Vector2 player)
        {
            Vector3 forward = transform.forward;
            Vector2 heading = new Vector2(forward.x, -forward.z).normalized;
            Vector2 across = new Vector2(-heading.y, heading.x);
            Dot(player, 15, new Color32(213, 82, 30, 38));
            Vector2 tip = player + heading * (18 * unit);
            Line(tip, player + (heading * 7 + across * 5) * unit, marker, 3);
            Line(tip, player + (heading * 7 - across * 5) * unit, marker, 3);
            Dot(player, 9, Color.white);
            Dot(player, 6.5f, marker);
        }

        private void DrawDimensions()
        {
            Rect outer = Project(extents);
            Vector2 top = new Vector2(outer.x, outer.y - 24 * unit);
            Vector2 side = new Vector2(outer.x - 27 * unit, outer.y);
            Dimension(top, top + Vector2.right * outer.width, Vector2.up, extents.WidthMm);
            Dimension(side, side + Vector2.up * outer.height, Vector2.right, extents.DepthMm);
        }

        private void Dimension(Vector2 start, Vector2 end, Vector2 normal, int lengthMm)
        {
            Line(start, end, guide);
            Vector2 slash = new Vector2(4, -4) * unit;
            void Tick(Vector2 point)
            {
                Line(point - normal * (6 * unit), point + normal * (20 * unit), guide);
                Line(point - slash, point + slash, ink, 1.5f);
            }
            Tick(start);
            Tick(end);
            Vector2 middle = (start + end) / 2;
            Box(new Rect(middle.x - 26 * unit, middle.y - 11 * unit, 52 * unit, 22 * unit), paper);
            Label(middle.x - 26 * unit, middle.y, 52 * unit, lengthMm.ToString(), muted, 15);
        }

        private void DrawFrame(Vector2 mouse)
        {
            float width = Screen.width;
            float middle = sheet.y * .5f;
            bool compact = width < 740 * unit;
            if (!compact)
            {
                Rect tag = new Rect(20 * unit, 14 * unit, 60 * unit, 32 * unit);
                Box(tag, accent, 0, 5 * unit);
                Label(tag.x, middle, tag.width, "A-01", Color.white, 16, bold: true);
            }
            float title = (compact ? 12 : 96) * unit;
            Label(title, middle, Mathf.Min(156 * unit, sampleButton.x - title - 6 * unit),
                ShowingSample ? "样板预览" : site.State.Order.CompletedCount == 0 ? "交付毛坯" : "施工实况",
                ink, 23, TextAnchor.MiddleLeft, true);
            if (sampleButton.x - 252 * unit > 210 * unit)
                Label(252 * unit, middle, sampleButton.x - 262 * unit,
                    $"全屋平面图   /   第 {site.State.Step} 步   /   Tab 日程", muted, 15, TextAnchor.MiddleLeft);
            if (sample)
                Button(sampleButton, sampleBlocked ? "请先退出样板区" : ShowingSample ? "返回实况   B" : "卫 B 样板   B",
                    ShowingSample || sampleButton.Contains(mouse));
            Button(layerButton, "结构图层   S", ShowStructureLayer || layerButton.Contains(mouse));
            Button(home, "重置全屋   Home", home.Contains(mouse));
            Label(home.xMax, middle, width - home.xMax, "Esc   返回现场", ink, 16);
            Box(new Rect(0, sheet.y, width, 1), rule);
            Box(new Rect(0, sheet.yMax, sheet.width, 1), rule);

            Vector2 north = new Vector2(sheet.xMax - 32 * unit, sheet.y + 42 * unit);
            Dot(north, 23, Color.white);
            Label(north.x - 16 * unit, north.y - 11 * unit, 32 * unit, "北", ink, 14, bold: true);
            Line(north, north + new Vector2(-6, 16) * unit, ink, 2);
            Line(north, north + new Vector2(6, 16) * unit, ink, 2);
            Line(north, north + Vector2.up * (13 * unit), ink, 3);

            float baseline = sheet.yMax + 20 * unit;
            float lengthMm = 2000;
            while (lengthMm * Scale > 115 * unit)
                lengthMm *= .5f;
            float length = lengthMm * Scale;
            Box(new Rect(18 * unit, baseline - 3 * unit, length, 6 * unit), ink, 1);
            Box(new Rect(18 * unit, baseline - 3 * unit, length / 2, 6 * unit), ink);
            Label(26 * unit + length, baseline, 68 * unit, $"{lengthMm / 1000:0.###} m", muted, 14, TextAnchor.MiddleLeft);
            float start = 88 * unit + length;
            Label(start, baseline, sheet.width - start - 70 * unit,
                sheet.width > 500 * unit ? "滚轮缩放     拖动平移     点击查看尺寸" : "滚轮缩放   拖动平移", muted, 14);
            Label(sheet.width - 76 * unit, baseline, 60 * unit, $"{zoom * 100:0}%", accent, 15, TextAnchor.MiddleRight, true);
        }

        private Rect PanelRow(float center, float height = 32) => new Rect(panel.x + 18 * unit,
            panel.y + (center - height / 2) * unit, panel.width - 36 * unit, height * unit);

        private Rect FocusButton => new Rect(panel.xMax - 104 * unit, panel.y + 14 * unit, 86 * unit, 32 * unit);
        private bool ShowFloorLayers => !InspectingBath && (SelectedId == null || SelectedRoomId != null);
        private float IndexTop
        {
            get
            {
                if (InspectingBath)
                    return 312;
                if (TryGetStructureDetail(out float dividerY, out string detailText))
                {
                    ComputeStructureCardLayout(dividerY, detailText, out _, out _, out float top);
                    return top;
                }
                return ShowFloorLayers ? 227 : 174;
            }
        }
        private float IndexHeight => Mathf.Min(45, (panel.height / unit - IndexTop - 64) / Rooms.Length);
        private Rect IndexRow(int index) => PanelRow(IndexTop + (index + .5f) * IndexHeight, IndexHeight);
        private Rect DoorShortcut => PanelRow(panel.height / unit - 30, 36);

        private static string PermMark(bool allowed) => allowed ? "✓" : "✕";

        private static string FormatHostedHoles(PreReservedHole[] holes)
        {
            var items = new string[holes.Length];
            for (int i = 0; i < holes.Length; i++)
                items[i] = $"{holes[i].Name}（Φ{holes[i].DiameterMm} mm，+{holes[i].CenterYMm}）";
            return string.Join("；", items);
        }

        private static string GetHostDisplayName(string hostId)
        {
            if (ApartmentStructure.TryGetBeam(hostId, out BeamSegment beam))
                return beam.Name;
            if (ApartmentStructure.TryGetShaft(hostId, out ShaftDefinition shaft))
                return shaft.Name;
            if (ApartmentStructure.TryGetWall(hostId, out WallStructureDefinition wall))
                return wall.DisplayName;
            return hostId ?? string.Empty;
        }

        private bool TryGetStructureDetail(out float dividerY, out string detailText)
        {
            if (ApartmentStructure.TryGetWall(SelectedId, out WallStructureDefinition wallDef))
            {
                dividerY = 154;
                detailText = wallDef.Permissions.IsDraft
                    ? $"游戏设定 · {wallDef.Note}"
                    : wallDef.Permissions.Summary;
                return true;
            }
            if (ApartmentStructure.TryGetBeam(SelectedId, out BeamSegment beam))
            {
                dividerY = 154;
                var hosted = ShowingSample ? ApartmentStructure.GetHolesForHost(beam.Id) : System.Array.Empty<PreReservedHole>();
                string hostedText = hosted.Length > 0
                    ? "样板套管：" + FormatHostedHoles(hosted)
                    : beam.Note;
                detailText = $"{hostedText}\n游戏规则：超出示意区需确认风险，也可绕行或改走梁下。";
                return true;
            }
            if (ApartmentStructure.TryGetShaft(SelectedId, out ShaftDefinition shaft))
            {
                dividerY = 141;
                PreReservedHole[] hosted = ApartmentStructure.GetHolesForHost(shaft.Id);
                detailText = hosted.Length > 0
                    ? $"{shaft.Note}\n预留接口：{FormatHostedHoles(hosted)}"
                    : shaft.Note;
                return true;
            }
            if (ApartmentStructure.TryGetHole(SelectedId, out PreReservedHole hole))
            {
                dividerY = 141;
                detailText = $"用途：{hole.Purpose}";
                return true;
            }
            dividerY = 141;
            detailText = null;
            return false;
        }

        private void ComputeStructureCardLayout(float dividerY, string detailText,
            out Rect cardRect, out float fontSize, out float indexTop)
        {
            float cardTopU = dividerY + 10f;
            float maxBottomU = panel.height / unit - 56f;
            float maxCardHeightU = Mathf.Max(0f, maxBottomU - cardTopU);
            float innerWidthU = Mathf.Max(40f, panel.width / unit - 60f);
            fontSize = 13.5f;
            float measuredU = MeasureWrappedHeightU(detailText, innerWidthU, fontSize) + 16f;
            if (measuredU > maxCardHeightU)
            {
                fontSize = 12f;
                measuredU = MeasureWrappedHeightU(detailText, innerWidthU, fontSize) + 16f;
            }
            if (measuredU > maxCardHeightU)
            {
                fontSize = 11f;
                measuredU = MeasureWrappedHeightU(detailText, innerWidthU, fontSize) + 16f;
            }
            float cardHeightU = Mathf.Min(measuredU + 4, maxCardHeightU);
            cardRect = new Rect(panel.x + 18 * unit, panel.y + cardTopU * unit,
                panel.width - 36 * unit, cardHeightU * unit);
            indexTop = cardTopU + cardHeightU + 30f;
        }

        private GUIStyle GetWrapStyle(float size, Color color)
        {
            wrapStyle ??= new GUIStyle
            {
                font = ChineseFont,
                wordWrap = true,
                clipping = TextClipping.Clip,
                alignment = TextAnchor.UpperLeft
            };
            wrapStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(size * unit));
            wrapStyle.normal.textColor = color;
            return wrapStyle;
        }

        private float MeasureWrappedHeightU(string text, float widthU, float fontSizeU)
        {
            if (string.IsNullOrEmpty(text) || widthU <= 1f)
                return 0f;
            if (Event.current != null)
            {
                GUIStyle ws = GetWrapStyle(fontSizeU, ink);
                content.text = text;
                return ws.CalcHeight(content, widthU * unit) / unit;
            }
            float charsPerLine = Mathf.Max(8f, widthU / (fontSizeU * 1.05f));
            int lines = 0;
            foreach (string paragraph in text.Split('\n'))
                lines += Mathf.Max(1, Mathf.CeilToInt(paragraph.Length / charsPerLine));
            return lines * fontSizeU * 1.45f;
        }

        private bool SelectDetail(Vector2 point)
        {
            if (SelectedId != null && FocusButton.Contains(point))
                ZoomToSelection();
            else if (InspectingBath && PanelRow(220).Contains(point))
                SelectedId = "BathroomBWindow";
            else if (InspectingBath && PanelRow(258).Contains(point))
                SelectedId = "BathroomBDoor";
            else if (!InspectingBath && DoorShortcut.Contains(point))
                SelectedId = "BathroomBDoor";
            else
            {
                if (IndexHeight < 24)
                    return false;
                for (int index = 0; index < Rooms.Length; index++)
                {
                    if (!IndexRow(index).Contains(point))
                        continue;
                    SelectedId = Rooms[index].Id;
                    return true;
                }
                return false;
            }
            return true;
        }

        private void DrawPanel(Vector2 mouse)
        {
            Box(new Rect(panel.x, panel.y, 1, panel.height), rule);
            Box(new Rect(panel.x, panel.y, panel.width, 1), rule);
            Rect title = PanelRow(30);
            string heading;
            float dividerY = 141;
            string structureDetailText = null;
            if (ApartmentStructure.TryGetWall(SelectedId, out WallStructureDefinition wallDef))
            {
                heading = wallDef.DisplayName;
                Color kindColor = wallDef.Kind == StructureKind.ShearWall ? shearWallColor
                    : wallDef.Kind == StructureKind.PartitionWall ? accent : ink;
                WallPermissions p = wallDef.Permissions;
                Row(64, "结构分类", ApartmentStructure.GetKindLabel(wallDef.Kind), kindColor, 15, .34f);
                Row(88, "厚度 / 材料", $"{wallDef.ThicknessMm} mm · {p.MaterialLabel}", ink, 14.5f, .32f);
                Row(112, "拆 / 槽 / 孔", $"{PermMark(p.CanDemolish)} 拆   {PermMark(p.CanChase)} 槽   {PermMark(p.CanDrill)} 孔",
                    p.CanDemolish ? accent : ink, 15, .34f);
                Row(136, "开门 / 扩门", $"{PermMark(p.CanOpenDoor)} 新开   {PermMark(p.CanWidenOpening)} 扩大",
                    p.CanOpenDoor ? accent : ink, 15, .34f);
                TryGetStructureDetail(out dividerY, out structureDetailText);
            }
            else if (ApartmentStructure.TryGetBeam(SelectedId, out BeamSegment beam))
            {
                heading = beam.Name;
                Row(64, "梁类 / 标高", $"{ApartmentStructure.GetKindLabel(beam.Kind)} · 底 +{beam.BottomMm} mm", beamStroke, 15, .34f);
                Row(88, "截面 / 跨度", $"{beam.WidthMm} × {beam.HeightMm} mm · 跨 {beam.SpanMm} mm", ink, 15, .34f);
                Row(112, "游戏示意区", $"距端≥{beam.SupportZoneMm} mm · ≤Φ{beam.MaxHoleDiameterMm} · Y {beam.AllowedZoneBottomMm}–{beam.AllowedZoneTopMm}",
                    accent, 14f, .30f);
                Row(136, "过梁器净高", $"约 {StructureRules.CalculateUnderBeamClearHeightMm(beam)} mm", marker, 15, .34f);
                TryGetStructureDetail(out dividerY, out structureDetailText);
            }
            else if (ApartmentStructure.TryGetShaft(SelectedId, out ShaftDefinition shaft))
            {
                heading = shaft.Name;
                string roomName = Room(shaft.RoomId)?.Name ?? shaft.RoomId;
                Row(66, "类型 / 所在房间", $"{ApartmentStructure.GetKindLabel(shaft.Kind)} · {roomName}", shaftStroke, 15, .45f);
                Row(92, "平面尺寸", $"{shaft.Bounds.WidthMm} × {shaft.Bounds.DepthMm} mm");
                Row(118, "固定 · 禁拆", $"+{shaft.BottomMm} 至 +{shaft.TopMm} mm", shearWallColor, 15, .30f);
                TryGetStructureDetail(out dividerY, out structureDetailText);
            }
            else if (ApartmentStructure.TryGetHole(SelectedId, out PreReservedHole hole))
            {
                heading = hole.Name;
                Row(66, "孔径 / 中心标高", $"Φ{hole.DiameterMm} mm · +{hole.CenterYMm} mm", accent, 15, .44f);
                Row(92, "依托构件", GetHostDisplayName(hole.HostId), ink, 15, .32f);
                Row(118, "样板规则", "预留套管 · 免打孔费", accent, 15, .32f);
                TryGetStructureDetail(out dividerY, out structureDetailText);
            }
            else if (Opening(SelectedId) is OpeningDefinition opening)
            {
                string kind = opening.Kind switch
                {
                    OpeningKind.Entrance => "入户门",
                    OpeningKind.Window => "窗",
                    OpeningKind.Frosted => "磨砂窗",
                    OpeningKind.Railing => opening.AlongX ? "南栏杆" : "西栏杆",
                    OpeningKind.BalconyDoor => "通路",
                    _ => "门"
                };
                heading = Room(opening.RoomId).Name + " · " + kind;
                bool bareDoor = opening.Id == "BathroomBDoor" && !ShowingSample;
                Row(66, "宽 × 高", $"{opening.WidthMm} × {(bareDoor ? opening.TopMm : opening.HeightMm)} mm");
                Row(92, bareDoor ? "毛坯洞口" : DoorSelected ? "门底标高" : "下缘标高",
                    bareDoor ? "未装门扇" : $"+{opening.BottomMm} mm", accent);
                if (Hinged(opening))
                {
                    Vector2 corner = SwingCorner(opening);
                    string hinge = opening.AlongX ? (corner.x > 0 ? "西" : "东") : "南";
                    string direction = opening.AlongX ? (corner.y > 0 ? "南" : "北") : "西";
                    Row(118, "开启方式", $"{hinge}侧铰链 · 向{direction}内开 90°");
                }
                else
                {
                    var bay = System.Array.Find(Bays, b => b.WindowId == opening.Id);
                    if (bay.WindowId != null)
                        Row(118, "窗台高 / 深", $"+{bay.SillMm} / {bay.Bounds.DepthMm} mm");
                    else
                        Row(118, opening.Id == "BedroomCWindow" ? "按原图暂复" : "上缘标高", $"+{opening.TopMm} mm");
                }
            }
            else if (SelectedId == Vanity.Id)
            {
                heading = "浴室柜";
                Row(66, "位置", "卫生间B · 东墙");
                Row(92, "沿墙宽度", $"{Vanity.Bounds.DepthMm} mm");
                Row(118, "柜体进深", $"{Vanity.Bounds.WidthMm} mm");
            }
            else
            {
                RoomDefinition room = Room(SelectedId);
                heading = room == null ? "全屋概览" : room.Name;
                PlanRect bounds = room?.Bounds ?? extents;
                long area = 0;
                foreach (var space in Rooms)
                    area += space.AreaMm2;
                Row(66, room == null ? "净区合计 · 含阳台" : "净区面积", $"{(room?.AreaMm2 ?? area) / 1e6:0.00} m²", accent);
                Row(92, "外廓宽 × 深", $"{bounds.WidthMm} × {bounds.DepthMm} mm");
                Row(118, "交付净高估值", room?.Id is "BathroomA" or "BathroomB"
                    ? $"{ApartmentStructure.SoffitBottomMm} / {HeightMm} mm" : $"常规顶 {HeightMm} mm");
            }
            Label(title.x, title.center.y, title.width - 94 * unit, heading, ink, 21, TextAnchor.MiddleLeft, true);
            if (SelectedId != null)
                Button(FocusButton, "放大查看", FocusButton.Contains(mouse));
            else
                Label(FocusButton.x, title.center.y, FocusButton.width, $"{Rooms.Length} 个空间", muted, 15, TextAnchor.MiddleRight);
            Box(PanelRow(dividerY, 1), rule);

            if (InspectingBath)
                DrawBathDetail(mouse);
            else
            {
                if (structureDetailText != null)
                    DrawStructureDetailCard(dividerY, structureDetailText);
                if (ShowFloorLayers)
                {
                    var floor = FloorFor(SelectedRoomId);
                    Row(162, SelectedRoomId == null ? "室内原地面" : "原地面", $"暂估 {floor.ThicknessMm} mm", accent, 15);
                    Row(186, "保温 / 找平", $"{floor.InsulationMm} / {floor.ScreedMm} mm", muted, 15);
                }
                Button(DoorShortcut, "Enter    查看卫生间B门", DoorShortcut.Contains(mouse));
            }

            if (IndexHeight >= 24)
            {
                Row(IndexTop - 15, "空间索引", "参考面积 / m²", muted, 14);
                for (int index = 0; index < Rooms.Length; index++)
                {
                    var space = Rooms[index];
                    Rect row = IndexRow(index);
                    bool active = SelectedId == space.Id || hoverId == space.Id || row.Contains(mouse);
                    if (active)
                        Box(row, tint, 0, 4 * unit);
                    else
                        Box(new Rect(row.x, row.yMax - 1, row.width, 1), rule);
                    Color stroke = active ? accent : ink;
                    Label(row.x + 9 * unit, row.center.y, row.width * .6f, space.Name, stroke, 16, TextAnchor.MiddleLeft, active);
                    Label(row.center.x, row.center.y, row.width / 2 - 9 * unit, $"{space.ReferenceTenths / 10f:0.0}", stroke, 16, TextAnchor.MiddleRight);
                }
            }
            else if (!InspectingBath && !InspectingStructure && !ShowFloorLayers)
            {
                Row(173, "图中面积", "原户型参考值", muted, 15);
                Row(204, "橙色箭头", "当前位置与朝向", marker, 15);
            }
        }

        private void DrawStructureDetailCard(float dividerY, string detailText)
        {
            ComputeStructureCardLayout(dividerY, detailText, out Rect card, out float fontSize, out _);
            if (card.height < 16 * unit)
                return;
            Box(card, paper, 0, 6 * unit);
            Box(card, rule, 1f, 6 * unit);
            Rect textRect = new Rect(card.x + 10 * unit, card.y + 8 * unit,
                Mathf.Max(1, card.width - 20 * unit), Mathf.Max(1, card.height - 16 * unit));
            GUIStyle ws = GetWrapStyle(fontSize, ink);
            content.text = detailText;
            GUI.Label(textRect, content, ws);
        }

        private void DrawBathDetail(Vector2 mouse)
        {
            Rect tiles = PanelRow(173, 42);
            var order = site.State.Order;
            for (int row = 0; row < Rows; row++)
            {
                for (int column = 0; column < Columns; column++)
                {
                    var rect = new Rect(tiles.x + column * 22 * unit, tiles.y + (Rows - 1 - row) * 22 * unit, 20 * unit, 20 * unit);
                    bool placed = order.IsPlaced(column, row);
                    Box(rect, ShowingSample ? glass : placed ? accent : guide, ShowingSample || placed ? 0 : 1, 2 * unit);
                }
            }
            Label(tiles.x + 74 * unit, tiles.center.y - 11 * unit, tiles.width - 74 * unit,
                $"{(ShowingSample ? "样板" : "西墙")} · 实铺 {order.CompletedCount}/{Columns * Rows}", accent, 16, TextAnchor.MiddleLeft, true);
            var floor = FloorFor("BathroomB");
            Label(tiles.x + 74 * unit, tiles.center.y + 11 * unit, tiles.width - 74 * unit,
                ShowingSample ? $"{SizeMm} × {SizeMm}   下缘 +{Tiles.BottomMm}" : $"原保温 / 找平 暂估 {floor.InsulationMm} / {floor.ScreedMm} mm",
                muted, 14, TextAnchor.MiddleLeft);
            var window = Opening("BathroomBWindow").Value;
            var door = Opening("BathroomBDoor").Value;
            Button(PanelRow(220), $"北墙磨砂窗     {window.WidthMm} × {window.HeightMm} mm", window.Id == SelectedId || PanelRow(220).Contains(mouse));
            Button(PanelRow(258), ShowingSample ? $"东侧内开门     门底 +{door.BottomMm} mm" : $"东侧门洞     宽 {door.WidthMm} mm",
                door.Id == SelectedId || PanelRow(258).Contains(mouse));
        }

        private void Row(float center, string name, string value, Color? color = null, float size = 16, float split = .38f)
        {
            Rect row = PanelRow(center);
            float nameWidth = Mathf.Approximately(split, .38f) ? .47f : Mathf.Max(.24f, split - .02f);
            Label(row.x, row.center.y, row.width * nameWidth, name, muted, size, TextAnchor.MiddleLeft);
            Label(row.x + row.width * split, row.center.y, row.width * (1f - split), value, color ?? ink, size, TextAnchor.MiddleRight);
        }

        private void Button(Rect bounds, string text, bool active)
        {
            Box(bounds, active ? accent : tint, 0, 6 * unit);
            Label(bounds.x + 4 * unit, bounds.center.y, bounds.width - 8 * unit, text, active ? Color.white : accent, 15, bold: true);
        }

        private void Label(float left, float centerY, float width, string text, Color color, float size,
            TextAnchor alignment = TextAnchor.MiddleCenter, bool bold = false)
        {
            if (width <= 0)
                return;
            style ??= new GUIStyle { font = ChineseFont, clipping = TextClipping.Clip };
            style.alignment = alignment;
            style.normal.textColor = color;
            style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            style.fontSize = Mathf.Max(11, Mathf.RoundToInt(size * unit));
            content.text = text;
            float measured = style.CalcSize(content).x;
            if (measured > width)
                style.fontSize = Mathf.Max(10, Mathf.FloorToInt(style.fontSize * width / measured));
            float height = style.fontSize * 1.65f;
            GUI.Label(new Rect(left, centerY - height / 2, width, height), content, style);
        }

        private void Line(Vector2 start, Vector2 end, Color color, float weight = 1)
        {
            float thickness = Mathf.Max(1, weight * unit);
            Vector2 delta = end - start;
            if (delta.x == 0)
                Box(new Rect(start.x - thickness / 2, Mathf.Min(start.y, end.y), thickness, Mathf.Abs(delta.y)), color);
            else if (delta.y == 0)
                Box(new Rect(Mathf.Min(start.x, end.x), start.y - thickness / 2, Mathf.Abs(delta.x), thickness), color);
            else
            {
                Matrix4x4 previous = GUI.matrix;
                GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, start);
                Box(new Rect(start.x, start.y - thickness / 2, delta.magnitude, thickness), color);
                GUI.matrix = previous;
            }
        }

        private void Dot(Vector2 center, float radius, Color color)
        {
            radius *= unit;
            Box(new Rect(center - Vector2.one * radius, Vector2.one * radius * 2), color, 0, radius);
        }

        private static Rect Expanded(Rect bounds, float margin) => Rect.MinMaxRect(bounds.x - margin,
            bounds.y - margin, bounds.xMax + margin, bounds.yMax + margin);

        private void Box(Rect bounds, Color color, float border = 0, float radius = 0)
        {
            float stroke = border > 0 ? Mathf.Max(1, border * unit) : 0;
            GUI.DrawTexture(bounds, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, stroke, radius);
        }
    }
}
