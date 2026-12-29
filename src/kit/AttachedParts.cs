using System;
using System.Collections.Generic;
using System.Linq;
using Timberborn.BaseComponentSystem;
using Timberborn.BlockSystem;
using Timberborn.EntitySystem;
using Timberborn.Localization;
using Timberborn.SingletonSystem;
using Timberborn.TemplateSystem;

namespace BuildingKit
{
    /// <summary>Implemented by the mod's own part spec. Use int.MaxValue for no limit.
    /// Limits come from the part being attached and are compared with its main's current counts.</summary>
    public interface IAttachedPartSpec
    {
        /// <summary>Allowed main TemplateName values.</summary>
        IReadOnlyCollection<string> MainTemplates { get; }
        /// <summary>Most parts on floor 0 per main.</summary>
        int MaxGround { get; }
        /// <summary>Most parts on floors 1 and above per main.</summary>
        int MaxUpper { get; }
        /// <summary>Most parts of all kinds per main.</summary>
        int MaxTotal { get; }
        /// <summary>Most parts of this part's template per main.</summary>
        int MaxPerKind { get; }
        /// <summary>Whether a part may stand directly on a main's roof.</summary>
        bool OnMainRoof { get; }
        /// <summary>Highest allowed floor. Zero allows only the side of the main and its ground parts.</summary>
        int FloorLimit { get; }
        /// <summary>Translation key used when placement is refused.</summary>
        string RefusalLocKey { get; }
    }

    /// <summary>A cell in world coordinates, or a direction in the XY plane.</summary>
    public readonly struct PartCell
    {
        public int X { get; }
        public int Y { get; }
        public int Z { get; }

        public PartCell(int x, int y, int z) { X = x; Y = y; Z = z; }
    }

    /// <summary>Placement limits without game types. Use int.MaxValue for no limit.</summary>
    public sealed class PartRules
    {
        public IReadOnlyCollection<string> MainTemplates { get; set; }
        public int MaxGround { get; set; }
        public int MaxUpper { get; set; }
        public int MaxTotal { get; set; }
        public int MaxPerKind { get; set; }
        public bool OnMainRoof { get; set; }
        public int FloorLimit { get; set; }
    }

    /// <summary>A main or part, using its full occupied shape. Mains have null Rules.</summary>
    public sealed class PartPiece
    {
        public string Id { get; set; }
        public long Order { get; set; }
        public bool IsMain { get; set; }
        public string Template { get; set; }
        public PartCell[] Cells { get; set; }
        public PartCell? Facing { get; set; }
        public PartRules Rules { get; set; }
        public int BaseZ => Cells.Min(cell => cell.Z);
        public int TopZ => Cells.Max(cell => cell.Z) + 1;

        /// <summary>True when the two shapes are too far apart to touch or stack (a cheap test before the cell loops).</summary>
        internal bool FarFrom(PartPiece other) =>
            Cells.Min(c => c.X) > other.Cells.Max(c => c.X) + 1 || other.Cells.Min(c => c.X) > Cells.Max(c => c.X) + 1 ||
            Cells.Min(c => c.Y) > other.Cells.Max(c => c.Y) + 1 || other.Cells.Min(c => c.Y) > Cells.Max(c => c.Y) + 1;
    }

    /// <summary>Finds attachment chains without game objects. Input IDs must be unique and shapes nonempty.</summary>
    public static class AttachedPartMath
    {
        public static bool SideTouch(PartPiece p, PartPiece q) => p.BaseZ == q.BaseZ && !p.FarFrom(q) &&
            p.Cells.Any(a => a.Z == p.BaseZ && q.Cells.Any(b => a.Z == b.Z &&
                Math.Abs((long)a.X - b.X) + Math.Abs((long)a.Y - b.Y) == 1));

        public static bool StandsOn(PartPiece p, PartPiece q) => p.BaseZ == q.TopZ && !p.FarFrom(q) &&
            p.Cells.Any(a => a.Z == p.BaseZ && q.Cells.Any(b => a.X == b.X && a.Y == b.Y && b.Z == a.Z - 1));

