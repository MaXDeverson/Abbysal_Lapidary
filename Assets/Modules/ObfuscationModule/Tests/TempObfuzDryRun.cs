using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using dnlib.DotNet;
using Obfuz;
using Obfuz.Settings;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEditor.Compilation;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace Game.Obfuscation.Tests
{
    internal static class TempObfuzDryRun
    {
        private const string Out = "Temp/ObfuzDryRun";

        private sealed class Callbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor t) { }
            public void TestStarted(ITestAdaptor t) { }
            public void TestFinished(ITestResultAdaptor r)
            {
                if (!r.HasChildren && r.TestStatus != TestStatus.Passed)
                    File.AppendAllText(Out + "/tests.txt", $"{r.TestStatus} {r.FullName}: {r.Message}\n");
            }
            public void RunFinished(ITestResultAdaptor r) =>
                File.AppendAllText(Out + "/tests.txt", $"DONE passed={r.PassCount} failed={r.FailCount} skipped={r.SkipCount}\n");
        }

        [MenuItem("Tools/TempObfuz/Tests")]
        private static void Tests()
        {
            Directory.CreateDirectory(Out);
            File.WriteAllText(Out + "/tests.txt", "");
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.RegisterCallbacks(new Callbacks());
            api.Execute(new ExecutionSettings(new Filter
            {
                testMode = TestMode.EditMode,
                assemblyNames = new[] { "Game.Obfuscation.Editor.Tests", "Game.MeshGrinding.Tests" },
            }));
        }

        [MenuItem("Tools/TempObfuz/DryRun")]
        private static void DryRun() => EditorApplication.delayCall += () =>
        {
            var log = new StringBuilder();
            ObfuzSettings s = ObfuzSettings.Instance;
            bool debug = s.symbolObfusSettings.debug;
            string[] rules = s.obfuscationPassSettings.ruleFiles;
            try
            {
                Directory.CreateDirectory(Out);
                string dlls = Out + "/Player";
                PlayerBuildInterface.CompilePlayerScripts(new ScriptCompilationSettings
                {
                    target = BuildTarget.Android, group = BuildTargetGroup.Android,
                }, dlls);
                s.symbolObfusSettings.debug = true;

                Run(s, dlls, "with rule", log);

                string text = File.ReadAllText(rules[0]);
                string[] kept = text.Split('\n').Where(l => !l.Contains("CentreComparer")).ToArray();
                File.WriteAllText(Out + "/norule.xml", string.Join("\n", kept));
                s.obfuscationPassSettings.ruleFiles = new[] { Out + "/norule.xml" };
                Run(s, dlls, "without rule", log);
            }
            catch (Exception e) { log.AppendLine("EXCEPTION " + e); }
            finally
            {
                s.symbolObfusSettings.debug = debug;
                s.obfuscationPassSettings.ruleFiles = rules;
                File.WriteAllText(Out + "/result.txt", log + "DONE\n");
            }
        };

        [MenuItem("Tools/TempObfuz/Build")]
        private static void Build() => EditorApplication.delayCall += () =>
        {
            Directory.CreateDirectory(Out);
            File.Delete(Out + "/build.txt");
            var log = new StringBuilder();
            void OnLog(string m, string st, LogType t)
            {
                if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert || m.StartsWith("[Obfuscation]") || m.StartsWith("Obfuscation"))
                    log.AppendLine(t + ": " + m + (t == LogType.Exception ? "\n" + st : ""));
            }
            Application.logMessageReceivedThreaded += OnLog;
            try
            {
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(x => x.enabled).Select(x => x.path).ToArray(),
                    locationPathName = Out + "/check.apk", target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.Development,
                });
                log.AppendLine("RESULT " + report.summary.result + " errors=" + report.summary.totalErrors + " time=" + report.summary.totalTime);
            }
            catch (Exception e) { log.AppendLine("EXCEPTION " + e); }
            finally
            {
                Application.logMessageReceivedThreaded -= OnLog;
                Directory.CreateDirectory(Out);
                File.WriteAllText(Out + "/build.txt", log + "DONE\n");
            }
        };

        private static void Run(ObfuzSettings s, string dlls, string label, StringBuilder log)
        {
            ObfuscatorBuilder b = ObfuscatorBuilder.FromObfuzSettings(s, BuildTarget.Android, true);
            var dirs = new List<string> { dlls };
            dirs.AddRange(CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies)
                .SelectMany(a => a.compiledAssemblyReferences).Select(Path.GetDirectoryName).Distinct());
            b.CoreSettingsFacade.assemblySearchPaths.Add(EditorApplication.applicationContentsPath + "/NetStandard/EditorExtensions");
            b.InsertTopPriorityAssemblySearchPaths(dirs);
            b.Build().Run();
            string output = b.CoreSettingsFacade.obfuscatedAssemblyOutputPath;
            log.AppendLine($"== {label}: {Directory.GetFiles(output, "*.dll").Length} assemblies in {output}");

            foreach (string name in new[] { "Game.MeshGrinding", "Game.GemRendering" })
            {
                using ModuleDefMD m = ModuleDefMD.Load(File.ReadAllBytes($"{output}/{name}.dll"));
                foreach (TypeDef t in m.GetTypes())
                {
                    bool burst = false;
                    for (TypeDef d = t; d != null; d = d.DeclaringType)
                        burst |= d.CustomAttributes.Any(a => a.TypeFullName == "Unity.Burst.BurstCompileAttribute");
                    int hits = t.Methods.Where(x => x.HasBody).SelectMany(x => x.Body.Instructions)
                        .Count(i => i.Operand is IMemberRef r && (r.DeclaringType?.FullName.Contains("Obfuz") ?? false));
                    if (burst || t.BaseType?.FullName == "UnityEngine.MonoBehaviour" || hits > 0)
                        log.AppendLine($"{name} | {t.FullName} | burst={burst} | encrypted refs={hits}" +
                                       (t.BaseType?.FullName == "UnityEngine.MonoBehaviour" ? " | fields: " + string.Join(",", t.Fields.Where(f => !f.IsStatic).Select(f => f.Name.ToString())) : ""));
                }
            }
        }
    }
}
