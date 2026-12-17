using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using Debug = UnityEngine.Debug;

namespace Game.AutoBuilder
{
    /// <summary>
    /// macOS only: turns the Xcode project Unity wrote into an IPA — <c>xcodebuild archive</c>, then
    /// <c>xcodebuild -exportArchive</c> — signed by the team or the provisioning profile from Player Settings.
    /// A release build is exported for App Store Connect, a development build for our own devices.
    /// </summary>
    /// <remarks>
    /// Both steps log to <c>xcodebuild.log</c> in the Xcode project folder. CocoaPods (the ads and analytics SDKs) are
    /// installed by the External Dependency Manager after Unity's build, which leaves a <c>.xcworkspace</c>; when it is
    /// there, it is the one archived.
    /// </remarks>
    internal static class IosXcodeArchive
    {
        private const string Scheme = "Unity-iPhone";
        private const string LogFileName = "xcodebuild.log";

        /// <summary>The exported .ipa, or null with <paramref name="error"/> saying why not.</summary>
        public static string Run(string xcodeProject, AabBuildKind kind, out string error)
        {
            error = null;
            string workspace = Path.Combine(xcodeProject, Scheme + ".xcworkspace");
            string project = Path.Combine(xcodeProject, Scheme + ".xcodeproj");
            string container = Directory.Exists(workspace)
                ? $"-workspace {Quote(workspace)}"
                : $"-project {Quote(project)}";

            string archive = Path.Combine(xcodeProject, "build", Scheme + ".xcarchive");
            string export = Path.Combine(xcodeProject, "ipa");
            string options = Path.Combine(xcodeProject, "ExportOptions.plist");
            string log = Path.Combine(xcodeProject, LogFileName);
            File.WriteAllText(options, ExportOptions(kind), new UTF8Encoding(false));
            File.Delete(log);

            string configuration = kind == AabBuildKind.Development ? "Debug" : "Release";
            string signing = TeamArgument();

            if (!Xcodebuild($"{container} -scheme {Scheme} -configuration {configuration} -destination generic/platform=iOS " +
                            $"-archivePath {Quote(archive)} -allowProvisioningUpdates{signing} archive",
                    "Archiving the Xcode project…", log, out error))
                return null;

            if (!Xcodebuild($"-exportArchive -archivePath {Quote(archive)} -exportPath {Quote(export)} " +
                            $"-exportOptionsPlist {Quote(options)} -allowProvisioningUpdates",
                    "Exporting the IPA…", log, out error))
                return null;

            string ipa = Directory.Exists(export)
                ? Directory.GetFiles(export, "*.ipa").FirstOrDefault()
                : null;
            if (ipa == null)
                error = $"xcodebuild exported no .ipa into {export}. See {log}.";
            return ipa;
        }

        private static string TeamArgument()
        {
            string team = PlayerSettings.iOS.appleDeveloperTeamID;
            return PlayerSettings.iOS.appleEnableAutomaticSigning && !string.IsNullOrWhiteSpace(team)
                ? $" DEVELOPMENT_TEAM={team.Trim()}"
                : string.Empty;
        }

        /// <summary>
        /// "app-store-connect" and "debugging" are the names since Xcode 15.3 (before: "app-store", "development").
        /// </summary>
        private static string ExportOptions(AabBuildKind kind)
        {
            string method = kind == AabBuildKind.Development ? "debugging" : "app-store-connect";
            bool automatic = PlayerSettings.iOS.appleEnableAutomaticSigning;
            string team = PlayerSettings.iOS.appleDeveloperTeamID?.Trim() ?? string.Empty;

            var plist = new StringBuilder();
            plist.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
            plist.AppendLine("<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">");
            plist.AppendLine("<plist version=\"1.0\">");
            plist.AppendLine("<dict>");
            Entry(plist, "method", method);
            Entry(plist, "signingStyle", automatic ? "automatic" : "manual");
            if (team.Length > 0)
                Entry(plist, "teamID", team);
            if (!automatic)
            {
                plist.AppendLine("    <key>provisioningProfiles</key>");
                plist.AppendLine("    <dict>");
                Entry(plist, PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS),
                    PlayerSettings.iOS.iOSManualProvisioningProfileID, "        ");
                plist.AppendLine("    </dict>");
            }

            plist.AppendLine("    <key>uploadSymbols</key>");
            plist.AppendLine("    <true/>");
            plist.AppendLine("</dict>");
            plist.AppendLine("</plist>");
            return plist.ToString();
        }

        private static void Entry(StringBuilder plist, string key, string value, string indent = "    ")
        {
            plist.AppendLine($"{indent}<key>{SecurityElement.Escape(key)}</key>");
            plist.AppendLine($"{indent}<string>{SecurityElement.Escape(value ?? string.Empty)}</string>");
        }

        /// <summary>Runs xcodebuild with a progress bar that can cancel it; its output is appended to the log.</summary>
        private static bool Xcodebuild(string arguments, string title, string log, out string error)
        {
            error = null;
            File.AppendAllText(log, $"$ xcodebuild {arguments}\n");
            Debug.Log($"[AutoBuilder] xcodebuild {arguments}");

            var startInfo = new ProcessStartInfo("xcodebuild", arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            var output = new StringBuilder();
            try
            {
                using (Process process = Process.Start(startInfo))
                {
                    if (process == null)
                    {
                        error = "xcodebuild did not start. Is Xcode installed (xcode-select -p)?";
                        return false;
                    }

                    process.OutputDataReceived += (_, e) => Append(output, e.Data);
                    process.ErrorDataReceived += (_, e) => Append(output, e.Data);
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();

                    var stopwatch = Stopwatch.StartNew();
                    while (!process.WaitForExit(500))
                    {
                        if (UnityEngine.Application.isBatchMode)
                            continue;

                        if (EditorUtility.DisplayCancelableProgressBar("AutoBuilder",
                                $"{title} {AabBuilder.FormatDuration(stopwatch.Elapsed)}", 0.5f))
                        {
                            process.Kill();
                            process.WaitForExit();
                            error = "The xcodebuild step was cancelled.";
                            return false;
                        }
                    }

                    process.WaitForExit();
                    if (process.ExitCode == 0)
                        return true;

                    error = $"xcodebuild failed (exit code {process.ExitCode}):\n{LastErrors(output.ToString())}\nSee {log}.";
                    return false;
                }
            }
            catch (Exception exception)
            {
                error = $"xcodebuild could not run: {exception.Message}";
                return false;
            }
            finally
            {
                File.AppendAllText(log, output.ToString());
                if (!UnityEngine.Application.isBatchMode)
                    EditorUtility.ClearProgressBar();
            }
        }

        private static void Append(StringBuilder output, string line)
        {
            if (line == null)
                return;
            lock (output)
                output.AppendLine(line);
        }

        private static string LastErrors(string output)
        {
            string[] errors = output.Split('\n')
                .Where(line => line.Contains("error:") || line.Contains("** ARCHIVE FAILED") || line.Contains("** EXPORT FAILED"))
                .Select(line => line.Trim())
                .Distinct()
                .Take(5)
                .ToArray();
            return errors.Length > 0 ? string.Join("\n", errors) : "no error line in the output.";
        }

        private static string Quote(string path) => "\"" + path.Replace("\"", "\\\"") + "\"";
    }
}
