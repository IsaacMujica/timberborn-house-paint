using System.Collections.Generic;
using System.Linq;
using Timberborn.BaseComponentSystem;
using Timberborn.BlueprintSystem;
using Timberborn.Buildings;
using Timberborn.InventorySystem;
using Timberborn.Rendering;
using UnityEngine;

namespace HousePaint
{
    /// <summary>Places for pictures that wait: every stored one is on show.</summary>
    public sealed record HousePaintRackSpec : ComponentSpec
    {
        /// <summary>The empty children of the finished model where a picture stands, by the start of their names.</summary>
        [Serialize] public string PlaceKeyword { get; init; }

        [Serialize] public float PictureSize { get; init; }

        /// <summary>Each place has a Front and a Back child, because people see it from both sides.</summary>
        [Serialize] public bool BothSides { get; init; }
    }

    public sealed class Rack : BaseComponent, IExtension
    {
        private readonly PictureSheets _sheets;
        private List<PictureFrame[]> _places;

        public Rack(PictureSheets sheets) => _sheets = sheets;

        public int Places => PlacesHere.Count;

        private List<PictureFrame[]> PlacesHere => _places ??= FindPlaces();

        public void Clear() => Show(new List<PictureKind>(), 0);

        /// <summary>Fills the racks one after the other with what is in the store.</summary>
        public static void ShowStock(IReadOnlyList<Rack> racks, Inventory store)
        {
            var stock = PictureKind.All.SelectMany(kind => Enumerable.Repeat(kind, store.AmountInStock(kind.GoodId))).ToList();
            var first = 0;
            foreach (var rack in racks)
            {
                rack.Show(stock, first);
                first += rack.Places;
            }
        }

        private void Show(List<PictureKind> stock, int first)
        {
            for (var place = 0; place < Places; place++)
            {
                var kind = first + place < stock.Count ? stock[first + place] : null;
                foreach (var side in PlacesHere[place])
                {
                    if (side.Picture?.Kind != kind) side.Show(kind == null ? null : new Hanging(kind, place % PictureKind.Designs, 0f));
                }
            }
        }

        private List<PictureFrame[]> FindPlaces()
        {
            var spec = GetComponent<HousePaintRackSpec>();
            var size = new Vector2(spec.PictureSize, spec.PictureSize);
            return PictureFrame.Spots(this, spec.PlaceKeyword)
                .Select(spot => (spec.BothSides ? new[] { spot.Find("Front"), spot.Find("Back") } : new[] { spot })
                    .Select(side => new PictureFrame(side, this, size, _sheets)).ToArray()).ToList();
        }
    }
}
