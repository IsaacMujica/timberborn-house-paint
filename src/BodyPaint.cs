using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BeaverKit;
using Timberborn.AssetSystem;
using Timberborn.Attractions;
using Timberborn.BaseComponentSystem;
using Timberborn.Characters;
using Timberborn.EnterableSystem;
using Timberborn.EntitySystem;
using Timberborn.Persistence;
using Timberborn.SingletonSystem;
using Timberborn.TimeSystem;
using Timberborn.WorldPersistence;
using UnityEngine;

namespace HousePaint
{
    /// <summary>
    /// Paint on a beaver's body. Beaver Kit draws it over the fur, below bandages and work clothes, keeps it in the save and when a kit grows up,
    /// and takes it off when its day is over. This adds what only we know: washing, and the paint of towns saved before 0.5.
    /// </summary>
    public sealed class BodyPaint : BaseComponent, IAwakableComponent, IPostInitializableEntity, IPersistentEntity, IChildhoodInfluenced, IRegisteredComponent
    {
        private const string WetFur = "WetFur";
        private static readonly ComponentKey OldKey = new ComponentKey("HousePaint.BodyPaint");
        private static readonly PropertyKey<string> OldPartKey = new PropertyKey<string>("Part");
        private static readonly PropertyKey<string> OldPaintKey = new PropertyKey<string>("Paint");
        private static readonly PropertyKey<float> OldUntilKey = new PropertyKey<float>("Until");

        private readonly IDayNightCycle _clock;
        private Renderer _renderer;
        private (string Look, float Until)? _old;

        public BodyPaint(IDayNightCycle clock) => _clock = clock;

        internal Mesh Body => _renderer.GetComponent<MeshFilter>() is { } filter && filter ? filter.sharedMesh : null;

        internal Texture Fur => _renderer.sharedMaterial.GetTexture(BodyPaintLooks.FurPicture);

        /// <summary>The look that is on this beaver, or null.</summary>
        public string Where => Looks.InGroup(this, BodyPaintLooks.Group);

        public void Awake() => _renderer = GetComponentInChildren<Renderer>(true);

        public void PostInitializeEntity()
        {
            GetComponent<Enterer>().EnteredEnterable += (_, visit) =>
            {
                if (WashesFur(visit.Enterable)) Wash();
            };
            BringOver();
        }

        /// <summary>The newest paint replaces the one before it.</summary>
        public void Apply(BodyPart part, Paint paint, float hours)
        {
            if (PaintSettings.On && PaintSettings.BodyPaint) Looks.Give(this, BodyPaintLooks.Id(part, paint), hours / 24f);
        }

        /// <summary>For the test buttons: it stays until it is washed off.</summary>
        public void ApplyForGood(BodyPart part, Paint paint) => Looks.Give(this, BodyPaintLooks.Id(part, paint));

        public void Wash()
        {
            if (Where is { } look) Looks.Take(this, look);
        }

        /// <summary>Beaver Kit hands its looks to the grown-up by itself. Only paint that a kit still has from an old save goes this way.</summary>
        public void InfluenceByChildhood(Character child) => _old = child.GetComponent<BodyPaint>()._old;

        /// <summary>Beaver Kit saves it.</summary>
        public void Save(IEntitySaver entitySaver)
        {
        }

        public void Load(IEntityLoader entityLoader)
        {
            if (!entityLoader.TryGetComponent(OldKey, out var loader) || !loader.Has(OldUntilKey)) return; // without an end it came from a test button
            var paint = Paint.Find(loader.Get(OldPaintKey));
            if (paint != null && Enum.TryParse(loader.Get(OldPartKey), out BodyPart part)) _old = (BodyPaintLooks.Id(part, paint), loader.Get(OldUntilKey));
        }

        private void BringOver()
        {
            if (_old is not { } old) return;
            _old = null;
            var days = old.Until - _clock.PartialDayNumber;
            if (days > 0f && Where == null) Looks.Give(this, old.Look, days);
        }

        /// <summary>Every shower and pool of the game gives wet fur. Our studios have a shower too, but not everyone uses it.</summary>
        private static bool WashesFur(Enterable building)
        {
            var attraction = building.GetComponent<Attraction>();
            return attraction && attraction.Effects.Any(effect => effect.NeedId == WetFur);
        }
    }

    public enum BodyPart { Hands, Tail, Everywhere }

    /// <summary>Tells Beaver Kit about every kind of paint on a body. The pictures are made when the first beaver needs one.</summary>
    public sealed class BodyPaintLooks : ILoadableSingleton, IUnloadableSingleton
    {
        /// <summary>A beaver has one paint at a time.</summary>
        internal const string Group = "HousePaint.BodyPaint";
        internal static readonly int FurPicture = Shader.PropertyToID("_BaseMap");

        /// <summary>Wet paint lies on top of the patterns of other mods.</summary>
        private const int OnTop = 1000;

        private readonly BodyPaintPictures _pictures;

        public BodyPaintLooks(BodyPaintPictures pictures) => _pictures = pictures;

        /// <summary>It is in saves, so it never changes.</summary>
        internal static string Id(BodyPart part, Paint paint) => $"HousePaint.{part}.{paint.Id}";

        public void Load()
        {
            foreach (var paint in Paint.All)
            {
                foreach (BodyPart part in Enum.GetValues(typeof(BodyPart)))
                {
                    Looks.AddMark(Id(part, paint), beaver => Picture(beaver.GetComponent<BodyPaint>(), part, paint), Group, OnTop);
                }
            }
        }

