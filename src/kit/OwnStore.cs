using System.Collections.Generic;
using Timberborn.Goods;
using Timberborn.InventorySystem;

namespace BuildingKit
{
    /// <summary>Gives a building a store of its own for a few goods, each with its own limit. Use it in the mod's
    /// IDedicatedDecoratorInitializer&lt;MyBuilding, Inventory&gt;.</summary>
    internal static class OwnStore
    {
        /// <summary>Haulers and the building's own workers may bring these goods, and only the building's own code takes them out.
        /// Leaves out goods that this faction, or this set of mods, doesn't have: the game would stop at an unknown good.</summary>
        /// <param name="name">Goes into saved towns, so it is for good. Start it with the mod's name.</param>
        internal static void Fill(InventoryInitializerFactory factory, IGoodService known, Inventory inventory, string name,
            IEnumerable<GoodAmount> limits, IGoodDisallower disallower = null)
        {
            var goods = new List<StorableGoodAmount>();
            var capacity = 0;
            foreach (var limit in limits)
            {
                if (limit.Amount <= 0 || !known.HasGood(limit.GoodId)) continue;
                goods.Add(new StorableGoodAmount(StorableGood.CreateAsGivable(limit.GoodId), limit.Amount));
                capacity += limit.Amount;
            }

            var initializer = factory.Create(inventory, capacity, name);
            initializer.AddAllowedGoods(goods);
            if (disallower != null) initializer.AddGoodDisallower(disallower);
            initializer.Initialize();
        }
    }
}
