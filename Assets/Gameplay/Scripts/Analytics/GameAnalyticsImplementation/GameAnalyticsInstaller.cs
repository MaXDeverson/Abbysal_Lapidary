using UnityEngine;
using Zenject;

namespace Game.Analytics.GameAnalyticsImplementation
{
    /// <summary>
    /// Adds GameAnalytics to the analytics service: binds the <see cref="GameAnalyticsSink"/>, which the analytics
    /// integration attaches next to the other sinks.
    /// </summary>
    /// <remarks>
    /// Goes in the <c>ProjectContext</c>, on the <c>Analytics</c> object next to the <c>AnalyticsInstaller</c>, and in the
    /// context's <b>Mono Installers</b> list. Removing it stops everything going to GameAnalytics; nothing else in the
    /// game refers to the SDK.
    /// </remarks>
    public sealed class GameAnalyticsInstaller : MonoInstaller
    {
        /// <inheritdoc />
        public override void InstallBindings()
        {
            if (Container.HasBindingId(typeof(GameAnalyticsSink), null, InjectSources.Any))
            {
                Debug.LogWarning(
                    "[Analytics] GameAnalytics is already installed in this context or a parent, so the installer on '" +
                    name + "' was skipped. A second copy would send every event to GameAnalytics twice.", this);
                return;
            }

            DetachSdkObject();

            // As IAnalyticsSink for the service, and as itself for the check above.
            Container.BindInterfacesAndSelfTo<GameAnalyticsSink>().AsSingle();
        }

        /// <summary>
        /// Moves the SDK's <c>GameAnalytics</c> object (a child of this one in the prefab) to the scene root before it
        /// wakes up: its <c>Awake</c> calls <c>DontDestroyOnLoad</c> on itself, which Unity only accepts for root objects
        /// and otherwise answers with a warning.
        /// </summary>
        /// <remarks>
        /// Zenject instantiates the project context disabled and installs it before activating it, so the SDK object
        /// has not run <c>Awake</c> yet here. Once at the root it is activated on its own and keeps itself alive across
        /// scene loads, like the project context does.
        /// </remarks>
        private void DetachSdkObject()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            GameAnalyticsSDK.GameAnalytics sdkObject =
                GetComponentInChildren<GameAnalyticsSDK.GameAnalytics>(true);
            if (sdkObject == null || sdkObject.transform.parent == null)
            {
                return;
            }

            GameObject sdkGameObject = sdkObject.gameObject;
            bool wasActive = sdkGameObject.activeSelf;
            sdkGameObject.SetActive(false);
            sdkGameObject.transform.SetParent(null, false);
            sdkGameObject.SetActive(wasActive);
        }
    }
}
