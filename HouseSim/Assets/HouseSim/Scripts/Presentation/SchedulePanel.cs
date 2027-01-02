using UnityEngine;
using HouseSim.Simulation;
using static HouseSim.Simulation.TileGridDefinition;
using static UnityEngine.TextAnchor;

namespace HouseSim.Presentation
{
    public sealed class SchedulePanel
    {
        private static readonly Color paper = new Color32(245, 247, 247, 255);
        private static readonly Color ink = new Color32(31, 49, 59, 255);
        private static readonly Color muted = new Color32(80, 102, 115, 255);
        private static readonly Color rule = new Color32(219, 227, 230, 255);
        private static readonly Color accent = new Color32(0, 107, 101, 255);
        private static readonly Color tint = new Color32(206, 239, 232, 255);
        private static readonly Color warm = new Color32(161, 79, 18, 255);
        private static readonly Color sand = new Color32(255, 240, 219, 255);
        private readonly GUIContent content = new GUIContent();
        private GUIStyle style;
        private float unit;
        private Vector2 origin;

        private Rect PauseButton => Area(836, 14, 144, 44);
        private Rect NormalButton => Area(992, 14, 68, 44);
        private Rect FastButton => Area(1068, 14, 68, 44);
        private Rect DelegateButton => Area(472, 372, 184, 48);

        private void Fit()
        {
            unit = Mathf.Min(Screen.width / 1160f, Screen.height / 700f);
            origin = new Vector2(Screen.width - 1160 * unit, Screen.height - 700 * unit) * .5f;
        }

        private Rect Area(float x, float y, float width, float height) =>
            new Rect(origin.x + x * unit, origin.y + y * unit, width * unit, height * unit);

        public bool HandleSelection(Event input, SiteState site)
        {
            if (input.type != EventType.MouseDown || input.button != 0)
                return false;
            Fit();
            Vector2 point = input.mousePosition;
            if (PauseButton.Contains(point))
                site.TogglePause();
            else if (NormalButton.Contains(point))
                site.SetSpeed(1);
            else if (FastButton.Contains(point))
                site.SetSpeed(4);
            else if (site.Order.Status == WorkStatus.Unassigned && DelegateButton.Contains(point))
                return site.DelegateOrder();
            else
                return false;
            return true;
        }

        public void Draw(SiteState site)
        {
            Event input = Event.current;
            if (HandleSelection(input, site))
                input.Use();
            if (input.type != EventType.Repaint || Screen.width <= 0 || Screen.height <= 0)
                return;
            Fit();
            Box(new Rect(0, 0, Screen.width, Screen.height), paper);
            DrawClock(site);
            DrawOrder(site);
            DrawDeliveries(site);
            DrawBill(site);
            Label(24, 667, 620, "空格   暂停 / 恢复          M   看图纸          Tab / Esc   返回现场", muted, 15);
            Label(656, 667, 480, "切换视图不改变工地时钟", muted, 15, MiddleRight);
        }

        private void DrawClock(SiteState site)
        {
            Box(new Rect(0, 0, Screen.width, origin.y + 72 * unit), Color.white);
            Box(new Rect(0, origin.y + 72 * unit, Screen.width, 1), rule);
            Box(Area(24, 20, 60, 32), accent, 5);
            Label(24, 36, 60, "A-01", Color.white, 16, MiddleCenter, true);
            Label(100, 36, 220, "工地日程", ink, 24, bold: true);
            Label(388, 36, 322, $"第 {site.Step} 步", ink, 24, MiddleRight, true);
            Color state = site.IsPaused ? warm : accent;
            Box(Area(736, 32, 8, 8), state, 4);
            Label(754, 36, 74, site.IsPaused ? "已暂停" : "运行中", state, 16, bold: true);
            Button(PauseButton, site.IsPaused ? "恢复时钟" : "暂停时钟",
                site.IsPaused && site.Order.Status is WorkStatus.Working or WorkStatus.WaitingForTiles);
            Button(NormalButton, "1×", site.Speed == 1);
            Button(FastButton, "4×", site.Speed == 4);
        }

