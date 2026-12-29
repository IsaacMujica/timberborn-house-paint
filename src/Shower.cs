using System;
using System.Linq;
using Timberborn.BaseComponentSystem;
using Timberborn.BlueprintSystem;
using Timberborn.Buildings;
using Timberborn.EnterableSystem;
using Timberborn.EntitySystem;
using Timberborn.Particles;
using UnityEngine;

namespace HousePaint
{
    /// <summary>A little shower for one beaver at a time, in a studio or beside it.</summary>
    public sealed record HousePaintShowerSpec : ComponentSpec
    {
        /// <summary>The empty child of the finished model where one beaver stands under the water.</summary>
        [Serialize] public string PlaceName { get; init; }

        /// <summary>The water that falls while someone is under it.</summary>
        [Serialize] public string WaterAttachment { get; init; }

        /// <summary>The bucket that tips or the valve that turns to let the water run.</summary>
        [Serialize] public string HandleName { get; init; }

        [Serialize] public Vector3 HandleTurn { get; init; }
    }

    public sealed class Shower : BaseComponent, IAwakableComponent, IInitializableEntity, IUpdatableComponent, IExtension
    {
        private const float SecondsToTurn = 0.7f;

        private HousePaintShowerSpec _spec;
        private ParticlesRunner _water;
        private Transform _handle;
        private Quaternion _closed;
        private float _turned;
        private float _wanted;

        public Transform Place { get; private set; }

        /// <summary>Who is under it or on the way to it.</summary>
        public Enterer User { get; set; }

        /// <summary>False when the last visitor who wanted to use it found no way from the door of the studio.</summary>
        public bool Reachable { get; set; } = true;

        /// <summary>The day on which someone looks for that way again.</summary>
        public float LookAgain { get; set; }

        public void Awake()
        {
            _spec = GetComponent<HousePaintShowerSpec>();
            DisableComponent();
        }

        public void InitializeEntity()
        {
            var parts = GetComponent<BuildingModel>().FinishedModel.GetComponentsInChildren<Transform>(true);
            Place = parts.First(part => part.name == _spec.PlaceName);
            _handle = parts.First(part => part.name == _spec.HandleName);
            _closed = _handle.localRotation;
            _water = GetComponent<ParticlesCache>().GetParticlesRunner(_spec.WaterAttachment);
            Water(false);
        }

        public void Clear()
        {
            User = null;
            Reachable = true;
            Pour(false);
        }

        public void Pour(bool on)
        {
            Water(on);
            _wanted = on ? 1f : 0f;
            EnableComponent();
        }

        /// <summary>Only while the bucket or the valve moves.</summary>
        public void Update()
        {
            _turned = Mathf.MoveTowards(_turned, _wanted, Time.deltaTime / SecondsToTurn);
            _handle.localRotation = _closed * Quaternion.Euler(_spec.HandleTurn * Mathf.SmoothStep(0f, 1f, _turned));
            if (_turned == _wanted) DisableComponent();
        }

        private void Water(bool on)
        {
            if (on)
            {
                _water.Enable();
                _water.Play();
            }
            else
            {
                _water.Stop();
                _water.Disable();
            }
        }
    }
}
