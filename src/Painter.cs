using System;
using BeaverKit;
using Timberborn.BaseComponentSystem;
using Timberborn.BehaviorSystem;
using Timberborn.BlockSystem;
using Timberborn.CharacterModelSystem;
using Timberborn.Coordinates;
using Timberborn.EntitySystem;
using Timberborn.Goods;
using Timberborn.Persistence;
using Timberborn.TimeSystem;
using Timberborn.WalkingSystem;
using Timberborn.WorkSystem;
using Timberborn.WorldPersistence;
using UnityEngine;

namespace HousePaint
{
    /// <summary>The house a worker is painting and the paint it took along. Every worker has one, and it is empty for all but painters.</summary>
    public sealed class Painter : BaseComponent, IAwakableComponent, IPersistentEntity, IPostInitializableEntity, IDeletableEntity
    {
        private const int MostPerWalk = 4;
        private const float HoursUntilNextTry = 1f;
        private const float PaintStaysHours = 24f;
        private static readonly ComponentKey PainterKey = new ComponentKey("HousePaint.Painter");
        private static readonly PropertyKey<PaintersHut> HutKey = new PropertyKey<PaintersHut>("Hut");
        private static readonly PropertyKey<PaintedHouse> HouseKey = new PropertyKey<PaintedHouse>("House");
        private static readonly PropertyKey<string> PaintKey = new PropertyKey<string>("Paint");
        private static readonly PropertyKey<int> AmountKey = new PropertyKey<int>("Amount");

        private readonly ReferenceSerializer _references;
        private readonly IDayNightCycle _clock;
        private BodyPaint _body;

        public Painter(ReferenceSerializer references, IDayNightCycle clock)
        {
            _references = references;
            _clock = clock;
        }

        public PaintersHut Hut { get; private set; }
        public PaintedHouse House { get; private set; }
        public Paint Paint { get; private set; }

        /// <summary>Barrels taken from the hut and not used up yet.</summary>
        public int Amount { get; private set; }

        public bool HasJob => Paint != null;

        /// <summary>False when the house or the hut is gone, or the house should get another colour now.</summary>
        public bool JobIsGood => HasJob && Hut && House && House.WantsPaint && House.WantedPaint == Paint;

        public void Awake() => _body = GetComponent<BodyPaint>();

        public void Start(PaintersHut hut, PaintedHouse house)
        {
            Hut = hut;
            House = house;
            Paint = house.WantedPaint;
            house.Painter = this;
        }

        /// <summary>At the hut: take what the house needs, and dip in.</summary>
        public bool TakePaint()
        {
            Amount = Math.Min(MostPerWalk, Math.Min(House.PaintMissing, Hut.Inventory.AmountInStock(Paint.GoodId)));
            if (Amount <= 0) return false;
            Hut.Inventory.TakeConsumed(new GoodAmount(Paint.GoodId, Amount));
            if (_body && Enum.TryParse(Hut.Spec.PaintsWith, out BodyPart part)) _body.Apply(part, Paint, PaintStaysHours);
            return true;
        }

        /// <summary>One barrel is on the wall.</summary>
        public void UsePaint()
        {
            Amount--;
            var house = House;
            house.AddPaint();
            if (Amount <= 0 || !house.WantsPaint) GiveUp();
        }

        /// <summary>Also the normal end of a job. Paint that is left goes back to the hut.</summary>
        public void GiveUp()
        {
            if (Amount > 0 && Hut) Hut.Inventory.GiveExistingIgnoringCapacity(new GoodAmount(Paint.GoodId, Amount));
            if (House && House.Painter == this) House.Painter = null;
            Hut = null;
            House = null;
            Paint = null;
            Amount = 0;
        }

        /// <summary>The way is blocked, so painters look at other houses first.</summary>
        public void GiveUpForNow()
        {
            if (House) House.TryAgain = _clock.PartialDayNumber + HoursUntilNextTry / 24f;
            GiveUp();
        }

        public void Save(IEntitySaver entitySaver)
        {
            if (!JobIsGood) return;
            var saver = entitySaver.GetComponent(PainterKey);
            saver.Set(HutKey, Hut, _references.Of<PaintersHut>());
            saver.Set(HouseKey, House, _references.Of<PaintedHouse>());
            saver.Set(PaintKey, Paint.Id);
            saver.Set(AmountKey, Amount);
        }

        public void Load(IEntityLoader entityLoader)
        {
            if (!entityLoader.TryGetComponent(PainterKey, out var loader)) return;
            if (!loader.GetObsoletable(HutKey, _references.Of<PaintersHut>(), out var hut)) return;
            if (!loader.GetObsoletable(HouseKey, _references.Of<PaintedHouse>(), out var house)) return;
            Hut = hut;
            House = house;
            Paint = Paint.Find(loader.Get(PaintKey));
            Amount = loader.Get(AmountKey);
        }

        public void PostInitializeEntity()
        {
            if (HasJob) House.Painter = this;
        }

        public void DeleteEntity() => GiveUp();
    }

