using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Unity.Android.Types;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Game.AutoBuilder
{
    /// <summary>
    /// Builds the Android App Bundle (or an APK) or the iOS Xcode project (and on macOS, the IPA) and, once it is built,
    /// raises the game version and that platform's version code / build number for the next one. A failed or
    /// cancelled build changes nothing in the project.
    /// </summary>
    internal static class AabBuilder
    {
        private const string LogTag = "[AutoBuilder]";

        public static AabBuildResult Build(AabBuildRequest request)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));

            var stopwatch = Stopwatch.StartNew();
            DateTime startedAt = DateTime.Now;
            GitInfo git = GitInfo.Read();
            AabBuildHistory history = AabBuildHistory.instance;

            var result = new AabBuildResult
            {
                Version = PlayerSettings.bundleVersion,
                VersionCode = ProjectSettingsVersionFile.ReadCode(request.Platform),
            };

            List<PreflightIssue> issues = BuildPreflight.Run(request, git, history);
            if (BuildPreflight.HasErrors(issues))
            {
                result.Error = "Not built:\n" + string.Join("\n", issues
                    .Where(issue => issue.Severity == PreflightSeverity.Error)
                    .Select(issue => "• " + issue.Message));
                Debug.LogError($"{LogTag} {result.Error}");
                return result;
            }

            foreach (PreflightIssue warning in issues)
                Debug.LogWarning($"{LogTag} {warning.Message}");

            string directory = AutoBuilderPaths.ResolveDirectory(request.OutputDirectory, request.Platform, request.Format);
            result.OutputPath = Path.Combine(directory, AutoBuilderPaths.BuildFileName(PlayerSettings.productName,
                result.Version, result.VersionCode, request.Kind, request.Platform, request.Format, startedAt));

            if (request.IsWebGl)
                RunWebGlBuild(request, directory, result);
            else if (request.IsIos)
                RunIosBuild(request, directory, result);
            else
                RunAndroidBuild(request, directory, result);
            result.Duration = stopwatch.Elapsed;

            if (result.Succeeded && request.BumpAfterSuccess)
                RaiseVersion(request.Platform, request.BumpPart, result);

            history.Add(ToRecord(request, result, git, startedAt));
            LogOutcome(request, result);
            return result;
        }

        private static void RunAndroidBuild(AabBuildRequest request, string directory, AabBuildResult result)
        {
            bool appBundleBefore = EditorUserBuildSettings.buildAppBundle;
            bool exportProjectBefore = EditorUserBuildSettings.exportAsGoogleAndroidProject;
            DebugSymbolLevel symbolLevelBefore = UserBuildSettings.DebugSymbols.level;
            DebugSymbolFormat symbolFormatBefore = UserBuildSettings.DebugSymbols.format;

            try
            {
                Directory.CreateDirectory(directory);

                bool appBundle = request.Format == AndroidPackageFormat.Aab;
                EditorUserBuildSettings.buildAppBundle = appBundle;
                // With "Export Project" on, Unity writes a Gradle project folder instead of the package.
                EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
                if (appBundle && request.IncludeSymbols)
                {
                    UserBuildSettings.DebugSymbols.level = DebugSymbolLevel.SymbolTable;
                    UserBuildSettings.DebugSymbols.format = DebugSymbolFormat.IncludeInBundle;
                }

                // Unity keeps these only until the editor closes, so they are set again for every build.
                if (PlayerSettings.Android.useCustomKeystore)
                {
                    PlayerSettings.Android.keystorePass = request.KeystorePass;
                    PlayerSettings.Android.keyaliasPass = request.KeyaliasPass;
                }

                if (!BuildPlayer(request, result))
                    return;

                if (!File.Exists(result.OutputPath))
                {
                    result.Error = $"Unity reported success, but {result.OutputPath} is not a package file.";
                    return;
                }

                result.Succeeded = true;
                result.SizeBytes = AutoBuilderPaths.Size(result.OutputPath);
            }
            catch (Exception exception)
            {
                result.Error = exception.Message;
                Debug.LogException(exception);
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle = appBundleBefore;
                EditorUserBuildSettings.exportAsGoogleAndroidProject = exportProjectBefore;
                UserBuildSettings.DebugSymbols.level = symbolLevelBefore;
                UserBuildSettings.DebugSymbols.format = symbolFormatBefore;
            }
        }

        /// <summary>The build is the version's own folder: <c>build/webgl/&lt;name&gt;_v&lt;version&gt;_&lt;date&gt;/index.html</c>.</summary>
        private static void RunWebGlBuild(AabBuildRequest request, string directory, AabBuildResult result)
        {
            try
            {
                Directory.CreateDirectory(directory);
                if (!BuildPlayer(request, result))
                    return;

                result.Succeeded = true;
                result.SizeBytes = AutoBuilderPaths.Size(result.OutputPath);
            }
            catch (Exception exception)
            {
                result.Error = exception.Message;
                Debug.LogException(exception);
            }
        }

        /// <summary>
        /// Unity writes the Xcode project into its own new folder; on macOS xcodebuild then archives it and exports the
        /// IPA, which becomes the build's output.
        /// </summary>
        private static void RunIosBuild(AabBuildRequest request, string directory, AabBuildResult result)
        {
            try
            {
                Directory.CreateDirectory(directory);
                if (!BuildPlayer(request, result))
                    return;

                string xcodeProject = result.OutputPath;
                if (request.ArchiveIpa && BuildPreflight.IsMacEditor)
                {
                    string ipa = IosXcodeArchive.Run(xcodeProject, request.Kind, out string error);
                    if (ipa == null)
                    {
                        result.Error = $"The Xcode project is built ({xcodeProject}), but not the IPA: {error}";
                        return;
                    }

                    result.OutputPath = ipa;
                }

                result.Succeeded = true;
                result.SizeBytes = AutoBuilderPaths.Size(result.OutputPath);
            }
            catch (Exception exception)
            {
                result.Error = exception.Message;
                Debug.LogException(exception);
            }
        }

        /// <summary>Unity's own build into <see cref="AabBuildResult.OutputPath"/>; false with the error in the result.</summary>
        private static bool BuildPlayer(AabBuildRequest request, AabBuildResult result)
        {
            var options = new BuildPlayerOptions
            {
                scenes = BuildPreflight.BuildScenes(),
                locationPathName = result.OutputPath,
                target = BuildPreflight.Target(request.Platform),
                targetGroup = BuildPreflight.TargetGroup(request.Platform),
                options = Options(request),
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            result.Report = report;

            if (report.summary.result == BuildResult.Succeeded && AutoBuilderPaths.Exists(result.OutputPath))
                return true;

            result.Error = Describe(report);
            return false;
        }

        private static BuildOptions Options(AabBuildRequest request)
        {
            BuildOptions options = BuildOptions.None;
            if (request.Kind == AabBuildKind.Development)
                options |= BuildOptions.Development | BuildOptions.AllowDebugging;
            // On iOS Unity runs the build through Xcode, which exists only on a Mac.
            if (request.BuildAndRun && !request.IsWebGl && (!request.IsIos || BuildPreflight.IsMacEditor))
                options |= BuildOptions.AutoRunPlayer;
            return options;
        }

        private static void RaiseVersion(BuildPlatform platform, VersionPart part, AabBuildResult result)
        {
            if (!AppVersion.TryParse(result.Version, out AppVersion built))
                return;

            string next = built.Bump(part).ToString();
            int nextCode = platform == BuildPlatform.WebGL ? 0 : result.VersionCode + 1;
            try
            {
                ProjectSettingsVersionFile.Write(next, platform, nextCode);
                result.NextVersion = next;
                result.NextVersionCode = nextCode;
            }
            catch (Exception exception)
            {
                result.Error = $"Built, but the version was not raised: {exception.Message}";
                Debug.LogException(exception);
            }
        }

        private static string Describe(BuildReport report)
        {
            if (report.summary.result == BuildResult.Cancelled)
                return "The build was cancelled.";

            string[] errors = report.steps
                .SelectMany(step => step.messages)
                .Where(message => message.type == LogType.Error || message.type == LogType.Exception)
                .Select(message => message.content.Trim())
                .Distinct()
                .Take(5)
                .ToArray();

            return errors.Length > 0
                ? $"The build failed ({report.summary.totalErrors} error(s)):\n" + string.Join("\n", errors)
                : $"The build failed ({report.summary.result}). See the Console.";
        }

        private static AabBuildRecord ToRecord(AabBuildRequest request, AabBuildResult result, GitInfo git,
            DateTime startedAt)
        {
            return new AabBuildRecord
            {
                Succeeded = result.Succeeded,
                Error = result.Error,
                Platform = request.Platform,
                Format = request.Format,
                Kind = request.Kind,
                Version = result.Version,
                VersionCode = result.VersionCode,
                StartedAt = startedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                DurationSeconds = (float)result.Duration.TotalSeconds,
                SizeBytes = result.SizeBytes,
                OutputPath = result.Succeeded ? result.OutputPath : string.Empty,
                Branch = git.Branch,
                Commit = git.Commit,
                UncommittedFiles = git.ChangedFiles,
                ReleaseNotes = request.ReleaseNotes,
            };
        }

        private static void LogOutcome(AabBuildRequest request, AabBuildResult result)
        {
            string label = request.IsIos
                ? OutputLabel(BuildPlatform.iOS, request.Format, request.ArchiveIpa && BuildPreflight.IsMacEditor)
                : OutputLabel(request.Platform, request.Format, false);
            string code = CodeLabel(request.Platform);
            if (request.IsWebGl)
            {
                if (!result.Succeeded)
                    Debug.LogError($"{LogTag} {label} v{result.Version} — {result.Error}");
                else
                    Debug.Log($"{LogTag} Built {label} v{result.Version}, {FormatSize(result.SizeBytes)} in " +
                              $"{FormatDuration(result.Duration)}: {result.OutputPath}." +
                              (result.Bumped ? $" The project is now v{result.NextVersion}." : string.Empty));
                return;
            }

            if (!result.Succeeded)
            {
                Debug.LogError($"{LogTag} {label} v{result.Version} ({code} {result.VersionCode}) — {result.Error}");
                return;
            }

            string raised = result.Bumped
                ? $" The project is now v{result.NextVersion} ({code} {result.NextVersionCode})."
                : string.Empty;
            Debug.Log($"{LogTag} Built {label} v{result.Version} ({code} {result.VersionCode}), " +
                      $"{FormatSize(result.SizeBytes)} in {FormatDuration(result.Duration)}: {result.OutputPath}.{raised}");
            if (!string.IsNullOrEmpty(result.Error))
                Debug.LogError($"{LogTag} {result.Error}");
        }

        /// <summary>What the build makes: AAB, APK, Xcode project or IPA.</summary>
        public static string OutputLabel(BuildPlatform platform, AndroidPackageFormat format, bool ipa)
        {
            if (platform == BuildPlatform.WebGL)
                return "WebGL";
            if (platform == BuildPlatform.iOS)
                return ipa ? "IPA" : "Xcode";
            return format == AndroidPackageFormat.Apk ? "APK" : "AAB";
        }

        /// <summary>What a finished build is, read from its record.</summary>
        public static string OutputLabel(AabBuildRecord record) =>
            OutputLabel(record.Platform, record.Format,
                record.OutputPath.EndsWith(".ipa", StringComparison.OrdinalIgnoreCase));

        /// <summary>The name of the platform's build counter.</summary>
        public static string CodeLabel(BuildPlatform platform) =>
            platform == BuildPlatform.iOS ? "build" : platform == BuildPlatform.WebGL ? string.Empty : "code";

        public static string FormatSize(long bytes) =>
            string.Format(CultureInfo.InvariantCulture, "{0:0.0} MB", bytes / (1024.0 * 1024.0));

        public static string FormatDuration(TimeSpan duration) =>
            duration.TotalHours >= 1
                ? duration.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)
                : duration.ToString(@"m\:ss", CultureInfo.InvariantCulture);
    }
}
