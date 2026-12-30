using Bindito.Core;
using BuildingKit;
using Timberborn.BlockSystem;
using Timberborn.BlueprintSystem;
using Timberborn.BottomBarSystem;
using Timberborn.DwellingSystem;
using Timberborn.Emptying;
using Timberborn.EntityPanelSystem;
using Timberborn.GameDistricts;
using Timberborn.Hauling;
using Timberborn.Particles;
using Timberborn.Rendering;
using Timberborn.TemplateInstantiation;
using Timberborn.WorkSystem;
using Timberborn.Workshops;

namespace HousePaint
{
    [Context("Game")]
    public sealed class HousePaintConfigurator : Configurator
    {
        protected override void Configure()
        {
            Bind<WallFinder>().AsSingleton();
            Bind<PaleWalls>().AsSingleton();
            Bind<PaintedMeshes>().AsSingleton();
            Bind<PaintFragment>().AsSingleton();
            Bind<BodyPaintPictures>().AsSingleton();
#if TEST_BUTTONS
            Bind<BodyPaintFragment>().AsSingleton();
            MultiBind<EntityPanelModule>().ToProvider<TestPanels>().AsSingleton();
#endif
            Bind<ResidentsChoice>().AsSingleton();
            Bind<PaintToolButtons>().AsSingleton();
            Bind<PaintedHouse>().AsTransient();
            Bind<Resident>().AsTransient();
            Bind<BodyPaint>().AsTransient();
            Bind<PaintJobs>().AsSingleton();
            Bind<PaintTanks>().AsSingleton();
            Bind<BodyPaintLooks>().AsSingleton();
            Bind<PaintSwitch>().AsSingleton();
            Bind<DistrictPaint>().AsTransient();
            Bind<PaintersHutInventory>().AsSingleton();
            Bind<PaintersHutFragment>().AsSingleton();
            Bind<PotColours>().AsSingleton();
            Bind<PaintPot>().AsTransient();
            Bind<WorkshopGoods>().AsTransient();
            Bind<PaintersHut>().AsTransient();
            Bind<PaintHousesWorkplaceBehavior>().AsTransient();
            Bind<Painter>().AsTransient();
            Bind<PaintHouseBehavior>().AsTransient();
            Bind<PaintWallsExecutor>().AsTransient();
            Bind<PictureSheets>().AsSingleton();
            Bind<GalleryInventory>().AsSingleton();
            Bind<GalleryFragment>().AsSingleton();
            Bind<PaintedHomeBonus>().AsSingleton();
            Bind<Gallery>().AsTransient();
            Bind<GalleryStatus>().AsTransient();
            Bind<WholeCollection>().AsTransient();
            Bind<StudioPaintInventory>().AsSingleton();
            Bind<StudioPicturesInventory>().AsSingleton();
            Bind<StudioFragment>().AsSingleton();
            Bind<SidePartFragment>().AsSingleton();
            Bind<AttachedParts>().AsSingleton();
            Bind<AttachedPart>().AsTransient();
            Bind<AttachedMain>().AsTransient();
            MultiBind<IBlockObjectValidator>().To<AttachedPartRule>().AsSingleton();
            Bind<SideParts>().AsTransient();
            Bind<SideFrame>().AsTransient();
            Bind<Shower>().AsTransient();
            Bind<Tanks>().AsTransient();
            Bind<Rack>().AsTransient();
            Bind<Studio>().AsTransient();
            Bind<StudioPaint>().AsTransient();
            Bind<StudioPictures>().AsTransient();
            Bind<Samples>().AsTransient();
            Bind<MovingPart>().AsTransient();
            Bind<FloorTiles>().AsSingleton();
            Bind<FloorTile>().AsTransient();
            MultiBind<TemplateModule>().ToProvider<Templates>().AsSingleton();
            MultiBind<EntityPanelModule>().ToProvider<Panels>().AsSingleton();
            MultiBind<BottomBarModule>().ToProvider<BottomBar>().AsSingleton();
            MultiBind<IBlueprintModifierProvider>().To<RealisticCosts>().AsSingleton();
            OptionalModSettings.Install(Install);
        }

        private sealed class Templates : IProvider<TemplateModule>
        {
            private readonly PaintersHutInventory _hutInventory;
            private readonly GalleryInventory _galleryInventory;
            private readonly StudioPaintInventory _studioPaint;
            private readonly StudioPicturesInventory _studioPictures;

            public Templates(PaintersHutInventory hutInventory, GalleryInventory galleryInventory, StudioPaintInventory studioPaint, StudioPicturesInventory studioPictures)
            {
                _studioPaint = studioPaint;
                _studioPictures = studioPictures;
                _hutInventory = hutInventory;
                _galleryInventory = galleryInventory;
            }

