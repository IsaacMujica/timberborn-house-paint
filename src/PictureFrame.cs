using System;
using System.Collections.Generic;
using System.Linq;
using Timberborn.BaseComponentSystem;
using Timberborn.Buildings;
using Timberborn.Persistence;
using Timberborn.Rendering;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HousePaint
{
    /// <summary>A picture on the wall.</summary>
    public sealed class Hanging
    {
        public readonly PictureKind Kind;
        public readonly int Design;

        /// <summary>The day on which it comes down.</summary>
        public readonly float Until;

        public Hanging(PictureKind kind, int design, float until)
        {
            Kind = kind;
            Design = design;
            Until = until;
        }

        public string NameKey => $"HousePaint.Picture.{Kind.GoodId}.{Design}";
    }

    /// <summary>Writes hanging pictures into a save and reads them back.</summary>
    internal static class HangingList
    {
        private static readonly ListKey<string> GoodsKey = new ListKey<string>("Goods");
        private static readonly ListKey<int> DesignsKey = new ListKey<int>("Designs");
        private static readonly ListKey<float> UntilKey = new ListKey<float>("Until");

        public static void Save(IObjectSaver saver, IReadOnlyCollection<Hanging> pictures)
        {
            saver.Set(GoodsKey, pictures.Select(picture => picture.Kind.GoodId).ToList());
            saver.Set(DesignsKey, pictures.Select(picture => picture.Design).ToList());
            saver.Set(UntilKey, pictures.Select(picture => picture.Until).ToList());
        }

        public static IEnumerable<Hanging> Load(IObjectLoader loader)
        {
            var goods = loader.Get(GoodsKey);
            var designs = loader.Get(DesignsKey);
            var until = loader.Get(UntilKey);
            for (var index = 0; index < goods.Count && index < designs.Count && index < until.Count; index++)
            {
                var kind = PictureKind.Find(goods[index]);
                if (kind != null) yield return new Hanging(kind, Mathf.Clamp(designs[index], 0, PictureKind.Designs - 1), until[index]);
            }
        }
    }

    /// <summary>A spot in a building's model where a picture can hang.</summary>
    public sealed class PictureFrame
    {
        private readonly Vector2 _size;
        private readonly MeshRenderer _building;
        private readonly EntityMaterials _materials;
        private readonly PictureSheets _sheets;
        private readonly Transform _spot;
        private MeshFilter _filter;
        private MeshRenderer _renderer;
        private string _faction;

        public PictureFrame(Transform spot, BaseComponent building, Vector2 size, PictureSheets sheets)
        {
            _size = size;
            _spot = spot;
            _sheets = sheets;
            _building = Model(building).GetComponentInChildren<MeshRenderer>(true);
            _materials = building.GetComponent<EntityMaterials>();
        }

        /// <summary>The empty children of the finished model whose names start with this.</summary>
        public static IEnumerable<Transform> Spots(BaseComponent building, string keyword) => Model(building).GetComponentsInChildren<Transform>(true)
            .Where(part => part.name.StartsWith(keyword, StringComparison.Ordinal)).OrderBy(part => part.name, StringComparer.Ordinal).ToList();

        /// <summary>Null while the frame is empty.</summary>
        public Hanging Picture { get; private set; }

        public void Show(Hanging picture)
        {
            Picture = picture;
            if (picture == null)
            {
                if (_renderer) _renderer.gameObject.SetActive(false);
                return;
            }

            if (!_renderer) AddRenderer();
            _renderer.gameObject.SetActive(true);
            _filter.sharedMesh = _sheets.Get(picture.Kind, picture.Design, _size);
            _renderer.enabled = _building.enabled; // the game switches renderers off to hide a model, and only when something changes
            _renderer.shadowCastingMode = _building.shadowCastingMode;
            if (_faction == picture.Kind.Faction) return;
            if (_faction != null) _materials.DestroyMaterial(_renderer.sharedMaterial);
            _faction = picture.Kind.Faction;
            var made = _sheets.Material(_building, _faction);
            _renderer.sharedMaterial = made;
            var own = _renderer.material; // Unity makes the renderer's own copy the first time anyone asks, and the game does
            if (own != made) Object.Destroy(made);
            _materials.AddMaterial(_renderer.transform, own);
        }

        private static GameObject Model(BaseComponent building) => building.GetComponent<BuildingModel>().FinishedModel;

        /// <summary>Not before the first picture: the game colours every renderer of a model and fails on one without a material.</summary>
        private void AddRenderer()
        {
            var picture = new GameObject("HousePaint.Picture") { layer = _building.gameObject.layer };
            picture.transform.SetParent(_spot, false);
            _filter = picture.AddComponent<MeshFilter>();
            _renderer = picture.AddComponent<MeshRenderer>();
            _renderer.renderingLayerMask = _building.renderingLayerMask;
        }
    }
}
