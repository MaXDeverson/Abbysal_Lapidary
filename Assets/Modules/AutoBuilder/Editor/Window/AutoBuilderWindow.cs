using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Toolbars;
using UnityEngine;

namespace Game.AutoBuilder
{
    /// <summary>
    /// Tools > AutoBuilder: build the Android App Bundle, an APK or the iOS Xcode project (an IPA on macOS), raise the
    /// version, keep a history of builds.
    /// </summary>
    internal sealed class AutoBuilderWindow : EditorWindow
    {
        private static readonly string[] KindLabels = { "Release", "Development" };

        private static readonly GUIContent[] PlatformLabels =
        {
            new GUIContent(" Android", EditorGUIUtility.IconContent("BuildSettings.Android.Small").image),
            new GUIContent(" iOS", EditorGUIUtility.IconContent("BuildSettings.iPhone.Small").image),
            new GUIContent(" WebGL", EditorGUIUtility.IconContent("BuildSettings.WebGL.Small").image),
        };

        private static readonly GUIContent[] FormatLabels =
        {
            new GUIContent("AAB", "Android App Bundle — the file Google Play takes."),
            new GUIContent("APK", "Installs directly on a phone or goes to testers. Google Play does not take it."),
        };

        [SerializeField] private Vector2 _scroll;
        [SerializeField] private bool _showHistory = true;

        private GitInfo _git = GitInfo.Unavailable;
        private List<PreflightIssue> _issues = new List<PreflightIssue>();

        [MenuItem("Tools/AutoBuilder", priority = 0)]
        public static void Open()
        {
            var window = GetWindow<AutoBuilderWindow>();
            window.titleContent = new GUIContent("AutoBuilder", EditorGUIUtility.IconContent("BuildSettings.Android.Small").image);
            window.minSize = new Vector2(420f, 480f);
            window.Show();
        }

        [MainToolbarElement("Project/AutoBuilder", defaultDockPosition = MainToolbarDockPosition.Left)]
        public static MainToolbarElement ToolbarButton()
        {
            var icon = EditorGUIUtility.IconContent("BuildSettings.Android.Small").image as Texture2D;
            return new MainToolbarButton(new MainToolbarContent(icon, "AutoBuilder"), Open);
        }

        private void OnEnable() => RefreshGit();

        private void OnFocus() => RefreshGit();

        private void RefreshGit() => _git = GitInfo.Read();

        private void OnGUI()
        {
            AutoBuilderUserSettings settings = AutoBuilderUserSettings.instance;
            if (Event.current.type == EventType.Layout)
                _issues = BuildPreflight.Run(settings.ToRequest(), _git, AabBuildHistory.instance, false);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUI.BeginChangeCheck();

            DrawHeader(settings);
            DrawVersion(settings);
            DrawBuildOptions(settings);
            DrawSigning(settings);
            DrawReleaseNotes(settings);

            if (EditorGUI.EndChangeCheck())
                settings.Save();

            DrawChecks(settings);
            DrawBuildButton(settings);
            DrawLastBuild();
            DrawHistory();

            EditorGUILayout.EndScrollView();
        }

        private void DrawHeader(AutoBuilderUserSettings settings)
        {
            EditorGUILayout.Space(4f);
            settings.Platform = (BuildPlatform)GUILayout.Toolbar((int)settings.Platform, PlatformLabels, GUILayout.Height(24f));

            EditorGUILayout.Space(2f);
            EditorGUILayout.LabelField($"{PlayerSettings.productName}  ·  " +
                                       PlayerSettings.GetApplicationIdentifier(BuildPreflight.NamedTarget(settings.Platform)),
                EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                string git = _git.IsAvailable
                    ? $"{_git.Branch} @ {_git.Commit}" + (_git.ChangedFiles > 0 ? $"  ·  {_git.ChangedFiles} uncommitted" : "  ·  clean")
                    : "git is not available";
                EditorGUILayout.LabelField(git, EditorStyles.miniLabel);
                if (GUILayout.Button(EditorGUIUtility.IconContent("Refresh"), EditorStyles.iconButton, GUILayout.Width(20f)))
                    RefreshGit();
            }
        }

