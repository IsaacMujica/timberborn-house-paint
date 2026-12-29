using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Bindito.Core;
using Timberborn.ModManagerScene;
using UnityEngine;

namespace HousePaint
{
    public sealed class HousePaintStarter : IModStarter
    {
        internal static string ModPath { get; private set; }

        public void StartMod(IModEnvironment modEnvironment) => ModPath = modEnvironment.ModPath;
    }

    [Context("MainMenu")]
    public sealed class HousePaintMenuConfigurator : Configurator
    {
        protected override void Configure() => OptionalModSettings.Install(Install);
    }

    /// <summary>
    /// Adds the settings page when eMka's Mod Settings is installed. Its part of the mod is kept in a .bin file, because the game would load
    /// a .dll at once and fail without Mod Settings.
    /// </summary>
    internal static class OptionalModSettings
    {
        private const string FileName = "HousePaint.ModSettings.bin";
        private const string ConfiguratorName = "HousePaint.Settings.SettingsConfigurator";
        private static Assembly _assembly;

        internal static void Install(Action<IConfigurator> install)
        {
            try
            {
                if (Find("ModSettings.Core") == null) return;
                if (_assembly == null)
                {
                    AppDomain.CurrentDomain.AssemblyResolve += (_, args) => Find(new AssemblyName(args.Name).Name);
                    _assembly = Assembly.Load(File.ReadAllBytes(Path.Combine(HousePaintStarter.ModPath, FileName)));
                }

                install((IConfigurator)Activator.CreateInstance(_assembly.GetType(ConfiguratorName, true)));
            }
            catch (Exception error)
            {
                Debug.LogError("[HousePaint] settings page: " + error);
            }
        }

        private static Assembly Find(string name) => AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(assembly => assembly.GetName().Name == name);
    }
}
