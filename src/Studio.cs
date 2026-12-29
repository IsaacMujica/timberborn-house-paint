using System;
using System.Collections.Generic;
using System.Linq;
using BeaverKit;
using Timberborn.BaseComponentSystem;
using Timberborn.BlockSystem;
using Timberborn.BlueprintSystem;
using Timberborn.Buildings;
using Timberborn.CharacterModelSystem;
using Timberborn.Common;
using Timberborn.Coordinates;
using Timberborn.EnterableSystem;
using Timberborn.EntitySystem;
using Timberborn.Navigation;
using Timberborn.TickSystem;
using Timberborn.TimeSystem;
using UnityEngine;

namespace HousePaint
{
    /// <summary>A place where visitors paint with their bodies and make pictures.</summary>
    public sealed record HousePaintStudioSpec : ComponentSpec
    {
        /// <summary>Hands or Tail: what gets dirty.</summary>
        [Serialize] public string PaintsWith { get; init; }

        /// <summary>An animation only grown-ups have, for those who paint with the tail and their back to the picture. Empty for none.</summary>
        [Serialize] public string TailAnimation { get; init; }

        /// <summary>How many visits together make one picture.</summary>
        [Serialize] public int VisitsPerPicture { get; init; }

        [Serialize] public float ShowerHours { get; init; }

        /// <summary>From 0 to 1: how many visitors care to be clean.</summary>
        [Serialize] public float ShareWhoShower { get; init; }

        /// <summary>The free strip from the back to the front that visitors walk along, in tiles from the left.</summary>
        [Serialize] public float LaneX { get; init; }
    }

    /// <summary>Paints the visitors and sends most of them under a shower before they leave.</summary>
    public sealed class Studio : TickableComponent, IAwakableComponent, IInitializableEntity, IUpdatableComponent, IFinishedStateListener
    {
        private const string SlotKeyword = "#Slot#";

        /// <summary>A visit takes at least half an hour, so both of these happen in every visit when there is paint and a free shower.</summary>
        private const float HoursUntilDirty = 0.1f;

        private const float HoursUntilShower = 0.3f;
        private const float PaintStaysHours = 24f;

        /// <summary>Eight visits use one barrel, as a picture from the Dye House or the Paint Mill does.</summary>
        private const int PortionsForPicture = 3;

        private const int PortionsForFun = 1;

        /// <summary>Just inside the door, between the tanks.</summary>
        private const float InsideDoor = 0.6f;

        /// <summary>In tiles. Nobody walks around the block for a shower.</summary>
        private const float LongestWay = 8f;

        private readonly IDayNightCycle _clock;
        private readonly IRandomNumberGenerator _random;
        private readonly INavigationService _navigation;
        private readonly Dictionary<Enterer, Visit> _visits = new Dictionary<Enterer, Visit>();
        private readonly List<PathCorner> _corners = new List<PathCorner>();
        private HousePaintStudioSpec _spec;
        private StudioPaint _paint;
        private StudioPictures _pictures;
        private SideParts _sides;
        private BlockObject _block;
        private Transform _model;
        private List<Transform> _slots;
        private BodyPart _part;

        public Studio(IDayNightCycle clock, IRandomNumberGenerator random, INavigationService navigation)
        {
            _clock = clock;
            _random = random;
            _navigation = navigation;
        }

        public void Awake()
        {
            _spec = GetComponent<HousePaintStudioSpec>();
            _part = (BodyPart)Enum.Parse(typeof(BodyPart), _spec.PaintsWith);
            _paint = GetComponent<StudioPaint>();
            _pictures = GetComponent<StudioPictures>();
            _sides = GetComponent<SideParts>();
            _block = GetComponent<BlockObject>();
            var enterable = GetComponent<Enterable>();
            enterable.EntererAdded += (_, change) => _visits[change.Enterer] = new Visit { Start = _clock.PartialDayNumber, WantsShower = _random.Range(0f, 1f) < _spec.ShareWhoShower };
            enterable.EntererRemoved += (_, change) => Leave(change.Enterer);
            DisableComponent();
        }

        public void InitializeEntity()
        {
            _model = GetComponent<BuildingModel>().FinishedModel.transform;
            _slots = PictureFrame.Spots(this, SlotKeyword).ToList();
        }

        public void OnEnterFinishedState() => EnableComponent();

        public void OnExitFinishedState() => DisableComponent();

        /// <summary>Only what must look smooth.</summary>
        public void Update()
        {
            if (_visits.Count == 0) return;
            var now = _clock.PartialDayNumber;
            foreach (var visit in _visits.Values)
            {
                if (visit.Trip != null && !visit.Trip.Done) visit.Trip.Update(now);
            }
        }

        public override void Tick()
        {
            if (_visits.Count == 0) return;
            var now = _clock.PartialDayNumber;
            foreach (var pair in _visits) PaintWithBody(pair.Key, pair.Value, now);
            foreach (var shower in _sides.Showers)
            {
                if (shower && !shower.User) SendNext(shower, now);
            }
        }

