using System.Collections.Generic;
using System.Linq;
using Timberborn.BaseComponentSystem;
using Timberborn.BlockSystem;
using Timberborn.BlueprintSystem;
using Timberborn.Buildings;
using Timberborn.EnterableSystem;
using Timberborn.EntitySystem;
using UnityEngine;

namespace HousePaint
{
    /// <summary>A part that moves while visitors are inside and the building works.</summary>
    public sealed record HousePaintMovingPartSpec : ComponentSpec
    {
        [Serialize] public string PartName { get; init; }

        /// <summary>For a wheel: how fast it turns around the line to the front. 0 for a part that slides.</summary>
        [Serialize] public float DegreesPerSecond { get; init; }

        /// <summary>For a drum: the wheel turns around the upright line instead.</summary>
        [Serialize] public bool Upright { get; init; }

        /// <summary>For a rail: how far it slides to each side, in tiles.</summary>
        [Serialize] public float Slide { get; init; }

        /// <summary>For a rail: seconds for one way there and back.</summary>
        [Serialize] public float SlideSeconds { get; init; }
    }

    public sealed class MovingPart : BaseComponent, IAwakableComponent, IInitializableEntity, IUpdatableComponent, IFinishedStateListener
    {
        private const float SecondsToFullSpeed = 2f;
        private const float SecondsBetweenLooks = 0.25f;

        private readonly List<IBuildingEfficiencyProvider> _conditions = new List<IBuildingEfficiencyProvider>();
        private HousePaintMovingPartSpec _spec;
        private Enterable _enterable;
        private Transform _part;
        private Vector3 _start;
        private float _speed;
        private float _wanted;
        private float _nextLook;
        private float _time;

        public void Awake()
        {
            _spec = GetComponent<HousePaintMovingPartSpec>();
            _enterable = GetComponent<Enterable>();
            GetComponents(_conditions);
            DisableComponent();
        }

        public void InitializeEntity()
        {
            _part = GetComponent<BuildingModel>().FinishedModel.GetComponentsInChildren<Transform>(true).First(part => part.name == _spec.PartName);
            _start = _part.localPosition;
        }

        public void OnEnterFinishedState() => EnableComponent();

        public void OnExitFinishedState() => DisableComponent();

        public void Update()
        {
            if (Time.unscaledTime >= _nextLook)
            {
                _nextLook = Time.unscaledTime + SecondsBetweenLooks;
                _wanted = _enterable.NumberOfEnterersInside > 0 && _conditions.All(condition => condition.CanUse) ? 1f : 0f;
            }

            if (_wanted == 0f && _speed == 0f) return;
            _speed = Mathf.MoveTowards(_speed, _wanted, Time.deltaTime / SecondsToFullSpeed);
            var step = _speed * Time.deltaTime;
            if (_spec.DegreesPerSecond != 0f) _part.Rotate(_spec.Upright ? Vector3.up : Vector3.forward, _spec.DegreesPerSecond * step, Space.Self);
            if (_spec.Slide == 0f) return;
            _time = Mathf.Repeat(_time + step / _spec.SlideSeconds, 1f);
            _part.localPosition = _start + new Vector3(_spec.Slide * Mathf.Sin(_time * 2f * Mathf.PI), 0f, 0f);
        }
    }
}
