using Game.AutoBuilder;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// <summary>
/// What a game made from the template must set up as its own before it goes to a store. Shown in the AutoBuilder window
/// with its other checks. What must never ship (the template's package name, Google's sample AdMob app, saves in plain
/// text) stops a store build; what only switches a service off is a warning.
/// </summary>
internal sealed class TemplateSetupCheck : IAutoBuilderCheck
{
    private const string TemplatePackage = "com.neonwhitepink.maintemplate";

    // The publisher of every sample and test ID Google gives out.
    private const string SampleAdMobPublisher = "ca-app-pub-3940256099942544";

    private const string AdMobSettingsPath = "Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset";
    private const string AdMobProviderPath = "Assets/Modules/AdsManagerModule/Prefabs/AdmobAdsProvider.prefab";
    private const string AnalyticsSettingsPath = "Assets/Resources/GameAnalytics/Settings.asset";
    private const string PrivacyConfigPath = "Assets/Modules/PrivacyModule/Configs/PrivacyConfig.asset";

    private static readonly string[] AndroidAdUnits =
    {
        "_androidBannerUnitId", "_androidInterstitialUnitId", "_androidRewardedUnitId", "_androidLoadingAdUnitId"
    };

    private static readonly string[] IosAdUnits =
    {
        "_iosBannerUnitId", "_iosInterstitialUnitId", "_iosRewardedUnitId", "_iosLoadingAdUnitId"
    };

    public void Run(bool development, bool forStore, AutoBuilderCheckReport report)
    {
        bool isIos = EditorUserBuildSettings.activeBuildTarget == BuildTarget.iOS;
        NamedBuildTarget target = isIos ? NamedBuildTarget.iOS : NamedBuildTarget.Android;

        if (PlayerSettings.GetApplicationIdentifier(target) == TemplatePackage)
            Report(forStore, report, "The package name is still the template's: set the game's own in Player Settings.");

        if (!SaveEncryptionSecret.IsSet)
            Report(forStore, report, "The saves are not encrypted: Tools → Saves → Create Encryption Secret. " +
                                     "Do it once, before the first release.");

        CheckAds(isIos, forStore, report);
        CheckAnalytics(isIos, report);

        if (string.IsNullOrWhiteSpace(Read(PrivacyConfigPath, "_privacyPolicyUrl")))
            report.Warning("PrivacyConfig has no privacy policy address: Google Play asks for one inside the game.");
    }

    private static void CheckAds(bool isIos, bool forStore, AutoBuilderCheckReport report)
    {
        string appId = Read(AdMobSettingsPath, isIos ? "adMobIOSAppId" : "adMobAndroidAppId");
        if (string.IsNullOrWhiteSpace(appId))
            Report(forStore, report, "There is no AdMob app ID (Assets → Google Mobile Ads → Settings): the game crashes on start.");
        else if (appId.StartsWith(SampleAdMobPublisher))
            Report(forStore, report, "The AdMob app ID is Google's sample: set the game's own in Assets → Google Mobile Ads → Settings.");

        foreach (string field in isIos ? IosAdUnits : AndroidAdUnits)
        {
            if (string.IsNullOrWhiteSpace(Read(AdMobProviderPath, field)))
            {
                report.Warning("AdmobAdsProvider.prefab has no ID for some of its ad units: a release build never shows those ads.");
                return;
            }
        }
    }

    private static void CheckAnalytics(bool isIos, AutoBuilderCheckReport report)
    {
        // One key for each platform of the list, the platforms as RuntimePlatform.
        Object settings = AssetDatabase.LoadMainAssetAtPath(AnalyticsSettingsPath);
        if (settings == null)
            return;

        var serialized = new SerializedObject(settings);
        SerializedProperty platforms = serialized.FindProperty("Platforms");
        SerializedProperty keys = serialized.FindProperty("gameKey");
        int platform = (int)(isIos ? RuntimePlatform.IPhonePlayer : RuntimePlatform.Android);

        for (int i = 0; platforms != null && keys != null && i < platforms.arraySize && i < keys.arraySize; i++)
        {
            if (platforms.GetArrayElementAtIndex(i).intValue == platform &&
                !string.IsNullOrWhiteSpace(keys.GetArrayElementAtIndex(i).stringValue))
                return;
        }

        report.Warning("GameAnalytics has no keys for this platform (Window → GameAnalytics → Select Settings): nothing is sent.");
    }

    /// <summary>The text of a serialized field; empty when the asset, or the field, is not there.</summary>
    private static string Read(string path, string field)
    {
        var asset = AssetDatabase.LoadMainAssetAtPath(path);
        if (asset is GameObject prefab)
        {
            foreach (MonoBehaviour component in prefab.GetComponentsInChildren<MonoBehaviour>(true))
            {
                SerializedProperty property = component != null
                    ? new SerializedObject(component).FindProperty(field)
                    : null;
                if (property != null)
                    return property.stringValue;
            }

            return string.Empty;
        }

        return asset != null ? new SerializedObject(asset).FindProperty(field)?.stringValue ?? string.Empty : string.Empty;
    }

    private static void Report(bool forStore, AutoBuilderCheckReport report, string message)
    {
        if (forStore)
            report.Error(message);
        else
            report.Warning(message);
    }
}
