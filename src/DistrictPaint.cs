using System.Linq;
using Timberborn.BaseComponentSystem;
using Timberborn.EntitySystem;
using Timberborn.GameDistricts;
using Timberborn.Persistence;
using Timberborn.WorldPersistence;

namespace HousePaint
{
    /// <summary>
    /// One choice for all houses of a district that the player didn't decide one by one: a colour, no paint, or let the residents choose, which is
    /// how every district begins. Chosen in the window of a Painter's Hut.
    /// </summary>
    public sealed class DistrictPaint : BaseComponent, IPersistentEntity
    {
        private static readonly ComponentKey DistrictKey = new ComponentKey("HousePaint.DistrictPaint");
        private static readonly PropertyKey<string> PaintKey = new PropertyKey<string>("Paint");

        private readonly ResidentsChoice _residents;
        private readonly EntityComponentRegistry _registry;

        public DistrictPaint(ResidentsChoice residents, EntityComponentRegistry registry)
        {
            _residents = residents;
            _registry = registry;
        }

        /// <summary>False while the residents choose.</summary>
        public bool Decided { get; private set; }

        /// <summary>The colour for all houses, or null for no paint.</summary>
        public string PaintId { get; private set; }

        public void Decide(string paint) => Change(true, paint);

        public void LeaveToResidents() => Change(false, null);

        public void Save(IEntitySaver entitySaver)
        {
            if (Decided) entitySaver.GetComponent(DistrictKey).Set(PaintKey, PaintId ?? "");
        }

        public void Load(IEntityLoader entityLoader)
        {
            if (!entityLoader.TryGetComponent(DistrictKey, out var loader)) return;
            var saved = loader.Get(PaintKey);
            PaintId = Paint.Find(saved)?.Id;
            Decided = saved == "" || PaintId != null; // a colour this version doesn't know leaves it to the residents
        }

        private void Change(bool decided, string paint)
        {
            Decided = decided;
            PaintId = paint;
            foreach (var house in _registry.GetEnabled<PaintedHouse>().Where(house => house.District == this)) _residents.ResidentsChanged(house);
        }
    }
}
