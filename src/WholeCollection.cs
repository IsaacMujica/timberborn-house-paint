using System.Collections.Generic;
using Timberborn.Attractions;
using Timberborn.BaseComponentSystem;
using Timberborn.BlockSystem;
using Timberborn.BlueprintSystem;
using Timberborn.Effects;
using Timberborn.EnterableSystem;
using Timberborn.NeedSystem;
using Timberborn.TickSystem;
using Timberborn.TimeSystem;

namespace HousePaint
{
    /// <summary>A gallery that gives its visitors something more while every kind of picture of the faction hangs in it.</summary>
    public sealed record HousePaintWholeCollectionSpec : ComponentSpec
    {
        [Serialize] public string NeedId { get; init; }
    }

    /// <summary>
    /// Fills a second need of everybody inside, as fast as the building fills its own one. It isn't one of the attraction's effects: the game groups
    /// attractions by their needs when they are finished, so a need that comes and goes would send beavers here for nothing.
    /// </summary>
    public sealed class WholeCollection : TickableComponent, IAwakableComponent, IFinishedStateListener
    {
        private readonly IDayNightCycle _clock;
        private readonly List<ContinuousEffect> _effects = new List<ContinuousEffect>();
        private Attraction _attraction;
        private Enterable _enterable;
        private Gallery _gallery;
        private string _needId;

        public WholeCollection(IDayNightCycle clock) => _clock = clock;

        public void Awake()
        {
            _needId = GetComponent<HousePaintWholeCollectionSpec>().NeedId;
            _attraction = GetComponent<Attraction>();
            _enterable = GetComponent<Enterable>();
            _gallery = GetComponent<Gallery>();
            DisableComponent();
        }

        public void OnEnterFinishedState() => EnableComponent();

        public void OnExitFinishedState() => DisableComponent();

        public override void Tick()
        {
            if (_enterable.NumberOfEnterersInside == 0 || !_gallery.ShowsEveryKind || !_attraction.IsUsable) return;
            _attraction.GetEfficiencyAdjustedEffects(_effects);
            if (_effects.Count > 0)
            {
                var effect = new ContinuousEffect(_needId, _effects[0].PointsPerHour);
                foreach (var visitor in _enterable.EnterersInside)
                {
                    var needs = visitor.GetComponent<NeedManager>();
                    if (needs && needs.HasNeed(_needId)) needs.ApplyEffect(effect, _clock.FixedDeltaTimeInHours);
                }
            }

            _effects.Clear();
        }
    }
}
