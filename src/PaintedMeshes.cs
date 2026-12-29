using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Timberborn.BlueprintSystem;
using Timberborn.PrefabOptimization;
using Timberborn.SingletonSystem;
using UnityEngine;

namespace HousePaint
{
    /// <summary>What a painted house shows. Walls is null when the walls are still part of the house's own mesh.</summary>
    public sealed class PaintedMesh
    {
        public readonly Mesh House;
        public readonly Mesh Walls;

        public PaintedMesh(Mesh house, Mesh walls)
        {
            House = house;
            Walls = walls;
        }
    }

    /// <summary>One copy of a house's mesh for each colour in use, shared by every house of that kind. When the walls
    /// need a material of their own, they get a mesh of their own.</summary>
    public sealed class PaintedMeshes : IUnloadableSingleton
    {
        private readonly WallFinder _walls;
        private readonly PaleWalls _pale;
        private readonly Dictionary<(Mesh, string, string), PaintedMesh> _painted = new Dictionary<(Mesh, string, string), PaintedMesh>();

        public PaintedMeshes(WallFinder walls, PaleWalls pale)
        {
            _walls = walls;
            _pale = pale;
        }

        public bool HasWalls(Blueprint house, Mesh original) => _walls.Find(house, original) != null;

        /// <summary>The original mesh when it has no walls or no colour is asked for.</summary>
        public PaintedMesh Get(Blueprint house, Mesh original, Paint paint)
        {
            if (paint == null) return new PaintedMesh(original, null);
            var key = (original, paint.Id, _pale.Choice);
            if (_painted.TryGetValue(key, out var painted)) return painted;
            var clock = Stopwatch.StartNew();
            var walls = _walls.Find(house, original);
            painted = walls == null ? new PaintedMesh(original, null) : Copy(original, walls, paint, _pale.For(house), _pale.NeedsMaterial(house));
            _painted.Add(key, painted);
            if (walls != null) Log.Write($"{house.Name}, {original.name}: {paint.Id} mesh made in {clock.Elapsed.TotalMilliseconds:0.0} ms, {_painted.Count} meshes so far");
            return painted;
        }

        public void Unload()
        {
            foreach (var pair in _painted)
            {
                if (pair.Value.House != pair.Key.Item1) UnityEngine.Object.Destroy(pair.Value.House);
                if (pair.Value.Walls) UnityEngine.Object.Destroy(pair.Value.Walls);
            }
        }

        private static PaintedMesh Copy(Mesh original, Walls walls, Paint paint, AutoAtlasFragment pale, bool ownPart)
        {
            var copy = UnityEngine.Object.Instantiate(original);
            copy.name = original.name; // the game reads meaning into mesh names
            var colors = original.colors32;
            for (var index = 0; index < walls.Vertices.Length; index++)
            {
                var from = walls.Untinted[index];
                colors[walls.Vertices[index]] = new Color32(Mix(from.r, paint.Color.r), Mix(from.g, paint.Color.g), Mix(from.b, paint.Color.b), from.a);
            }

            copy.colors32 = colors;
            if (pale != null)
            {
                var uv = copy.uv;
                for (var index = 0; index < walls.Vertices.Length; index++) uv[walls.Vertices[index]] = walls.OwnPicture[index] * pale.UVScale + pale.UVOffset;
                copy.uv = uv;
            }

            return new PaintedMesh(copy, ownPart ? SplitOff(copy, walls) : null);
        }

        private static Mesh SplitOff(Mesh copy, Walls walls)
        {
            var isWall = new bool[copy.vertexCount];
            foreach (var index in walls.Vertices) isWall[index] = true;
            var boards = UnityEngine.Object.Instantiate(copy);
            boards.name = "HousePaint.Walls";
            var uv = boards.uv;
            for (var index = 0; index < walls.Vertices.Length; index++) uv[walls.Vertices[index]] = walls.OwnPicture[index];
            boards.uv = uv;

            var wallCorners = new List<int>();
            for (var part = 0; part < copy.subMeshCount; part++)
            {
                var corners = copy.GetTriangles(part);
                var triangles = Enumerable.Range(0, corners.Length / 3).ToLookup(triangle => isWall[corners[triangle * 3]]);
                wallCorners.AddRange(triangles[true].SelectMany(triangle => new ArraySegment<int>(corners, triangle * 3, 3)));
                copy.SetTriangles(triangles[false].SelectMany(triangle => new ArraySegment<int>(corners, triangle * 3, 3)).ToArray(), part);
            }

            boards.subMeshCount = 1;
            boards.SetTriangles(wallCorners, 0);
            return boards;
        }

        private static byte Mix(byte a, byte b) => (byte)Math.Min(255, a * b / 255);
    }
}
