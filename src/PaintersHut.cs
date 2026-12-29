using System.Collections.Generic;
using System.Linq;
using Timberborn.BaseComponentSystem;
using Timberborn.BlockSystem;
using Timberborn.BlueprintSystem;
using Timberborn.Buildings;
using Timberborn.EntitySystem;
using Timberborn.GameDistricts;
using Timberborn.Goods;
using Timberborn.InventorySystem;
using Timberborn.Navigation;
using Timberborn.TemplateInstantiation;
using Timberborn.TimeSystem;
using Timberborn.WorkSystem;
using UnityEngine;

namespace HousePaint
{
    /// <summary>What makes a building a Painter's Hut, and how its beavers put paint on a wall.</summary>
    public sealed record HousePaintPaintersHutSpec : ComponentSpec
    {
        /// <summary>Barrels of each colour that fit in the hut.</summary>
        [Serialize] public int CapacityPerPaint { get; init; }

        /// <summary>Hands or Tail: what gets dirty.</summary>
        [Serialize] public string PaintsWith { get; init; }

        /// <summary>A switch of the grown-up beaver's animations.</summary>
        [Serialize] public string Animation { get; init; }

        /// <summary>Tails work with the back to the wall.</summary>
        [Serialize] public bool BackToWall { get; init; }
    }

    /// <summary>Keeps some paint of each colour, and finds the next house for its painters.</summary>
    public sealed class PaintersHut : BaseComponent, IAwakableComponent, IInitializableEntity, IFinishedStateListener
    {
        private readonly PaintJobs _jobs;
        private readonly IDayNightCycle _clock;
        private DistrictBuilding _building;
        private Workplace _workplace;

        public PaintersHut(PaintJobs jobs, IDayNightCycle clock)
        {
            _jobs = jobs;
            _clock = clock;
        }

        public HousePaintPaintersHutSpec Spec { get; private set; }
        public Inventory Inventory { get; private set; }
        public Accessible Accessible { get; private set; }

        /// <summary>The choice for all houses of its district. Null without a district.</summary>
        public DistrictPaint District => _building.District ? _building.District.GetComponent<DistrictPaint>() : null;

        public IEnumerable<PaintedHouse> Waiting
        {
            get
            {
                var district = _building.District;
                return district ? _jobs.Waiting.Where(house => house && house.GetComponent<DistrictBuilding>().District == district) : Enumerable.Empty<PaintedHouse>();
            }
        }

        public void Awake()
        {
            Spec = GetComponent<HousePaintPaintersHutSpec>();
            _building = GetComponent<DistrictBuilding>();
            _workplace = GetComponent<Workplace>();
        }

        public void InitializeEntity()
        {
            Accessible = GetComponent<BuildingAccessible>().Accessible;
            _workplace.WorkerUnassigned += (_, change) => change.Worker.GetComponent<Painter>()?.GiveUp();
        }

        public void InitializeInventory(Inventory inventory) => Inventory = inventory;

        public void OnEnterFinishedState() => Inventory.Enable();

        public void OnExitFinishedState() => Inventory.Disable();

        /// <summary>The nearest house whose paint is in the hut. Houses the player decided come first.</summary>
        public PaintedHouse NextHouse(List<PaintedHouse> free) => free.Find(house => Inventory.AmountInStock(house.WantedPaint.GoodId) > 0);

        /// <summary>Barrels of each colour that free houses need and the hut doesn't have or expect, most urgent house first.</summary>
        public IEnumerable<GoodAmount> MissingPaint(List<PaintedHouse> free)
        {
            var needs = new Dictionary<string, int>();
            var order = new List<string>();
            foreach (var house in free)
            {
                var good = house.WantedPaint.GoodId;
                if (!needs.ContainsKey(good)) order.Add(good);
                needs[good] = needs.TryGetValue(good, out var sum) ? sum + house.PaintMissing : house.PaintMissing;
            }

            foreach (var good in order)
            {
                if (!Inventory.Takes(good)) continue;
                var missing = needs[good] - Inventory.AmountInStock(good) - Inventory.ReservedCapacity(good);
                if (missing > 0) yield return new GoodAmount(good, missing);
            }
        }

        /// <summary>The houses no painter works on, most urgent first.</summary>
        public List<PaintedHouse> FreeHouses()
        {
            var here = Transform.position;
            return Waiting.Where(house => !house.Painter && _clock.PartialDayNumber >= house.TryAgain)
                .OrderByDescending(house => house.ByPlayer).ThenBy(house => (house.Transform.position - here).sqrMagnitude).ToList();
        }
    }

    /// <summary>Gives the hut its store. Only its own painters fill and empty it.</summary>
    public sealed class PaintersHutInventory : IDedicatedDecoratorInitializer<PaintersHut, Inventory>
    {
        private const string InventoryName = "HousePaint.PaintersHut";

        private readonly IGoodService _goods;
        private readonly InventoryInitializerFactory _factory;

        public PaintersHutInventory(IGoodService goods, InventoryInitializerFactory factory)
        {
            _goods = goods;
            _factory = factory;
        }

        public void Initialize(PaintersHut subject, Inventory decorator)
        {
            var each = subject.GetComponent<HousePaintPaintersHutSpec>().CapacityPerPaint;
            var paints = Paint.All.Where(paint => _goods.HasGood(paint.GoodId)).ToList();
            var initializer = _factory.Create(decorator, each * paints.Count, InventoryName);
            initializer.AddAllowedGoods(paints.Select(paint => new StorableGoodAmount(StorableGood.CreateAsGivable(paint.GoodId), each)));
            initializer.Initialize();
            subject.InitializeInventory(decorator);
        }
    }
}