        public static Dictionary<string, (string Main, int Floor)> Attach(IEnumerable<PartPiece> pieces)
        {
            var ordered = pieces.OrderBy(piece => piece.Order).ThenBy(piece => piece.Id, StringComparer.Ordinal).ToArray();
            var mains = ordered.Where(piece => piece.IsMain).ToDictionary(piece => piece.Id, StringComparer.Ordinal);
            var parts = ordered.Where(piece => !piece.IsMain).ToArray();
            var result = new Dictionary<string, (string Main, int Floor)>(StringComparer.Ordinal);
            bool changed;
            do
            {
                changed = false;
                foreach (var p in parts)
                {
                    if (result.ContainsKey(p.Id)) continue;
                    var chosen = Choose(p, mains, parts, result);
                    if (chosen == null) continue;
                    result.Add(p.Id, chosen.Value);
                    changed = true;
                }
            } while (changed);
            return result;
        }

        /// <summary>The owner and floor part p gets from the attachments made so far, or null.</summary>
        public static (string Main, int Floor)? Choose(PartPiece p, IReadOnlyDictionary<string, PartPiece> mains,
            IReadOnlyList<PartPiece> parts, Dictionary<string, (string Main, int Floor)> result)
        {
            var candidates = new List<(PartPiece Main, int Floor, int Priority)>();
            foreach (var main in mains.Values)
            {
                if (SideTouch(p, main)) candidates.Add((main, 0, DirectPriority(p, main)));
                if (p.Rules.OnMainRoof && StandsOn(p, main)) candidates.Add((main, 1, DirectPriority(p, main)));
            }
            foreach (var q in parts)
            {
                if (!result.TryGetValue(q.Id, out var owner)) continue;
                if (SideTouch(p, q)) candidates.Add((mains[owner.Main], owner.Floor, 2));
                if (StandsOn(p, q)) candidates.Add((mains[owner.Main], owner.Floor + 1, 2));
            }
            var allowed = candidates.Where(candidate =>
            {
                var counts = Counts(result, candidate.Main.Id);
                var sameKind = parts.Count(part => part.Template == p.Template &&
                    result.TryGetValue(part.Id, out var owner) && owner.Main == candidate.Main.Id);
                return p.Rules.MainTemplates.Contains(candidate.Main.Template, StringComparer.Ordinal) &&
                    candidate.Floor <= p.Rules.FloorLimit && counts.total < p.Rules.MaxTotal &&
                    sameKind < p.Rules.MaxPerKind && (candidate.Floor == 0
                        ? counts.ground < p.Rules.MaxGround : counts.upper < p.Rules.MaxUpper);
            }).OrderBy(candidate => candidate.Priority).ThenBy(candidate => candidate.Main.Order)
                .ThenBy(candidate => candidate.Main.Id, StringComparer.Ordinal).ThenBy(candidate => candidate.Floor).ToArray();
            return allowed.Length == 0 ? ((string, int)?)null : (allowed[0].Main.Id, allowed[0].Floor);
        }

        private static int DirectPriority(PartPiece p, PartPiece main)
        {
            if (!p.Facing.HasValue) return 2;
            var facing = p.Facing.Value;
            bool Hits(int sign) => p.Cells.Any(a => main.Cells.Any(b =>
                a.X + sign * facing.X == b.X && a.Y + sign * facing.Y == b.Y && a.Z == b.Z));
            return Hits(-1) ? 0 : Hits(1) ? 1 : 2;
        }

        /// <summary>Checks a preview as the newest piece: it may take only what the existing pieces left free.</summary>
        public static bool CanPlace(IEnumerable<PartPiece> existing, PartPiece candidate)
        {
            var pieces = existing.ToArray();
            return CanPlace(pieces, Attach(pieces), candidate);
        }

        /// <summary>The same with the existing attachments already worked out, as a preview is checked each frame.</summary>
        public static bool CanPlace(IReadOnlyList<PartPiece> existing, Dictionary<string, (string Main, int Floor)> result, PartPiece candidate)
        {
            var mains = existing.Where(piece => piece.IsMain).ToDictionary(piece => piece.Id, StringComparer.Ordinal);
            var parts = existing.Where(piece => !piece.IsMain).ToArray();
            return Choose(candidate, mains, parts, result) != null;
        }

        public static (int ground, int upper, int total) Counts(Dictionary<string, (string Main, int Floor)> result, string mainId)
        {
            var ground = 0;
            var upper = 0;
            foreach (var owner in result.Values)
            {
                if (owner.Main != mainId) continue;
                if (owner.Floor == 0) ground++;
                else upper++;
            }
            return (ground, upper, ground + upper);
        }
    }