        private static void DrawVersion(AutoBuilderUserSettings settings)
        {
            Section("Version");

            BuildPlatform platform = settings.Platform;
            string version = PlayerSettings.bundleVersion;
            bool codeReadable = ProjectSettingsVersionFile.TryReadCode(platform, out int code);
            string codeLabel = AabBuilder.CodeLabel(platform);

            bool web = platform == BuildPlatform.WebGL;
            using (new EditorGUILayout.HorizontalScope())
            {
                string newVersion = EditorGUILayout.DelayedTextField(
                    new GUIContent("Version", "One version for all platforms; each store counts its builds on its own."),
                    version);
                int newCode = code;
                if (!web)
                {
                    newCode = EditorGUILayout.DelayedIntField(code, GUILayout.Width(60f));
                    GUILayout.Label(new GUIContent(codeLabel, platform == BuildPlatform.iOS
                            ? "iOS build number (CFBundleVersion)."
                            : "Android version code."), EditorStyles.miniLabel, GUILayout.Width(30f));
                }

                if (newVersion != version || newCode != code)
                    SetVersion(newVersion.Trim(), platform, web ? 0 : Mathf.Max(1, newCode));
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Raise now");
                bool parsed = AppVersion.TryParse(version, out AppVersion current);
                using (new EditorGUI.DisabledScope(!parsed))
                {
                    if (GUILayout.Button("+ Patch", EditorStyles.miniButtonLeft))
                        SetVersion(current.Bump(VersionPart.Patch).ToString(), platform, web ? 0 : code + 1);
                    if (GUILayout.Button("+ Minor", EditorStyles.miniButtonMid))
                        SetVersion(current.Bump(VersionPart.Minor).ToString(), platform, web ? 0 : code + 1);
                    if (GUILayout.Button("+ Major", EditorStyles.miniButtonMid))
                        SetVersion(current.Bump(VersionPart.Major).ToString(), platform, web ? 0 : code + 1);
                }

                if (!web && GUILayout.Button(platform == BuildPlatform.iOS ? "+ Build" : "+ Code", EditorStyles.miniButtonRight))
                    SetVersion(version, platform, code + 1);
            }

            if (!codeReadable)
            {
                EditorGUILayout.HelpBox($"The iOS build number '{PlayerSettings.iOS.buildNumber}' is not a whole number; " +
                                        "entering one here replaces it.", MessageType.Warning);
            }

            string afterBuild = settings.BumpAfterSuccess && AppVersion.TryParse(version, out AppVersion parsedVersion)
                ? (web ? parsedVersion.Bump(settings.BumpPart).ToString()
                    : $"{parsedVersion.Bump(settings.BumpPart)} ({codeLabel} {code + 1})")
                : (web ? $"stays {version}" : $"stays {version} ({codeLabel} {code})");
            EditorGUILayout.LabelField("After a build", afterBuild, EditorStyles.miniLabel);

            if (web)
                return;

            BuildPlatform other = platform == BuildPlatform.iOS ? BuildPlatform.Android : BuildPlatform.iOS;
            EditorGUILayout.LabelField(other.ToString(),
                $"{AabBuilder.CodeLabel(other)} {ProjectSettingsVersionFile.ReadCode(other)} (raised only by its own builds)",
                EditorStyles.miniLabel);
        }

        private static void SetVersion(string version, BuildPlatform platform, int code)
        {
            if (!AppVersion.TryParse(version, out _))
            {
                EditorUtility.DisplayDialog("AutoBuilder", $"'{version}' is not a version: use major.minor.patch, e.g. 1.2.0.", "OK");
                return;
            }

            try
            {
                ProjectSettingsVersionFile.Write(version, platform, code);
            }
            catch (Exception exception)
            {
                EditorUtility.DisplayDialog("AutoBuilder", exception.Message, "OK");
            }

            GUI.FocusControl(null);
        }

