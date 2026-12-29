using System.Collections.Generic;
using System.Linq;
using Timberborn.AreaSelectionSystem;
using Timberborn.AreaSelectionSystemUI;
using Timberborn.BlockSystem;
using Timberborn.Goods;
using Timberborn.InputSystem;
using Timberborn.Localization;
using Timberborn.ToolSystem;
using Timberborn.ToolSystemUI;
using Timberborn.UISound;
using UnityEngine;

namespace HousePaint
{
    /// <summary>What one button of the paint tool does to a house, and how it shows.</summary>
    public sealed class PaintChoice
    {
        public readonly string Title;
        public readonly string Icon;
        public readonly Color Highlight;
        public readonly System.Action<PaintedHouse> Apply;

        private PaintChoice(string title, string icon, Color highlight, System.Action<PaintedHouse> apply)
        {
            Title = title;
            Icon = icon;
            Highlight = highlight;
            Apply = apply;
        }

        /// <summary>The colours this faction can make, and the two choices without paint.</summary>
        public static IEnumerable<PaintChoice> All(IGoodService goods, ILoc loc) => Paint.All.Where(paint => goods.HasGood(paint.GoodId))
            .Select(paint => new PaintChoice(loc.T(paint.NameKey), paint.Id, paint.Color, house => house.SetByPlayer(paint.Id)))
            .Append(new PaintChoice(loc.T("HousePaint.NoPaint"), "NoPaint", Color.white, house => house.SetByPlayer(null)))
            .Append(new PaintChoice(loc.T("HousePaint.Residents"), "Residents", new Color(0.5f, 0.9f, 0.5f), house => house.LeaveToResidents()));
    }

    /// <summary>Click a house or drag over many. Works like the game's own priority tool.</summary>
    public sealed class PaintTool : ITool, IToolDescriptor, IInputProcessor
    {
        private static readonly Color Area = new Color(0.8f, 0.8f, 0.8f);

        private readonly InputService _input;
        private readonly CursorService _cursor;
        private readonly UISoundController _sounds;
        private readonly AreaBlockObjectPicker _picker;
        private readonly BlockObjectSelectionDrawer _drawer;
        private readonly PaintChoice _choice;
        private readonly ToolDescription _description;

        public PaintTool(InputService input, CursorService cursor, UISoundController sounds, AreaBlockObjectPickerFactory pickers,
            BlockObjectSelectionDrawerFactory drawers, PaintChoice choice, ILoc loc)
        {
            _input = input;
            _cursor = cursor;
            _sounds = sounds;
            _picker = pickers.CreatePickingDownwards();
            _drawer = drawers.Create(choice.Highlight, Area, Color.white);
            _choice = choice;
            _description = new ToolDescription.Builder(choice.Title).AddSection(loc.T("HousePaint.Tool.Description")).Build();
        }

        public void Enter()
        {
            _input.AddInputProcessor(this);
            _cursor.SetCursor("PriorityCursor");
        }

        public void Exit()
        {
            _cursor.ResetCursor();
            _picker.Reset();
            _drawer.StopDrawing();
            _input.RemoveInputProcessor(this);
        }

        public ToolDescription DescribeTool() => _description;

        public bool ProcessInput() => _picker.PickBlockObjects<PaintedHouse>(Preview, Act, _drawer.StopDrawing);

        private void Preview(IEnumerable<BlockObject> houses, Vector3Int start, Vector3Int end, bool started, bool area) =>
            _drawer.Draw(houses, start, end, area);

        private void Act(IEnumerable<BlockObject> picked, Vector3Int start, Vector3Int end, bool started, bool area)
        {
            var houses = picked.Select(block => block.GetComponent<PaintedHouse>()).ToList();
            _drawer.StopDrawing();
            if (houses.Count == 0) return;
            var paintable = houses.Where(house => house.CanBePainted).ToList();
            foreach (var house in paintable) _choice.Apply(house);
            _sounds.PlayClickSound();
            Log.Write($"paint tool, {_choice.Title}: {paintable.Count} houses, {houses.Count - paintable.Count} can't be painted");
        }
    }
}
