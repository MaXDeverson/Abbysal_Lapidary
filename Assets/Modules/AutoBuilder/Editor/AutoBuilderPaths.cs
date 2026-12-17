using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Game.AutoBuilder
{
    internal static class AutoBuilderPaths
    {
        public const string DefaultAabOutputDirectory = "build/aab";
        public const string DefaultApkOutputDirectory = "build/apk";
        public const string DefaultIosOutputDirectory = "build/ios";

        public const string DefaultWebGlOutputDirectory = "build/webgl";

        public static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        public static string DefaultOutputDirectory(BuildPlatform platform, AndroidPackageFormat format)
        {
            if (platform == BuildPlatform.WebGL)
                return DefaultWebGlOutputDirectory;
            if (platform == BuildPlatform.iOS)
                return DefaultIosOutputDirectory;
            return format == AndroidPackageFormat.Apk ? DefaultApkOutputDirectory : DefaultAabOutputDirectory;
        }

        /// <summary>A folder from the settings, relative to the project root unless it is absolute.</summary>
        public static string ResolveDirectory(string directory, BuildPlatform platform, AndroidPackageFormat format) =>
            Path.GetFullPath(Path.Combine(ProjectRoot,
                string.IsNullOrWhiteSpace(directory) ? DefaultOutputDirectory(platform, format) : directory.Trim()));

        /// <summary>
        /// <c>MyGame_v0.0.2_c3_2026-10-03_1530.aab</c> (or <c>.apk</c>), with <c>_dev</c> after the code for
        /// development builds — every build gets its own file, and the name alone says which upload it is. An iOS build
        /// is a folder, the Xcode project: <c>MyGame_v0.0.2_b3_2026-10-03_1530</c> (<c>b</c> for the build number).
        /// </summary>
        public static string BuildFileName(string productName, string version, int versionCode, AabBuildKind kind,
            BuildPlatform platform, AndroidPackageFormat format, DateTime time)
        {
            // A WebGL build is a folder of its own per version: MyGame_v0.0.2_2026-10-03_1530 (no store counter).
            if (platform == BuildPlatform.WebGL)
                return string.Format(CultureInfo.InvariantCulture, "{0}_v{1}{2}_{3:yyyy-MM-dd_HHmm}",
                    FileSafe(productName), FileSafe(version), kind == AabBuildKind.Development ? "_dev" : string.Empty, time);

            string name = string.Format(CultureInfo.InvariantCulture, "{0}_v{1}_{2}{3}{4}_{5:yyyy-MM-dd_HHmm}",
                FileSafe(productName), FileSafe(version), platform == BuildPlatform.iOS ? "b" : "c", versionCode,
                kind == AabBuildKind.Development ? "_dev" : string.Empty, time);

            if (platform == BuildPlatform.iOS)
                return name;
            return name + (format == AndroidPackageFormat.Apk ? ".apk" : ".aab");
        }

        /// <summary>A build's file or folder is still on disk.</summary>
        public static bool Exists(string path) =>
            !string.IsNullOrEmpty(path) && (File.Exists(path) || Directory.Exists(path));

        /// <summary>A file's size, or the size of everything in a folder.</summary>
        public static long Size(string path)
        {
            if (File.Exists(path))
                return new FileInfo(path).Length;
            if (!Directory.Exists(path))
                return 0;

            long size = 0;
            foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                size += new FileInfo(file).Length;
            return size;
        }

        private static string FileSafe(string text)
        {
            var safe = new StringBuilder();
            foreach (char c in text ?? string.Empty)
            {
                if (char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_')
                    safe.Append(c);
            }

            return safe.Length > 0 ? safe.ToString() : "Game";
        }
    }
}
