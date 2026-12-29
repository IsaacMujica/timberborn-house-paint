using System.Collections.Generic;
using System.Linq;
using Timberborn.DwellingSystem;
using Timberborn.EntitySystem;
using Timberborn.SingletonSystem;

namespace HousePaint
{
    /// <summary>
    /// The beaver who has lived longest in a house chooses its paint, unless the player did, for the house or for its whole district. When that beaver leaves, the next one chooses.
    /// Houses report a change of residents, and are looked at once per frame, after everyone has moved.
    /// </summary>
    public sealed class ResidentsChoice : IUpdatableSingleton
    {
        private readonly EntityComponentRegistry _registry;
        private readonly HashSet<PaintedHouse> _changed = new HashSet<PaintedHouse>();

        public ResidentsChoice(EntityComponentRegistry registry) => _registry = registry;

        private bool _wasOn = true;

#if TEST_BUTTONS
        public void Toggle() => PaintSettings.ResidentsChoose = !PaintSettings.ResidentsChoose;
#endif

        public void ResidentsChanged(PaintedHouse house) => _changed.Add(house);

        public void UpdateSingleton()
        {
            var on = PaintSettings.ResidentsChoose;
            if (on && !_wasOn) _changed.UnionWith(_registry.GetEnabled<PaintedHouse>()); // they catch up with what they missed
            if (on != _wasOn) Log.Write($"residents choose: {on}");
            _wasOn = on;
            if (_changed.Count == 0) return;
            foreach (var house in _changed)
            {
                if (!house) continue;
                foreach (var resident in Residents(house.Dwelling)) resident.Settle(house.Dwelling);
                var district = house.District;
                if (house.Finished && !district) continue; // it reports again when it has one, and without one no painter comes
                if (district && district.Decided)
                {
                    house.SetByDistrict(district.PaintId);
                    continue;
                }

                var chooser = Chooser(house.Dwelling);
                if (on && chooser) house.SetByResident(chooser);
            }

            _changed.Clear();
        }

        /// <summary>Null for an empty house. Of beavers who moved in together, or before anybody counted, the oldest one chooses.</summary>
        public static Resident Chooser(Dwelling house) => Residents(house)
            .OrderBy(resident => resident.HomeSince).ThenBy(resident => resident.DayOfBirth).ThenBy(resident => resident.Id).FirstOrDefault();

        private static IEnumerable<Resident> Residents(Dwelling house) => house.AdultDwellers.Concat(house.ChildDwellers).Select(dweller => dweller.GetComponent<Resident>());
    }
}
