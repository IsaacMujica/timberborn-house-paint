using System.Collections.Generic;
using System.Linq;
using Timberborn.BaseComponentSystem;
using Timberborn.BlockSystem;
using Timberborn.BlueprintSystem;
using UnityEngine;

namespace HousePaint
{
    /// <summary>One tile of floor with the boards of our buildings. Buildings and paths stand on it, so a whole workshop can share one floor.</summary>
    public sealed record HousePaintFloorSpec : ComponentSpec
    {
        /// <summary>The border on each side: Front, Back, Left and Right come after this.</summary>
        [Serialize] public string EdgePrefix { get; init; }

        /// <summary>The same boards with other grain, so that a large floor doesn't repeat. One of them shows.</summary>
        [Serialize] public string BoardsPrefix { get; init; }
    }

    /// <summary>The finished floor tiles of the town, by where they are.</summary>
    public sealed class FloorTiles
    {
        private readonly Dictionary<Vector3Int, FloorTile> _tiles = new Dictionary<Vector3Int, FloorTile>();

        internal bool Has(Vector3Int place) => _tiles.ContainsKey(place);

        internal void Add(FloorTile tile, Vector3Int place)
        {
            _tiles[place] = tile;
            tile.ShowEdges();
            RefreshAround(place);
        }

        internal void Remove(FloorTile tile, Vector3Int place)
        {
            if (!_tiles.TryGetValue(place, out var known) || known != tile) return;
            _tiles.Remove(place);
            RefreshAround(place);
        }

        private void RefreshAround(Vector3Int place)
        {
            foreach (var side in FloorTile.Sides)
            {
                if (_tiles.TryGetValue(place + side.Step, out var neighbour)) neighbour.ShowEdges();
            }
        }
    }

    /// <summary>Shows a border only where the floor ends. While it is being placed or built there is none.</summary>
    public sealed class FloorTile : BaseComponent, IAwakableComponent, IFinishedStateListener
    {
        internal static readonly (string Name, Vector3Int Step)[] Sides =
        {
            ("Front", new Vector3Int(0, -1, 0)), ("Back", new Vector3Int(0, 1, 0)), ("Left", new Vector3Int(-1, 0, 0)), ("Right", new Vector3Int(1, 0, 0)),
        };

        private readonly FloorTiles _tiles;
        private BlockObject _blockObject;
        private GameObject[] _edges;
        private GameObject[] _boards;

        public FloorTile(FloorTiles tiles)
        {
            _tiles = tiles;
        }

        public void Awake()
        {
            var spec = GetComponent<HousePaintFloorSpec>();
            _blockObject = GetComponent<BlockObject>();
            var parts = GameObject.GetComponentsInChildren<Transform>(true).Select(part => part.gameObject).ToList();
            _edges = Sides.Select(side => parts.First(part => part.name == spec.EdgePrefix + side.Name)).ToArray();
            _boards = parts.Where(part => part.name.StartsWith(spec.BoardsPrefix)).ToArray();
            foreach (var edge in _edges) edge.SetActive(false);
            ShowBoards(0);
        }

        public void OnEnterFinishedState()
        {
            var place = _blockObject.Coordinates;
            ShowBoards(((place.x * 7 + place.y * 13 + place.x * place.y * 5) & int.MaxValue) % _boards.Length);
            _tiles.Add(this, place);
        }

        public void OnExitFinishedState() => _tiles.Remove(this, _blockObject.Coordinates);

        internal void ShowEdges()
        {
            for (var i = 0; i < Sides.Length; i++) _edges[i].SetActive(!_tiles.Has(_blockObject.TransformCoordinates(Sides[i].Step)));
        }

        private void ShowBoards(int shown)
        {
            for (var i = 0; i < _boards.Length; i++) _boards[i].SetActive(i == shown);
        }
    }
}
