using UnityEngine;
using HouseSim.Simulation;

namespace HouseSim.Presentation
{
    public sealed class SiteFocus : MonoBehaviour
    {
        private static readonly Color accent = new Color32(110, 255, 230, 255);
        private static readonly Color panel = new Color32(14, 31, 37, 215);
        private Camera eye;
        private FloorPlan plan;
        private SiteWalker walker;
        private SiteRuntime site;
        private GUIStyle label;
        private int lastStep;
        private string deliveryNotice;
        private float noticeUntil;

        public TileCell Target { get; private set; }

        private void Awake()
        {
            eye = GetComponentInChildren<Camera>();
            plan = GetComponent<FloorPlan>();
            walker = GetComponent<SiteWalker>();
            site = GetComponent<SiteRuntime>();
        }

        private void LateUpdate()
        {
            Target = null;
            var state = site.State;
            if (lastStep != state.Step)
            {
                string notice = null;
                foreach (var delivery in state.Deliveries)
                {
                    if (!delivery.Received || delivery.DueStep <= lastStep)
                        continue;
                    string item = delivery.Kind == MaterialKind.Tile ? $"墙砖 {delivery.Quantity} 块" : $"配件 {delivery.Quantity} 件";
                    notice = notice == null ? item : $"{notice}、{item}";
                }
                if (notice != null)
                {
                    deliveryNotice = $"{notice} 已入库";
                    noticeUntil = Time.unscaledTime + 2f;
                }
                lastStep = state.Step;
            }
            if (!plan.IsOpen && !site.ScheduleOpen && Physics.Raycast(eye.transform.position, eye.transform.forward, out var hit, 5f))
                Target = hit.collider.GetComponent<TileCell>();
        }

        private void OnGUI()
        {
            if (plan.IsOpen || site.ScheduleOpen || Event.current.type != EventType.Repaint)
                return;

            label ??= new GUIStyle { font = FloorPlan.ChineseFont, alignment = TextAnchor.MiddleCenter };
            label.normal.textColor = Color.white;
            float unit = Mathf.Clamp(Mathf.Min(Screen.width / 1200f, Screen.height / 700f), .7f, 2f);
            label.fontSize = Mathf.RoundToInt(16 * unit);
            var center = new Vector2(Screen.width, Screen.height) * .5f;
            Color original = GUI.color;
            if (Target != null)
            {
                Vector2 lowerLeft = Corner(-.5f, -.5f);
                Vector2 lowerRight = Corner(.5f, -.5f);
                Vector2 upperRight = Corner(.5f, .5f);
                Vector2 upperLeft = Corner(-.5f, .5f);
                Edge(lowerLeft, lowerRight, unit);
                Edge(lowerRight, upperRight, unit);
                Edge(upperRight, upperLeft, unit);
                Edge(upperLeft, lowerLeft, unit);
                float bottom = Mathf.Max(lowerLeft.y, lowerRight.y);
                float captionTop = Mathf.Clamp(bottom + 10 * unit, center.y + 20 * unit, Screen.height - 102 * unit);
                Caption(center.x, captionTop, 226 * unit, 34 * unit,
                    $"{Target.Label} · {(plan.ShowingSample ? "样板" : "师傅已贴")}");
            }
            Draw(new Rect(center.x - 4, center.y - 4, 8, 8), panel, 4);
            Draw(new Rect(center.x - 2, center.y - 2, 4, 4), Target ? accent : Color.white, 2);
            string stance = walker.IsCrouching ? "站起" : "蹲下";
            string torch = walker.TorchOn ? "关灯" : "手电";
            var state = site.State;
            var order = state.Order;
            string work = order.Status switch
            {
                WorkStatus.Unassigned => "未委派",
                WorkStatus.Complete => "已完工",
                WorkStatus.WaitingForTiles => "师傅等砖",
                _ => state.IsPaused ? "师傅待工" : "师傅施工"
            };
            string speed = state.IsPaused ? "暂停" : $"{state.Speed}×";
            string mode = plan.ShowingSample ? "样板预览 · 实铺" : "卫 B";
            Caption(center.x, 16 * unit, Mathf.Min(Screen.width - 8, 432 * unit), 34 * unit,
                $"第 {state.Step} 步  ·  {speed}     {mode}  {order.CompletedCount}/{TileGridDefinition.Rows * TileGridDefinition.Columns}  ·  {work}");
            if (Time.unscaledTime < noticeUntil)
                Caption(center.x, 56 * unit, Mathf.Min(Screen.width - 8, 268 * unit), 32 * unit, deliveryNotice);
            string hint = Cursor.lockState == CursorLockMode.Locked
                ? $"WASD  移动     Ctrl  {stance}     F  {torch}     M  图纸     Tab  日程" : "点击画面控制视角    ·    Tab  日程";
            Caption(center.x, Screen.height - 58 * unit, Mathf.Min(Screen.width - 8, 496 * unit), 36 * unit, hint);
            GUI.color = original;
        }

        private Vector2 Corner(float horizontal, float vertical)
        {
            var position = Target.transform.TransformPoint(horizontal, vertical, -.5f);
            var screen = eye.WorldToScreenPoint(position);
            return new Vector2(screen.x, Screen.height - screen.y);
        }

        private static void Edge(Vector2 start, Vector2 end, float unit)
        {
            var previous = GUI.matrix;
            var delta = end - start;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, start);
            Draw(new Rect(start.x, start.y - 2 * unit, delta.magnitude, 4 * unit), panel, 0);
            Draw(new Rect(start.x, start.y - unit, delta.magnitude, 2 * unit), accent, 0);
            GUI.matrix = previous;
        }

        private void Caption(float middle, float top, float width, float height, string text)
        {
            var bounds = new Rect(middle - width / 2, top, width, height);
            Draw(bounds, panel, height * .25f);
            GUI.Label(bounds, text, label);
        }

        private static void Draw(Rect bounds, Color color, float radius)
        {
            GUI.DrawTexture(bounds, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius);
        }
    }
}