    /// <summary>From the hut with paint to the house, and an hour of work for each barrel.</summary>
    public sealed class PaintHouseBehavior : Behavior, IAwakableComponent, IJobBehavior
    {
        /// <summary>From the middle of the tile before the door, in tiles. The wall is at 0.5 or a little more.</summary>
        private const float TowardsWall = 0.3f;

        private Painter _painter;
        private WalkToAccessibleExecutor _walkToHut;
        private WalkToPositionExecutor _walkToHouse;
        private PaintWallsExecutor _paintWalls;

        public void Awake()
        {
            _painter = GetComponent<Painter>();
            _walkToHut = GetComponent<WalkToAccessibleExecutor>();
            _walkToHouse = GetComponent<WalkToPositionExecutor>();
            _paintWalls = GetComponent<PaintWallsExecutor>();
        }

        public override Decision Decide(BehaviorAgent agent)
        {
            if (!_painter.HasJob) return Decision.ReleaseNow();
            if (!_painter.JobIsGood) return Stop(_painter.GiveUp);
            if (_painter.Amount == 0)
            {
                var atHut = _walkToHut.Launch(_painter.Hut.Accessible);
                if (atHut == ExecutorStatus.Running) return Decision.ReturnWhenFinished(_walkToHut);
                if (atHut == ExecutorStatus.Failure) return Stop(_painter.GiveUpForNow);
                if (!_painter.TakePaint()) return Stop(_painter.GiveUp);
            }

            var atHouse = _walkToHouse.Launch(FrontOf(_painter.House));
            if (atHouse == ExecutorStatus.Running) return Decision.ReturnWhenFinished(_walkToHouse);
            if (atHouse == ExecutorStatus.Failure) return Stop(_painter.GiveUpForNow);
            _paintWalls.Launch();
            return Decision.ReleaseWhenFinished(_paintWalls); // after each barrel the beaver may eat or sleep first
        }

        /// <summary>
        /// On the tile before the door, close to the wall. The game calls the tile behind the door the doorstep, and there nobody sees the painter.
        /// </summary>
        private static Vector3 FrontOf(PaintedHouse house)
        {
            var entrance = house.GetComponent<BlockObject>().PositionedEntrance;
            return Vector3.Lerp(CoordinateSystem.GridToWorldCentered(entrance.Coordinates), CoordinateSystem.GridToWorldCentered(entrance.DoorstepCoordinates), TowardsWall);
        }

        private static Decision Stop(Action how)
        {
            how();
            return Decision.ReleaseNextTick();
        }
    }

    /// <summary>One barrel of paint, one hour. Folktails turn their back to the wall and use the tail, Iron Teeth use their hands.</summary>
    public sealed class PaintWallsExecutor : BaseComponent, IAwakableComponent, IExecutor
    {
        private const float HoursPerPaint = 1f;
        private const string BotAnimation = "Working";
        private static readonly ComponentKey WorkKey = new ComponentKey("HousePaint.PaintWallsExecutor");
        private static readonly PropertyKey<float> HoursKey = new PropertyKey<float>("Hours");

        private CharacterAnimator _animator;
        private Painter _painter;
        private Worker _worker;
        private bool _isBeaver;
        private float _hours;
        private string _animation;

        public void Awake()
        {
            _animator = GetComponent<CharacterAnimator>();
            _painter = GetComponent<Painter>();
            _worker = GetComponent<Worker>();
            _isBeaver = GetComponent<BodyPaint>();
        }

        public void Launch() => _hours = 0;

        public ExecutorStatus Tick(float deltaTimeInHours)
        {
            if (!_painter.JobIsGood || _painter.Amount <= 0)
            {
                Animate(null);
                return ExecutorStatus.Failure;
            }

            FaceWall(); // every time, because the last steps of the walk still turn the beaver
            if (_animation == null) Animate(_isBeaver ? _painter.Hut.Spec.Animation : BotAnimation); // also after a save was loaded
            _hours += deltaTimeInHours * _worker.WorkingSpeedMultiplier;
            if (_hours < HoursPerPaint) return ExecutorStatus.Running;
            Animate(null);
            _painter.UsePaint();
            return ExecutorStatus.Success;
        }

        public void Save(IEntitySaver entitySaver) => entitySaver.GetComponent(WorkKey).Set(HoursKey, _hours);

        public void Load(IEntityLoader entityLoader)
        {
            if (entityLoader.TryGetComponent(WorkKey, out var loader)) _hours = loader.Get(HoursKey);
        }

        private void FaceWall()
        {
            var entrance = _painter.House.GetComponent<BlockObject>().PositionedEntrance;
            var wall = CoordinateSystem.GridToWorldCentered(entrance.DoorstepCoordinates);
            var away = CoordinateSystem.GridToWorldCentered(entrance.Coordinates) - wall;
            Moves.Face(this, _painter.Hut.Spec.BackToWall && _isBeaver ? wall + 3f * away : wall);
        }

        private void Animate(string animation)
        {
            if (_animation != null) _animator.SetBool(_animation, false);
            _animation = animation;
            if (_animation != null) _animator.SetBool(_animation, true);
        }
    }
}
