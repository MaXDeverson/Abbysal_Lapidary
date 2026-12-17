using Sirenix.OdinInspector;
using UnityEngine;
using Zenject;

namespace Game.Audio.DI
{
    /// <summary>
    /// Wires the audio module into a Zenject context and gives the voice pool somewhere to live.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Put it on a child of the <c>ProjectContext</c> and add it to that context's <b>Mono Installers</b> list.
    /// Project scope is what lets music carry across a level load and keeps one pool for the whole session; on a
    /// <c>SceneContext</c> everything still works, but the pool is rebuilt — and every sound cut — on each load.
    /// </para>
    /// <para>
    /// The pooled sources are parented to this installer's own GameObject, so they inherit its lifetime and are
    /// visible in the hierarchy while the game runs, which makes it obvious at a glance how many voices are busy.
    /// </para>
    /// </remarks>
    public class AudioSystemInstaller : MonoInstaller
    {
        [Required("Without a config the service starts up but cannot play anything.")]
        [Tooltip("The asset holding the mixer routing, the pool sizes and the sound library.")]
        [SerializeField] private AudioSystemConfig _config;

        [Tooltip("Binds a service that plays nothing, for contexts that must stay silent — a benchmark or a " +
                 "test scene. Everything that asks for sound still resolves and runs; no voices are created.")]
        [SerializeField] private bool _silent;

        public override void InstallBindings()
        {
            if (_silent)
            {
                Container.Bind<IAudioService>().To<SilentAudioService>().AsSingle();
                return;
            }

            var voicesRoot = new GameObject("Audio Voices").transform;
            voicesRoot.SetParent(transform, false);

            // Bound as IAudioService for gameplay, and through its remaining interfaces so this context drives
            // Initialize, Tick and Dispose. All four resolve the same instance.
            Container
                .BindInterfacesAndSelfTo<AudioService>()
                .AsSingle()
                .WithArguments(_config, voicesRoot);
        }
    }
}