        private void DrawOrder(SiteState site)
        {
            var order = site.Order;
            bool waiting = order.Status == WorkStatus.WaitingForTiles;
            bool unassigned = order.Status == WorkStatus.Unassigned;
            string status = order.Status switch
            {
                WorkStatus.Unassigned => "待委派",
                WorkStatus.WaitingForTiles => "等料中",
                WorkStatus.Complete => "已完工",
                _ => site.IsPaused ? "已接单" : "施工中"
            };
            Box(Area(24, 92, 660, 352), Color.white, 10);
            Label(52, 130, 470, "卫生间 B  ·  西墙贴砖", ink, 23, bold: true);
            Label(532, 130, 124, status, waiting ? warm : accent, 18, MiddleRight, true);
            Box(Area(52, 164, 604, 1), rule);

            for (int row = 0; row < Rows; row++)
            {
                int y = 186 + (Rows - row - 1) * 74;
                for (int column = 0; column < Columns; column++)
                {
                    bool placed = order.IsPlaced(column, row);
                    int x = 52 + column * 74;
                    Box(Area(x, y, 70, 70), placed ? accent : paper, 4);
                    if (!placed)
                        Box(Area(x, y, 70, 70), rule, 4, 1);
                    Label(x, y + (placed ? 24 : 35), 70, $"{row * Columns + column + 1:00}",
                        placed ? Color.white : muted, 18, MiddleCenter, true);
                    if (placed)
                        Label(x, y + 48, 70, "已贴", Color.white, 14, MiddleCenter);
                }
            }
            Label(52, 348, 218, $"{SizeMm} × {SizeMm} mm / 格", muted, 14, MiddleCenter);
            Label(308, 206, 214, $"已贴  {order.CompletedCount} / {Rows * Columns} 格", ink, 22, bold: true);
            Label(526, 206, 130, $"剩余 {order.Remaining} 格", muted, 16, MiddleRight);
            Box(Area(308, 234, 348, 7), rule, 3);
            if (order.CompletedCount > 0)
                Box(Area(308, 234, 348f * order.CompletedCount / (Rows * Columns), 7), accent, 3);
            Label(308, 278, 130, "执行者", muted);
            Label(438, 278, 218, unassigned ? "未指派" : "贴砖师傅", ink, 17, MiddleRight, true);
            Label(308, 320, 130, "人工单价", muted);
            Label(438, 320, 218, $"{Yuan(TileOrder.LaborPerTileFen)} 元 / 格", ink, 17, MiddleRight);

            if (unassigned)
            {
                Label(52, 396, 404, site.IsPaused ? "先委派师傅，再恢复时钟开始施工。" : "委派后，师傅从下一步开始施工。", muted);
                Button(DelegateButton, "委派师傅", true);
                return;
            }
            string message = order.Status switch
            {
                WorkStatus.WaitingForTiles => $"还差 {order.Remaining - site.TilesInStock} 块墙砖 · " +
                    (site.RestockStep is int step ? $"等待第 {step} 步到货，到货后自动续贴。" : "尚未订货"),
                WorkStatus.Complete => "西墙已贴完，按 Tab 回现场查看。",
                WorkStatus.Working when site.IsPaused && order.CompletedCount > 0 => "工地已暂停，按空格恢复时钟后继续贴砖。",
                _ => site.IsPaused ? "师傅已接单，按空格恢复时钟后施工。" : "师傅正在贴砖，每步完成一格。"
            };
            Box(Area(52, 372, 604, 48), waiting ? sand : tint, 6);
            Label(68, 396, 572, message, waiting ? warm : accent, 17, bold: true);
        }

        private void DrawDeliveries(SiteState site)
        {
            Box(Area(24, 462, 660, 174), Color.white, 10);
            Label(52, 496, 160, "到货记录", ink, 20, bold: true);
            Label(212, 496, 444, $"在库     墙砖 {site.TilesInStock} 块    /    配件 {site.AccessoriesInStock} 件",
                ink, 16, MiddleRight);
            Box(Area(52, 526, 604, 1), rule);
            int y = 554;
            foreach (var delivery in site.Deliveries)
            {
                bool tile = delivery.Kind == MaterialKind.Tile;
                Label(52, y, 130, $"第 {delivery.DueStep} 步", muted);
                Label(182, y, 150, tile ? $"墙砖  {delivery.Quantity} 块" : $"配件  {delivery.Quantity} 件", ink);
                Label(332, y, 180, tile ? "西墙贴砖" : "独立订单", muted);
                Label(512, y, 144, delivery.Received ? "已入库" : "待到货",
                    delivery.Received ? accent : muted, 16, MiddleRight, true);
                y += 46;
            }
            if (site.Deliveries.Count == 1)
                Label(52, y, 604, site.Order.Remaining > site.TilesInStock ? "墙砖不足 · 尚未订货" : "墙砖已备齐，无需补货。", muted);
        }