            public TemplateModule Get()
            {
                var builder = new TemplateModule.Builder();
                builder.AddDecorator<Dwelling, PaintedHouse>();
                builder.AddDecorator<Dweller, Resident>();
                builder.AddDecorator<Dweller, BodyPaint>();
                builder.AddDecorator<DistrictCenter, DistrictPaint>();
                builder.AddDecorator<Worker, Painter>();
                builder.AddDecorator<Worker, PaintHouseBehavior>();
                builder.AddDecorator<Worker, PaintWallsExecutor>();
                builder.AddDecorator<HousePaintPaintPotSpec, PaintPot>();
                builder.AddDecorator<HousePaintPaintPotSpec, WorkshopGoods>();
                builder.AddDecorator<HousePaintPaintersHutSpec, PaintersHut>();
                builder.AddDedicatedDecorator(_hutInventory);
                builder.AddDecorator<HousePaintPaintersHutSpec, PaintHousesWorkplaceBehavior>();
                builder.AddDecorator<HousePaintPaintersHutSpec, WaitInsideIdlyWorkplaceBehavior>(); // the last one: only when there is nothing to paint
                AddLeisure(builder);
                return builder.Build();
            }

            /// <summary>A gallery is filled by haulers the way the game fills a Sauna, and a studio is one of those buildings itself.</summary>
            private void AddLeisure(TemplateModule.Builder builder)
            {
                builder.AddDecorator<HousePaintStudioSpec, StudioPaint>();
                builder.AddDecorator<HousePaintStudioSpec, StudioPictures>();
                builder.AddDecorator<HousePaintStudioSpec, Studio>();
                builder.AddDecorator<Studio, AttachedMain>();
                builder.AddDecorator<Studio, SideParts>();
                builder.AddDedicatedDecorator(_studioPaint);
                builder.AddDedicatedDecorator(_studioPictures);
                builder.AddDecorator<StudioPictures, EmptyOutputWorkplaceBehavior>();
                builder.AddDecorator<HousePaintSamplesSpec, Samples>();
                builder.AddDecorator<HousePaintMovingPartSpec, MovingPart>();
                builder.AddDecorator<HousePaintFloorSpec, FloorTile>();
                builder.AddDecorator<HousePaintShowerSpec, Shower>();
                builder.AddDecorator<Shower, ParticlesCache>();
                builder.AddDecorator<HousePaintTanksSpec, Tanks>();
                builder.AddDecorator<HousePaintRackSpec, Rack>();
                builder.AddDecorator<Rack, EntityMaterials>(); // the pictures' own materials
                builder.AddDecorator<HousePaintSideFrameSpec, SideFrame>();
                builder.AddDecorator<SideFrame, EntityMaterials>();
                builder.AddDecorator<HousePaintSidePartSpec, AttachedPart>();
                builder.AddDecorator<HousePaintGallerySpec, Gallery>();
                builder.AddDecorator<HousePaintWholeCollectionSpec, WholeCollection>();
                builder.AddDecorator<Gallery, AttachedMain>();
                builder.AddDecorator<Gallery, SideParts>();
                builder.AddDecorator<Gallery, EntityMaterials>();
                builder.AddDecorator<Gallery, AutoEmptiable>();
                builder.AddDecorator<Gallery, Emptiable>();
                builder.AddDecorator<Gallery, FillInputHaulBehaviorProvider>();
                builder.AddDecorator<Gallery, GalleryStatus>();
                builder.AddDecorator<GalleryStatus, LackOfResourcesStatus>();
                builder.AddDecorator<GalleryStatus, NoHaulingPostStatus>();
                builder.AddDedicatedDecorator(_galleryInventory);
                builder.AddDecorator<Gallery, EmptyInventoriesWorkplaceBehavior>();
                builder.AddDecorator<Gallery, FillInputWorkplaceBehavior>();
                builder.AddDecorator<Gallery, RemoveUnwantedStockWorkplaceBehavior>();
            }
        }

        private sealed class BottomBar : IProvider<BottomBarModule>
        {
            private const int AfterPriorities = 67;

            private readonly PaintToolButtons _buttons;

            public BottomBar(PaintToolButtons buttons) => _buttons = buttons;

            public BottomBarModule Get()
            {
                var builder = new BottomBarModule.Builder();
                if (PaintToolButtons.Wanted) builder.AddLeftSectionElement(_buttons, AfterPriorities);
                return builder.Build();
            }
        }

#if TEST_BUTTONS
        private sealed class TestPanels : IProvider<EntityPanelModule>
        {
            private readonly BodyPaintFragment _body;

            public TestPanels(BodyPaintFragment body) => _body = body;

            public EntityPanelModule Get()
            {
                var builder = new EntityPanelModule.Builder();
                builder.AddMiddleFragment(_body);
                return builder.Build();
            }
        }
#endif

        private sealed class Panels : IProvider<EntityPanelModule>
        {
            private readonly PaintFragment _fragment;
            private readonly PaintersHutFragment _hut;
            private readonly GalleryFragment _gallery;
            private readonly StudioFragment _studio;
            private readonly SidePartFragment _sidePart;

            public Panels(PaintFragment fragment, PaintersHutFragment hut, GalleryFragment gallery, StudioFragment studio, SidePartFragment sidePart)
            {
                _studio = studio;
                _sidePart = sidePart;
                _gallery = gallery;
                _fragment = fragment;
                _hut = hut;
            }

            public EntityPanelModule Get()
            {
                var builder = new EntityPanelModule.Builder();
                builder.AddMiddleFragment(_fragment);
                builder.AddMiddleFragment(_hut);
                builder.AddMiddleFragment(_gallery);
                builder.AddMiddleFragment(_studio);
                builder.AddMiddleFragment(_sidePart);
                return builder.Build();
            }
        }
    }
}
