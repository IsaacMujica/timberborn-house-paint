using System;
using System.Collections.Generic;
using System.Linq;
using Timberborn.AreaSelectionSystem;
using Timberborn.AreaSelectionSystemUI;
using Timberborn.AssetSystem;
using Timberborn.BottomBarSystem;
using Timberborn.Goods;
using Timberborn.InputSystem;
using Timberborn.Localization;
using Timberborn.ToolButtonSystem;
using Timberborn.ToolSystem;
using Timberborn.UISound;
using UnityEngine;

namespace HousePaint
{
    /// <summary>
    /// The paint button in the bottom bar, with one button for each choice above it. Only for players who use the mod Moddable Tool Groups,
    /// which CustomTools needs too. It puts the buttons of other mods in the bar by itself, so nothing here depends on it.
    /// </summary>
    public sealed class PaintToolButtons : IBottomBarElementsProvider
    {
        /// <summary>The mod's id is ModdableToolGroups, its assembly kept an older name.</summary>
        public static bool Wanted => AppDomain.CurrentDomain.GetAssemblies().Any(assembly => assembly.GetName().Name == "ConfigurableToolGroups");

        private readonly ToolGroupButtonFactory _groups;
        private readonly ToolGroupService _groupService;
        private readonly ToolButtonFactory _buttons;
        private readonly IAssetLoader _assets;
        private readonly InputService _input;
        private readonly CursorService _cursor;
        private readonly UISoundController _sounds;
        private readonly AreaBlockObjectPickerFactory _pickers;
        private readonly BlockObjectSelectionDrawerFactory _drawers;
        private readonly IGoodService _goods;
        private readonly ILoc _loc;

        public PaintToolButtons(ToolGroupButtonFactory groups, ToolGroupService groupService, ToolButtonFactory buttons, IAssetLoader assets,
            InputService input, CursorService cursor, UISoundController sounds, AreaBlockObjectPickerFactory pickers, BlockObjectSelectionDrawerFactory drawers,
            IGoodService goods, ILoc loc)
        {
            _groups = groups;
            _groupService = groupService;
            _buttons = buttons;
            _assets = assets;
            _input = input;
            _cursor = cursor;
            _sounds = sounds;
            _pickers = pickers;
            _drawers = drawers;
            _goods = goods;
            _loc = loc;
        }

        public IEnumerable<BottomBarElement> GetElements()
        {
            var group = _groupService.GetGroup("HousePaintTool");
            var groupButton = _groups.CreateBlue(group);
            foreach (var choice in PaintChoice.All(_goods, _loc))
            {
                var tool = new PaintTool(_input, _cursor, _sounds, _pickers, _drawers, choice, _loc);
                var button = _buttons.Create(tool, _assets.Load<Sprite>("Sprites/HousePaint/" + choice.Icon), groupButton.ToolButtonsElement);
                _groupService.AssignToGroup(group, tool);
                groupButton.AddTool(button);
            }

            yield return BottomBarElement.CreateMultiLevel(groupButton.Root, groupButton.ToolButtonsElement);
        }
    }
}
