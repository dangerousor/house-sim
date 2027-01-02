using System;

namespace HouseSim.Simulation
{
    public sealed class SiteClock
    {
        private readonly double secondsPerStep;
        private double fraction;
        private int resumeSpeed = 1;

        public int Speed { get; private set; }
        public bool IsPaused => Speed == 0;

        public SiteClock(double secondsPerStep)
        {
            if (secondsPerStep <= 0 || double.IsNaN(secondsPerStep) || double.IsInfinity(secondsPerStep))
                throw new ArgumentOutOfRangeException(nameof(secondsPerStep));
            this.secondsPerStep = secondsPerStep;
        }

        public void SetSpeed(int speed)
        {
            if (speed != 0 && speed != 1 && speed != 4)
                throw new ArgumentOutOfRangeException(nameof(speed));
            if (speed != 0)
                resumeSpeed = speed;
            Speed = speed;
        }

        public void TogglePause() => SetSpeed(IsPaused ? resumeSpeed : 0);

        public int Accumulate(double elapsedSeconds)
        {
            if (IsPaused)
                return 0;
            if (elapsedSeconds < 0 || double.IsNaN(elapsedSeconds) || double.IsInfinity(elapsedSeconds))
                throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));

            double total = fraction + elapsedSeconds * Speed / secondsPerStep;
            int steps = checked((int)Math.Floor(total + 1e-9));
            fraction = Math.Max(0, total - steps);
            return steps;
        }
    }

    public enum MaterialKind { Tile, Accessory }
    public enum TileSupply { Split, Full, NoRestock }

    public sealed class Delivery
    {
        public string Id { get; }
        public MaterialKind Kind { get; }
        public int Quantity { get; }
        public int DueStep { get; }
        public bool Received { get; private set; }

        internal Delivery(string id, MaterialKind kind, int quantity, int dueStep)
        {
            Id = id;
            Kind = kind;
            Quantity = quantity;
            DueStep = dueStep;
        }

        internal bool Receive(int step)
        {
            if (Received || step < DueStep)
                return false;
            Received = true;
            return true;
        }
    }
}
