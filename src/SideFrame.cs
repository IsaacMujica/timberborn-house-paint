using System.Linq;
using Timberborn.BaseComponentSystem;
using Timberborn.BlockSystem;
using Timberborn.BlueprintSystem;
using Timberborn.EntitySystem;
using Timberborn.Persistence;
using Timberborn.TickSystem;
using Timberborn.TimeSystem;
using Timberborn.WorldPersistence;
using UnityEngine;

namespace HousePaint
{
    /// <summary>One more frame beside a gallery.</summary>
    public sealed record HousePaintSideFrameSpec : ComponentSpec
    {
        [Serialize] public string FrameKeyword { get; init; }

        [Serialize] public float PictureWidth { get; init; }

        [Serialize] public float PictureHeight { get; init; }
    }

    /// <summary>The gallery hangs up its picture. It keeps it and takes it down after its days, also when the gallery is gone.</summary>
    public sealed class SideFrame : TickableComponent, IAwakableComponent, IInitializableEntity, IFinishedStateListener, IPersistentEntity, IExtension
    {
        private static readonly ComponentKey SideFrameKey = new ComponentKey("HousePaint.SideFrame");

        private readonly PictureSheets _sheets;
        private readonly IDayNightCycle _clock;
        private Hanging _loaded;

        public SideFrame(PictureSheets sheets, IDayNightCycle clock)
        {
            _sheets = sheets;
            _clock = clock;
        }

        /// <summary>Null until the building is there.</summary>
        internal PictureFrame Frame { get; private set; }

        public void Awake() => DisableComponent();

        public void InitializeEntity()
        {
            var spec = GetComponent<HousePaintSideFrameSpec>();
            Frame = new PictureFrame(PictureFrame.Spots(this, spec.FrameKeyword).First(), this, new Vector2(spec.PictureWidth, spec.PictureHeight), _sheets);
            if (_loaded != null) Frame.Show(_loaded);
            _loaded = null;
        }

        public void OnEnterFinishedState() => EnableComponent();

        public void OnExitFinishedState() => DisableComponent();

        public override void Tick()
        {
            if (Frame.Picture != null && _clock.PartialDayNumber >= Frame.Picture.Until) Frame.Show(null);
        }

        public void Clear()
        {
        }

        public void Save(IEntitySaver entitySaver)
        {
            if (Frame?.Picture != null) HangingList.Save(entitySaver.GetComponent(SideFrameKey), new[] { Frame.Picture });
        }

        public void Load(IEntityLoader entityLoader)
        {
            if (entityLoader.TryGetComponent(SideFrameKey, out var loader)) _loaded = HangingList.Load(loader).FirstOrDefault();
        }
    }
}
