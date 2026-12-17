using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Compilation;
using UnityEditor.UnityLinker;
using UnityEngine;

namespace Game.AutoBuilder
{
    /// <summary>
    /// Keeps every game assembly whole through managed code stripping, on every player build: the AutoBuilder window,
    /// the command line and Unity's own Build / Build And Run alike. Zenject constructs the bound classes through
    /// reflection, so the linker sees no use of their constructors and strips them — the build succeeds and the game
    /// fails on the device with <c>MissingMethodException: Constructor on type '...' not found</c>. A hand-kept list in
    /// <c>Assets/link.xml</c> went stale with every new module, so the list is made here, at build time, from the
    /// assembly definitions in the game's own folders.
    /// </summary>
    internal sealed class GameAssembliesLinkXml : IUnityLinkerProcessor
    {
        /// <summary>
        /// Our code. An assembly whose .asmdef lies under one of these is kept whole; third-party code elsewhere in
        /// Assets (Plugins, the art packs) is stripped as usual.
        /// </summary>
        private static readonly string[] GameFolders = { "Assets/Modules/", "Assets/Gameplay/Scripts/" };

        /// <summary>The scripts that are in no assembly definition.</summary>
        private const string DefaultAssemblyName = "Assembly-CSharp";

        private const string OutputPath = "Library/AutoBuilder/GameAssemblies.link.xml";

        public int callbackOrder => 0;

        public string GenerateAdditionalLinkXmlFile(BuildReport report, UnityLinkerBuildPipelineData data)
        {
            List<string> names = GameAssemblyNames();
            string path = Path.GetFullPath(Path.Combine(AutoBuilderPaths.ProjectRoot, OutputPath));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, LinkXml(names));

            Debug.Log($"AutoBuilder: managed code stripping keeps {names.Count} game assemblies whole ({OutputPath}):\n" +
                      string.Join("\n", names));
            return path;
        }

        public static List<string> GameAssemblyNames()
        {
            var names = new List<string>();
            foreach (Assembly assembly in CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies))
            {
                if (assembly.name == DefaultAssemblyName ||
                    IsInGameFolder(CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(assembly.name)))
                    names.Add(assembly.name);
            }

            names.Sort(StringComparer.Ordinal);
            return names;
        }

        private static bool IsInGameFolder(string asmdefPath)
        {
            if (string.IsNullOrEmpty(asmdefPath))
                return false;

            string path = asmdefPath.Replace('\\', '/');
            foreach (string folder in GameFolders)
            {
                if (path.StartsWith(folder, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// <c>ignoreIfMissing</c>: an assembly can be left out of a build (its platforms, define constraints), and the
        /// linker fails on a link.xml entry it cannot find.
        /// </summary>
        private static string LinkXml(IEnumerable<string> names)
        {
            var xml = new StringBuilder();
            xml.AppendLine("<!-- Written on every player build by Game.AutoBuilder.GameAssembliesLinkXml; edits are lost. -->");
            xml.AppendLine("<linker>");
            foreach (string name in names)
                xml.AppendLine($"    <assembly fullname=\"{name}\" preserve=\"all\" ignoreIfMissing=\"1\"/>");
            xml.AppendLine("</linker>");
            return xml.ToString();
        }
    }
}