    /// <summary>Town attachment state. Bind with Bind&lt;AttachedParts&gt;().AsSingleton() in the game configurator.</summary>
    public sealed class AttachedParts : IPostLoadableSingleton
    {
        private readonly List<AttachedPart> _parts = new List<AttachedPart>();
        private readonly List<AttachedMain> _mains = new List<AttachedMain>();
        private List<PartPiece> _pieces = new List<PartPiece>();
        private Dictionary<string, (string Main, int Floor)> _result = new Dictionary<string, (string Main, int Floor)>();
        private bool _dirty = true;
        private long _nextOrder;
        private bool _loaded;
        private BaseComponent _leaving;
        internal int RebuildCount { get; private set; }
        internal BaseComponent Leaving => _leaving;

        internal long NextOrder() => _nextOrder++;
        internal void MarkDirty() => _dirty = true;
        internal void Register(AttachedPart part) { if (!_parts.Contains(part)) _parts.Add(part); MarkDirty(); }
        internal void Register(AttachedMain main) { if (!_mains.Contains(main)) _mains.Add(main); MarkDirty(); }
        internal void Unregister(AttachedPart part) { _parts.Remove(part); part.SetOwner(null); Changed(); }
        internal void Unregister(AttachedMain main)
        {
            _mains.Remove(main);
            if (main.SetParts(Array.Empty<AttachedPart>())) main.NotifyPartsChanged();
            Changed();
        }
        /// <summary>Called by the game once every saved entity has loaded: the first push-based recompute.</summary>
        public void PostLoad() { _loaded = true; Changed(); }
        // A finish, unfinish or deletion recomputes at once, so PartsChanged fires without anyone reading Parts.
        // Before PostLoad, entities are still loading: the recompute waits for PostLoad.
        // leaving: a part or main in OnExitFinishedState. The game still reports it finished there, so this
        // recompute leaves it out by hand, as if it were already deleted.
        internal void Changed(BaseComponent leaving = null)
        {
            MarkDirty();
            if (!_loaded) return;
            _leaving = leaving;
            try { Rebuild(); } finally { _leaving = null; }
        }
        /// <summary>Whether a preview fits beside what is placed now, construction sites included.</summary>
        internal bool CanPlace(PartPiece preview) { Rebuild(); return AttachedPartMath.CanPlace(_pieces, _result, preview); }

        /// <summary>Rebuilds only after registration, removal, completion or an order change. Sites count too.</summary>
        public void Rebuild()
        {
            if (!_dirty) return;
            ++RebuildCount;
            _pieces = _mains.Where(main => main != _leaving).Select(main => MakePiece(main.GetComponent<BlockObject>(), main.Order, true))
                .Concat(_parts.Where(part => part != _leaving)
                    .Select(part => MakePiece(part.GetComponent<BlockObject>(), part.Order, false))).ToList();
            // shortcut: Attach compares every pair of pieces; fine for tens of buildings, add a cell index if a town holds hundreds.
            var result = _result = AttachedPartMath.Attach(_pieces);
            var mains = _mains.ToDictionary(main => main.GetComponent<EntityComponent>().EntityId.ToString(), StringComparer.Ordinal);
            var orderedParts = _parts.OrderBy(part => part.Order)
                .ThenBy(part => part.GetComponent<EntityComponent>().EntityId.ToString(), StringComparer.Ordinal).ToArray();
            foreach (var part in orderedParts)
                part.SetOwner(result.TryGetValue(part.GetComponent<EntityComponent>().EntityId.ToString(), out var owner)
                    ? mains[owner.Main] : null);
            var changed = new List<AttachedMain>();
            foreach (var main in _mains)
                if (main.SetParts(orderedParts.Where(part => part.CurrentOwner == main && part.GetComponent<BlockObject>().IsFinished).ToArray()))
                    changed.Add(main);
            _dirty = false;
            foreach (var main in changed) main.NotifyPartsChanged();
        }

        internal static PartPiece MakePiece(BlockObject block, long order, bool isMain)
        {
            var spec = isMain ? null : block.GetComponent<IAttachedPartSpec>();
            PartCell? facing = null;
            if (block.HasEntrance)
            {
                var entrance = block.PositionedEntrance;
                facing = new PartCell(entrance.DoorstepCoordinates.x - entrance.Coordinates.x,
                    entrance.DoorstepCoordinates.y - entrance.Coordinates.y, 0);
            }
            return new PartPiece
            {
                Id = block.GetComponent<EntityComponent>()?.EntityId.ToString() ?? "", Order = order, IsMain = isMain,
                Template = block.GetComponent<TemplateSpec>().TemplateName, Facing = facing,
                Cells = block.PositionedBlocks.GetAllCoordinates().Select(cell => new PartCell(cell.x, cell.y, cell.z)).ToArray(),
                Rules = spec == null ? null : new PartRules { MainTemplates = spec.MainTemplates,
                    MaxGround = spec.MaxGround, MaxUpper = spec.MaxUpper, MaxTotal = spec.MaxTotal,
                    MaxPerKind = spec.MaxPerKind, OnMainRoof = spec.OnMainRoof, FloorLimit = spec.FloorLimit }
            };
        }
    }

