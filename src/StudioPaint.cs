using System;
using System.Collections.Generic;
using System.Linq;
using BuildingKit;
using Timberborn.BaseComponentSystem;
using Timberborn.BlockSystem;
using Timberborn.Buildings;
using Timberborn.Common;
using Timberborn.EntitySystem;
using Timberborn.GameDistricts;
using Timberborn.Goods;
using Timberborn.InventorySystem;
using Timberborn.Localization;
using Timberborn.Persistence;
using Timberborn.StatusSystem;
using Timberborn.TemplateInstantiation;
using Timberborn.TickSystem;
using Timberborn.WorldPersistence;

namespace HousePaint
{
    /// <summary>
    /// The paint of a studio: haulers bring barrels of every colour, visitors open one and use it up in portions. The tanks show what is left,
    /// open barrels included. One colour is enough to open the studio.
    /// </summary>
    public sealed class StudioPaint : TickableComponent, IAwakableComponent, IInitializableEntity, IFinishedStateListener, IPersistentEntity, IBuildingEfficiencyProvider
    {
        public const int PortionsPerBarrel = 24;
        private const float FavouriteChance = 0.5f;
        private const float HoursBeforeWarning = 3f;
        private static readonly ComponentKey StudioKey = new ComponentKey("HousePaint.Studio");
        private static readonly ListKey<string> OpenPaintsKey = new ListKey<string>("OpenPaints");
        private static readonly ListKey<int> OpenPortionsKey = new ListKey<int>("OpenPortions");

        private readonly IRandomNumberGenerator _random;
        private readonly ILoc _loc;
        private readonly Dictionary<Paint, int> _open = new Dictionary<Paint, int>();
        private List<Paint> _paints = new List<Paint>();
        private StoreLimits _limits;
        private SideParts _sides;
        private DistrictBuilding _building;
        private StatusToggle _noPaint;

        public StudioPaint(IRandomNumberGenerator random, ILoc loc)
        {
            _random = random;
            _loc = loc;
        }

        public Inventory Inventory { get; private set; }

        /// <summary>The colours this town knows, in the order of the tanks.</summary>
        public IReadOnlyList<Paint> Paints => _paints;

        /// <summary>Barrels of each colour there is room for.</summary>
        public int BarrelsPerPaint => _sides.Tanks.Sum(tanks => tanks.BarrelsPerPaint);

        public bool CanUse
        {
            get
            {
                foreach (var paint in _paints) // asked for every visitor, so without lists
                {
                    if (Has(paint)) return true;
                }

                return false;
            }
        }

        public float Efficiency => CanUse ? 1f : 0f;

        public void InitializeInventory(Inventory inventory, StoreLimits limits)
        {
            Inventory = inventory;
            _limits = limits;
            _paints = Paint.All.Where(paint => inventory.Takes(paint.GoodId)).ToList();
        }

        public void Awake()
        {
            _sides = GetComponent<SideParts>();
            _building = GetComponent<DistrictBuilding>();
            DisableComponent();
        }

        public void InitializeEntity()
        {
            _noPaint = StatusToggle.CreateNormalStatusWithAlert("LackOfResources", _loc.T("HousePaint.Studio.NoPaint"), _loc.T("HousePaint.Studio.NoPaint.Short"), HoursBeforeWarning);
            GetComponent<StatusSubject>().RegisterStatus(_noPaint);
            _sides.Changed += (_, __) =>
            {
                _limits.Set(BarrelsPerPaint);
                ShowTanks();
            };
            Inventory.InventoryStockChanged += (_, __) => ShowTanks();
            ShowTanks();
        }

        public void OnEnterFinishedState()
        {
            EnableComponent();
            Inventory.Enable();
        }

        public void OnExitFinishedState()
        {
            _noPaint?.Deactivate();
            Inventory.Disable();
            DisableComponent();
        }

        public override void Tick()
        {
            var missing = !CanUse && NoneInDistrict();
            if (missing) _noPaint.Activate();
            else _noPaint.Deactivate();
        }

