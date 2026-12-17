using System;
using System.Collections.Generic;
using GameAnalyticsSDK;
using UnityEngine;

namespace Game.Analytics.GameAnalyticsImplementation
{
    /// <summary>
    /// Delivers analytics events to GameAnalytics: brings the SDK up and turns every event into the GameAnalytics call
    /// of its kind. The only code in the game that talks to the SDK.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A progression becomes a progression event on its one to three hierarchy segments, scored with
    /// <see cref="AnalyticsEvent.Value"/>; a design event becomes a design event on
    /// <see cref="AnalyticsEvent.HierarchyPath"/> with the value; an ad event becomes an ad event from its
    /// <see cref="AnalyticsEvent.AdDetails"/> — action, type, network as the ad SDK name, placement and, for a failed
    /// show, the reason. The parameters, global ones included, travel as custom fields. GameAnalytics reports on the
    /// hierarchy and the value only — custom fields reach the raw export alone — which is why the trackers put the level
    /// and the cause of a death in the hierarchy.
    /// </para>
    /// <para>
    /// The SDK is initialized the first time the service says collection is allowed — at the start of the project
    /// context when the player's answer is already saved, or when they answer the consent form — and never before:
    /// <c>GameAnalytics.Initialize()</c> reads the advertising ID and talks to the GameAnalytics servers even with event
    /// submission off. The service holds the events back until then, so <c>game_launch</c> still reaches an SDK that is
    /// up. A player who refuses has nothing sent, not even the session start; one who withdraws later has event
    /// submission switched off (the SDK itself cannot be stopped before the game restarts).
    /// </para>
    /// <para>
    /// The <c>GameAnalytics</c> object the SDK needs for error reporting and native callbacks lives in the project
    /// context, in the <c>Analytics</c> prefab (the installer moves it to the scene root at startup); the sink only uses
    /// the static API.
    /// </para>
    /// </remarks>
    public sealed class GameAnalyticsSink : IAnalyticsSink
    {
        private bool _sdkInitialized;

        /// <inheritdoc />
        public string Name
        {
            get { return "GameAnalytics"; }
        }

        /// <inheritdoc />
        public void Initialize()
        {
            // Nothing yet: the SDK comes up on the first SetCollectionEnabled(true), which the service sends right after
            // this call when collection is already allowed.
        }

        /// <inheritdoc />
        public void Send(AnalyticsEvent analyticsEvent)
        {
            Dictionary<string, object> fields = ToCustomFields(analyticsEvent.Parameters);
            switch (analyticsEvent.Category)
            {
                case AnalyticsCategory.Progression:
                    SendProgression(analyticsEvent, fields);
                    break;
                case AnalyticsCategory.Design:
                    SendDesign(analyticsEvent, fields);
                    break;
                case AnalyticsCategory.Ad:
                    SendAd(analyticsEvent.AdDetails, fields);
                    break;
                default:
                    // Thrown rather than skipped: the service logs it and the debugger shows this sink failing on the event.
                    throw new NotSupportedException(
                        "Analytics event '" + analyticsEvent.Name + "' is of kind " + analyticsEvent.Category +
                        ", which has no GameAnalytics mapping yet.");
            }
        }

        /// <inheritdoc />
        public void SetCollectionEnabled(bool enabled)
        {
            if (_sdkInitialized)
            {
                GameAnalytics.SetEnabledEventSubmission(enabled);
                return;
            }

            if (!enabled)
            {
                // Not started, and it stays that way.
                return;
            }

            GameAnalytics.SetEnabledEventSubmission(true);
            GameAnalytics.Initialize();
            _sdkInitialized = true;
            Debug.Log("[Analytics] GameAnalytics initialized: the player's consent allows collection.");
        }

        /// <inheritdoc />
        public void Flush()
        {
            // Nothing is buffered here: the SDK stores its events on the device and ends the session on pause by itself.
        }

        /// <inheritdoc />
        public void Shutdown()
        {
            // The SDK has no shutdown; it lives as long as the process.
        }

