using System.Linq;
using BuildingKit;
using Timberborn.Localization;
using Timberborn.TimeSystem;

namespace HousePaint
{
    /// <summary>The pictures on show with the days they still hang, and the spare ones.</summary>
    public sealed class GalleryFragment : TextFragment<Gallery>
    {
        private readonly ILoc _loc;
        private readonly IDayNightCycle _clock;

        public GalleryFragment(ILoc loc, IDayNightCycle clock)
        {
            _loc = loc;
            _clock = clock;
        }

        protected override string GetText(Gallery gallery)
        {
            var pictures = gallery.Pictures.ToList();
            var lines = pictures.Select(picture => _loc.T("HousePaint.Gallery.Picture", _loc.T(picture.NameKey), $"{picture.Until - _clock.PartialDayNumber:0.0}"))
                .Prepend(_loc.T("HousePaint.Gallery.Frames", pictures.Count, gallery.Frames))
                .Append(_loc.T("HousePaint.Gallery.Spare", gallery.Inventory.TotalAmountInStock, gallery.SparePlaces));
            if (gallery.GetComponent<WholeCollection>()) lines = lines.Prepend(_loc.T(gallery.ShowsEveryKind ? "HousePaint.Gallery.Whole" : "HousePaint.Gallery.NotWhole"));
            return string.Join("\n", lines);
        }
    }
}
