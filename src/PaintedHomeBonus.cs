using BeaverKit;
using Timberborn.EnterableSystem;
using Timberborn.SingletonSystem;
using Timberborn.TimeSystem;

namespace HousePaint
{
    /// <summary>Beavers like to be at home in a painted house. Looks a few times an hour, and only at painted houses.</summary>
    public sealed class PaintedHomeBonus : IUpdatableSingleton
    {
        private const string Need = "HPPaintedHome";
        private const float PointsPerHour = 0.3f;
        private const float HoursBetweenLooks = 0.25f;

        private readonly PaintJobs _jobs;
        private readonly IDayNightCycle _clock;
        private float _lastLook;

        public PaintedHomeBonus(PaintJobs jobs, IDayNightCycle clock)
        {
            _jobs = jobs;
            _clock = clock;
        }

        public void UpdateSingleton()
        {
            var now = _clock.PartialDayNumber;
            if (now >= _lastLook && now < _lastLook + HoursBetweenLooks / 24f) return;
            _lastLook = now;
            if (!PaintSettings.PaintedHomeBonus) return;
            foreach (var house in _jobs.Painted)
            {
                foreach (var beaver in house.GetComponent<Enterable>().EnterersInside) Needs.Fill(beaver, Need, PointsPerHour * HoursBetweenLooks);
            }
        }
    }
}
