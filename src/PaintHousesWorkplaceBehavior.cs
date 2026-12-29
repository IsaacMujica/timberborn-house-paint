using System.Collections.Generic;
using System.Linq;
using Timberborn.BaseComponentSystem;
using Timberborn.BehaviorSystem;
using Timberborn.Carrying;
using Timberborn.WorkSystem;

namespace HousePaint
{
    /// <summary>
    /// What a painter does next: finish the house it has paint for, start a new one, or bring paint to the hut. Works like the Builders' Hut.
    /// </summary>
    public sealed class PaintHousesWorkplaceBehavior : WorkplaceBehavior, IAwakableComponent
    {
        private PaintersHut _hut;

        public void Awake() => _hut = GetComponent<PaintersHut>();

        public override Decision Decide(BehaviorAgent agent)
        {
            var painter = agent.GetComponent<Painter>();
            List<PaintedHouse> free = null;
            if (!painter.HasJob)
            {
                free = _hut.FreeHouses();
                var house = _hut.NextHouse(free);
                if (house) painter.Start(_hut, house);
            }

            if (painter.HasJob)
            {
                free = null; // this house is taken now, or given up again
                var behavior = agent.GetComponent<PaintHouseBehavior>();
                var decision = behavior.Decide(agent);
                if (!decision.ShouldReleaseNow) return Decision.TransferNow(behavior, in decision);
            }

            var finder = agent.GetComponent<CarrierInventoryFinder>();
            // The game's own carrying takes over from here: the paint is reserved, and the beaver goes for it on its next turn.
            return _hut.MissingPaint(free ?? _hut.FreeHouses()).ToList().Any(paint => finder.TryCarryFromAnyInventoryLimited(paint.GoodId, _hut.Inventory, paint.Amount))
                ? Decision.ReleaseNextTick()
                : Decision.ReleaseNow();
        }
    }
}
