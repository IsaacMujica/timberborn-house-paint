using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HousePaint
{
    /// <summary>
    /// Where each point of a beaver's fur picture sits on its body. With that, paint is placed on the body itself: a splash is round on the
    /// beaver, however the picture is cut up, and it has the same share of the body on a child as on a grown-up.
    /// </summary>
    public sealed class BodySurface
    {
        private const int Splashes = 26;
        private const float SmallestSplash = 0.035f;
        private const float LargestSplash = 0.1f;
        private const float Wobble = 0.35f;

        /// <summary>Splashes start this far apart, so they don't run together and leave the rest of the body bare.</summary>
        private const float Apart = 0.13f;
        private const int Tries = 40;

        /// <summary>The front of the body above this share of its height gets no splashes, which keeps the eyes and teeth free.</summary>
        private const float Face = 0.6f;

        /// <summary>A bandage stops before the tip of the tail, so paint goes on past it by this share of its length.</summary>
        private const float PastBand = 0.5f;
        private const float WiderThanBand = 1.3f;

        private readonly int _size;
        private readonly Vector3[] _corners;
        private readonly Vector2[] _picture;
        private readonly int[] _triangles;
        private readonly int[] _welded;
        private readonly Vector3[] _place;
        private readonly bool[] _used;
        private readonly List<int> _usedPoints = new List<int>();
        private readonly Vector3 _middle;
        private readonly float _height;

        public BodySurface(Vector3[] corners, Vector2[] picture, int[] triangles, int size)
        {
            _size = size;
            _corners = corners;
            _picture = picture;
            _triangles = triangles;
            _welded = Weld(corners);
            _place = new Vector3[size * size];
            _used = new bool[size * size];
            Fill((point, a, b, c, weights) =>
            {
                _place[point] = corners[a] * weights.x + corners[b] * weights.y + corners[c] * weights.z;
                if (!_used[point]) _usedPoints.Add(point);
                _used[point] = true;
            });
            _middle = _usedPoints.Aggregate(Vector3.zero, (sum, point) => sum + _place[point]) / Mathf.Max(1, _usedPoints.Count);
            _height = corners.Max(corner => corner.y) - corners.Min(corner => corner.y);
        }

        public float UsedShare => _usedPoints.Count / (float)_used.Length;

        /// <summary>
        /// The whole hand or tail, starting from the band that a bandage covers and following the skin to the tip. Null when the band is not
        /// on this body.
        /// </summary>
        public float[] Limb(float[] band)
        {
            var start = _usedPoints.Where(point => band[point] > 0.5f).ToList();
            if (start.Count == 0) return null;
            var root = start.Select(point => _place[point]).OrderBy(place => (place - _middle).sqrMagnitude).First();
            var end = start.Select(point => _place[point]).OrderByDescending(place => (place - root).sqrMagnitude).First();
            var centre = start.Aggregate(Vector3.zero, (sum, point) => sum + _place[point]) / start.Count;
            var along = (end - root).normalized;
            var inner = start.Min(point => Along(_place[point]));
            var outer = start.Max(point => Along(_place[point]));
            var length = outer - inner;
            var width = start.Max(point => Aside(_place[point])) * WiderThanBand;

            var painted = new HashSet<int>();
            var next = new Queue<int>();
            for (var corner = 0; corner < _corners.Length; corner++)
            {
                if (Along(_corners[corner]) <= outer && OnLimb(corner) && painted.Add(_welded[corner])) next.Enqueue(_welded[corner]);
            }

            var neighbours = Neighbours();
            while (next.Count > 0)
            {
                foreach (var corner in neighbours[next.Dequeue()])
                {
                    if (OnLimb(corner) && painted.Add(corner)) next.Enqueue(corner);
                }
            }

            var shape = new float[_place.Length];
            Fill((point, a, b, c, weights) =>
            {
                var share = (painted.Contains(_welded[a]) ? weights.x : 0f) + (painted.Contains(_welded[b]) ? weights.y : 0f) + (painted.Contains(_welded[c]) ? weights.z : 0f);
                shape[point] = Soft((share + Wobble * (Noise(_place[point] / _height * 22f) - 0.5f) - 0.35f) * 6f);
            });
            return Spread(shape);

            float Along(Vector3 place) => Vector3.Dot(place - centre, along);
            float Aside(Vector3 place) => (place - centre - along * Along(place)).magnitude;
            bool OnLimb(int corner) => Along(_corners[corner]) >= inner && Along(_corners[corner]) <= outer + length * PastBand && Aside(_corners[corner]) <= width;
        }

        /// <summary>Round splashes all over the body, but not in the face.</summary>
        public float[] Splash(int seed)
        {
            var random = new System.Random(seed);
            var shape = new float[_place.Length];
            if (_usedPoints.Count == 0) return shape;
            var tail = _corners.OrderByDescending(corner => Flat(corner - _middle).sqrMagnitude).First(); // nothing sticks out further
            var faceBottom = _corners.Min(corner => corner.y) + Face * _height;
            var centres = new List<Vector3>();
            for (var attempt = 0; attempt < Splashes * Tries && centres.Count < Splashes; attempt++)
            {
                var place = _place[_usedPoints[random.Next(_usedPoints.Count)]];
                var inFace = place.y > faceBottom && Vector3.Dot(place - _middle, Flat(tail - _middle)) < 0f;
                if (!inFace && centres.All(other => (other - place).magnitude > Apart * _height)) centres.Add(place);
            }

            foreach (var centre in centres)
            {
                var share = (float)random.NextDouble();
                var radius = _height * Mathf.Lerp(SmallestSplash, LargestSplash, share * share);
                foreach (var point in _usedPoints)
                {
                    var distance = (_place[point] - centre).magnitude / radius;
                    if (distance > 1.5f) continue;
                    distance += Wobble * (Noise(_place[point] / radius * 1.6f) - 0.5f) * 2f;
                    shape[point] = Mathf.Max(shape[point], Soft((1f - distance) * 5f));
                }
            }
            return Spread(shape);
        }

        private static Vector3 Flat(Vector3 direction) => new Vector3(direction.x, 0f, direction.z);

        /// <summary>Two points past every seam, so no unpainted line shows where the picture is cut.</summary>
        private float[] Spread(float[] shape)
        {
            var known = (bool[])_used.Clone();
            for (var step = 0; step < 2; step++)
            {
                var before = (bool[])known.Clone();
                for (var point = 0; point < shape.Length; point++)
                {
                    if (before[point]) continue;
                    var x = point % _size;
                    var near = new[] { x > 0 ? point - 1 : -1, x < _size - 1 ? point + 1 : -1, point - _size, point + _size };
                    var found = near.Where(other => other >= 0 && other < shape.Length && before[other]).ToList();
                    if (found.Count == 0) continue;
                    shape[point] = found.Average(other => shape[other]);
                    known[point] = true;
                }
            }
            return shape;
        }

        private delegate void Visit(int point, int a, int b, int c, Vector3 weights);

        /// <summary>Goes over every point of the picture that a triangle of the body uses.</summary>
        private void Fill(Visit visit)
        {
            for (var index = 0; index < _triangles.Length; index += 3)
            {
                int a = _triangles[index], b = _triangles[index + 1], c = _triangles[index + 2];
                Vector2 p = _picture[a] * _size, q = _picture[b] * _size, r = _picture[c] * _size;
                var area = (q.x - p.x) * (r.y - p.y) - (r.x - p.x) * (q.y - p.y);
                if (Mathf.Abs(area) < 1e-6f) continue;
                var bottom = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p.y, Mathf.Min(q.y, r.y))));
                var top = Mathf.Min(_size - 1, Mathf.CeilToInt(Mathf.Max(p.y, Mathf.Max(q.y, r.y))));
                var left = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p.x, Mathf.Min(q.x, r.x))));
                var right = Mathf.Min(_size - 1, Mathf.CeilToInt(Mathf.Max(p.x, Mathf.Max(q.x, r.x))));
                for (var y = bottom; y <= top; y++)
                {
                    for (var x = left; x <= right; x++)
                    {
                        float u = x + 0.5f, v = y + 0.5f;
                        var second = ((u - p.x) * (r.y - p.y) - (r.x - p.x) * (v - p.y)) / area;
                        var third = ((q.x - p.x) * (v - p.y) - (u - p.x) * (q.y - p.y)) / area;
                        if (second < 0f || third < 0f || second + third > 1f) continue;
                        visit(y * _size + x, a, b, c, new Vector3(1f - second - third, second, third));
                    }
                }
            }
        }

        /// <summary>The model has a corner more than once where the picture is cut. Each gets the number of the first one in that place.</summary>
        private static int[] Weld(Vector3[] corners)
        {
            var first = new Dictionary<(int, int, int), int>();
            return corners.Select((corner, index) =>
            {
                var place = (Mathf.RoundToInt(corner.x * 10000f), Mathf.RoundToInt(corner.y * 10000f), Mathf.RoundToInt(corner.z * 10000f));
                if (!first.ContainsKey(place)) first.Add(place, index);
                return first[place];
            }).ToArray();
        }

        private Dictionary<int, HashSet<int>> Neighbours()
        {
            var neighbours = _welded.Distinct().ToDictionary(corner => corner, _ => new HashSet<int>());
            for (var index = 0; index < _triangles.Length; index++)
            {
                var other = index % 3 == 2 ? index - 2 : index + 1;
                int from = _welded[_triangles[index]], to = _welded[_triangles[other]];
                neighbours[from].Add(to);
                neighbours[to].Add(from);
            }
            return neighbours;
        }

        private static float Soft(float value)
        {
            value = Mathf.Clamp01(value);
            return value * value * (3f - 2f * value);
        }

        /// <summary>Smooth random values between 0 and 1 in space. Unity's own noise only knows two directions.</summary>
        private static float Noise(Vector3 place)
        {
            int x = Mathf.FloorToInt(place.x), y = Mathf.FloorToInt(place.y), z = Mathf.FloorToInt(place.z);
            float u = Soft(place.x - x), v = Soft(place.y - y), w = Soft(place.z - z);
            return Mathf.Lerp(
                Mathf.Lerp(Mathf.Lerp(Hash(x, y, z), Hash(x + 1, y, z), u), Mathf.Lerp(Hash(x, y + 1, z), Hash(x + 1, y + 1, z), u), v),
                Mathf.Lerp(Mathf.Lerp(Hash(x, y, z + 1), Hash(x + 1, y, z + 1), u), Mathf.Lerp(Hash(x, y + 1, z + 1), Hash(x + 1, y + 1, z + 1), u), v), w);
        }

        private static float Hash(int x, int y, int z)
        {
            unchecked
            {
                var hash = (uint)(x * 374761393 + y * 668265263 + z * 2147483647);
                hash = (hash ^ (hash >> 13)) * 1274126177u;
                return ((hash ^ (hash >> 16)) & 0xffff) / 65535f;
            }
        }
    }
}
