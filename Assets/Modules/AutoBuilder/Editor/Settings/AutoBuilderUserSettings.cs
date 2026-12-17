using UnityEditor;
using UnityEngine;

namespace Game.AutoBuilder
{
    /// <summary>
    /// This machine's choices in the AutoBuilder window and the keystore passwords, kept in UserSettings/ — the folder
    /// Unity reserves for per-user state, and one this project's .gitignore keeps out of the repository.
    /// </summary>
    /// <remarks>
    /// Unity itself forgets the keystore passwords on every editor restart. They are kept here in plain text, so whoever
    /// can read this file can sign as the game — the same as whoever holds the keystore file and its password.
    /// </remarks>
    [FilePath("UserSettings/AutoBuilderUserSettings.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class AutoBuilderUserSettings : ScriptableSingleton<AutoBuilderUserSettings>
    {
        [SerializeField] private string _keystorePass = string.Empty;
        [SerializeField] private string _keyaliasPass = string.Empty;
        [SerializeField] private BuildPlatform _platform = BuildPlatform.Android;
        [SerializeField] private AndroidPackageFormat _format = AndroidPackageFormat.Aab;
        [SerializeField] private AabBuildKind _kind = AabBuildKind.Release;
        [SerializeField] private VersionPart _bumpPart = VersionPart.Patch;
        [SerializeField] private bool _bumpAfterSuccess = true;
        [SerializeField] private bool _buildAndRun;
        [SerializeField] private bool _includeSymbols = true;
        [SerializeField] private bool _archiveIpa = true;
        [SerializeField] private string _outputDirectory = AutoBuilderPaths.DefaultAabOutputDirectory;
        [SerializeField] private string _apkOutputDirectory = AutoBuilderPaths.DefaultApkOutputDirectory;
        [SerializeField] private string _iosOutputDirectory = AutoBuilderPaths.DefaultIosOutputDirectory;
        [SerializeField] private string _webGlOutputDirectory = AutoBuilderPaths.DefaultWebGlOutputDirectory;
        [SerializeField] private string _releaseNotes = string.Empty;

        public string KeystorePass
        {
            get => _keystorePass;
            set => _keystorePass = value ?? string.Empty;
        }

        public string KeyaliasPass
        {
            get => _keyaliasPass;
            set => _keyaliasPass = value ?? string.Empty;
        }

        public BuildPlatform Platform
        {
            get => _platform;
            set => _platform = value;
        }

        public AndroidPackageFormat Format
        {
            get => _format;
            set => _format = value;
        }

        public AabBuildKind Kind
        {
            get => _kind;
            set => _kind = value;
        }

        public VersionPart BumpPart
        {
            get => _bumpPart;
            set => _bumpPart = value;
        }

        public bool BumpAfterSuccess
        {
            get => _bumpAfterSuccess;
            set => _bumpAfterSuccess = value;
        }

        public bool BuildAndRun
        {
            get => _buildAndRun;
            set => _buildAndRun = value;
        }

        public bool IncludeSymbols
        {
            get => _includeSymbols;
            set => _includeSymbols = value;
        }

        /// <summary>iOS on macOS: archive the Xcode project and export an IPA once Unity has written it.</summary>
        public bool ArchiveIpa
        {
            get => _archiveIpa;
            set => _archiveIpa = value;
        }

        /// <summary>The output folder of the chosen platform and format: AABs, APKs and Xcode projects each keep their own.</summary>
        public string OutputDirectory
        {
            get => OutputDirectoryFor(_platform, _format);
            set
            {
                if (_platform == BuildPlatform.WebGL)
                    _webGlOutputDirectory = value ?? string.Empty;
                else if (_platform == BuildPlatform.iOS)
                    _iosOutputDirectory = value ?? string.Empty;
                else if (_format == AndroidPackageFormat.Apk)
                    _apkOutputDirectory = value ?? string.Empty;
                else
                    _outputDirectory = value ?? string.Empty;
            }
        }

        public string OutputDirectoryFor(BuildPlatform platform, AndroidPackageFormat format)
        {
            string directory = platform == BuildPlatform.WebGL ? _webGlOutputDirectory
                : platform == BuildPlatform.iOS ? _iosOutputDirectory
                : format == AndroidPackageFormat.Apk ? _apkOutputDirectory
                : _outputDirectory;
            return string.IsNullOrWhiteSpace(directory)
                ? AutoBuilderPaths.DefaultOutputDirectory(platform, format)
                : directory;
        }

        public string ReleaseNotes
        {
            get => _releaseNotes;
            set => _releaseNotes = value ?? string.Empty;
        }

        public AabBuildRequest ToRequest() => new AabBuildRequest
        {
            Platform = _platform,
            Format = _format,
            Kind = _kind,
            BumpAfterSuccess = _bumpAfterSuccess,
            BumpPart = _bumpPart,
            BuildAndRun = _buildAndRun,
            IncludeSymbols = _includeSymbols,
            ArchiveIpa = _archiveIpa,
            OutputDirectory = OutputDirectory,
            KeystorePass = _keystorePass,
            KeyaliasPass = _keyaliasPass,
            ReleaseNotes = _releaseNotes,
        };

        public void Save() => Save(true);
    }
}