        private void DrawBill(SiteState site)
        {
            Box(Area(704, 92, 432, 544), Color.white, 10);
            Label(732, 130, 240, "贴砖账单", ink, 23, bold: true);
            Label(972, 130, 136, "单位：元", muted, 15, MiddleRight);
            Box(Area(732, 164, 376, 1), rule);
            string bricks = $"{site.PurchasedTiles} 块 × {Yuan(SiteState.TilePriceFen)}";
            Label(732, 194, 268, $"已付砖款    {bricks}", ink);
            Label(1000, 194, 108, Yuan(site.MaterialCostFen), ink, 18, MiddleRight, true);
            Label(732, 234, 268, "师傅人工", ink);
            Label(1000, 234, 108, Yuan(site.LaborCostFen), ink, 18, MiddleRight, true);
            Box(Area(732, 262, 376, 34), paper, 4);
            Label(744, 279, 140, "砖格", muted, 14);
            Label(884, 279, 110, "施工时间", muted, 14, MiddleCenter);
            Label(994, 279, 102, "人工费", muted, 14, MiddleRight);
            var placements = site.Order.Placements;
            for (int i = 0; i < Rows * Columns; i++)
            {
                bool done = i < placements.Count;
                int row = done ? placements[i].Row : i / Columns;
                int column = done ? placements[i].Column : i % Columns;
                int y = 316 + i * 36;
                string position = (row == 0 ? "下排" : "上排") + "左中右"[column] + "格";
                Label(744, y, 140, $"{row * Columns + column + 1:00}   {position}", done ? ink : muted, 15);
                Label(884, y, 110, done ? $"第 {placements[i].Step} 步" : "未贴", done ? ink : muted, 15, MiddleCenter);
                Label(994, y, 102, done ? Yuan(placements[i].LaborFen) : "—", done ? ink : muted, 16, MiddleRight);
            }
            Box(Area(732, 522, 376, 1), rule);
            Label(732, 562, 160, "贴砖小计", ink, 19, bold: true);
            Label(892, 562, 216, $"¥ {Yuan(site.TotalFen)}", accent, 30, MiddleRight, true);
            Label(732, 604, 376, "配件已另付，不计入贴砖小计。", muted, 14);
        }

        private static string Yuan(int fen) => (fen / 100m).ToString("0.##");

        private void Button(Rect bounds, string text, bool primary)
        {
            bool hover = bounds.Contains(Event.current.mousePosition);
            Box(bounds, primary ? (hover ? ink : accent) : (hover ? tint : paper), 6);
            if (!primary)
                Box(bounds, hover ? accent : rule, 6, 1);
            Text(bounds, text, primary ? Color.white : accent, 17, MiddleCenter, true);
        }

        private void Box(Rect bounds, Color color, float radius = 0, float border = 0) =>
            GUI.DrawTexture(bounds, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color,
                border > 0 ? Mathf.Max(1, border * unit) : 0, radius * unit);

        private void Label(float x, float y, float width, string text, Color color, int size = 16,
            TextAnchor alignment = MiddleLeft, bool bold = false) =>
            Text(Area(x, y - size, width, size * 2), text, color, size, alignment, bold);

        private void Text(Rect bounds, string text, Color color, int size, TextAnchor alignment, bool bold)
        {
            style ??= new GUIStyle { font = FloorPlan.ChineseFont, clipping = TextClipping.Clip };
            style.alignment = alignment;
            style.normal.textColor = color;
            style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            style.fontSize = Mathf.Max(1, Mathf.RoundToInt(size * unit));
            content.text = text;
            float width = style.CalcSize(content).x;
            if (width > bounds.width)
                style.fontSize = Mathf.Max(1, Mathf.FloorToInt(style.fontSize * bounds.width / width));
            GUI.Label(bounds, content, style);
        }
    }
}
