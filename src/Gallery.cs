using System;
using System.Collections.Generic;
using System.Linq;
using BuildingKit;
using Timberborn.BaseComponentSystem;
using Timberborn.BlockSystem;
using Timberborn.BlueprintSystem;
using Timberborn.Buildings;
using Timberborn.Common;
using Timberborn.EntitySystem;
using Timberborn.GameDistricts;
using Timberborn.Goods;
using Timberborn.Hauling;
using Timberborn.InventorySystem;
using Timberborn.Persistence;
using Timberborn.TemplateInstantiation;
using Timberborn.TickSystem;
using Timberborn.TimeSystem;
using Timberborn.Workshops;
using Timberborn.WorldPersistence;
using UnityEngine;

namespace HousePaint
{
    /// <summary>A building that shows pictures in frames.</summary>
    public sealed record HousePaintGallerySpec : ComponentSpec
    {
        /// <summary>The empty children of the finished model where a picture hangs, by the start of their names.</summary>
        [Serialize] public string FrameKeyword { get; init; }

        [Serialize] public float PictureWidth { get; init; }

        [Serialize] public float PictureHeight { get; init; }

        /// <summary>How long a picture hangs before its paint is gone.</summary>
        [Serialize] public float DaysPerPicture { get; init; }
    }

    /// <summary>
    /// Hangs up the pictures that haulers bring and takes each one down after its days, also in the frames beside it. One picture opens the
    /// building, and every further one makes a visit work faster. The spare ones wait on its racks.
    /// </summary>
    public sealed class Gallery : TickableComponent, IAwakableComponent, IInitializableEntity, IFinishedStateListener, IPersistentEntity, IBuildingEfficiencyProvider
    {
        private static readonly ComponentKey GalleryKey = new ComponentKey("HousePaint.Gallery");

        private readonly PictureSheets _sheets;
        private readonly IDayNightCycle _clock;
        private readonly IRandomNumberGenerator _random;
        private readonly List<PictureFrame> _frames = new List<PictureFrame>();
        private readonly List<Hanging> _loaded = new List<Hanging>();
        private StoreLimits _limits;
        private SideParts _sides;

        public Gallery(PictureSheets sheets, IDayNightCycle clock, IRandomNumberGenerator random)
        {
            _sheets = sheets;
            _clock = clock;
            _random = random;
        }

        public Inventory Inventory { get; private set; }

        public int Frames => _frames.Count + _sides.Frames.Count;

        public IEnumerable<Hanging> Pictures => AllFrames.Select(frame => frame.Picture).Where(picture => picture != null);

        /// <summary>Pictures there is a place for, besides the ones that hang.</summary>
        public int SparePlaces => _sides.Racks.Sum(rack => rack.Places);

        /// <summary>Whether each kind of picture this faction makes hangs here at least once.</summary>
        public bool ShowsEveryKind
        {
            get
            {
                foreach (var good in Inventory.InputGoods)
                {
                    if (!Shows(good)) return false;
                }

                return true;
            }
        }

        public bool CanUse => Efficiency > 0f;

        public float Efficiency
        {
            get
            {
                var hanging = 0; // asked for every visitor, so without lists
                foreach (var frame in _frames) hanging += frame.Picture == null ? 0 : 1;
                foreach (var side in _sides.Frames) hanging += side && side.Frame?.Picture != null ? 1 : 0;
                return hanging;
            }
        }

        private IEnumerable<PictureFrame> AllFrames => _frames.Concat(_sides.Frames.Where(side => side && side.Frame != null).Select(side => side.Frame));

        public void Awake()
        {
            _sides = GetComponent<SideParts>();
            DisableComponent();
        }

        public void InitializeInventory(Inventory inventory, StoreLimits limits)
        {
            Inventory = inventory;
            _limits = limits;
        }

        public void InitializeEntity()
        {
            var spec = GetComponent<HousePaintGallerySpec>();
            var size = new Vector2(spec.PictureWidth, spec.PictureHeight);
            _frames.AddRange(PictureFrame.Spots(this, spec.FrameKeyword).Select(spot => new PictureFrame(spot, this, size, _sheets)));
            for (var index = 0; index < _loaded.Count && index < _frames.Count; index++) _frames[index].Show(_loaded[index]);
            _loaded.Clear();
            _sides.Changed += (_, __) =>
            {
                _limits.Set(SparePlaces / Math.Max(1, Inventory.InputGoods.Count));
                ShowRacks();
            };
            Inventory.InventoryStockChanged += (_, __) => ShowRacks();
            ShowRacks();
        }

        public void OnEnterFinishedState()
        {
            EnableComponent();
            Inventory.Enable();
        }

