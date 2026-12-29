using Bindito.Core;
using ModSettings.Core;
using Timberborn.Modding;
using Timberborn.SettingsSystem;

namespace HousePaint.Settings
{
    public sealed class SettingsConfigurator : Configurator
    {
        protected override void Configure() => Bind<PaintModSettings>().AsSingleton();
    }

    public sealed class PaintModSettings : ModSettingsOwner
    {
        public PaintModSettings(ISettings settings, ModSettingsOwnerRegistry registry, ModRepository repository)
            : base(settings, registry, repository)
        {
        }

        protected override string ModId => "LocalAI.HousePaint";

        public override ModSettingsContext ChangeableOn => ModSettingsContext.All;

        public ModSetting<bool> On { get; } = new ModSetting<bool>(true, ModSettingDescriptor.CreateLocalized("HousePaint.Setting.On"));

        public ModSetting<bool> ResidentsChoose { get; } = new ModSetting<bool>(true, ModSettingDescriptor.CreateLocalized("HousePaint.Setting.ResidentsChoose"));

        public ModSetting<bool> BodyPaint { get; } = new ModSetting<bool>(true, ModSettingDescriptor.CreateLocalized("HousePaint.Setting.BodyPaint"));

        public ModSetting<bool> PaintedHomeBonus { get; } = new ModSetting<bool>(true, ModSettingDescriptor.CreateLocalized("HousePaint.Setting.PaintedHomeBonus"));

        public ModSetting<bool> Realistic { get; } = new ModSetting<bool>(false, ModSettingDescriptor.CreateLocalized("HousePaint.Setting.Realistic"));

        protected override void OnAfterLoad()
        {
            On.ValueChanged += (_, _) => Apply();
            ResidentsChoose.ValueChanged += (_, _) => Apply();
            BodyPaint.ValueChanged += (_, _) => Apply();
            PaintedHomeBonus.ValueChanged += (_, _) => Apply();
            Realistic.ValueChanged += (_, _) => Apply();
            Apply();
        }

        private void Apply()
        {
            PaintSettings.On = On.Value;
            PaintSettings.ResidentsChoose = ResidentsChoose.Value;
            PaintSettings.BodyPaint = BodyPaint.Value;
            PaintSettings.PaintedHomeBonus = PaintedHomeBonus.Value;
            PaintSettings.Realistic = Realistic.Value;
        }
    }
}