        /// <summary>The slots put their visitors in place after this building hears of them, so it all happens a tick later.</summary>
        private void PaintWithBody(Enterer visitor, Visit visit, float now)
        {
            if (!visit.Started)
            {
                visit.Started = true;
                visit.Slot = SlotOf(visitor.GetComponent<CharacterModel>());
                TurnTail(visitor, visit.Slot);
            }

            if (visit.Dirty || now < visit.Start + HoursUntilDirty / 24f) return;
            var paint = _paint.Choose(visitor.GetComponent<Resident>() is { } resident && resident ? resident.Favourite : null);
            if (paint == null) return; // paint may still come
            visit.Dirty = true;
            var forPicture = _pictures.Wanted;
            _paint.Use(paint, forPicture ? PortionsForPicture : PortionsForFun);
            if (forPicture) _pictures.Add(paint);
            if (visitor.GetComponent<BodyPaint>() is { } body && body) body.Apply(_part, paint, PaintStaysHours);
        }

        /// <summary>Children keep to their hands: the game has no tail tap for them.</summary>
        private void TurnTail(Enterer visitor, Transform slot)
        {
            if (string.IsNullOrEmpty(_spec.TailAnimation) || !visitor.GetComponent<CharacterAnimator>().HasParameter(_spec.TailAnimation)) return;
            Moves.Place(visitor, ShowerTrip.Owner, BackOf(slot), _spec.TailAnimation);
        }

        private Transform SlotOf(CharacterModel model) => _slots.OrderBy(slot => (slot.position - model.Position).sqrMagnitude).First();

        /// <summary>A place on the same spot that looks the other way.</summary>
        private static Transform BackOf(Transform slot)
        {
            const string name = "HousePaint.Back";
            var back = slot.Find(name);
            if (back) return back;
            back = new GameObject(name).transform;
            back.SetParent(slot, false);
            back.localRotation = Quaternion.Euler(0f, 180f, 0f);
            return back;
        }

        /// <summary>The one who came first goes first.</summary>
        private void SendNext(Shower shower, float now)
        {
            Enterer next = null;
            Visit visit = null;
            foreach (var pair in _visits) // every tick, so without lists
            {
                var other = pair.Value;
                if (!other.WantsShower || !other.Dirty || now < other.Start + HoursUntilShower / 24f || visit != null && visit.Start <= other.Start) continue;
                next = pair.Key;
                visit = other;
            }

            if (visit == null) return;
            var own = shower == _sides.Showers[0];
            if (!own && now < shower.LookAgain) return;
            var way = WayTo(shower, visit.Slot, own);
            shower.Reachable = way != null;
            if (way == null)
            {
                shower.LookAgain = now + 1f / 24f;
                return;
            }

            visit.WantsShower = false;
            visit.Trip = ShowerTrip.Start(next, shower, way, visit.Slot.rotation, _spec.ShowerHours);
        }

        /// <summary>Along the free strip inside. For a shower outside then through the door, and along the way the game itself finds from there. Null for no way.</summary>
        private List<Vector3> WayTo(Shower shower, Transform slot, bool own)
        {
            var from = _model.InverseTransformPoint(slot.position);
            Vector3 Inside(float x, float z) => _model.TransformPoint(new Vector3(x, from.y, z));
            var way = new List<Vector3> { slot.position, Inside(_spec.LaneX, from.z) };
            if (own)
            {
                way.Add(Inside(_spec.LaneX, _model.InverseTransformPoint(shower.Place.position).z));
            }
            else
            {
                var door = _block.PositionedEntrance;
                var outside = CoordinateSystem.GridToWorldCentered(door.DoorstepCoordinates);
                if (!FindOutside(outside, shower)) return null;
                way.Add(Inside(_spec.LaneX, InsideDoor));
                way.Add(Inside(_model.InverseTransformPoint(CoordinateSystem.GridToWorldCentered(door.Coordinates)).x, InsideDoor));
                way.Add(outside);
                way.AddRange(_corners.Select(corner => corner.Position));
            }

            way.Add(shower.Place.position);
            return way;
        }

        /// <summary>Fills the corners of the way from the doorstep to a tile beside the shower.</summary>
        private bool FindOutside(Vector3 outside, Shower shower)
        {
            _corners.Clear();
            var tile = shower.GetComponent<BlockObject>().Coordinates;
            var beside = new[] { Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right }
                .Select(step => CoordinateSystem.GridToWorldCentered(tile + step)).Where(_navigation.IsOnNavMesh).ToList();
            if (beside.Any(end => (end - outside).sqrMagnitude < 0.01f)) return true;
            return beside.Count > 0 && _navigation.FindPathUnlimitedRange(outside, beside, _corners, out var length) && length <= LongestWay;
        }

        private void Leave(Enterer visitor)
        {
            if (!_visits.TryGetValue(visitor, out var visit)) return;
            _visits.Remove(visitor);
            if (visit.Trip != null) visit.Trip.End();
            else Moves.Free(visitor, ShowerTrip.Owner);
        }

        private sealed class Visit
        {
            public float Start;
            public bool Started;
            public bool Dirty;
            public bool WantsShower;
            public Transform Slot;
            public ShowerTrip Trip;
        }
    }
}
