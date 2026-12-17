using Game.Audio;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

/// <summary>
/// Plays a sound whenever the <see cref="Button"/> on this object is clicked. It subscribes to the button's own
/// <c>onClick</c>, so it fires exactly when the button's action does: not for a press dragged off the button, not
/// while the button is non-interactable.
/// </summary>
/// <remarks>
/// The audio service lives in the <c>ProjectContext</c>. Windows and widgets are often spawned with a plain
/// <c>Instantiate</c> that never injects them, so the service is taken from the project container on the first
/// click instead of through <c>[Inject]</c>.
/// </remarks>
[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public class ButtonClickSound : MonoBehaviour
{
    [SerializeField] private SoundId _sound = SoundId.UiButtonClick;

    private Button _button;
    private IAudioService _audio;

    private void Awake()
    {
        _button = GetComponent<Button>();
    }

    private void OnEnable()
    {
        _button.onClick.AddListener(PlaySound);
    }

    private void OnDisable()
    {
        _button.onClick.RemoveListener(PlaySound);
    }

    private void PlaySound()
    {
        if (_sound == SoundId.None)
            return;

        if (_audio == null)
        {
            if (!ProjectContext.HasInstance)
                return;

            _audio = ProjectContext.Instance.Container.TryResolve<IAudioService>();
            if (_audio == null)
                return;
        }

        _audio.Play(_sound);
    }
}
