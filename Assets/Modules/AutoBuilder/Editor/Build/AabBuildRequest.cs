using System;
using UnityEditor.Build.Reporting;

namespace Game.AutoBuilder
{
    /// <remarks>Android stays first: build records and settings saved before iOS existed read as Android.</remarks>
    internal enum BuildPlatform
    {
        Android,
        iOS,

        /// <summary>A web build: one folder per version (index.html, Build/, TemplateData/). No store counter, only the version.</summary>
        WebGL,
    }

    internal enum AabBuildKind
    {
        /// <summary>
        /// No development flags: the build for the store. A release AAB goes to Google Play, so it also needs IL2CPP +
        /// ARM64 and the upload key; a release iOS build goes to App Store Connect.
        /// </summary>
        Release,

        /// <summary>Development Build with script debugging, for testing on our phones. Never upload it.</summary>
        Development,
    }

    /// <remarks>Aab stays first: build records saved before APKs existed read as Aab.</remarks>
    internal enum AndroidPackageFormat
    {
        /// <summary>Android App Bundle, the only format Google Play takes.</summary>
        Aab,

        /// <summary>An APK to install directly on a phone or hand to testers.</summary>
        Apk,
    }

    internal sealed class AabBuildRequest
    {
        public BuildPlatform Platform = BuildPlatform.Android;

        /// <summary>Android only; an iOS build is always an Xcode project (and, with <see cref="ArchiveIpa"/>, an IPA).</summary>
        public AndroidPackageFormat Format = AndroidPackageFormat.Aab;

        public AabBuildKind Kind = AabBuildKind.Release;
        public bool BumpAfterSuccess = true;
        public VersionPart BumpPart = VersionPart.Patch;

        /// <summary>
        /// Install and start the build on the connected phone once it is built. On iOS Unity opens Xcode for that, so
        /// it works on macOS only.
        /// </summary>
        public bool BuildAndRun;

        /// <summary>Native symbols packed into the AAB, so Play Console shows readable native crash stacks. AAB only.</summary>
        public bool IncludeSymbols = true;

        /// <summary>
        /// iOS on macOS: archive the Xcode project and export an IPA with xcodebuild after Unity has written it.
        /// </summary>
        public bool ArchiveIpa;

        /// <summary>Relative to the project root unless absolute; empty means the platform's default folder.</summary>
        public string OutputDirectory = string.Empty;

        public string KeystorePass = string.Empty;
        public string KeyaliasPass = string.Empty;
        public string ReleaseNotes = string.Empty;

        public bool IsIos => Platform == BuildPlatform.iOS;

        /// <summary>The build that goes to a store: a release AAB (Google Play) or a release iOS build (App Store Connect).</summary>
        public bool ForStore => Kind == AabBuildKind.Release && !IsWebGl && (IsIos || Format == AndroidPackageFormat.Aab);

        public bool IsWebGl => Platform == BuildPlatform.WebGL;
    }

    internal sealed class AabBuildResult
    {
        public bool Succeeded;
        public string Error = string.Empty;

        /// <summary>The .aab/.apk, the Xcode project folder, or the exported .ipa.</summary>
        public string OutputPath = string.Empty;

        public string Version = string.Empty;

        /// <summary>The Android version code or the iOS build number.</summary>
        public int VersionCode;

        public long SizeBytes;
        public TimeSpan Duration;

        /// <summary>What the project was raised to after the build; empty when it was not raised.</summary>
        public string NextVersion = string.Empty;
        public int NextVersionCode;

        public BuildReport Report;

        public bool Bumped => !string.IsNullOrEmpty(NextVersion);
    }
}
