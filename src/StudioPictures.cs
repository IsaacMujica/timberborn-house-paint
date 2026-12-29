using System;
using System.Collections.Generic;
using System.Linq;
using Timberborn.BaseComponentSystem;
using Timberborn.BlockSystem;
using Timberborn.BlueprintSystem;
using Timberborn.Common;
using Timberborn.Emptying;
using Timberborn.EntitySystem;
using Timberborn.Goods;
using Timberborn.Hauling;
using Timberborn.InventorySystem;
using Timberborn.Persistence;
using Timberborn.TemplateInstantiation;
using Timberborn.WorldPersistence;

namespace HousePaint
{
    /// <summary>
    /// The pictures of a studio. Several visits together make one, of the kind whose paints they used most. It dries on the studio's rack until a
    /// hauler takes it to a gallery or a warehouse. With a full rack the visitors paint for fun only.
    /// </summary>
    public sealed class StudioPictures : BaseComponent, IAwakableComponent, IInitializableEntity, IFinishedStateListener, IPersistentEntity, IHaulBehaviorProvider
    {
        private static readonly ComponentKey PicturesKey = new ComponentKey("HousePaint.StudioPictures");
        private static readonly PropertyKey<int> VisitsKey = new PropertyKey<int>("Visits");
        private static readonly ListKey<string> UsedKey = new ListKey<string>("Used");

        private readonly IRandomNumberGenerator _random;
        private readonly List<string> _used = new List<string>();
        private EmptyOutputWorkplaceBehavior _takeAway;
        private SideParts _sides;

        public StudioPictures(IRandomNumberGenerator random) => _random = random;

        public Inventory Inventory { get; private set; }

        /// <summary>Pictures there is a place for.</summary>
        public int Places => _sides.Racks.Sum(rack => rack.Places);

        /// <summary>False while the racks are full.</summary>
        public bool Wanted => Inventory.TotalAmountInStock < Places;

        /// <summary>Visits that went into the next picture.</summary>
        public int Visits { get; private set; }

        public int VisitsPerPicture { get; private set; }

        public void InitializeInventory(Inventory inventory) => Inventory = inventory;

        public void Awake()
        {
            VisitsPerPicture = GetComponent<HousePaintStudioSpec>().VisitsPerPicture;
            _takeAway = GetComponent<EmptyOutputWorkplaceBehavior>();
            _sides = GetComponent<SideParts>();
        }

        public void InitializeEntity()
        {
            _sides.Changed += (_, __) => ShowRacks();
            Inventory.InventoryStockChanged += (_, __) => ShowRacks();
            ShowRacks();
        }

        public void OnEnterFinishedState() => Inventory.Enable();

        public void OnExitFinishedState() => Inventory.Disable();

        /// <summary>Someone has painted with this colour.</summary>
        public void Add(Paint paint)
        {
            _used.Add(paint.Id);
            Visits++;
            if (Visits < VisitsPerPicture) return;
            var best = PictureKind.All.Where(kind => Inventory.Gives(kind.GoodId)).GroupBy(kind => _used.Count(used => kind.Paints.Contains(used)))
                .OrderByDescending(group => group.Key).FirstOrDefault()?.ToList();
            Visits = 0;
            _used.Clear();
            if (best == null) return;
            var made = new GoodAmount(best[_random.Range(0, best.Count)].GoodId, 1);
            if (Inventory.HasUnreservedCapacity(made)) Inventory.GiveProduced(made);
        }

        public void GetWeightedBehaviors(IList<WeightedBehavior> weightedBehaviors)
        {
            if (!Inventory.Enabled || Inventory.IsEmpty || !Inventory.IsUnblocked) return;
            weightedBehaviors.Add(new WeightedBehavior(Math.Min(1f, Inventory.TotalAmountInStock / (float)Places), _takeAway));
        }

        public void Save(IEntitySaver entitySaver)
        {
            if (Visits == 0) return;
            var saver = entitySaver.GetComponent(PicturesKey);
            saver.Set(VisitsKey, Visits);
            saver.Set(UsedKey, _used);
        }

        public void Load(IEntityLoader entityLoader)
        {
            if (!entityLoader.TryGetComponent(PicturesKey, out var loader)) return;
            Visits = Math.Clamp(loader.Get(VisitsKey), 0, VisitsPerPicture - 1);
            _used.AddRange(loader.Get(UsedKey));
        }

        private void ShowRacks() => Rack.ShowStock(_sides.Racks, Inventory);
    }

    /// <summary>A store that haulers empty, the way they empty a workshop.</summary>
    public sealed class StudioPicturesInventory : IDedicatedDecoratorInitializer<StudioPictures, Inventory>
    {
        private const string InventoryName = "HousePaint.StudioPictures";

        private readonly IGoodService _goods;
        private readonly InventoryInitializerFactory _factory;

        public StudioPicturesInventory(IGoodService goods, InventoryInitializerFactory factory)
        {
            _goods = goods;
            _factory = factory;
        }

        public void Initialize(StudioPictures subject, Inventory decorator)
        {
            var initializer = _factory.Create(decorator, Room.MostPictures, InventoryName);
            initializer.AddAllowedGoods(PictureKind.All.Where(kind => _goods.HasGood(kind.GoodId))
                .Select(kind => new StorableGoodAmount(StorableGood.CreateAsTakeable(kind.GoodId), Room.MostPictures)));
            initializer.HasPublicOutput();
            initializer.Initialize();
            subject.InitializeInventory(decorator);
        }
    }
}
