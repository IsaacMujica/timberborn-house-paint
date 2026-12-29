#if TEST_BUTTONS
using System.Linq;
using Timberborn.BaseComponentSystem;
using Timberborn.CoreUI;
using Timberborn.EntityPanelSystem;
using Timberborn.EntitySystem;
using UnityEngine.UIElements;

namespace HousePaint
{
    /// <summary>Test buttons on a beaver: put paint on its body and wash it off.</summary>
    public sealed class BodyPaintFragment : IEntityPanelFragment
    {
        private readonly VisualElementLoader _loader;
        private readonly EntityComponentRegistry _registry;
        private VisualElement _root;
        private Label _text;
        private BodyPaint _beaver;

        public BodyPaintFragment(VisualElementLoader loader, EntityComponentRegistry registry)
        {
            _loader = loader;
            _registry = registry;
        }

        public VisualElement InitializeFragment()
        {
            _root = new NineSliceVisualElement();
            _root.AddToClassList("entity-sub-panel");
            _root.AddToClassList("bg-sub-box--green");
            _text = new Label();
            _text.AddToClassList("entity-panel__text");
            _root.Add(_text);
            AddButton("TEST: paint on the hands, Rust Red", () => _beaver.ApplyForGood(BodyPart.Hands, Paint.Find("RustRed")));
            AddButton("TEST: paint on the tail, Berry Blue", () => _beaver.ApplyForGood(BodyPart.Tail, Paint.Find("BerryBlue")));
            AddButton("TEST: paint everywhere, Dandelion Yellow", () => _beaver.ApplyForGood(BodyPart.Everywhere, Paint.Find("DandelionYellow")));
            AddButton("TEST: wash", () => _beaver.Wash());
            AddButton("TEST: paint all beavers", PaintAll);
            AddButton("TEST: wash all beavers", WashAll);
            _root.ToggleDisplayStyle(false);
            return _root;
        }

        public void ShowFragment(BaseComponent entity)
        {
            _beaver = entity.GetComponent<BodyPaint>();
            UpdateFragment();
        }

        public void ClearFragment()
        {
            _beaver = null;
            _root.ToggleDisplayStyle(false);
        }

        public void UpdateFragment()
        {
            _root.ToggleDisplayStyle(_beaver);
            if (_beaver) _text.text = $"Body paint: {_beaver.Where ?? "none"}";
        }

        private void PaintAll()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var beavers = _registry.GetEnabled<BodyPaint>().ToList();
            for (var index = 0; index < beavers.Count; index++) beavers[index].ApplyForGood((BodyPart)(index % 3), Paint.All[index % Paint.All.Length]);
            Log.Write($"{beavers.Count} beavers painted in {clock.Elapsed.TotalMilliseconds:0.0} ms");
        }

        private void WashAll()
        {
            foreach (var beaver in _registry.GetEnabled<BodyPaint>()) beaver.Wash();
        }

        private void AddButton(string text, System.Action action) => _root.Add(PanelButton.Create(_loader, text, action));
    }
}
#endif
