using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Game.Obfuscation
{
    /// <summary>
    /// Finds every method the project's assets make Unity call by name, straight from the text of the assets:
    /// UnityEvent listeners set in the Inspector (buttons, sliders, Timeline signals) in scenes, prefabs and assets, and
    /// animation events in <c>.anim</c> clips and in the clip settings of imported models.
    /// </summary>
    internal static class UnityCallbackScanner
    {
        private const string TargetTypeKey = "m_TargetAssemblyTypeName:";
        private const string MethodNameKey = "m_MethodName:";
        private const string CallStartKey = "- m_Target:";
        private const string FunctionNameKey = "functionName:";
        private const string ScriptKey = "m_Script:";
        private const int MonoBehaviourClassId = 114;

        // "--- !u!114 &123456" starts an object: its Unity class id and its fileID in the file.
        private static readonly Regex ObjectHeader = new Regex(@"^--- !u!(\d+) &(-?\d+)", RegexOptions.Compiled);

        // A reference to an object of the same file has no guid: "{fileID: 123456}".
        private static readonly Regex LocalTarget = new Regex(@"^\{fileID: (-?\d+)\}$", RegexOptions.Compiled);

        private static readonly Regex ScriptGuidPattern = new Regex(@"guid: ([0-9a-fA-F]{32})", RegexOptions.Compiled);

        private static readonly HashSet<string> EventAssetExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".unity", ".prefab", ".asset", ".playable",
        };

        private static readonly HashSet<string> ModelExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".fbx", ".obj", ".blend", ".dae", ".max", ".ma", ".mb", ".3ds", ".dxf", ".c4d", ".lxo",
        };

        /// <summary>Scans every text asset under <paramref name="assetsRoot"/> (the project's <c>Assets</c> by default).</summary>
        public static List<UnityCallbackReference> ScanProject(string assetsRoot = "Assets")
        {
            var references = new List<UnityCallbackReference>();

            foreach (string file in Directory.EnumerateFiles(assetsRoot, "*", SearchOption.AllDirectories))
            {
                string extension = Path.GetExtension(file);
                bool eventAsset = EventAssetExtensions.Contains(extension);
                bool animation = extension.Equals(".anim", StringComparison.OrdinalIgnoreCase) || IsModelMeta(file, extension);

                if (!eventAsset && !animation)
                    continue;

                string text = ReadYaml(file);
                if (text == null)
                    continue;

                string assetPath = file.Replace('\\', '/');
                references.AddRange(eventAsset
                    ? ParsePersistentCalls(text, assetPath)
                    : ParseAnimationEvents(text, assetPath));
            }

            return references;
        }

        /// <summary>
        /// UnityEvent listeners from a serialized scene/prefab/asset. Each listener is saved as
        /// <c>- m_Target</c>, then <c>m_TargetAssemblyTypeName</c>, then <c>m_MethodName</c>; a listener with no
        /// method chosen in the Inspector has an empty name and is skipped.
        /// </summary>
        public static List<UnityCallbackReference> ParsePersistentCalls(string yaml, string assetPath)
        {
            var references = new List<UnityCallbackReference>();
            if (yaml.IndexOf(MethodNameKey, StringComparison.Ordinal) < 0)
                return references;

            Dictionary<long, LocalObject> objects = null;
            string target = null;
            string typeName = null;

            using (var reader = new StringReader(yaml))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string trimmed = line.TrimStart();

                    if (TryReadValue(trimmed, CallStartKey, out string targetValue))
                    {
                        target = targetValue;
                        typeName = null;
                    }
                    else if (TryReadValue(trimmed, TargetTypeKey, out string type))
                    {
                        typeName = type;
                    }
                    else if (TryReadValue(trimmed, MethodNameKey, out string method) && method.Length > 0)
                    {
                        if (!string.IsNullOrEmpty(typeName))
                        {
                            references.Add(new UnityCallbackReference(typeName, method, assetPath));
                            continue;
                        }

                        objects = objects ?? IndexObjects(yaml);
                        AddListenerWithoutClass(references, target, method, assetPath, objects);
                    }
                }
            }

            return references;
        }

        /// <summary>
        /// Unity before 2020 saved a listener with only its target and method. When the target sits in the same file,
        /// the file shows what it is: a GameObject or a built-in component is not our code (most such listeners call
        /// <c>GameObject.SetActive</c>), a MonoBehaviour names its script. Otherwise only the method name is known.
        /// </summary>
        private static void AddListenerWithoutClass(List<UnityCallbackReference> references, string target,
            string method, string assetPath, Dictionary<long, LocalObject> objects)
        {
            Match local = LocalTarget.Match(target ?? string.Empty);
            if (!local.Success)
            {
                references.Add(new UnityCallbackReference(null, method, assetPath));
                return;
            }

            long fileId = long.Parse(local.Groups[1].Value);
            if (fileId == 0)
                return; // No target: Unity calls nothing.

            if (!objects.TryGetValue(fileId, out LocalObject targetObject))
            {
                references.Add(new UnityCallbackReference(null, method, assetPath));
                return;
            }

            if (targetObject.ClassId != MonoBehaviourClassId)
                return;

            // A MonoBehaviour of a nested prefab ("stripped") has no m_Script here: only the name is known then.
            references.Add(new UnityCallbackReference(null, method, assetPath, targetObject.ScriptGuid));
        }

        private struct LocalObject
        {
            public int ClassId;
            public string ScriptGuid;
        }

        /// <summary>Every object of a YAML file by its fileID: its Unity class and, for a MonoBehaviour, its script.</summary>
        private static Dictionary<long, LocalObject> IndexObjects(string yaml)
        {
            var objects = new Dictionary<long, LocalObject>();
            long current = 0;

            using (var reader = new StringReader(yaml))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    Match header = ObjectHeader.Match(line);
                    if (header.Success)
                    {
                        current = long.Parse(header.Groups[2].Value);
                        objects[current] = new LocalObject { ClassId = int.Parse(header.Groups[1].Value) };
                        continue;
                    }

                    if (!line.TrimStart().StartsWith(ScriptKey, StringComparison.Ordinal) ||
                        !objects.TryGetValue(current, out LocalObject owner) ||
                        owner.ClassId != MonoBehaviourClassId || owner.ScriptGuid != null)
                    {
                        continue;
                    }

                    Match guid = ScriptGuidPattern.Match(line);
                    if (guid.Success)
                    {
                        owner.ScriptGuid = guid.Groups[1].Value;
                        objects[current] = owner;
                    }
                }
            }

            return objects;
        }

        /// <summary>Animation events from an <c>.anim</c> clip or a model's import settings: only the method name is known.</summary>
        public static List<UnityCallbackReference> ParseAnimationEvents(string yaml, string assetPath)
        {
            var references = new List<UnityCallbackReference>();
            if (yaml.IndexOf(FunctionNameKey, StringComparison.Ordinal) < 0)
                return references;

            using (var reader = new StringReader(yaml))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (TryReadValue(line.TrimStart(), FunctionNameKey, out string method) && method.Length > 0)
                        references.Add(new UnityCallbackReference(null, method, assetPath));
                }
            }

            return references;
        }

        private static bool TryReadValue(string trimmedLine, string key, out string value)
        {
            if (!trimmedLine.StartsWith(key, StringComparison.Ordinal))
            {
                value = null;
                return false;
            }

            value = trimmedLine.Substring(key.Length).Trim();
            if (value.Length >= 2 && (value[0] == '\'' || value[0] == '"') && value[value.Length - 1] == value[0])
                value = value.Substring(1, value.Length - 2);
            return true;
        }

        private static bool IsModelMeta(string file, string extension)
        {
            return extension.Equals(".meta", StringComparison.OrdinalIgnoreCase) &&
                   ModelExtensions.Contains(Path.GetExtension(file.Substring(0, file.Length - extension.Length)));
        }

        /// <summary>The file's text when Unity saved it as YAML; null for binary-serialized assets.</summary>
        private static string ReadYaml(string file)
        {
            using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                var header = new byte[5];
                int read = stream.Read(header, 0, header.Length);
                bool yaml = read == header.Length && Encoding.ASCII.GetString(header) == "%YAML";
                bool meta = file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase);

                // .meta files are always text but do not start with the YAML header.
                if (!yaml && !meta)
                    return null;

                stream.Position = 0;
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                    return reader.ReadToEnd();
            }
        }
    }
}