        public void OnExitFinishedState()
        {
            Inventory.Disable();
            DisableComponent();
        }

        public override void Tick()
        {
            var now = _clock.PartialDayNumber;
            foreach (var frame in _frames)
            {
                if (frame.Picture != null && now >= frame.Picture.Until) frame.Show(null);
                if (frame.Picture == null && Inventory.HasAnyUnreservedStock) HangNew(frame, now);
            }

            foreach (var side in _sides.Frames)
            {
                if (side && side.Enabled && side.Frame.Picture == null && Inventory.HasAnyUnreservedStock) HangNew(side.Frame, now);
            }
        }

        public void Save(IEntitySaver entitySaver)
        {
            var pictures = _frames.Select(frame => frame.Picture).Where(picture => picture != null).ToList(); // each frame beside it saves its own
            if (pictures.Count > 0) HangingList.Save(entitySaver.GetComponent(GalleryKey), pictures);
        }

        public void Load(IEntityLoader entityLoader)
        {
            if (entityLoader.TryGetComponent(GalleryKey, out var loader)) _loaded.AddRange(HangingList.Load(loader));
        }

        /// <summary>A kind that doesn't hang yet comes first, and so does a design.</summary>
        private void HangNew(PictureFrame frame, float now)
        {
            var stock = PictureKind.All.Where(kind => Inventory.UnreservedAmountInStock(kind.GoodId) > 0).ToList();
            if (stock.Count == 0) return;
            var hanging = Pictures.ToList();
            var kinds = Preferred(stock, kind => hanging.All(picture => picture.Kind != kind));
            var kind = kinds[_random.Range(0, kinds.Count)];
            var designs = Preferred(Enumerable.Range(0, PictureKind.Designs).ToList(), design => hanging.All(picture => picture.Kind != kind || picture.Design != design));
            Inventory.TakeConsumed(new GoodAmount(kind.GoodId, 1));
            frame.Show(new Hanging(kind, designs[_random.Range(0, designs.Count)], now + GetComponent<HousePaintGallerySpec>().DaysPerPicture));
        }

        private static List<T> Preferred<T>(List<T> all, Func<T, bool> better)
        {
            var best = all.Where(better).ToList();
            return best.Count > 0 ? best : all;
        }

        private bool Shows(string goodId)
        {
            foreach (var frame in _frames)
            {
                if (frame.Picture?.Kind.GoodId == goodId) return true;
            }

            foreach (var side in _sides.Frames)
            {
                if (side && side.Frame?.Picture?.Kind.GoodId == goodId) return true;
            }

            return false;
        }

        private void ShowRacks() => Rack.ShowStock(_sides.Racks, Inventory);
    }

    /// <summary>Spare pictures of every kind, as many as stand on the racks of the gallery and beside it.</summary>
    public sealed class GalleryInventory : IDedicatedDecoratorInitializer<Gallery, Inventory>
    {
        private const string InventoryName = "HousePaint.Gallery";

        private readonly IGoodService _goods;
        private readonly InventoryInitializerFactory _factory;

        public GalleryInventory(IGoodService goods, InventoryInitializerFactory factory)
        {
            _goods = goods;
            _factory = factory;
        }

        public void Initialize(Gallery subject, Inventory decorator)
        {
            var kinds = PictureKind.All.Select(kind => kind.GoodId).Where(_goods.HasGood).ToList();
            var limits = new StoreLimits(kinds);
            OwnStore.Fill(_factory, _goods, decorator, InventoryName, kinds.Select(kind => new GoodAmount(kind, Room.MostPictures / kinds.Count)), limits);
            subject.InitializeInventory(decorator, limits);
        }
    }

    /// <summary>The game's own warnings: no picture anywhere, and nobody to bring one.</summary>
    public sealed class GalleryStatus : BaseComponent, IFinishedStateListener
    {
        public void OnEnterFinishedState()
        {
            GetComponent<LackOfResourcesStatus>().Initialize(NoPictures);
            GetComponent<NoHaulingPostStatus>().Initialize(() => true);
        }

        public void OnExitFinishedState()
        {
            GetComponent<LackOfResourcesStatus>().Disable();
            GetComponent<NoHaulingPostStatus>().Disable();
        }

        private bool NoPictures()
        {
            var gallery = GetComponent<Gallery>();
            var district = GetComponent<DistrictBuilding>().District;
            if (gallery.CanUse || !district) return false;
            var stores = district.GetComponent<DistrictInventoryRegistry>();
            foreach (var good in gallery.Inventory.InputGoods)
            {
                if (stores.ActiveInventoriesWithStock(good).Count > 0) return false;
            }

            return true;
        }
    }
}
