using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Timberborn.AssetSystem;
using Timberborn.BlueprintSystem;
using Timberborn.SingletonSystem;
using Timberborn.Timbermesh;
using UnityEngine;

namespace HousePaint
{
    /// <summary>Which corners of a house's mesh belong to its walls, and the colours they had before the game tinted them.</summary>
    public sealed class Walls
    {
        public int[] Vertices;
        public Color32[] Untinted;

        /// <summary>Where each corner sits in its material's own picture, before that became a tile of the shared one.</summary>
        public Vector2[] OwnPicture;
    }

    /// <summary>
    /// The game melts all materials of a building into one picture and writes each material's colour into the mesh, so a finished house no
    /// longer knows which part is wall. This reads the model file once more with the game's own importer, where the material names are still
    /// there. A house is only painted when every corner of that second reading is where the finished mesh has it.
    /// </summary>
    public sealed class WallFinder : IUnloadableSingleton
    {
        private const float Tolerance = 1e-4f;

        private readonly IAssetLoader _assets;
        private readonly TimbermeshImporter _importer;
        private readonly Dictionary<string, List<Mesh>> _modelMeshes = new Dictionary<string, List<Mesh>>();
        private readonly Dictionary<Mesh, string[]> _materials = new Dictionary<Mesh, string[]>();
        private readonly Dictionary<Mesh, Walls> _walls = new Dictionary<Mesh, Walls>();

        public WallFinder(IAssetLoader assets, TimbermeshImporter importer)
        {
            _assets = assets;
            _importer = importer;
        }

        /// <summary>Null when this mesh has no walls to paint.</summary>
        public Walls Find(Blueprint house, Mesh finished)
        {
            if (_walls.TryGetValue(finished, out var known)) return known;
            Walls found = null;
            try
            {
                found = Search(house, finished);
            }
            catch (Exception exception)
            {
                Debug.LogError($"{Log.Mark}{house.Name}, {finished.name}: left unpainted, {exception}");
            }

            _walls.Add(finished, found);
            return found;
        }

        public void Unload()
        {
            foreach (var mesh in _materials.Keys) UnityEngine.Object.Destroy(mesh);
        }

        private Walls Search(Blueprint house, Mesh finished)
        {
            if (!finished.isReadable)
            {
                Log.Problem($"{house.Name}, {finished.name}: left unpainted, the mesh can't be read");
                return null;
            }

            var named = ModelMeshes(house).Where(mesh => mesh.name == finished.name).ToList();
            var source = named.FirstOrDefault(mesh => SameShape(mesh, finished));
            if (source == null)
            {
                Log.Problem($"{house.Name}, {finished.name}: left unpainted, {named.Count} parts of that name in the model and none matches");
                return null;
            }

            var owner = new int[source.vertexCount]; // 0 unused, 1 wall, 2 something else
            var materials = _materials[source];
            var wall = WallMaterials.Of(ModelMeshes(house).SelectMany(mesh => _materials[mesh]));
            for (var part = 0; part < source.subMeshCount; part++)
            {
                var kind = materials[part] == wall ? 1 : 2;
                foreach (var index in source.GetIndices(part)) owner[index] = Math.Max(owner[index], kind);
            }

            var vertices = Enumerable.Range(0, owner.Length).Where(index => owner[index] == 1).ToArray();
            Log.Write($"{house.Name}, {finished.name}: {vertices.Length} of {owner.Length} corners are wall ({wall ?? "no wall material"}); materials {string.Join(", ", materials)}");
            var colors = source.colors32;
            var uv = source.uv;
            return vertices.Length == 0 ? null : new Walls
            {
                Vertices = vertices,
                Untinted = vertices.Select(index => colors.Length == 0 ? new Color32(255, 255, 255, 255) : colors[index]).ToArray(),
                OwnPicture = vertices.Select(index => uv[index]).ToArray()
            };
        }

        private static bool SameShape(Mesh a, Mesh b)
        {
            if (a.vertexCount != b.vertexCount) return false;
            var first = a.vertices;
            var second = b.vertices;
            for (var index = 0; index < first.Length; index++)
            {
                if ((first[index] - second[index]).sqrMagnitude > Tolerance * Tolerance) return false;
            }

            return true;
        }

        private List<Mesh> ModelMeshes(Blueprint house)
        {
            if (_modelMeshes.TryGetValue(house.Name, out var meshes)) return meshes;
            meshes = new List<Mesh>();
            var holder = new GameObject("HousePaint.Model");
            holder.SetActive(false);
            try
            {
                foreach (var path in ModelPaths(house).Where(IsFinished).Distinct())
                {
                    using (var stream = new MemoryStream(_assets.Load<BinaryData>(path).Bytes)) _importer.Import(stream, holder.transform);
                }

                foreach (var filter in holder.GetComponentsInChildren<MeshFilter>(true))
                {
                    meshes.Add(filter.sharedMesh);
                    _materials[filter.sharedMesh] = filter.GetComponent<MeshRenderer>().sharedMaterials.Select(material => material.name).ToArray();
                }
            }
            finally
            {
                UnityEngine.Object.Destroy(holder);
            }

            _modelMeshes.Add(house.Name, meshes);
            return meshes;
        }

        /// <summary>A building site has scaffolding, whose boards say nothing about the walls.</summary>
        private static bool IsFinished(string path) => !path.Contains(".ConstructionStage");

        private static IEnumerable<string> ModelPaths(Blueprint blueprint)
        {
            foreach (var model in blueprint.Specs.OfType<TimbermeshSpec>()) yield return model.Model.Path;
            foreach (var path in blueprint.Children.SelectMany(ModelPaths)) yield return path;
        }
    }
}

