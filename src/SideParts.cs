using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using BuildingKit;
using Timberborn.BaseComponentSystem;
using Timberborn.BlockSystem;
using Timberborn.BlueprintSystem;
using Timberborn.InventorySystem;
using Timberborn.TickSystem;

namespace HousePaint
{
    /// <summary>A part that stands against a studio or a gallery and gives it another shower, more paint, or more pictures.</summary>
    public sealed record HousePaintSidePartSpec : ComponentSpec, IAttachedPartSpec
    {
        [Serialize] public ImmutableArray<string> MainBuildings { get; init; }

        [Serialize] public int MostPerBuilding { get; init; }

        public IReadOnlyCollection<string> MainTemplates => MainBuildings;
        public int MaxGround => int.MaxValue;
        public int MaxUpper => 0;
        public int MaxTotal => int.MaxValue;
        public int MaxPerKind => MostPerBuilding;
        public bool OnMainRoof => false;
        public int FloorLimit => 0;
        public string RefusalLocKey => "HousePaint.SidePart.Refused";
    }

    /// <summary>What a building has itself and what a part beside it can add.</summary>
    internal interface IExtension
    {
        /// <summary>It no longer belongs to the building that filled it.</summary>
        void Clear();
    }

    /// <summary>The most a store can ever grow to. The game fixes the size of a store when it loads; <see cref="StoreLimits"/> keeps to the real room.</summary>
    internal static class Room
    {
        public const int PartsOfAKind = 2;
        public const int PicturesPerRack = 6;
        public const int BarrelsPerSideTank = 10;
        public const int MostPictures = PicturesPerRack * (1 + PartsOfAKind);
    }

    /// <summary>The showers, tanks, racks and frames of a studio or gallery, its own ones first and then those of the parts beside it.</summary>
    public sealed class SideParts : TickableComponent, IAwakableComponent, IFinishedStateListener
    {
        private readonly List<IExtension> _found = new List<IExtension>();
        private IReadOnlyList<AttachedPart> _parts;
        private AttachedMain _main;

        public IReadOnlyList<Shower> Showers { get; private set; }
        public IReadOnlyList<Tanks> Tanks { get; private set; }
        public IReadOnlyList<Rack> Racks { get; private set; }
        public IReadOnlyList<SideFrame> Frames { get; private set; }

        /// <summary>False until all buildings of a loaded town are there. For a town that loads that is before its first tick, so the windows are right in a paused game too.</summary>
        public bool Known { get; private set; }

        public event EventHandler Changed;

        public void Awake()
        {
            _main = GetComponent<AttachedMain>();
            Collect(Array.Empty<AttachedPart>());
            _main.PartsChanged += (_, __) =>
            {
                if (Enabled && !Known) TakeParts();
            };
            DisableComponent();
        }

        public void OnEnterFinishedState() => EnableComponent();

        public void OnExitFinishedState()
        {
            Collect(Array.Empty<AttachedPart>());
            _parts = null;
            DisableComponent();
        }

        public override void Tick() => TakeParts();

        private void TakeParts()
        {
            var parts = _main.Parts; // the same list until something changes
            if (ReferenceEquals(parts, _parts)) return;
            _parts = parts;
            Collect(parts);
            Known = true;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void Collect(IReadOnlyList<AttachedPart> parts)
        {
            Showers = Find<Shower>(parts);
            Tanks = Find<Tanks>(parts);
            Racks = Find<Rack>(parts);
            Frames = Find<SideFrame>(parts);
            var now = Showers.Cast<IExtension>().Concat(Tanks).Concat(Racks).Concat(Frames).ToList();
            foreach (var gone in _found.Except(now))
            {
                if ((BaseComponent)gone) gone.Clear();
            }

            _found.Clear();
            _found.AddRange(now);
        }

        private List<T> Find<T>(IReadOnlyList<AttachedPart> parts) where T : BaseComponent
        {
            var found = parts.Select(part => part.GetComponent<T>()).Where(part => part).ToList();
            if (GetComponent<T>() is { } own && own) found.Insert(0, own);
            return found;
        }
    }

    /// <summary>Lets a store take only as much as there is room for now. Until the parts beside the building are known everything stays.</summary>
    public sealed class StoreLimits : IGoodDisallower
    {
        private readonly IReadOnlyList<string> _goods;
        private int _each = int.MaxValue;

        public StoreLimits(IReadOnlyList<string> goods) => _goods = goods;

        public event EventHandler<DisallowedGoodsChangedEventArgs> DisallowedGoodsChanged;

        public int AllowedAmount(string goodId) => _each;

        public void Set(int each)
        {
            if (each == _each) return;
            _each = each;
            foreach (var good in _goods) DisallowedGoodsChanged?.Invoke(this, new DisallowedGoodsChangedEventArgs(good));
        }
    }
}
