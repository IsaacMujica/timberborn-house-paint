using System.Collections.Generic;
using System.Linq;
using Timberborn.BaseComponentSystem;
using Timberborn.CoreUI;
using Timberborn.EntityPanelSystem;
using Timberborn.EntitySystem;
using Timberborn.Goods;
using Timberborn.Localization;
using UnityEngine.UIElements;

namespace HousePaint
{
    /// <summary>The paint choices for one house, and who chose. A test build adds buttons for all houses at once.</summary>
    public sealed class PaintFragment : IEntityPanelFragment
    {
        private readonly VisualElementLoader _loader;
        private readonly EntityComponentRegistry _registry;
        private readonly PaleWalls _pale;
        private readonly ResidentsChoice _residents;
        private readonly IGoodService _goods;
        private readonly ILoc _loc;
        private VisualElement _root;
        private Label _text;
        private VisualElement _choices;
        private PaintedHouse _house;

        public PaintFragment(VisualElementLoader loader, EntityComponentRegistry registry, PaleWalls pale, ResidentsChoice residents, IGoodService goods,
            ILoc loc)
        {
            _loader = loader;
            _registry = registry;
            _pale = pale;
            _residents = residents;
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
            _choices = new VisualElement();
            foreach (var choice in PaintChoice.All(_goods, _loc)) _choices.Add(PanelButton.Create(_loader, choice.Title, () => choice.Apply(_house)));
            _root.Add(_choices);
#if TEST_BUTTONS
            AddButton("TEST: paint all houses, mixed", PaintAll);
            AddButton("TEST: finish all waiting paint, no beavers needed", FinishAll);
            AddButton("TEST: clear all houses", ClearAll);
            AddButton("TEST: residents choose, on or off", _residents.Toggle);
            AddButton("TEST: next picture for painted Iron Teeth walls", NextPicture);
#endif
            _root.ToggleDisplayStyle(false);
            return _root;
        }

        public void ShowFragment(BaseComponent entity)
        {
            _house = entity.GetComponent<PaintedHouse>();
            UpdateFragment();
        }

        public void ClearFragment()
        {
            _house = null;
            _root.ToggleDisplayStyle(false);
        }

        public void UpdateFragment()
        {
            _root.ToggleDisplayStyle(_house);
            if (!_house) return;
            _choices.ToggleDisplayStyle(_house.CanBePainted);
            _text.text = _house.CanBePainted ? string.Join("\n", Lines()) : _loc.T("HousePaint.House.NoWalls");
        }

        private IEnumerable<string> Lines()
        {
            if (!PaintSettings.On) yield return _loc.T("HousePaint.SwitchedOff");
            var color = _house.PaintId == null ? _loc.T("HousePaint.NoPaint") : Name(_house.PaintId);
            yield return _loc.T(_house.ByPlayer ? "HousePaint.House.YourPaint" : "HousePaint.House.Paint", color);
            var wanted = _house.WantedId;
            if (wanted != null && !_house.Finished) yield return _loc.T(wanted == _house.PaintId ? "HousePaint.House.ShowsLater" : "HousePaint.House.PaintedLater", Name(wanted), _house.PaintNeeded);
            else if (wanted != null && wanted != _house.PaintId)
            {
                yield return _loc.T("HousePaint.House.Waits", Name(wanted), _house.PaintUsed, _house.PaintNeeded);
                if (_house.Painter) yield return _loc.T("HousePaint.House.Painter");
            }

            var district = _house.District;
            if (!_house.ByPlayer && district && district.Decided)
                yield return _loc.T("HousePaint.House.District", district.PaintId == null ? _loc.T("HousePaint.NoPaint") : Name(district.PaintId));
            var chooser = ResidentsChoice.Chooser(_house.Dwelling);
            if (chooser && chooser.Favourite != null) yield return _loc.T("HousePaint.House.Longest", chooser.FirstName, Name(chooser.Favourite));
        }

        private string Name(string paint) => _loc.T(Paint.Find(paint).NameKey);

#if TEST_BUTTONS
        private void PaintAll()
        {
            var paints = Paint.All.Where(paint => _goods.HasGood(paint.GoodId)).ToList();
            ForAll((house, index) =>
            {
                house.SetByPlayer(paints[index % paints.Count].Id);
                if (house.WantsPaint) house.FinishPainting();
            });
        }

        private void FinishAll() => ForAll((house, _) =>
        {
            if (house.WantsPaint) house.FinishPainting();
        });

        private void ClearAll() => ForAll((house, _) => house.Clear());

        private void NextPicture()
        {
            _pale.Next();
            foreach (var house in _registry.GetEnabled<PaintedHouse>()) house.Repaint();
            Log.Write($"painted Iron Teeth walls show {_pale.Choice}");
        }

        private void ForAll(System.Action<PaintedHouse, int> action)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var houses = _registry.GetEnabled<PaintedHouse>().ToList();
            for (var index = 0; index < houses.Count; index++) action(houses[index], index);
            Log.Write($"{houses.Count} houses set in {clock.Elapsed.TotalMilliseconds:0.0} ms");
        }

        private void AddButton(string text, System.Action action) => _root.Add(PanelButton.Create(_loader, text, action));
#endif
    }

    internal static class PanelButton
    {
        private const string Layout = "Game/EntityPanel/DebugButton";

        public static Button Create(VisualElementLoader loader, string text, System.Action action)
        {
            var layout = loader.LoadVisualElement(Layout);
            var button = layout as Button ?? layout.Q<Button>() ?? new Button();
            button.text = text;
            button.RegisterCallback<ClickEvent>(_ => action());
            return button;
        }
    }
}
