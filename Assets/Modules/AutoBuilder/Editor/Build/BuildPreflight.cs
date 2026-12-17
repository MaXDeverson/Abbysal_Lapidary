using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.AutoBuilder
{
    internal enum PreflightSeverity
    {
        Error,
        Warning,
    }

    internal enum PreflightFix
    {
        None,

        /// <summary>Switch the active platform to the one the build is for.</summary>
        SwitchPlatform,

        OpenPlayerSettings,
        OpenBuildSettings,
    }

    internal sealed class PreflightIssue
    {
        public readonly PreflightSeverity Severity;
        public readonly string Message;
        public readonly PreflightFix Fix;

        public PreflightIssue(PreflightSeverity severity, string message, PreflightFix fix = PreflightFix.None)
        {
            Severity = severity;
            Message = message;
            Fix = fix;
        }
    }

    /// <summary>
    /// What is checked before a build starts. An error stops the build; a warning is shown and the build goes on.
    /// </summary>
    internal static class BuildPreflight
    {
        /// <summary>How long the window reuses what the other modules' checks found: it lays itself out many times a second.</summary>
        private const double ModuleChecksCacheSeconds = 2.0;

        /// <summary>The bundle identifier Unity gives a new project.</summary>
        private const string DefaultIdentifierPrefix = "com.DefaultCompany.";

        private static List<PreflightIssue> s_moduleIssues;
        private static (bool development, bool forStore) s_moduleIssuesBuild;
        private static double s_moduleIssuesTime;

        public static BuildTarget Target(BuildPlatform platform) =>
            platform == BuildPlatform.WebGL ? BuildTarget.WebGL
            : platform == BuildPlatform.iOS ? BuildTarget.iOS : BuildTarget.Android;

        public static BuildTargetGroup TargetGroup(BuildPlatform platform) =>
            platform == BuildPlatform.WebGL ? BuildTargetGroup.WebGL
            : platform == BuildPlatform.iOS ? BuildTargetGroup.iOS : BuildTargetGroup.Android;

        public static NamedBuildTarget NamedTarget(BuildPlatform platform) =>
            platform == BuildPlatform.WebGL ? NamedBuildTarget.WebGL
            : platform == BuildPlatform.iOS ? NamedBuildTarget.iOS : NamedBuildTarget.Android;

        /// <summary>Xcode, and with it Build & Run and the IPA, exists only on a Mac.</summary>
        public static bool IsMacEditor => Application.platform == RuntimePlatform.OSXEditor;

        /// <param name="freshModuleChecks">
        /// Run the other modules' checks (<see cref="IAutoBuilderCheck"/>) now; otherwise their last result is reused for
        /// up to <see cref="ModuleChecksCacheSeconds"/>. A build always runs them fresh.
        /// </param>
        public static List<PreflightIssue> Run(AabBuildRequest request, GitInfo git, AabBuildHistory history,
            bool freshModuleChecks = true)
        {
            var issues = new List<PreflightIssue>();
            bool forStore = request.ForStore;
            BuildTarget target = Target(request.Platform);

            if (EditorApplication.isPlayingOrWillChangePlaymode)
                issues.Add(Error("Exit Play Mode to build."));

            if (EditorApplication.isCompiling)
                issues.Add(Error("Scripts are compiling."));

            if (!BuildPipeline.IsBuildTargetSupported(TargetGroup(request.Platform), target))
                issues.Add(Error($"{request.Platform} Build Support is not installed in this editor (Unity Hub > " +
                                 "Installs > Add modules)."));
            else if (EditorUserBuildSettings.activeBuildTarget != target)
                issues.Add(Error($"The active platform is {EditorUserBuildSettings.activeBuildTarget}, not {request.Platform}.",
                    PreflightFix.SwitchPlatform));

            if (!AppVersion.TryParse(PlayerSettings.bundleVersion, out _))
                issues.Add(Error($"Version '{PlayerSettings.bundleVersion}' is not major.minor.patch.",
                    PreflightFix.OpenPlayerSettings));

            if (BuildScenes().Length == 0)
                issues.Add(Error("No scene is enabled in the build list.", PreflightFix.OpenBuildSettings));

            if (request.IsWebGl)
            {
                // Nothing platform-specific to check: the build is a folder of static files.
            }
            else if (request.IsIos)
                CheckIos(request, forStore, history, issues);
            else
                CheckAndroid(request, forStore, history, issues);

            issues.AddRange(ModuleChecks(request.Kind == AabBuildKind.Development, forStore, freshModuleChecks));

            if (Enumerable.Range(0, EditorSceneManager.sceneCount)
                .Any(i => EditorSceneManager.GetSceneAt(i).isDirty))
                issues.Add(Warning("An open scene has unsaved changes — the build takes scenes from disk. " +
                                   "You will be asked to save."));

            if (git.IsAvailable && git.ChangedFiles > 0)
                issues.Add(Warning($"{git.ChangedFiles} uncommitted change(s): the build will not match commit {git.Commit}."));

            if (request.Kind == AabBuildKind.Development)
                issues.Add(Warning(request.IsWebGl
                    ? "Development build: bigger and slower, do not publish it."
                    : request.IsIos
                        ? "Development build: for our phones only, do not upload it to App Store Connect."
                        : "Development build: for our phones only, do not upload it to Google Play."));

            return issues;
        }

        private static void CheckAndroid(AabBuildRequest request, bool forPlay, AabBuildHistory history,
            List<PreflightIssue> issues)
        {
            bool apk = request.Format == AndroidPackageFormat.Apk;

            if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) != ScriptingImplementation.IL2CPP)
                issues.Add(Issue(forPlay, "The scripting backend is not IL2CPP — Google Play needs 64-bit, which needs IL2CPP.",
                    PreflightFix.OpenPlayerSettings));

            if ((PlayerSettings.Android.targetArchitectures & AndroidArchitecture.ARM64) == 0)
                issues.Add(Issue(forPlay, "ARM64 is not among the target architectures — Google Play requires it.",
                    PreflightFix.OpenPlayerSettings));

            if (apk && PlayerSettings.Android.buildApkPerCpuArchitecture)
                issues.Add(Error("Split APKs by target architecture is on: the build would make one APK per architecture " +
                                 "instead of a single file.", PreflightFix.OpenPlayerSettings));

            CheckSigning(request, forPlay, issues);

            // APKs are not uploaded, so only an earlier AAB can make this code a rejected upload.
            AabBuildRecord last = apk ? null : history.LastSucceeded(AndroidPackageFormat.Aab);
            if (last != null && last.VersionCode >= PlayerSettings.Android.bundleVersionCode)
                issues.Add(Warning($"Version code {last.VersionCode} was already built on {last.StartedAt}; " +
                                   $"Google Play rejects a code that is not higher than an uploaded one.",
                    PreflightFix.OpenPlayerSettings));
        }

        private static void CheckIos(AabBuildRequest request, bool forStore, AabBuildHistory history,
            List<PreflightIssue> issues)
        {
            string identifier = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS);
            if (string.IsNullOrWhiteSpace(identifier) ||
                identifier.StartsWith(DefaultIdentifierPrefix, StringComparison.Ordinal))
                issues.Add(Error($"The iOS bundle identifier is '{identifier}': set the game's own in Player Settings > " +
                                 "iOS > Other Settings.", PreflightFix.OpenPlayerSettings));

            if (!ProjectSettingsVersionFile.TryReadCode(BuildPlatform.iOS, out int buildNumber))
                issues.Add(Error($"The iOS build number '{PlayerSettings.iOS.buildNumber}' is not a whole number.",
                    PreflightFix.OpenPlayerSettings));

            if (!HasIcon(NamedBuildTarget.iOS) && !HasIcon(NamedBuildTarget.Unknown))
                issues.Add(Issue(forStore, "No app icon: neither Player Settings > Icon nor the iOS icons have one — " +
                                           "App Store Connect rejects a build without it.", PreflightFix.OpenPlayerSettings));

            bool ipa = request.ArchiveIpa && IsMacEditor;
            if (PlayerSettings.iOS.appleEnableAutomaticSigning)
            {
                if (string.IsNullOrWhiteSpace(PlayerSettings.iOS.appleDeveloperTeamID))
                    issues.Add(Issue(ipa, "No Apple Developer Team ID (Player Settings > iOS > Other Settings > " +
                                          "Signing Team Id): " + (ipa
                                              ? "xcodebuild cannot sign the IPA without it."
                                              : "choose the team in Xcode before archiving."),
                        PreflightFix.OpenPlayerSettings));
            }
            else if (string.IsNullOrWhiteSpace(PlayerSettings.iOS.iOSManualProvisioningProfileID))
            {
                issues.Add(Issue(ipa, "Manual signing is on but no provisioning profile is chosen (Player Settings > iOS > " +
                                      "Other Settings).", PreflightFix.OpenPlayerSettings));
            }

            if (request.ArchiveIpa && !IsMacEditor && Application.isBatchMode)
                issues.Add(Warning("An IPA needs Xcode, which runs on macOS only: only the Xcode project is built."));

            if (request.BuildAndRun && !IsMacEditor)
                issues.Add(Warning("Build & Run on iOS needs Xcode on macOS: it is skipped, only the Xcode project is built."));

            if (!IsMacEditor)
                issues.Add(Warning("Built on Windows: the Xcode project still needs a Mac — run `pod install` in its " +
                                   "folder, open Unity-iPhone.xcworkspace, then Product > Archive."));

            AabBuildRecord last = request.Kind == AabBuildKind.Release
                ? history.LastSucceeded(record => record.Platform == BuildPlatform.iOS &&
                                                  record.Kind == AabBuildKind.Release &&
                                                  record.Version == PlayerSettings.bundleVersion)
                : null;
            if (last != null && last.VersionCode >= buildNumber)
                issues.Add(Warning($"Build {last.VersionCode} of v{last.Version} was already built on {last.StartedAt}; " +
                                   "App Store Connect rejects a build number that is not higher than an uploaded one " +
                                   "of the same version.", PreflightFix.OpenPlayerSettings));
        }

        private static bool HasIcon(NamedBuildTarget target) =>
            PlayerSettings.GetIcons(target, IconKind.Any).Any(icon => icon != null);

        /// <summary>What the checks of the other modules found; a check that throws is reported as an error of its own.</summary>
        private static List<PreflightIssue> ModuleChecks(bool development, bool forStore, bool fresh)
        {
            double now = EditorApplication.timeSinceStartup;
            if (!fresh && s_moduleIssues != null && s_moduleIssuesBuild == (development, forStore) &&
                now - s_moduleIssuesTime < ModuleChecksCacheSeconds)
                return s_moduleIssues;

            var report = new AutoBuilderCheckReport();
            foreach (Type type in TypeCache.GetTypesDerivedFrom<IAutoBuilderCheck>())
            {
                if (type.IsAbstract || type.IsInterface)
                    continue;

                try
                {
                    ((IAutoBuilderCheck)Activator.CreateInstance(type)).Run(development, forStore, report);
                }
                catch (Exception exception)
                {
                    report.Error($"The check {type.FullName} failed: {exception.Message}");
                }
            }

            s_moduleIssues = report.Issues;
            s_moduleIssuesBuild = (development, forStore);
            s_moduleIssuesTime = now;
            return s_moduleIssues;
        }

        public static bool HasErrors(IEnumerable<PreflightIssue> issues) =>
            issues.Any(issue => issue.Severity == PreflightSeverity.Error);

        public static string[] BuildScenes() =>
            EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();

        /// <summary>
        /// The keystore as Player Settings names it. A keystore in the dedicated location (Preferences > External Tools)
        /// is stored as <c>{dedicated}: name</c> and resolved against that folder, but
        /// <see cref="PlayerSettings.Android.keystoreName"/> drops the prefix, so it is read from the asset itself.
        /// Any other relative name is resolved against the project root.
        /// </summary>
        public static string KeystorePath()
        {
            string name = PlayerSettings.Android.keystoreName;
            if (string.IsNullOrEmpty(name))
                return string.Empty;

            string root = RawKeystoreName().StartsWith(DedicatedKeystorePrefix, StringComparison.Ordinal)
                ? AndroidExternalToolsSettings.keystoresDedicatedLocation
                : AutoBuilderPaths.ProjectRoot;
            return Path.GetFullPath(Path.Combine(root, name));
        }

        private const string DedicatedKeystorePrefix = "{dedicated}:";

        private static string RawKeystoreName()
        {
            PlayerSettings settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")
                .OfType<PlayerSettings>().FirstOrDefault();
            return settings == null
                ? string.Empty
                : new SerializedObject(settings).FindProperty("AndroidKeystoreName")?.stringValue ?? string.Empty;
        }

        private static void CheckSigning(AabBuildRequest request, bool forPlay, List<PreflightIssue> issues)
        {
            if (!PlayerSettings.Android.useCustomKeystore)
            {
                issues.Add(Issue(forPlay, "Signed with Unity's debug key: Google Play accepts only the upload key " +
                                          "(Player Settings > Publishing Settings > Custom Keystore).",
                    PreflightFix.OpenPlayerSettings));
                return;
            }

            string keystore = KeystorePath();
            if (string.IsNullOrEmpty(keystore) || !File.Exists(keystore))
                issues.Add(Error($"Keystore not found: {(string.IsNullOrEmpty(keystore) ? "none is chosen" : keystore)}",
                    PreflightFix.OpenPlayerSettings));

            if (string.IsNullOrEmpty(PlayerSettings.Android.keyaliasName))
                issues.Add(Error("No key alias is chosen in Publishing Settings.", PreflightFix.OpenPlayerSettings));

            if (string.IsNullOrEmpty(request.KeystorePass))
                issues.Add(Error("Enter the keystore password."));

            if (string.IsNullOrEmpty(request.KeyaliasPass))
                issues.Add(Error("Enter the key alias password."));
        }

        /// <summary>An error when <paramref name="asError"/> (a build for the store), a warning otherwise.</summary>
        private static PreflightIssue Issue(bool asError, string message, PreflightFix fix) =>
            new PreflightIssue(asError ? PreflightSeverity.Error : PreflightSeverity.Warning, message, fix);

        private static PreflightIssue Error(string message, PreflightFix fix = PreflightFix.None) =>
            new PreflightIssue(PreflightSeverity.Error, message, fix);

        private static PreflightIssue Warning(string message, PreflightFix fix = PreflightFix.None) =>
            new PreflightIssue(PreflightSeverity.Warning, message, fix);
    }
}
