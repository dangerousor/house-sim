using System;
using System.Collections.Generic;
using static HouseSim.Simulation.TileGridDefinition;

namespace HouseSim.Simulation
{
    public enum WorkStatus { Unassigned, Working, WaitingForTiles, Complete }

    public readonly struct TilePlacement
    {
        public readonly int Column, Row, Step, LaborFen;
        public readonly string WorkerId;

        internal TilePlacement(int column, int row, int step, string workerId, int laborFen)
        {
            Column = column;
            Row = row;
            Step = step;
            WorkerId = workerId;
            LaborFen = laborFen;
        }
    }

    public sealed class TileOrder
    {
        public const int LaborPerTileFen = 500;
        private readonly List<TilePlacement> placements = new List<TilePlacement>(Rows * Columns);
        private readonly SiteState site;

        public string Id { get; }
        public string WallId { get; }
        public string WorkerId { get; private set; }
        public IReadOnlyList<TilePlacement> Placements { get; }
        public int CompletedCount => placements.Count;
        public int Remaining => Rows * Columns - CompletedCount;
        public WorkStatus Status => Remaining == 0 ? WorkStatus.Complete
            : WorkerId == null ? WorkStatus.Unassigned
            : site.TilesInStock == 0 ? WorkStatus.WaitingForTiles : WorkStatus.Working;

        internal TileOrder(SiteState site, string wallId)
        {
            this.site = site;
            WallId = wallId;
            Id = "tile:" + wallId;
            Placements = placements.AsReadOnly();
        }

        public bool IsPlaced(int column, int row)
        {
            foreach (var tile in placements)
                if (tile.Column == column && tile.Row == row)
                    return true;
            return false;
        }

        internal bool Assign(string workerId)
        {
            if (Status != WorkStatus.Unassigned || string.IsNullOrEmpty(workerId))
                return false;
            WorkerId = workerId;
            return true;
        }

        internal TilePlacement PlaceNext(int step)
        {
            if (Status != WorkStatus.Working)
                throw new InvalidOperationException("No work ready for " + Id);
            var tile = new TilePlacement(CompletedCount % Columns, CompletedCount / Columns, step, WorkerId, LaborPerTileFen);
            placements.Add(tile);
            return tile;
        }
    }
}
