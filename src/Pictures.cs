using System.Collections.Generic;
using System.Linq;
using Timberborn.AssetSystem;
using Timberborn.SingletonSystem;
using UnityEngine;

namespace HousePaint
{
    /// <summary>One of the six goods beavers hang up. Which of its designs they painted shows when it hangs.</summary>
    public sealed class PictureKind
    {
        public const int Designs = 5;

        public readonly string GoodId;

        /// <summary>The sheet of drawings it is on. Each kind has a row of its own there.</summary>
        public readonly string Faction;

        public readonly int Row;

        /// <summary>The two paints it is made with.</summary>
        public readonly string[] Paints;

        private PictureKind(string goodId, string faction, int row, params string[] paints)
        {
            Paints = paints;
            GoodId = goodId;
            Faction = faction;
            Row = row;
        }

        public static readonly PictureKind[] All =
        {
            new PictureKind("PaintingWarm", "Folktails", 0, "RustRed", "ChestnutBrown"),
            new PictureKind("PaintingSunny", "Folktails", 1, "DandelionYellow", "CarrotOrange"),
            new PictureKind("PaintingRiver", "Folktails", 2, "BerryBlue", "DandelionYellow"),
            new PictureKind("PanelRusty", "IronTeeth", 0, "RustRed", "CoffeeBrown"),
            new PictureKind("PanelCorn", "IronTeeth", 1, "CornYellow", "AlgaeGreen"),
            new PictureKind("PanelNight", "IronTeeth", 2, "EggplantPurple", "CornYellow")
        };

        /// <summary>Null for a good that is no picture.</summary>
        public static PictureKind Find(string goodId) => All.FirstOrDefault(kind => kind.GoodId == goodId);
    }

    /// <summary>A flat picture for each design, cut from one sheet of drawings per faction, and the material that shows it.</summary>
    public sealed class PictureSheets : IUnloadableSingleton
    {
        private const string Folder = "Sprites/HousePaint/Pictures.";
        private const int Rows = 3;

        /// <summary>Makes the drawings a little darker. In the sun their paper turned white in the game.</summary>
        private const byte Shade = 200;

        private readonly IAssetLoader _assets;
        private readonly Dictionary<(PictureKind, int, Vector2), Mesh> _meshes = new Dictionary<(PictureKind, int, Vector2), Mesh>();
        private readonly Dictionary<Color32, Texture2D> _plain = new Dictionary<Color32, Texture2D>();

        public PictureSheets(IAssetLoader assets) => _assets = assets;

        /// <summary>An upright picture around its middle that looks to the front of the building.</summary>
        public Mesh Get(PictureKind kind, int design, Vector2 size)
        {
            if (_meshes.TryGetValue((kind, design, size), out var known)) return known;
            var half = size / 2f;
            var left = (float)design / PictureKind.Designs;
            var right = (design + 1f) / PictureKind.Designs;
            var bottom = (Rows - 1f - kind.Row) / Rows;
            var top = (float)(Rows - kind.Row) / Rows;
            var mesh = new Mesh
            {
                name = "HousePaint.Picture",
                vertices = new[] { new Vector3(-half.x, -half.y), new Vector3(-half.x, half.y), new Vector3(half.x, half.y), new Vector3(half.x, -half.y) },
                uv = new[] { new Vector2(left, bottom), new Vector2(left, top), new Vector2(right, top), new Vector2(right, bottom) },
                normals = Enumerable.Repeat(Vector3.back, 4).ToArray(),
                tangents = Enumerable.Repeat(new Vector4(1f, 0f, 0f, -1f), 4).ToArray(),
                colors32 = Enumerable.Repeat(new Color32(Shade, Shade, Shade, 255), 4).ToArray(),
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            _meshes.Add((kind, design, size), mesh);
            return mesh;
        }

        /// <summary>The building's own material, highlight and all, with a sheet of drawings and an even, dull surface.</summary>
        public Material Material(Renderer building, string faction)
        {
            var solid = building.sharedMaterials.FirstOrDefault(IsSolid) ?? building.sharedMaterials[0];
            var material = new Material(solid) { name = "HousePaint.Pictures" };
            var black = Plain(new Color32(0, 0, 0, 0));
            var white = Plain(new Color32(255, 255, 255, 255));
            material.SetTexture("_MainTex", _assets.Load<Sprite>(Folder + faction).texture);
            material.SetTexture("_BumpMap", Plain(new Color32(128, 128, 255, 255)));
            material.SetTexture("_ColorMask", white);
            material.SetTexture("_AmbientOcclusion", white);
            material.SetTexture("_MetallicGlossMap", black);
            material.SetTexture("_LightingMap", black);
            return material;
        }

        public void Unload()
        {
            foreach (var mesh in _meshes.Values) Object.Destroy(mesh);
            foreach (var picture in _plain.Values) Object.Destroy(picture);
        }

        /// <summary>Leaves are cut out of their picture, which a painting must not be.</summary>
        private static bool IsSolid(Material material) => Off(material, "_CutoutWithAlpha") && Off(material, "_MainUVFromCoordinates");

        private static bool Off(Material material, string name) => !material.HasProperty(name) || material.GetFloat(name) < 0.5f;

        private Texture2D Plain(Color32 color)
        {
            if (_plain.TryGetValue(color, out var known)) return known;
            var picture = new Texture2D(1, 1, TextureFormat.RGBA32, false, true) { name = "HousePaint.Plain" };
            picture.SetPixel(0, 0, color);
            picture.Apply(false, true);
            return _plain[color] = picture;
        }
    }
}
