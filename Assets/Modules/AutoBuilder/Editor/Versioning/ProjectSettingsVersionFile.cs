using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;

namespace Game.AutoBuilder
{
    /// <summary>
    /// Reads and sets the game version and a platform's build counter — the Android version code or the iOS build
    /// number — in memory and in ProjectSettings/ProjectSettings.asset.
    /// </summary>
    /// <remarks>
    /// The version players see is one for both platforms; each store counts its uploads on its own, so the two counters
    /// are kept apart and a build raises only its own platform's.
    /// <para>
    /// Unity has no call that saves only the player settings: <c>AssetDatabase.SaveAssetIfDirty</c> skips them and
    /// <c>AssetDatabase.SaveAssets</c> would also save every other unsaved asset in the editor. So the lines are
    /// rewritten in the file directly, next to the same values set through <see cref="PlayerSettings"/> — memory and disk
    /// agree, and the diff is exactly those lines.
    /// </para>
    /// </remarks>
    internal static class ProjectSettingsVersionFile
    {
        public const string FilePath = "ProjectSettings/ProjectSettings.asset";

        private static readonly Regex VersionLine = new Regex(@"^(  bundleVersion: )[^\r\n]*", RegexOptions.Multiline);
        private static readonly Regex CodeLine = new Regex(@"^(  AndroidBundleVersionCode: )[^\r\n]*", RegexOptions.Multiline);

        /// <summary>The <c>iPhone:</c> entry of the <c>buildNumber:</c> map (Standalone, VisionOS, iPhone, tvOS...).</summary>
        private static readonly Regex IosBuildNumberLine = new Regex(
            @"^(  buildNumber:\r?\n(?:    [^\r\n]*\r?\n)*?    iPhone: )[^\r\n]*", RegexOptions.Multiline);

        /// <summary>The platform's counter as a number; false when the iOS build number is not a whole number.</summary>
        public static bool TryReadCode(BuildPlatform platform, out int code)
        {
            if (platform == BuildPlatform.WebGL)
            {
                code = 0; // the web has no store counter: only the version is raised
                return true;
            }

            if (platform == BuildPlatform.Android)
            {
                code = PlayerSettings.Android.bundleVersionCode;
                return true;
            }

            return int.TryParse(PlayerSettings.iOS.buildNumber, NumberStyles.None, CultureInfo.InvariantCulture, out code);
        }

        /// <summary>The platform's counter, 0 when it cannot be read.</summary>
        public static int ReadCode(BuildPlatform platform) => TryReadCode(platform, out int code) ? code : 0;

        public static void Write(string version, BuildPlatform platform, int code)
        {
            string path = Path.Combine(AutoBuilderPaths.ProjectRoot, FilePath);
            string yaml = Apply(File.ReadAllText(path), version, platform, code);

            PlayerSettings.bundleVersion = version;
            if (platform == BuildPlatform.WebGL)
            {
            }
            else if (platform == BuildPlatform.Android)
                PlayerSettings.Android.bundleVersionCode = code;
            else
                PlayerSettings.iOS.buildNumber = code.ToString(CultureInfo.InvariantCulture);

            File.WriteAllText(path, yaml, new UTF8Encoding(false));
        }

        /// <summary>The settings file's text with both lines replaced; throws if either line is not there exactly once.</summary>
        public static string Apply(string yaml, string version, BuildPlatform platform, int code)
        {
            if (string.IsNullOrWhiteSpace(version) || version.IndexOfAny(new[] { '\r', '\n', ':', '#' }) >= 0)
                throw new ArgumentException($"'{version}' cannot be written as a version.", nameof(version));

            yaml = ReplaceOnce(yaml, VersionLine, version, "bundleVersion");
            if (platform == BuildPlatform.WebGL)
                return yaml;

            string value = code.ToString(CultureInfo.InvariantCulture);
            return platform == BuildPlatform.Android
                ? ReplaceOnce(yaml, CodeLine, value, "AndroidBundleVersionCode")
                : ReplaceOnce(yaml, IosBuildNumberLine, value, "buildNumber: iPhone");
        }

        private static string ReplaceOnce(string yaml, Regex line, string value, string key)
        {
            int count = line.Matches(yaml).Count;
            if (count != 1)
                throw new InvalidOperationException($"{FilePath} has {count} '{key}' lines, expected one.");

            return line.Replace(yaml, match => match.Groups[1].Value + value);
        }
    }
}
