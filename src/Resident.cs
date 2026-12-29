using System.Collections.Generic;
using System.Linq;
using BeaverKit;
using Timberborn.BaseComponentSystem;
using Timberborn.Characters;
using Timberborn.DwellingSystem;
using Timberborn.EntitySystem;
using Timberborn.Persistence;
using Timberborn.TemplateSystem;
using Timberborn.WorldPersistence;
using UnityEngine;

namespace HousePaint
{
    /// <summary>
    /// A beaver's favourite colour. Beaver Kit keeps it, and the day the beaver moved into its home, also when a kit grows up. Up to 0.6 this mod
    /// kept both itself, so what an older save holds is read here and handed over.
    /// </summary>
    public sealed class Resident : BaseComponent, IAwakableComponent, IPostInitializableEntity, IPersistentEntity
    {
        private const string FavouriteMemory = "HousePaint.Favourite";
        private static readonly ComponentKey ResidentKey = new ComponentKey("HousePaint.Resident");
        private static readonly PropertyKey<float> SinceKey = new PropertyKey<float>("Since");
        private static readonly PropertyKey<string> FavouriteKey = new PropertyKey<string>("Favourite");
        private const float InheritChance = 0.5f;

        private Character _character;
        private EntityComponent _entity;
        private string _oldFavourite;
        private float _oldSince;

        public string FirstName => _character.FirstName;
        public int DayOfBirth => _character.DayOfBirth;
        public System.Guid Id => _entity.EntityId;

        /// <summary>The name of a paint. Null until the beaver has its first house.</summary>
        public string Favourite => Memory.Get(this, FavouriteMemory);

        /// <summary>The day this beaver moved into its present house. 0 when that was before anybody counted, so those come first.</summary>
        public double HomeSince => Life.HomeSince(this);

        public void Awake()
        {
            _character = GetComponent<Character>();
            _entity = GetComponent<EntityComponent>();
        }

        public void PostInitializeEntity()
        {
            if (_oldFavourite != null) Memory.SetIfEmpty(this, FavouriteMemory, _oldFavourite);
        }

        /// <summary>Called for everybody in a house when a town is opened, and when its residents change.</summary>
        public void Settle(Dwelling house)
        {
            if (_oldSince > 0f) Life.SetHomeSinceIfUnknown(this, _oldSince);
            _oldSince = 0f;
            if (Favourite == null) ChooseFavourite(house);
        }

        /// <summary>
        /// Half of the newborns take the favourite of a parent. Beaver Kit knows the parents of everyone born since it is there. Without them: where
        /// beavers have children at home, a newborn's first house is its parents' house, so a grown-up living in it counts. All others get any colour.
        /// </summary>
        private void ChooseFavourite(Dwelling house)
        {
            var blueprint = house.GetComponent<TemplateSpec>().Blueprint;
            var bornHere = _character.Age == 0 && blueprint.Specs.Any(spec => spec.GetType().Name == "ProcreationHouseSpec");
            var family = Parents();
            if (family.Count == 0 && bornHere) family = house.AdultDwellers.Select(dweller => dweller.GetComponent<Resident>()).Where(adult => adult != this && adult.Favourite != null).ToList();
            var inherits = family.Count > 0 && Random.value < InheritChance;
            Memory.Set(this, FavouriteMemory, inherits ? family[Random.Range(0, family.Count)].Favourite : Paint.Any(blueprint.Name).Id);
            if (family.Count > 0) Log.Write($"{FirstName} was born, favourite {Favourite}, {(inherits ? "from a parent" : "its own")}");
        }

        private List<Resident> Parents()
        {
            if (Family.Of(this) is not { } me) return new List<Resident>();
            return Family.Parents(me).Select(parent => Family.Living(parent.Id)).Where(parent => parent).Select(parent => parent.GetComponent<Resident>())
                .Where(parent => parent && parent.Favourite != null).ToList();
        }

        /// <summary>Nothing: Beaver Kit saves it.</summary>
        public void Save(IEntitySaver entitySaver)
        {
        }

        public void Load(IEntityLoader entityLoader)
        {
            if (!entityLoader.TryGetComponent(ResidentKey, out var loader)) return;
            _oldFavourite = loader.Get(FavouriteKey);
            if (loader.Has(SinceKey)) _oldSince = loader.Get(SinceKey);
        }
    }
}
