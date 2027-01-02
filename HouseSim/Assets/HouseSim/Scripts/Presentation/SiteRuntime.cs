using HouseSim.Simulation;
using UnityEngine;

namespace HouseSim.Presentation
{
    [RequireComponent(typeof(FloorPlan))]
    public sealed class SiteRuntime : MonoBehaviour
    {
        [SerializeField] private TileSupply initialSupply = TileSupply.Split;
        [SerializeField, Min(.1f)] private float secondsPerStep = 3f;
        [SerializeField] private TileCell[] tiles;

        private readonly SchedulePanel panel = new SchedulePanel();
        private FloorPlan plan;
        private int shownCount = -1;

        public SiteState State { get; private set; }
        public bool ScheduleOpen { get; private set; } = true;

        public void BindTiles(TileCell[] cells) => tiles = cells;

        private void Awake()
        {
            plan = GetComponent<FloorPlan>();
            State = new SiteState(initialSupply, secondsPerStep);
            RefreshTiles();
        }

        private void Update()
        {
            State.Tick(Time.unscaledDeltaTime);
            RefreshTiles();
        }

        internal void SetScheduleOpen(bool open) => ScheduleOpen = open;

        internal bool WouldBlockPreview(System.Predicate<BoxCollider> blocked) =>
            System.Array.Exists(tiles, tile => !tile.gameObject.activeSelf && blocked(tile.GetComponent<BoxCollider>()));

        internal void RefreshTiles()
        {
            // 实铺与成品预览复用六个网格；预览开关只改变显示，不写入工单。
            int count = plan.ShowingSample ? tiles.Length : State.Order.CompletedCount;
            if (count == shownCount)
                return;
            foreach (var tile in tiles)
                tile.gameObject.SetActive(plan.ShowingSample || State.Order.IsPlaced(tile.Column, tile.Row));
            shownCount = count;
        }

        private void OnGUI()
        {
            if (ScheduleOpen)
                panel.Draw(State);
        }
    }
}
