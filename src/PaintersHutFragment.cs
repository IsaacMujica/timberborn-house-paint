using System;
using System.Linq;
using Timberborn.BaseComponentSystem;
using Timberborn.CoreUI;
using Timberborn.EntityPanelSystem;
using Timberborn.Goods;
using Timberborn.Localization;
using UnityEngine.UIElements;

namespace HousePaint
{
    /// <summary>The paint in a Painter's Hut, how many houses wait for each colour, and the choice for all houses of the district.</summary>
    public sealed class PaintersHutFragment : IEntityPanelFragment
    {
        private readonly VisualElementLoader _loader;
        private readonly IGoodService _goods;
        private readonly ILoc _loc;
        private VisualElement _root;
        private Label _text;
        private Label _rule;
        private VisualElement _district;
        private PaintersHut _hut;

        public PaintersHutFragment(VisualElementLoader loader, IGoodService goods, ILoc loc)
        {
            _loader = loader;
            _goods = goods;
            _loc = loc;
        }

        public VisualElement InitializeFragment()
        {
            _root = new NineSliceVisualElement();
            _root.AddToClassList("entity-sub-panel");
            _root.AddToClassList("bg-sub-box--green");
            _text = new Label();
            _text.AddToClassList("entity-panel__text");
            _root.Add(_text);
            _district = new VisualElement();
            _rule = new Label();
            _rule.AddToClassList("entity-panel__text");
            _district.Add(_rule);
            foreach (var paint in Paint.All.Where(paint => _goods.HasGood(paint.GoodId))) AddButton(paint.NameKey, rule => rule.Decide(paint.Id));
            AddButton("HousePaint.NoPaint", rule => rule.Decide(null));
            AddButton("HousePaint.District.Residents", rule => rule.LeaveToResidents());
            _root.Add(_district);
            _root.ToggleDisplayStyle(false);
            return _root;
        }

        public void ShowFragment(BaseComponent entity)
        {
            _hut = entity.GetComponent<PaintersHut>();
            UpdateFragment();
        }

        public void ClearFragment()
        {
            _hut = null;
            _root.ToggleDisplayStyle(false);
        }

        public void UpdateFragment()
        {
            _root.ToggleDisplayStyle(_hut && _hut.Inventory.Enabled);
            if (!_hut) return;
            var waiting = _hut.Waiting.ToList();
            var lines = Paint.All.Where(paint => _goods.HasGood(paint.GoodId))
                .Select(paint => (paint, stock: _hut.Inventory.AmountInStock(paint.GoodId), houses: waiting.Count(house => house.WantedPaint == paint)))
                .Where(line => line.stock > 0 || line.houses > 0)
                .Select(line => _loc.T("HousePaint.Hut.Line", _loc.T($"Good.{line.paint.GoodId}.PluralDisplayName"), line.stock, line.houses)).ToList();
            if (!PaintSettings.On) lines.Insert(0, _loc.T("HousePaint.SwitchedOff"));
            _text.text = lines.Count == 0 ? _loc.T("HousePaint.Hut.Nothing") : string.Join("\n", lines);
            var rule = _hut.District;
            _district.ToggleDisplayStyle(rule);
            if (rule) _rule.text = _loc.T("HousePaint.District", _loc.T(!rule.Decided ? "HousePaint.District.Residents" : rule.PaintId == null ? "HousePaint.NoPaint" : Paint.Find(rule.PaintId).NameKey));
        }

        private void AddButton(string text, Action<DistrictPaint> choose) => _district.Add(PanelButton.Create(_loader, _loc.T(text), () =>
        {
            if (_hut && _hut.District is { } rule && rule) choose(rule);
        }));
    }
}