        private static void DrawBuildOptions(AutoBuilderUserSettings settings)
        {
            Section("Build");

            bool web = settings.Platform == BuildPlatform.WebGL;
            bool ios = settings.Platform == BuildPlatform.iOS;
            if (web)
            {
                // A web build has no format, symbols, IPA or device to run on.
            }
            else if (ios)
            {
                using (new EditorGUI.DisabledScope(!BuildPreflight.IsMacEditor))
                {
                    bool archive = EditorGUILayout.ToggleLeft(
                        new GUIContent("Archive and export the IPA (xcodebuild)",
                            BuildPreflight.IsMacEditor
                                ? "After Unity writes the Xcode project: xcodebuild archive + export — for App Store Connect " +
                                  "(Release) or our devices (Development)."
                                : "Needs Xcode, so macOS only. On Windows the build is the Xcode project; archive it on a Mac."),
                        settings.ArchiveIpa && BuildPreflight.IsMacEditor);
                    if (BuildPreflight.IsMacEditor)
                        settings.ArchiveIpa = archive;
                }
            }
            else
            {
                settings.Format = (AndroidPackageFormat)GUILayout.Toolbar((int)settings.Format, FormatLabels);
            }

            settings.Kind = (AabBuildKind)GUILayout.Toolbar((int)settings.Kind, KindLabels);
            EditorGUILayout.Space(2f);

            using (new EditorGUILayout.HorizontalScope())
            {
                settings.BumpAfterSuccess = EditorGUILayout.ToggleLeft("Raise version after a successful build",
                    settings.BumpAfterSuccess);
                using (new EditorGUI.DisabledScope(!settings.BumpAfterSuccess))
                    settings.BumpPart = (VersionPart)EditorGUILayout.EnumPopup(settings.BumpPart, GUILayout.Width(80f));
            }

            if (!web)
            using (new EditorGUI.DisabledScope(ios && !BuildPreflight.IsMacEditor))
            {
                settings.BuildAndRun = EditorGUILayout.ToggleLeft(
                    ios
                        ? new GUIContent("Build & Run — run on the connected iPhone through Xcode",
                            "macOS only. Unity opens the project in Xcode and runs it on the device.")
                        : new GUIContent("Build & Run — install on the connected phone",
                            "Needs a phone with USB debugging. If the install fails, Unity reports the build as failed and the version is not raised."),
                    settings.BuildAndRun);
            }

            if (!ios && !web)
            {
                using (new EditorGUI.DisabledScope(settings.Format == AndroidPackageFormat.Apk))
                {
                    settings.IncludeSymbols = EditorGUILayout.ToggleLeft(
                        new GUIContent("Native symbols in the bundle",
                            "Play Console reads them from the AAB and shows native crash stacks with function names. AAB only."),
                        settings.IncludeSymbols);
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                settings.OutputDirectory = EditorGUILayout.TextField("Output folder", settings.OutputDirectory);
                if (GUILayout.Button("…", EditorStyles.miniButtonLeft, GUILayout.Width(24f)))
                    ChooseOutputDirectory(settings);
                if (GUILayout.Button("Open", EditorStyles.miniButtonRight, GUILayout.Width(44f)))
                    OpenFolder(AutoBuilderPaths.ResolveDirectory(settings.OutputDirectory, settings.Platform, settings.Format));
            }

            EditorGUILayout.LabelField(web ? "Version folder" : ios ? "Xcode project" : "File", AutoBuilderPaths.BuildFileName(PlayerSettings.productName,
                PlayerSettings.bundleVersion, ProjectSettingsVersionFile.ReadCode(settings.Platform), settings.Kind,
                settings.Platform, settings.Format, DateTime.Now), EditorStyles.miniLabel);
        }

        private static void ChooseOutputDirectory(AutoBuilderUserSettings settings)
        {
            string chosen = EditorUtility.OpenFolderPanel($"{OutputLabel(settings)} output folder",
                AutoBuilderPaths.ResolveDirectory(settings.OutputDirectory, settings.Platform, settings.Format), string.Empty);
            if (string.IsNullOrEmpty(chosen))
                return;

            string root = AutoBuilderPaths.ProjectRoot.Replace('\\', '/').TrimEnd('/') + "/";
            chosen = chosen.Replace('\\', '/');
            settings.OutputDirectory = chosen.StartsWith(root, StringComparison.OrdinalIgnoreCase)
                ? chosen.Substring(root.Length)
                : chosen;
            settings.Save();
            GUI.FocusControl(null);
        }

        private static void DrawSigning(AutoBuilderUserSettings settings)
        {
            if (settings.Platform == BuildPlatform.WebGL)
                return;

            Section("Signing");

            if (settings.Platform == BuildPlatform.iOS)
            {
                string team = PlayerSettings.iOS.appleDeveloperTeamID;
                if (PlayerSettings.iOS.appleEnableAutomaticSigning)
                    EditorGUILayout.LabelField("Automatic", string.IsNullOrWhiteSpace(team) ? "no team ID" : $"team {team}",
                        EditorStyles.miniLabel);
                else
                    EditorGUILayout.LabelField("Manual", $"profile {PlayerSettings.iOS.iOSManualProvisioningProfileID}",
                        EditorStyles.miniLabel);
                EditorGUILayout.LabelField("From Player Settings > iOS > Other Settings.", EditorStyles.centeredGreyMiniLabel);
                return;
            }

            if (!PlayerSettings.Android.useCustomKeystore)
            {
                EditorGUILayout.LabelField("Keystore", "Unity debug key", EditorStyles.miniLabel);
                return;
            }

            EditorGUILayout.LabelField("Keystore", $"{PlayerSettings.Android.keystoreName}  ·  alias {PlayerSettings.Android.keyaliasName}",
                EditorStyles.miniLabel);
            settings.KeystorePass = EditorGUILayout.PasswordField("Keystore password", settings.KeystorePass);
            settings.KeyaliasPass = EditorGUILayout.PasswordField("Alias password", settings.KeyaliasPass);
            EditorGUILayout.LabelField("Kept on this machine only, in UserSettings/ (not in git).", EditorStyles.centeredGreyMiniLabel);
        }

        private static void DrawReleaseNotes(AutoBuilderUserSettings settings)
        {
            EditorGUILayout.Space(6f);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Release notes", EditorStyles.boldLabel);
                if (GUILayout.Button("Copy", EditorStyles.miniButton, GUILayout.Width(50f)))
                    EditorGUIUtility.systemCopyBuffer = settings.ReleaseNotes;
            }

            settings.ReleaseNotes = EditorGUILayout.TextArea(settings.ReleaseNotes, GUILayout.MinHeight(48f));
            EditorGUILayout.LabelField("\"What's new\" for Play Console / App Store Connect; saved with the build in the history.",
                EditorStyles.centeredGreyMiniLabel);
        }