        public void Unload() => _pictures.Clear();

        private Texture Picture(BodyPaint beaver, BodyPart part, Paint paint) => _pictures.Get(beaver.Body, beaver.Fur, part, paint);
    }

    /// <summary>One picture for each body, part and colour, made the first time it is asked for and then shared by all beavers.</summary>
    public sealed class BodyPaintPictures
    {
        private const string Folder = "Materials/Beavers/Common/Injuries/";
        private const int Size = 256;
        private const int Seed = 7;

        /// <summary>The first game test showed body paint about half as bright again as the same paint on a wall.</summary>
        private const float Darker = 0.7f;

        private readonly IAssetLoader _assets;
        private readonly Dictionary<(Mesh, BodyPart, string), Texture2D> _made = new Dictionary<(Mesh, BodyPart, string), Texture2D>();
        private readonly Dictionary<(Mesh, BodyPart), float[]> _shapes = new Dictionary<(Mesh, BodyPart), float[]>();
        private readonly Dictionary<Mesh, BodySurface> _bodies = new Dictionary<Mesh, BodySurface>();

        public BodyPaintPictures(IAssetLoader assets) => _assets = assets;

        /// <summary>Null when the beaver's model or the game's pictures can't be read. The log says why.</summary>
        public Texture2D Get(Mesh body, Texture fur, BodyPart part, Paint paint)
        {
            if (!body) return null;
            var key = (body, part, paint.Id);
            if (_made.TryGetValue(key, out var known)) return known;
            Texture2D picture = null;
            try
            {
                picture = Make(Shape(body, part), paint.Color, fur ? Read(fur) : null);
            }
            catch (Exception error)
            {
                Log.Problem($"body paint left out for {body.name}, {part}: {error.Message}");
            }
            return _made[key] = picture;
        }

        /// <summary>The town closes, and nobody wears them any more.</summary>
        public void Clear()
        {
            foreach (var picture in _made.Values) if (picture) UnityEngine.Object.Destroy(picture);
            _made.Clear();
        }

        /// <summary>How much paint each point of the fur picture takes, from 0 to 1.</summary>
        private float[] Shape(Mesh body, BodyPart part)
        {
            if (_shapes.TryGetValue((body, part), out var known)) return known;
            float[] shape;
            if (part == BodyPart.Everywhere)
            {
                var splashes = Timed(body, "splashes", () => Surface(body).Splash(Seed));
                shape = Most(splashes, Shape(body, BodyPart.Hands), Shape(body, BodyPart.Tail));
            }
            else
            {
                shape = Most((part == BodyPart.Tail ? new[] { "Tail" } : new[] { "Hand_L", "Hand_R" }).Select(limb => Limb(body, limb)).ToArray());
            }
            return _shapes[(body, part)] = shape;
        }

        private float[] Limb(Mesh body, string limb)
        {
            var band = Read(_assets.Load<Texture2D>(Folder + limb + "_Bandages_D")).Select(pixel => pixel.a / 255f).ToArray();
            var shape = Timed(body, limb, () => Surface(body).Limb(band));
            return shape ?? throw new InvalidOperationException($"the bandage {limb} is not on this body");
        }

        private BodySurface Surface(Mesh body)
        {
            if (_bodies.TryGetValue(body, out var known)) return known;
            if (!body.isReadable) throw new InvalidOperationException("the mesh can't be read");
            var surface = new BodySurface(body.vertices, body.uv, body.triangles, Size);
            Log.Write($"body paint: {body.name}, {body.vertexCount} corners, {surface.UsedShare:P0} of the fur picture is used, size {body.bounds.size}");
            return _bodies[body] = surface;
        }

        private static float[] Timed(Mesh body, string what, Func<float[]> make)
        {
            var clock = Stopwatch.StartNew();
            var shape = make();
            if (shape != null) Log.Write($"body paint: {body.name}, {what} covers {shape.Count(value => value > 0.5f) * 100f / shape.Length:0.0}% of the fur picture, made in {clock.Elapsed.TotalMilliseconds:0} ms");
            return shape;
        }

        private static float[] Most(params float[][] shapes) => shapes[0].Select((_, point) => shapes.Max(shape => shape[point])).ToArray();

        /// <summary>The paint is lighter and darker where the fur is, so hairs and scales still show through it.</summary>
        private static Texture2D Make(float[] shape, Color32 color, Color32[] fur)
        {
            var painted = Enumerable.Range(0, shape.Length).Where(point => shape[point] > 0.5f).ToList();
            var usual = fur == null || painted.Count == 0 ? 0f : painted.Average(point => Light(fur[point]));
            var pixels = shape.Select((value, point) =>
            {
                var shade = Darker * (usual > 0f ? Mathf.Clamp(Light(fur[point]) / usual, 0.7f, 1.3f) : 1f);
                return new Color32((byte)(color.r * shade), (byte)(color.g * shade), (byte)(color.b * shade), (byte)(value * 255f));
            }).ToArray();
            var picture = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { name = "HousePaint.Body" };
            picture.SetPixels32(pixels);
            picture.Apply(true, true);
            return picture;
        }

        private static float Light(Color32 color) => color.r + color.g + color.b;

        /// <summary>The game's pictures are only on the graphics card, so they are drawn once and read back.</summary>
        private static Color32[] Read(Texture source)
        {
            var target = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32);
            var before = RenderTexture.active;
            var copy = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                copy.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                return copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(copy);
            }
        }
    }
}
