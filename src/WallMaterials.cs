using System;
using System.Collections.Generic;
using System.Linq;
using Timberborn.AssetSystem;
using Timberborn.BlueprintSystem;
using Timberborn.PrefabOptimization;
using Timberborn.Timbermesh;
using UnityEngine;

namespace HousePaint
{
    /// <summary>
    /// Which material of a house is its wall. All stock houses use the first name of their faction. A house from a mod may be built from
    /// another pale or orange board, so the next names count, but only when the house has none of the names before them. That way white
    /// trims stay white on a house with plastered walls.
    /// </summary>
    public static class WallMaterials
    {
        private static readonly string[] BestFirst =
        {
            "PlasteredWood_White.Folktails", "Plaster_White.Folktails", "BaseWood_White.Folktails", "IrregularPlanks_White.Folktails",
            "PlasteredWood_Orange.IronTeeth", "Plaster_Orange.IronTeeth", "Plaster_White.IronTeeth"
        };

        /// <summary>Null when none of the house's materials can be a wall.</summary>
        public static string Of(IEnumerable<string> houseMaterials) => BestFirst.FirstOrDefault(houseMaterials.Contains);
    }

    /// <summary>
    /// Paint multiplies the picture under it. The Iron Teeth wall picture looks orange, so painted walls there can show another picture: the
    /// game's white Folktails boards, which takes a second material, or a pale tile of the picture the house already uses. A test build
    /// switches between the choices.
    /// </summary>
    public sealed class PaleWalls
    {
        private const string WhiteBoards = "white boards";
        private const string WhiteBoardsPath = "Materials/UberAtlas/Materials/Folktails/PlasteredWood_White.Folktails";
        private static readonly string[] Pictures = { "_MainTex", "_BumpMap", "_ColorMask", "_AmbientOcclusion", "_MetallicGlossMap", "_LightingMap" };
        private static readonly string[] Choices = { WhiteBoards, "Plaster_White.IronTeeth", "BaseWood_Grey.IronTeeth", null };

        private readonly AutoAtlaser _atlaser;
        private readonly IMaterialRepository _materials;
        private readonly IAssetLoader _assets;
        private readonly Dictionary<string, AutoAtlasFragment> _fragments = new Dictionary<string, AutoAtlasFragment>();
        private int _choice = 0; // only a test build changes it

        public PaleWalls(AutoAtlaser atlaser, IMaterialRepository materials, IAssetLoader assets)
        {
            _atlaser = atlaser;
            _materials = materials;
            _assets = assets;
        }

        public string Choice => Choices[_choice] ?? "their own picture";

#if TEST_BUTTONS
        public void Next() => _choice = (_choice + 1) % Choices.Length;
#endif

        /// <summary>True when the walls need a material of their own.</summary>
        public bool NeedsMaterial(Blueprint house) => Choices[_choice] == WhiteBoards && IsIronTeeth(house);

        /// <summary>The house's own material, highlight and all, with the pictures of the white boards.</summary>
        public Material WithWhiteBoards(Material house)
        {
            var boards = _assets.Load<Material>(WhiteBoardsPath);
            var material = new Material(house);
            foreach (var name in Pictures) material.SetTexture(name, boards.GetTexture(name));
            return material;
        }

        /// <summary>Null when the walls don't move to another tile of the shared picture.</summary>
        public AutoAtlasFragment For(Blueprint house)
        {
            var pale = Choices[_choice];
            if (pale == null || pale == WhiteBoards || !IsIronTeeth(house)) return null;
            if (_fragments.TryGetValue(pale, out var fragment)) return fragment;
            var material = _materials.GetMaterial(pale);
            var key = new AutoAtlasKey(Picture(material, "_MainTex"), Picture(material, "_BumpMap"), Picture(material, "_ColorMask"),
                Picture(material, "_AmbientOcclusion"), Picture(material, "_MetallicGlossMap"), Picture(material, "_LightingMap"));
            if (!_atlaser.TryGetAutoAtlasFragment(key, "HousePaint", out fragment)) Log.Problem($"{pale} is not in the shared picture, walls keep their own");
            _fragments.Add(pale, fragment);
            return fragment;
        }

        private static bool IsIronTeeth(Blueprint house) => house.Name.EndsWith(".IronTeeth", StringComparison.Ordinal);

        private static Texture Picture(Material material, string name)
        {
            var picture = material.GetTexture(name);
            return picture ? picture : null;
        }
    }
}