        private static void SendProgression(AnalyticsEvent analyticsEvent, Dictionary<string, object> fields)
        {
            GAProgressionStatus status = ToProgressionStatus(analyticsEvent.ProgressionStatus);
            IReadOnlyList<string> hierarchy = analyticsEvent.Hierarchy;

            // A missing level goes as null, exactly what the SDK's shorter overloads pass on.
            string progression01 = hierarchy[0];
            string progression02 = hierarchy.Count > 1 ? hierarchy[1] : null;
            string progression03 = hierarchy.Count > 2 ? hierarchy[2] : null;

            if (analyticsEvent.Value.HasValue)
            {
                // The validator only lets whole numbers through as a progression score.
                int score = Convert.ToInt32(analyticsEvent.Value.Value);
                GameAnalytics.NewProgressionEvent(status, progression01, progression02, progression03, score, fields);
            }
            else
            {
                GameAnalytics.NewProgressionEvent(status, progression01, progression02, progression03, fields);
            }
        }

        private static void SendDesign(AnalyticsEvent analyticsEvent, Dictionary<string, object> fields)
        {
            if (analyticsEvent.Value.HasValue)
            {
                GameAnalytics.NewDesignEvent(analyticsEvent.HierarchyPath, (float)analyticsEvent.Value.Value, fields);
            }
            else
            {
                GameAnalytics.NewDesignEvent(analyticsEvent.HierarchyPath, fields);
            }
        }

        private static void SendAd(AdDetails ad, Dictionary<string, object> fields)
        {
            GAAdAction action = ToAdAction(ad.Action);
            GAAdType type = ToAdType(ad.Type);

            if (ad.FailureReason != AdFailureReason.None)
            {
                GameAnalytics.NewAdEvent(action, type, ad.Network, ad.Placement, ToAdError(ad.FailureReason), fields);
            }
            else
            {
                GameAnalytics.NewAdEvent(action, type, ad.Network, ad.Placement, fields);
            }
        }

        private static GAAdAction ToAdAction(AdAction action)
        {
            switch (action)
            {
                case AdAction.Show:
                    return GAAdAction.Show;
                case AdAction.RewardReceived:
                    return GAAdAction.RewardReceived;
                case AdAction.FailedShow:
                    return GAAdAction.FailedShow;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(action), action, "An ad event needs a show, reward received or failed show action.");
            }
        }

        private static GAAdType ToAdType(AdType type)
        {
            switch (type)
            {
                case AdType.Interstitial:
                    return GAAdType.Interstitial;
                case AdType.Rewarded:
                    return GAAdType.RewardedVideo;
                case AdType.AppOpen:
                    return GAAdType.AppOpen;
                case AdType.Banner:
                    return GAAdType.Banner;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(type), type, "An ad event needs an interstitial, rewarded, app open or banner type.");
            }
        }

        private static GAAdError ToAdError(AdFailureReason reason)
        {
            // Only the reasons the ads module can tell apart: no ad to show, or a failure the network did not explain.
            return reason == AdFailureReason.NoFill ? GAAdError.NoFill : GAAdError.Unknown;
        }

        private static GAProgressionStatus ToProgressionStatus(ProgressionStatus status)
        {
            switch (status)
            {
                case ProgressionStatus.Start:
                    return GAProgressionStatus.Start;
                case ProgressionStatus.Complete:
                    return GAProgressionStatus.Complete;
                case ProgressionStatus.Fail:
                    return GAProgressionStatus.Fail;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(status), status, "A progression event needs a start, complete or fail status.");
            }
        }

        private static Dictionary<string, object> ToCustomFields(IReadOnlyList<AnalyticsParameter> parameters)
        {
            Dictionary<string, object> fields = new Dictionary<string, object>(parameters.Count);
            for (int i = 0; i < parameters.Count; i++)
            {
                AnalyticsValue value = parameters[i].Value;

                // GameAnalytics takes text and numbers only, so a flag travels as 1 or 0.
                fields[parameters[i].Key] = value.Type == AnalyticsValueType.Boolean
                    ? (object)value.AsInteger
                    : value.ToObject();
            }

            return fields;
        }
    }
}
