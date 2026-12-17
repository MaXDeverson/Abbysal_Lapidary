using System;

namespace Game.Ads
{
    /// <summary>
    /// Whether every ad is switched off right now — in this game, the adblock of the admin panel.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Implemented outside the module and bound in the <c>ProjectContext</c>. Without a binding ads are never switched
    /// off.
    /// </para>
    /// <para>
    /// Not the same as the manager's ad block, which is the player's purchase and stops banners and interstitials only.
    /// While this is on, nothing is shown and the network is asked for nothing: no banner, no interstitial, no rewarded
    /// ad. A rewarded ad is not refused, so what hangs on its reward keeps working: it is answered at once as watched
    /// (<see cref="AdStatus.Completed"/>, network <see cref="AdResult.DisabledNetwork"/>).
    /// </para>
    /// <para>
    /// That makes it a way to earn rewards for free, so bind it to something a player cannot reach, such as the admin
    /// mode.
    /// </para>
    /// </remarks>
    public interface IAdsDisableSource
    {
        /// <summary>Whether every ad is switched off now.</summary>
        bool AdsDisabled { get; }

        /// <summary>Raised on the main thread whenever <see cref="AdsDisabled"/> may have changed.</summary>
        event Action Changed;
    }
}
