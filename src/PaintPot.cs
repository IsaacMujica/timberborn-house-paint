using System.Collections.Generic;
using System.Linq;
using Timberborn.BaseComponentSystem;
using Timberborn.BlueprintSystem;
using Timberborn.Buildings;
using Timberborn.EntitySystem;
using Timberborn.SingletonSystem;
using Timberborn.Workshops;
using UnityEngine;

namespace HousePaint
{
    /// <summary>A workshop with an open pot of paint on show.</summary>
    public sealed record HousePaintPaintPotSpec : ComponentSpec
    {
        /// <summary>The child of the finished model that is only paint.</summary>
        [Serialize] public string PartName { get; init; }

        /// <summary>The paint it is drawn with. It also stays while no recipe is chosen.</summary>
        [Serialize] public string DrawnPaint { get; init; }
    }

    /// <summary>Shows the paint of the chosen recipe in the pot.</summary>
    public sealed class PaintPot : BaseComponent, IInitializableEntity
    {
        private readonly PotColours _colours;
        private Manufactory _manufactory;
        private Paint _drawn;
        private MeshFilter[] _filters;
        private Mesh[] _originals;

        public PaintPot(PotColours colours) => _colours = colours;

        public void InitializeEntity()
        {
            var spec = GetComponent<HousePaintPaintPotSpec>();
            _drawn = Paint.Find(spec.DrawnPaint);
            _filters = GetComponent<BuildingModel>().FinishedModel.GetComponentsInChildren<Transform>(true).Where(part => part.name == spec.PartName)
                .SelectMany(part => part.GetComponentsInChildren<MeshFilter>(true)).ToArray();
            _originals = _filters.Select(filter => filter.sharedMesh).ToArray();
            if (_filters.Length == 0) Log.Problem($"no {spec.PartName} in this workshop, the pot keeps its colour");
            _manufactory = GetComponent<Manufactory>();
            _manufactory.RecipeChanged += (_, __) => Show();
            Show();
        }

        private void Show()
        {
            var goods = _manufactory.HasCurrentRecipe ? _manufactory.CurrentRecipe.Products.Select(product => product.Id).ToList() : new List<string>();
            var paint = Paint.All.FirstOrDefault(one => goods.Contains(one.GoodId)) ?? _drawn;
            for (var index = 0; index < _filters.Length; index++) _filters[index].sharedMesh = _colours.Get(_originals[index], _drawn, paint);
        }
    }

    /// <summary>One copy of a pot's mesh for each paint in use, shared by all workshops of that kind.</summary>
    public sealed class PotColours : IUnloadableSingleton
    {
        private readonly Dictionary<(Mesh, Paint), Mesh> _meshes = new Dictionary<(Mesh, Paint), Mesh>();

        public Mesh Get(Mesh original, Paint drawn, Paint paint)
        {
            if (paint == drawn || !original.isReadable) return original;
            if (_meshes.TryGetValue((original, paint), out var known)) return known;
            var copy = Object.Instantiate(original);
            copy.name = original.name;
            Color from = drawn.Color;
            Color to = paint.Color;
            copy.colors = original.colors.Select(corner => new Color(corner.r * to.r / from.r, corner.g * to.g / from.g, corner.b * to.b / from.b, corner.a)).ToArray();
            _meshes.Add((original, paint), copy);
            return copy;
        }

        public void Unload()
        {
            foreach (var mesh in _meshes.Values) Object.Destroy(mesh);
        }
    }
}
