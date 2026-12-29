using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Timberborn.BaseComponentSystem;
using Timberborn.EntitySystem;
using Timberborn.Goods;
using Timberborn.InventorySystem;
using Timberborn.Workshops;

namespace HousePaint
{
    /// <summary>
    /// One workshop makes paint and also pictures out of paint. The game asks "may this good be carried away?" for all recipes of a building together, so the paint
    /// that a picture needs was taken out again as soon as a tank had room for it. Here only the goods that the chosen recipe doesn't need may leave.
    /// The game keeps that list to itself. If it can't be reached, the workshop works as before.
    /// </summary>
    public sealed class WorkshopGoods : BaseComponent, IInitializableEntity
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo AllowedField = typeof(Inventory).GetField("_allowedGoods", Hidden);
        private static readonly FieldInfo OutputField = typeof(StorableGoodRegistry).GetField("_outputGoods", Hidden);
        private static readonly MethodInfo Tell = typeof(Inventory).GetMethod("InvokeInventoryChangedEvent", Hidden, null, new[] { typeof(string) }, null);
        private static bool _toldProblem;

        private Manufactory _manufactory;
        private HashSet<string> _output;
        private List<string> _products;

        public void InitializeEntity()
        {
            _manufactory = GetComponent<Manufactory>();
            var allowed = _manufactory.Inventory ? AllowedField?.GetValue(_manufactory.Inventory) : null;
            _output = allowed == null ? null : OutputField?.GetValue(allowed) as HashSet<string>;
            if (_output == null || Tell == null)
            {
                if (!_toldProblem) Log.Problem("haulers may carry paint out of workshops that need it for pictures, because the game changed");
                _toldProblem = true;
                return;
            }

            _products = _output.ToList();
            _manufactory.RecipeChanged += OnRecipeChanged;
            KeepIngredients();
        }

        private void OnRecipeChanged(object sender, EventArgs e) => KeepIngredients();

        private void KeepIngredients()
        {
            var needed = _manufactory.HasCurrentRecipe ? _manufactory.CurrentRecipe.Ingredients.Select(ingredient => ingredient.Id).ToList() : new List<string>();
            foreach (var good in _products)
            {
                var changed = needed.Contains(good) ? _output.Remove(good) : _output.Add(good);
                // The district keeps lists of who has what to give. This makes it look at this good again.
                if (changed) Tell.Invoke(_manufactory.Inventory, new object[] { good });
            }
        }
    }
}
