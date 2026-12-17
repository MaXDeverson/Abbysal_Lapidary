using Game.AutoBuilder;
using Obfuz.Settings;

namespace Game.Obfuscation
{
    /// <summary>
    /// Shows the obfuscation's preflight among the AutoBuilder's checks, so a broken setup is red in its window before
    /// the build is started instead of stopping the build halfway (<see cref="ObfuscationBuildHooks"/> still checks
    /// every player build, AutoBuilder's or not). The only code of the module that knows the AutoBuilder: without it,
    /// delete this folder.
    /// </summary>
    internal sealed class ObfuscationAutoBuilderCheck : IAutoBuilderCheck
    {
        public void Run(bool development, bool forStore, AutoBuilderCheckReport report)
        {
            ObfuzSettings settings = ObfuzSettings.Instance;

            if (!settings.buildPipelineSettings.enable)
            {
                const string message = "Obfuscation is off (Project Settings → Obfuz → Build Pipeline Settings → " +
                                       "Enable): the build would ship readable code.";
                string fix = ObfuscationPreflight.HasDefaultKeys(settings)
                    ? " Tools → Obfuscation → Create Keys makes the game's own keys and turns it on."
                    : " Turn it on for the store build, or make a Development build.";
                if (forStore)
                    report.Error(message + fix);
                else
                    report.Warning(message + fix);
                return;
            }

            foreach (string error in ObfuscationPreflight.Check(settings))
                report.Error("Obfuscation: " + error);
        }
    }
}