    /// <summary>Decorate the mod's part spec with this component. Previews never register.</summary>
    public sealed class AttachedPart : BaseComponent, IInitializableEntity, IDeletableEntity, IFinishedStateListener
    {
        private readonly AttachedParts _parts;
        private long? _order;
        private bool _registered;
        internal AttachedMain CurrentOwner { get; private set; }
        public AttachedMain Owner { get { _parts.Rebuild(); return CurrentOwner; } }
        // shortcut: order is not saved; a mod that needs stable order across loads sets Order from its own save
        public long Order { get => _order ?? 0; set { _order = value; _parts.MarkDirty(); } }

        public AttachedPart(AttachedParts parts) => _parts = parts;
        public void InitializeEntity()
        {
            if (_registered || GetComponent<BlockObject>().IsPreview) return;
            if (!_order.HasValue) _order = _parts.NextOrder();
            _registered = true;
            _parts.Register(this);
        }
        public void DeleteEntity() { if (!_registered) return; _registered = false; _parts.Unregister(this); }
        public void OnEnterFinishedState() { if (_registered) _parts.Changed(); }
        public void OnExitFinishedState() { if (_registered) _parts.Changed(this); }
        internal void SetOwner(AttachedMain owner) => CurrentOwner = owner;
    }

    /// <summary>Decorate only the mod's main building specs. Parts lists contain finished parts only.</summary>
    public sealed class AttachedMain : BaseComponent, IInitializableEntity, IDeletableEntity, IFinishedStateListener
    {
        private readonly AttachedParts _parts;
        private IReadOnlyList<AttachedPart> _finished = Array.Empty<AttachedPart>();
        private long? _order;
        private bool _registered;
        public IReadOnlyList<AttachedPart> Parts { get { _parts.Rebuild(); return _finished; } }
        /// <summary>Raised after a part or main is finished, unfinished, deleted or loaded, only when this main's Parts list changed.
        /// On a deletion it is raised from the leaving building's OnExitFinishedState, while that building still exists:
        /// it is already left out of Parts and Owner. Listeners must not keep or use the building that left.</summary>
        public event EventHandler PartsChanged;
        // shortcut: order is not saved; a mod that needs stable order across loads sets Order from its own save
        public long Order { get => _order ?? 0; set { _order = value; _parts.MarkDirty(); } }

        public AttachedMain(AttachedParts parts) => _parts = parts;
        public void InitializeEntity()
        {
            if (_registered || GetComponent<BlockObject>().IsPreview) return;
            if (!_order.HasValue) _order = _parts.NextOrder();
            _registered = true;
            _parts.Register(this);
        }
        public void DeleteEntity() { if (!_registered) return; _registered = false; _parts.Unregister(this); }
        public void OnEnterFinishedState() { if (_registered) _parts.Changed(); }
        public void OnExitFinishedState() { if (_registered) _parts.Changed(this); }
        internal bool SetParts(AttachedPart[] parts)
        {
            if (_finished.SequenceEqual(parts)) return false;
            _finished = Array.AsReadOnly(parts);
            return true;
        }
        internal void NotifyPartsChanged() => PartsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Register with MultiBind&lt;IBlockObjectValidator&gt;().To&lt;AttachedPartRule&gt;().AsSingleton().</summary>
    public sealed class AttachedPartRule : PlacementRule
    {
        private readonly AttachedParts _parts;
        private readonly ILoc _loc;
        public AttachedPartRule(AttachedParts parts, ILoc loc) { _parts = parts; _loc = loc; }

        protected override string GetRefusal(BlockObject preview)
        {
            var spec = preview.GetComponent<IAttachedPartSpec>();
            if (spec == null) return null;
            var piece = AttachedParts.MakePiece(preview, long.MaxValue, false);
            piece.Id = "preview";  // a preview's entity id may be empty or reused
            return _parts.CanPlace(piece) ? null : _loc.T(spec.RefusalLocKey);
        }
    }
}
