using System.Collections.Generic;
using System.Linq;
using Timberborn.BaseComponentSystem;
using Timberborn.BlockSystem;
using Timberborn.BlueprintSystem;
using Timberborn.Buildings;
using Timberborn.DwellingSystem;
using Timberborn.EntitySystem;
using Timberborn.GameDistricts;
using Timberborn.Persistence;
using Timberborn.Rendering;
using Timberborn.TemplateSystem;
using Timberborn.WorldPersistence;
using UnityEngine;

namespace HousePaint
{
    /// <summary>
    /// The colour a house shows, the one it should get, who chose that, and how much paint is on the walls already.
    /// The save holds only that, in a block the game skips when the mod is gone.
    /// </summary>
    public sealed class PaintedHouse : BaseComponent, IInitializableEntity, IPersistentEntity, IRegisteredComponent, IFinishedStateListener, IDeletableEntity
    {
        private const int BedsPerPaint = 2;

        private static readonly ComponentKey HouseKey = new ComponentKey("HousePaint.PaintedHouse");
        private static readonly PropertyKey<string> PaintKey = new PropertyKey<string>("Paint");
        private static readonly PropertyKey<bool> ByPlayerKey = new PropertyKey<bool>("ByPlayer");
        private static readonly PropertyKey<string> WantedKey = new PropertyKey<string>("Wanted");
        private static readonly PropertyKey<int> LayersKey = new PropertyKey<int>("Layers");

        private readonly PaintedMeshes _meshes;
        private readonly PaleWalls _pale;
        private readonly ResidentsChoice _residents;
        private readonly PaintJobs _jobs;
        private readonly List<Part> _parts = new List<Part>();
        private EntityMaterials _materials;
        private Blueprint _blueprint;
        private DistrictBuilding _building;
        private bool? _canBePainted;

        public PaintedHouse(PaintedMeshes meshes, PaleWalls pale, ResidentsChoice residents, PaintJobs jobs)
        {
            _meshes = meshes;
            _pale = pale;
            _residents = residents;
            _jobs = jobs;
        }

        /// <summary>The colour on the walls. Null for none.</summary>
        public string PaintId { get; private set; }

        /// <summary>The colour that can be seen: none while the player has switched paint off.</summary>
        public string ShownId => PaintSettings.On ? PaintId : null;

        /// <summary>The colour the walls should have. Painters work until both are the same.</summary>
        public string WantedId { get; private set; }

        /// <summary>Barrels of the wanted colour that are on the walls already. The new colour shows when all are.</summary>
        public int PaintUsed { get; private set; }

        public int PaintNeeded => System.Math.Max(1, (Dwelling.MaxBeavers + BedsPerPaint - 1) / BedsPerPaint);

        public int PaintMissing => PaintNeeded - PaintUsed;

        public Paint WantedPaint => Paint.Find(WantedId);

        /// <summary>The day from which painters try again after they couldn't get here. Not saved.</summary>
        public float TryAgain { get; set; }

        public bool WantsPaint => PaintSettings.On && Finished && WantedId != null && WantedId != PaintId && CanBePainted;

        /// <summary>The beaver at work on this house, or null. One at a time.</summary>
        public Painter Painter { get; set; }

        /// <summary>True once the player decided, also when the decision is no paint. Residents can't change it then.</summary>
        public bool ByPlayer { get; private set; }

        /// <summary>A house that is still being built keeps its colour in mind and shows it once it stands.</summary>
        public bool Finished { get; private set; }

        /// <summary>What its district decided for all houses. Null without a district, as in the first moments after loading.</summary>
        public DistrictPaint District => _building.District ? _building.District.GetComponent<DistrictPaint>() : null;

        public Dwelling Dwelling { get; private set; }

        /// <summary>False when the mod finds no walls on this house. Looked up when first needed, because it reads the model again.</summary>
        public bool CanBePainted => _canBePainted ??= _parts.Any(part => _meshes.HasWalls(_blueprint, part.Original));

        public void InitializeEntity()
        {
            _blueprint = GetComponent<TemplateSpec>().Blueprint;
            _materials = GetComponent<EntityMaterials>();
            var model = GetComponent<BuildingModel>();
            AddParts(model.FinishedModel);
            AddParts(model.FinishedUncoveredModel);
            if (PaintId != null && !CanBePainted) Clear();
            Dwelling = GetComponent<Dwelling>();
            Dwelling.NumberOfDwellersChanged += (_, __) => _residents.ResidentsChanged(this);
            _building = GetComponent<DistrictBuilding>();
            _building.ReassignedDistrict += (_, __) => _residents.ResidentsChanged(this);
            _residents.ResidentsChanged(this);
        }

        /// <summary>The game calls this after InitializeEntity, for a loaded house too. A finished house never goes back to unfinished.</summary>
        public void OnEnterFinishedState()
        {
            Finished = true;
            if (PaintId != null) Apply();
            _jobs.Update(this);
        }

        public void OnExitFinishedState()
        {
        }

        public void SetByPlayer(string id)
        {
            if (!CanBePainted) return;
            ByPlayer = true;
            SetPaint(id);
        }

        /// <summary>The colour stays until the district or a resident chooses another.</summary>
        public void LeaveToResidents()
        {
            ByPlayer = false;
            _residents.ResidentsChanged(this);
        }

