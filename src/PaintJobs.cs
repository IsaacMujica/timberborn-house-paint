using System.Collections.Generic;
using Timberborn.EntitySystem;
using Timberborn.SingletonSystem;

namespace HousePaint
{
    /// <summary>
    /// The houses that wait for paint, and those that show some. Painters and the bonus of a painted home look only at these, so a town pays for
    /// what it uses.
    /// </summary>
    public sealed class PaintJobs
    {
        private readonly HashSet<PaintedHouse> _waiting = new HashSet<PaintedHouse>();
        private readonly HashSet<PaintedHouse> _painted = new HashSet<PaintedHouse>();

        public IReadOnlyCollection<PaintedHouse> Waiting => _waiting;
        public IReadOnlyCollection<PaintedHouse> Painted => _painted;

        public void Update(PaintedHouse house)
        {
            Keep(_waiting, house, house.WantsPaint);
            Keep(_painted, house, house.Finished && house.ShownId != null);
        }

        public void Forget(PaintedHouse house)
        {
            _waiting.Remove(house);
            _painted.Remove(house);
        }

        private static void Keep(HashSet<PaintedHouse> houses, PaintedHouse house, bool wanted)
        {
            if (wanted) houses.Add(house);
            else houses.Remove(house);
        }
    }

    /// <summary>Shows or hides all paint when the player turns the main switch.</summary>
    public sealed class PaintSwitch : IUpdatableSingleton
    {
        private readonly EntityComponentRegistry _registry;
        private bool _wasOn = PaintSettings.On;

        public PaintSwitch(EntityComponentRegistry registry) => _registry = registry;

        public void UpdateSingleton()
        {
            if (_wasOn == PaintSettings.On) return;
            _wasOn = PaintSettings.On;
            foreach (var house in _registry.GetEnabled<PaintedHouse>()) house.Switched();
        }
    }
}
