using System.Linq;
using BuildingKit;
using Timberborn.BaseComponentSystem;
using Timberborn.EntitySystem;
using Timberborn.Localization;

namespace HousePaint
{
    /// <summary>The paint of a studio by colour, its finished pictures, and how far the next one is.</summary>
    public sealed class StudioFragment : TextFragment<StudioPaint>
    {
        private readonly ILoc _loc;

        public StudioFragment(ILoc loc) => _loc = loc;

        protected override string GetText(StudioPaint paint)
        {
            var pictures = paint.GetComponent<StudioPictures>();
            var room = paint.BarrelsPerPaint;
            var lines = paint.Paints.Select(one => _loc.T("HousePaint.Studio.Paint", _loc.T(one.NameKey), $"{paint.Amount(one):0.#}", room))
                .Append(_loc.T("HousePaint.Studio.Pictures", pictures.Inventory.TotalAmountInStock, pictures.Places))
                .Append(pictures.Wanted ? _loc.T("HousePaint.Studio.Next", pictures.Visits, pictures.VisitsPerPicture) : _loc.T("HousePaint.Studio.Full"));
            return string.Join("\n", lines);
        }
    }

    /// <summary>Which building a part belongs to.</summary>
    public sealed class SidePartFragment : TextFragment<AttachedPart>
    {
        private readonly ILoc _loc;

        public SidePartFragment(ILoc loc) => _loc = loc;

        protected override string GetText(AttachedPart part)
        {
            var owner = part.Owner;
            if (!owner) return _loc.T("HousePaint.SidePart.Alone");
            var text = _loc.T("HousePaint.SidePart.Belongs", _loc.T(owner.GetComponent<LabeledEntitySpec>().DisplayNameLocKey));
            return part.GetComponent<Shower>() is { } shower && shower && !shower.Reachable ? text + "\n" + _loc.T("HousePaint.SidePart.NoWay") : text;
        }
    }
}
