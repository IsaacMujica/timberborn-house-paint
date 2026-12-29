using System.Collections.Generic;
using BeaverKit;
using Timberborn.CharacterModelSystem;
using Timberborn.EnterableSystem;
using UnityEngine;

namespace HousePaint
{
    /// <summary>
    /// One visitor walks to a shower, turns around under the water while the paint runs off, shakes itself dry, walks back and sits down to look
    /// at the picture. Beaver Kit holds the beaver at a point that this moves.
    /// </summary>
    internal sealed class ShowerTrip
    {
        public const string Owner = "HousePaint";
        private const string Walking = "ForcedWalking";
        private const string KitWalking = "Jumping";
        private const string Showering = "Showering";
        private const string Shaking = "Dancing";
        private const string Resting = "Sitting";
        private const string WetFur = "WetFur";
        private const float TilesPerSecond = 1.3f;
        private const float DegreesPerSecond = 540f;
        private const float ShakeHours = 0.05f;

        /// <summary>The points an hour under the stock shower gives.</summary>
        private const float WetFurPerHour = 1f;

        private readonly Enterer _visitor;
        private readonly Shower _shower;
        private readonly IReadOnlyList<Vector3> _way;
        private readonly Quaternion _slotRotation;
        private readonly float _hours;
        private readonly Transform _walker;
        private Stage _stage;
        private int _next = 1;
        private float _since;
        private bool _clean;

        private ShowerTrip(Enterer visitor, Shower shower, IReadOnlyList<Vector3> way, Quaternion slotRotation, float hours)
        {
            _visitor = visitor;
            _shower = shower;
            _way = way;
            _slotRotation = slotRotation;
            _hours = hours;
            _walker = new GameObject("HousePaint.Walker").transform;
            _walker.SetPositionAndRotation(way[0], slotRotation);
        }

        private enum Stage { Going, Washing, Shaking, Returning, Resting }

        public bool Done => _stage == Stage.Resting;

        /// <summary>Null when something else holds the beaver, or when the player switched such moves off in Beaver Kit.</summary>
        /// <param name="way">From the place of the visitor to the place under the shower.</param>
        public static ShowerTrip Start(Enterer visitor, Shower shower, IReadOnlyList<Vector3> way, Quaternion slotRotation, float hours)
        {
            var trip = new ShowerTrip(visitor, shower, way, slotRotation, hours);
            if (!trip.Play(trip.WalkAnimation))
            {
                trip.End();
                return null;
            }

            shower.User = visitor;
            return trip;
        }

        /// <param name="day">The time of the game in days.</param>
        public void Update(float day)
        {
            if (!_shower && _stage < Stage.Returning) TurnBack();
            switch (_stage)
            {
                case Stage.Going:
                    if (!Walk(1)) return;
                    Enter(Stage.Washing, day, Showering);
                    _shower.Pour(true);
                    break;
                case Stage.Washing:
                    var share = (day - _since) * 24f / _hours;
                    _walker.rotation = _shower.Place.rotation * Quaternion.Euler(0f, 360f * Mathf.SmoothStep(0f, 1f, share), 0f);
                    if (share >= 0.5f) Clean();
                    if (share < 1f) return;
                    _shower.Pour(false);
                    Enter(Stage.Shaking, day, Has(Shaking) ? Shaking : Showering);
                    break;
                case Stage.Shaking:
                    if ((day - _since) * 24f < ShakeHours) return;
                    TurnBack();
                    break;
                case Stage.Returning:
                    if (!Walk(-1)) return;
                    _walker.SetPositionAndRotation(_way[0], _slotRotation);
                    Enter(Stage.Resting, day, Resting);
                    break;
            }
        }

        /// <summary>The visitor leaves, or the studio is gone.</summary>
        public void End()
        {
            Leave();
            Moves.Free(_visitor, Owner);
            Object.Destroy(_walker.gameObject);
        }

        private string WalkAnimation => Has(Walking) ? Walking : KitWalking;

        private void TurnBack()
        {
            Leave();
            _stage = Stage.Returning;
            _next = Mathf.Max(0, _next - 1);
            Play(WalkAnimation);
        }

        private void Leave()
        {
            if (!_shower || _shower.User != _visitor) return;
            _shower.Clear();
        }

        private void Enter(Stage stage, float day, string animation)
        {
            _stage = stage;
            _since = day;
            Play(animation);
        }

        /// <summary>Not Moves.Has, which writes a line in the log: kits and bots lack some of these, and that is fine.</summary>
        private bool Has(string animation) => _visitor.GetComponent<CharacterAnimator>().HasParameter(animation);

        private bool Play(string animation) => Moves.Place(_visitor, Owner, _walker, animation);

        /// <summary>True at the end of the way.</summary>
        private bool Walk(int direction)
        {
            var step = TilesPerSecond * Time.deltaTime;
            while (_next >= 0 && _next < _way.Count)
            {
                var goal = _way[_next];
                var toGoal = goal - _walker.position;
                var flat = new Vector3(toGoal.x, 0f, toGoal.z);
                if (flat.sqrMagnitude > 0.0001f)
                {
                    _walker.rotation = Quaternion.RotateTowards(_walker.rotation, Quaternion.LookRotation(flat), DegreesPerSecond * Time.deltaTime);
                }

                if (toGoal.magnitude > step)
                {
                    _walker.position += toGoal.normalized * step;
                    return false;
                }

                _walker.position = goal;
                step -= toGoal.magnitude;
                _next += direction;
            }

            return true;
        }

        private void Clean()
        {
            if (_clean) return;
            _clean = true;
            _visitor.GetComponent<BodyPaint>()?.Wash();
            Needs.Fill(_visitor, WetFur, WetFurPerHour * _hours);
        }
    }
}