        /// <summary>Barrels of this colour, a part of one for the open barrel.</summary>
        public float Amount(Paint paint) => Inventory.AmountInStock(paint.GoodId) + Open(paint) / (float)PortionsPerBarrel;

        /// <summary>Half of the visitors take their favourite when it is there. All others take any colour. Null when there is no paint.</summary>
        public Paint Choose(string favourite)
        {
            var here = _paints.Where(Has).ToList();
            if (here.Count == 0) return null;
            var best = here.Find(paint => paint.Id == favourite);
            return best != null && _random.Range(0f, 1f) < FavouriteChance ? best : here[_random.Range(0, here.Count)];
        }

        /// <summary>Opens a new barrel when the old one doesn't have enough. The last drops of a colour are enough for one beaver.</summary>
        public void Use(Paint paint, int portions)
        {
            if (Open(paint) < portions && Inventory.UnreservedAmountInStock(paint.GoodId) > 0)
            {
                _open[paint] = Open(paint) + PortionsPerBarrel;
                Inventory.TakeConsumed(new GoodAmount(paint.GoodId, 1));
            }

            _open[paint] = Math.Max(0, Open(paint) - portions);
            ShowTanks();
        }

        public void Save(IEntitySaver entitySaver)
        {
            var open = _open.Where(pair => pair.Value > 0).ToList();
            if (open.Count == 0) return;
            var saver = entitySaver.GetComponent(StudioKey);
            saver.Set(OpenPaintsKey, open.Select(pair => pair.Key.Id).ToList());
            saver.Set(OpenPortionsKey, open.Select(pair => pair.Value).ToList());
        }

        public void Load(IEntityLoader entityLoader)
        {
            if (!entityLoader.TryGetComponent(StudioKey, out var loader)) return;
            var paints = loader.Get(OpenPaintsKey);
            var portions = loader.Get(OpenPortionsKey);
            for (var index = 0; index < paints.Count && index < portions.Count; index++)
            {
                if (Paint.Find(paints[index]) is { } paint) _open[paint] = Math.Clamp(portions[index], 0, 2 * PortionsPerBarrel);
            }
        }

        private int Open(Paint paint) => _open.TryGetValue(paint, out var portions) ? portions : 0;

        private bool Has(Paint paint) => Open(paint) > 0 || Inventory.UnreservedAmountInStock(paint.GoodId) > 0;

        private void ShowTanks()
        {
            foreach (var paint in _paints)
            {
                var left = Amount(paint);
                foreach (var tanks in _sides.Tanks) left = tanks.Show(paint, left);
            }
        }

        private bool NoneInDistrict()
        {
            var district = _building.District;
            if (!district) return false;
            var stores = district.GetComponent<DistrictInventoryRegistry>();
            foreach (var paint in _paints)
            {
                if (stores.ActiveInventoriesWithStock(paint.GoodId).Count > 0) return false;
            }

            return true;
        }
    }

    /// <summary>Barrels of every colour, as many as the studio and the tanks beside it can show.</summary>
    public sealed class StudioPaintInventory : IDedicatedDecoratorInitializer<StudioPaint, Inventory>
    {
        private const string InventoryName = "HousePaint.StudioPaint";

        private readonly IGoodService _goods;
        private readonly InventoryInitializerFactory _factory;

        public StudioPaintInventory(IGoodService goods, InventoryInitializerFactory factory)
        {
            _goods = goods;
            _factory = factory;
        }

        public void Initialize(StudioPaint subject, Inventory decorator)
        {
            var most = subject.GetComponent<HousePaintTanksSpec>().BarrelsPerPaint + Room.PartsOfAKind * Room.BarrelsPerSideTank;
            var paints = Paint.All.Select(paint => paint.GoodId).Where(_goods.HasGood).ToList();
            var limits = new StoreLimits(paints);
            OwnStore.Fill(_factory, _goods, decorator, InventoryName, paints.Select(paint => new GoodAmount(paint, most)), limits);
            subject.InitializeInventory(decorator, limits);
        }
    }
}