        /// <summary>A rule for every house of the district that the player didn't decide one by one. Null for no paint.</summary>
        public void SetByDistrict(string id)
        {
            if (!ByPlayer && CanBePainted) SetPaint(id);
        }

        public void SetByResident(Resident resident)
        {
            if (ByPlayer || !CanBePainted) return;
            var id = resident.Favourite;
            if (id != WantedId) Log.Write($"{resident.FirstName} chose {id} for {_blueprint.Name}, was {PaintId ?? "plain"}");
            SetPaint(id);
        }

        /// <summary>For the test button: plain again, and open to everyone.</summary>
        public void Clear()
        {
            ByPlayer = false;
            SetPaint(null);
        }

        /// <summary>A painter has put one more barrel on the walls.</summary>
        public void AddPaint()
        {
            PaintUsed++;
            if (PaintUsed >= PaintNeeded) FinishPainting();
        }

        /// <summary>Also for the test button that needs no beavers.</summary>
        public void FinishPainting()
        {
            PaintUsed = 0;
            PaintId = WantedId;
            Apply();
            _jobs.Update(this);
        }

        public void DeleteEntity()
        {
            WantedId = null; // its painter stops
            _jobs.Forget(this);
        }

        /// <summary>The player turned the main switch. A colour that is on the walls or was chosen comes back with it.</summary>
        public void Switched()
        {
            if (Finished) Apply();
            _jobs.Update(this);
            _residents.ResidentsChanged(this);
        }

        /// <summary>Taking paint off is free. Going back to the colour that is still on the walls is too.</summary>
        private void SetPaint(string id)
        {
            if (WantedId == id) return;
            WantedId = id;
            PaintUsed = 0;
            if (id == null && PaintId != null)
            {
                PaintId = null;
                Apply();
            }

            _jobs.Update(this);
        }

        /// <summary>For the test buttons that change how every colour is drawn.</summary>
        public void Repaint() => Apply();

        public void Save(IEntitySaver entitySaver)
        {
            if (PaintId == null && WantedId == null && !ByPlayer) return;
            var saver = entitySaver.GetComponent(HouseKey);
            saver.Set(PaintKey, PaintId ?? "");
            saver.Set(ByPlayerKey, ByPlayer);
            saver.Set(WantedKey, WantedId ?? "");
            saver.Set(LayersKey, PaintUsed);
        }

        public void Load(IEntityLoader entityLoader)
        {
            if (!entityLoader.TryGetComponent(HouseKey, out var loader)) return;
            PaintId = Known(loader.Get(PaintKey));
            ByPlayer = loader.Get(ByPlayerKey);
            WantedId = loader.Has(WantedKey) ? Known(loader.Get(WantedKey)) : PaintId; // builds before 0.1 painted at once
            if (loader.Has(LayersKey)) PaintUsed = loader.Get(LayersKey);
        }

        private static string Known(string id) => Paint.Find(id)?.Id;

        private void AddParts(GameObject model)
        {
            if (!model) return;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true)) _parts.Add(new Part(filter));
        }

        private void Apply()
        {
            if (!Finished) return;
            var paint = Paint.Find(ShownId);
            foreach (var part in _parts)
            {
                var mesh = _meshes.Get(_blueprint, part.Original, paint);
                part.Filter.sharedMesh = mesh.House;
                if (mesh.Walls && !part.Walls) AddWalls(part);
                if (!part.Walls) continue;
                part.Walls.gameObject.SetActive(mesh.Walls);
                part.Walls.sharedMesh = mesh.Walls;
            }
        }

        /// <summary>
        /// Walls with other boards are an object of their own on top of the house. The house keeps its materials that way, which the game has
        /// on a list to dim and highlight them. The new one goes on that list too.
        /// </summary>
        private void AddWalls(Part part)
        {
            var walls = new GameObject("HousePaint.Walls") { layer = part.Filter.gameObject.layer };
            walls.transform.SetParent(part.Filter.transform, false);
            part.Walls = walls.AddComponent<MeshFilter>();
            var renderer = walls.AddComponent<MeshRenderer>();
            renderer.renderingLayerMask = part.Renderer.renderingLayerMask;
            renderer.shadowCastingMode = part.Renderer.shadowCastingMode;
            renderer.enabled = part.Renderer.enabled; // the game hides a model by switching off each renderer, and only when something changes
            var boards = _pale.WithWhiteBoards(part.Renderer.sharedMaterials[0]);
            renderer.sharedMaterial = boards;
            var own = renderer.material; // Unity makes the renderer's own copy the first time anyone asks, and the game does
            if (own != boards) UnityEngine.Object.Destroy(boards);
            if (_materials) _materials.AddMaterial(walls.transform, own);
            var lighting = GetComponent<MaterialLightingRenderers>();
            if (lighting) lighting.CollectRenderers();
        }

        private sealed class Part
        {
            public readonly MeshFilter Filter;
            public readonly MeshRenderer Renderer;
            public readonly Mesh Original;

            /// <summary>The walls with white boards. Null until they are needed.</summary>
            public MeshFilter Walls;

            public Part(MeshFilter filter)
            {
                Filter = filter;
                Renderer = filter.GetComponent<MeshRenderer>();
                Original = filter.sharedMesh;
            }
        }
    }
}