        private void DrawChecks(AutoBuilderUserSettings settings)
        {
            Section("Checks");

            if (_issues.Count == 0)
            {
                EditorGUILayout.HelpBox("Ready to build.", MessageType.Info);
                return;
            }

            foreach (PreflightIssue issue in _issues)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.HelpBox(issue.Message,
                        issue.Severity == PreflightSeverity.Error ? MessageType.Error : MessageType.Warning);
                    DrawFixButton(issue.Fix, settings.Platform);
                }
            }
        }

        private static void DrawFixButton(PreflightFix fix, BuildPlatform platform)
        {
            string label;
            switch (fix)
            {
                case PreflightFix.SwitchPlatform: label = "Switch"; break;
                case PreflightFix.OpenPlayerSettings: label = "Player"; break;
                case PreflightFix.OpenBuildSettings: label = "Scenes"; break;
                default: return;
            }

            if (!GUILayout.Button(label, GUILayout.Width(56f), GUILayout.Height(38f)))
                return;

            switch (fix)
            {
                case PreflightFix.SwitchPlatform:
                    EditorUserBuildSettings.SwitchActiveBuildTargetAsync(BuildPreflight.TargetGroup(platform),
                        BuildPreflight.Target(platform));
                    break;
                case PreflightFix.OpenPlayerSettings:
                    SettingsService.OpenProjectSettings("Project/Player");
                    break;
                case PreflightFix.OpenBuildSettings:
                    BuildPlayerWindow.ShowBuildPlayerWindow();
                    break;
            }

            GUIUtility.ExitGUI();
        }

        private void DrawBuildButton(AutoBuilderUserSettings settings)
        {
            EditorGUILayout.Space(6f);
            bool blocked = BuildPreflight.HasErrors(_issues);
            bool web = settings.Platform == BuildPlatform.WebGL;
            bool run = !web && settings.BuildAndRun && (settings.Platform == BuildPlatform.Android || BuildPreflight.IsMacEditor);
            string label = (run ? "Build & Run " : "Build ") + OutputLabel(settings);
            string kind = settings.Kind == AabBuildKind.Development ? "  ·  development" : string.Empty;

            using (new EditorGUI.DisabledScope(blocked))
            {
                Color background = GUI.backgroundColor;
                GUI.backgroundColor = blocked ? background : new Color(0.55f, 0.9f, 0.55f);
                bool pressed = GUILayout.Button(
                    web
                        ? $"{label}   v{PlayerSettings.bundleVersion}{kind}"
                        : $"{label}   v{PlayerSettings.bundleVersion} ({AabBuilder.CodeLabel(settings.Platform)} " +
                          $"{ProjectSettingsVersionFile.ReadCode(settings.Platform)}){kind}",
                    GUILayout.Height(34f));
                GUI.backgroundColor = background;

                if (pressed)
                {
                    // BuildPlayer must not run inside OnGUI: it would break the window's layout mid-frame.
                    EditorApplication.delayCall += RunBuild;
                    GUIUtility.ExitGUI();
                }
            }
        }

        private void RunBuild()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            AutoBuilderUserSettings settings = AutoBuilderUserSettings.instance;
            settings.Save();
            AabBuildRequest request = settings.ToRequest();
            request.ArchiveIpa &= BuildPreflight.IsMacEditor;
            AabBuildResult result = AabBuilder.Build(request);

            RefreshGit();
            EditorApplication.Beep();
            if (!result.Succeeded && (result.Report == null || result.Report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded))
                EditorUtility.DisplayDialog("AutoBuilder", result.Error, "OK");
            Repaint();
        }

        private static string OutputLabel(AutoBuilderUserSettings settings) =>
            AabBuilder.OutputLabel(settings.Platform, settings.Format, settings.ArchiveIpa && BuildPreflight.IsMacEditor);

        private static void DrawLastBuild()
        {
            IReadOnlyList<AabBuildRecord> records = AabBuildHistory.instance.Records;
            if (records.Count == 0)
                return;

            AabBuildRecord last = records[0];
            string format = $"{last.Platform} {AabBuilder.OutputLabel(last)}";
            string code = AabBuilder.CodeLabel(last.Platform);
            Section("Last build");

            if (last.Succeeded)
            {
                string message = $"v{last.Version}{(last.Platform == BuildPlatform.WebGL ? string.Empty : $" ({code} {last.VersionCode})")} {format} {last.Kind}, " +
                                 $"{AabBuilder.FormatSize(last.SizeBytes)}, {FormatSeconds(last.DurationSeconds)}  ·  " +
                                 $"{last.StartedAt}\n{last.OutputPath}";
                if (!string.IsNullOrEmpty(last.Error))
                    message += "\n" + last.Error;
                EditorGUILayout.HelpBox(message, string.IsNullOrEmpty(last.Error) ? MessageType.Info : MessageType.Warning);

                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(!AutoBuilderPaths.Exists(last.OutputPath)))
                    {
                        if (GUILayout.Button(Application.platform == RuntimePlatform.OSXEditor ? "Show in Finder" : "Show in Explorer"))
                            EditorUtility.RevealInFinder(last.OutputPath);
                    }

                    if (GUILayout.Button("Copy path"))
                        EditorGUIUtility.systemCopyBuffer = last.OutputPath;
                }
            }
            else
            {
                EditorGUILayout.HelpBox($"v{last.Version}{(last.Platform == BuildPlatform.WebGL ? string.Empty : $" ({code} {last.VersionCode})")} {format} {last.Kind} failed  ·  " +
                                        $"{last.StartedAt}\n{last.Error}", MessageType.Error);
            }
        }

        private void DrawHistory()
        {
            IReadOnlyList<AabBuildRecord> records = AabBuildHistory.instance.Records;
            if (records.Count == 0)
                return;

            EditorGUILayout.Space(6f);
            _showHistory = EditorGUILayout.Foldout(_showHistory, $"History ({records.Count})", true);
            if (!_showHistory)
                return;

            foreach (AabBuildRecord record in records)
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    GUIContent icon = EditorGUIUtility.IconContent(record.Succeeded ? "TestPassed" : "TestFailed");
                    GUILayout.Label(icon, GUILayout.Width(18f), GUILayout.Height(18f));

                    string format = AabBuilder.OutputLabel(record);
                    string code = record.Platform == BuildPlatform.iOS ? "b" : string.Empty;
                    string kind = record.Kind == AabBuildKind.Development ? " dev" : string.Empty;
                    string size = record.Succeeded ? $"  {AabBuilder.FormatSize(record.SizeBytes)}" : string.Empty;
                    string dirty = record.UncommittedFiles > 0 ? "*" : string.Empty;
                    GUILayout.Label(new GUIContent(
                            $"v{record.Version}{(record.Platform == BuildPlatform.WebGL ? string.Empty : $" ({code}{record.VersionCode})")} {format}{kind}   {record.StartedAt}{size}   {FormatSeconds(record.DurationSeconds)}   {record.Branch}@{record.Commit}{dirty}",
                            record.Succeeded ? record.OutputPath : record.Error),
                        EditorStyles.miniLabel);
                    GUILayout.FlexibleSpace();

                    using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(record.ReleaseNotes)))
                    {
                        if (GUILayout.Button(new GUIContent("Notes", record.ReleaseNotes), EditorStyles.miniButtonLeft, GUILayout.Width(44f)))
                            EditorGUIUtility.systemCopyBuffer = record.ReleaseNotes;
                    }

                    using (new EditorGUI.DisabledScope(!AutoBuilderPaths.Exists(record.OutputPath)))
                    {
                        if (GUILayout.Button(EditorGUIUtility.IconContent("FolderOpened Icon"), EditorStyles.miniButtonRight,
                                GUILayout.Width(28f), GUILayout.Height(18f)))
                            EditorUtility.RevealInFinder(record.OutputPath);
                    }
                }
            }

            if (GUILayout.Button("Clear history", EditorStyles.miniButton, GUILayout.Width(100f)) &&
                EditorUtility.DisplayDialog("AutoBuilder", "Clear the build history? The built files stay on disk.", "Clear", "Cancel"))
                AabBuildHistory.instance.Clear();
        }

        private static void Section(string title)
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        }

        private static void OpenFolder(string directory)
        {
            Directory.CreateDirectory(directory);
            Application.OpenURL("file:///" + directory.Replace('\\', '/'));
        }

        private static string FormatSeconds(float seconds) => AabBuilder.FormatDuration(TimeSpan.FromSeconds(seconds));
    }
}
