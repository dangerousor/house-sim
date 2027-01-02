using System;
using System.Collections.Generic;

namespace HouseSim.Simulation
{
    public sealed class SiteState
    {
        public const int TilePriceFen = 1000;
        private readonly SiteClock clock;
        private readonly Delivery restock;
        private readonly List<TileOrder> orders = new List<TileOrder>();
        private readonly HashSet<string> busyWorkers = new HashSet<string>(StringComparer.Ordinal);

        public int Step { get; private set; }
        public int Speed => clock.Speed;
        public bool IsPaused => clock.IsPaused;
        public int TilesInStock { get; private set; }
        public int AccessoriesInStock { get; private set; }
        public int? RestockStep => restock != null && !restock.Received ? restock.DueStep : (int?)null;
        public IReadOnlyList<Delivery> Deliveries { get; }
        public int PurchasedTiles { get; }
        public int MaterialCostFen => PurchasedTiles * TilePriceFen;
        public int LaborCostFen { get; private set; }
        public int TotalFen => MaterialCostFen + LaborCostFen;
        public TileOrder Order { get; }

        public SiteState(TileSupply supply = TileSupply.Split, double secondsPerStep = 3)
        {
            clock = new SiteClock(secondsPerStep);
            Order = AddOrder(ApartmentLayout.Tiles.WallId);
            int count = TileGridDefinition.Columns * TileGridDefinition.Rows;
            TilesInStock = supply == TileSupply.Full ? count : 1;
            var deliveries = new List<Delivery> { new Delivery("fitting", MaterialKind.Accessory, 1, 2) };
            if (supply == TileSupply.Split)
            {
                restock = new Delivery("tile-balance", MaterialKind.Tile, count - TilesInStock, 3);
                deliveries.Add(restock);
            }
            Deliveries = deliveries.AsReadOnly();
            PurchasedTiles = TilesInStock + (restock?.Quantity ?? 0);
        }

        public void SetSpeed(int speed) => clock.SetSpeed(speed);
        public void TogglePause() => clock.TogglePause();
        public void Tick(double elapsedSeconds) => Advance(clock.Accumulate(elapsedSeconds));
        public bool DelegateOrder() => Order.Assign("tiler-01");

        internal TileOrder AddOrder(string wallId)
        {
            if (string.IsNullOrEmpty(wallId) || orders.Exists(item => item.WallId == wallId))
                throw new ArgumentException("A unique work area is required", nameof(wallId));
            var order = new TileOrder(this, wallId);
            orders.Add(order);
            orders.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            return order;
        }

        public void Advance(int steps)
        {
            if (steps < 0 || steps > int.MaxValue - Step)
                throw new ArgumentOutOfRangeException(nameof(steps));
            if (IsPaused)
                return;
            for (int i = 0; i < steps; i++)
            {
                Step++;
                foreach (var delivery in Deliveries)
                {
                    if (!delivery.Receive(Step))
                        continue;
                    if (delivery.Kind == MaterialKind.Tile)
                        TilesInStock += delivery.Quantity;
                    else
                        AccessoriesInStock += delivery.Quantity;
                }

                // 每格一步完成；在轮到下一张单前结清本格，不能共用最后一块砖。
                busyWorkers.Clear();
                foreach (var order in orders)
                {
                    if (order.Status != WorkStatus.Working || !busyWorkers.Add(order.WorkerId))
                        continue;
                    var tile = order.PlaceNext(Step);
                    TilesInStock--;
                    LaborCostFen += tile.LaborFen;
                }
            }
        }
    }
}
