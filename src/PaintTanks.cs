using System;
using System.Linq;
using System.Reflection;
using Timberborn.BlueprintSystem;
using Timberborn.Goods;
using Timberborn.SingletonSystem;
using UnityEngine;

namespace HousePaint
{
    /// <summary>
    /// The surface of a full tank in the colour of its paint. The game takes a material by name there and a mod can't ship one, so each paint
    /// names a stock liquid, and this puts a tinted copy in its place. If that fails the tank shows the stock liquid.
    /// </summary>
    public sealed class PaintTanks : ILoadableSingleton
    {
        private static readonly string[] Colours = { "_BaseColor", "_Color" };
        private static readonly string[] Pictures = { "_BaseMap", "_MainTex" };

        private readonly IGoodService _goods;

        public PaintTanks(IGoodService goods) => _goods = goods;

        public void Load()
        {
            var property = typeof(GoodSpec).GetProperty(nameof(GoodSpec.ContainerMaterial), BindingFlags.Instance | BindingFlags.Public);
            foreach (var paint in Paint.All.Where(paint => _goods.HasGood(paint.GoodId)))
            {
                var good = _goods.GetGood(paint.GoodId);
                var stock = good.ContainerMaterial;
                try
                {
                    property.SetValue(good, new AssetRef<Material>(stock.Path, new Lazy<Material>(() => Tint(stock.Asset, paint))));
                }
                catch (Exception exception) when (exception is ArgumentException || exception is TargetInvocationException)
                {
                    Log.Problem($"tanks of {paint.GoodId} keep the look of {stock.Path}: {exception.Message}");
                }
            }
        }

        private static Material Tint(Material stock, Paint paint)
        {
            var material = new Material(stock) { name = "HousePaint." + paint.Id };
            var colours = Colours.Where(material.HasProperty).ToList();
            var pictures = Pictures.Where(material.HasProperty).ToList();
            foreach (var name in pictures) material.SetTexture(name, Texture2D.whiteTexture);
            foreach (var name in colours) material.SetColor(name, paint.Color);
            Log.Write($"tank of {paint.Id}: shader {stock.shader.name}, colours {string.Join(" ", colours)}, pictures {string.Join(" ", pictures)}, all pictures {string.Join(" ", stock.GetTexturePropertyNames())}");
            return material;
        }
    }
}
