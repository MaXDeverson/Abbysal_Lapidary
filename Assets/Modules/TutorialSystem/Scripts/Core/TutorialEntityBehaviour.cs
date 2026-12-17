using Sirenix.OdinInspector;
using UnityEngine;
using Zenject;

namespace Game.TutorialSystem
{
    /// <summary>
    /// Base class for a scene component the tutorial can reach by id. Carries the
    /// designer-typed id and registers/unregisters itself in <see cref="ITutorialEntityRegistry"/>, so a subclass only
    /// has to implement the capability interface its actions/tasks need.
    /// <para>
    /// The registry is injected optionally: a level with no <see cref="TutorialInstaller"/> simply leaves it null and
    /// the entity behaves like an ordinary component. Note that Zenject only injects scene objects and objects created
    /// through the container — an entity spawned with a plain <c>Instantiate</c> will not register itself.
    /// </para>
    /// </summary>
    public abstract class TutorialEntityBehaviour : MonoBehaviour, ITutorialEntity
    {
        [Title("Tutorial")]
        [LabelText("Tutorial Id")]
        [Tooltip("Id this object is addressed by from tutorial configs. Leave empty if no tutorial needs it.")]
        [SerializeField]
        private string _tutorialId;

        [InjectOptional] private ITutorialEntityRegistry _entityRegistry;

        /// <inheritdoc />
        public string TutorialId => _tutorialId;

        /// <summary>Registers into the tutorial registry. Override to add behaviour, but call the base implementation first.</summary>
        protected virtual void Awake() => _entityRegistry?.Register(this);

        /// <summary>Removes itself from the tutorial registry. Override to add cleanup, calling the base implementation.</summary>
        protected virtual void OnDestroy() => _entityRegistry?.Unregister(this);
    }
}
