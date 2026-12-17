using System.Globalization;
using Game.Cheating;
using Game.GameResources;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One row of <see cref="ResourceCheatsUI"/>: the icon, name and amount of a resource, the field with how much to move
/// and the buttons that take it away and add it. Copied from the template by <see cref="ResourceCheatsUI"/>, one per
/// resource. Taking away never goes below 0, adding never above the resource's max.
/// </summary>
public class ResourceCheatRow : MonoBehaviour
{
    [Tooltip("Optional. Gets the icon of the resource from the config; hidden when the resource has none.")]
    [SerializeField] private Image _icon;

    [SerializeField] private TMP_Text _nameText;
    [SerializeField] private TMP_Text _amountText;

    [Tooltip("How much one click adds or takes away.")]
    [SerializeField] private TMP_InputField _stepInput;

    [SerializeField] private Button _removeButton;
    [SerializeField] private Button _addButton;

    private GameResource _resource;
    private ICheatingService _cheatingService;

    public void Init(GameResource resource, ICheatingService cheatingService, double defaultStep)
    {
        _resource = resource;
        _cheatingService = cheatingService;

        if (_icon != null)
        {
            _icon.sprite = resource.Icon;
            _icon.gameObject.SetActive(resource.Icon != null);
        }

        _nameText.text = resource.Name;

        _stepInput.contentType = resource.IsInteger
            ? TMP_InputField.ContentType.IntegerNumber
            : TMP_InputField.ContentType.DecimalNumber;
        _stepInput.SetTextWithoutNotify(FormatStep(resource.Definition.NormalizeAmount(defaultStep)));

        _removeButton.onClick.AddListener(Remove);
        _addButton.onClick.AddListener(Add);

        // The resource lives in the project context and outlives this scene: OnDestroy lets go of it.
        _resource.Changed += OnChanged;
        ShowAmount();
    }

    // Not called for a row that was never active (the window never opened in the admin mode); OnChanged lets go then.
    private void OnDestroy()
    {
        Unsubscribe();
    }

    private void Add()
    {
        if (CanCheat() && TryGetStep(out double step))
            _resource.Add(step);
    }

    private void Remove()
    {
        // Not TrySpend: taking away more than there is leaves 0 instead of refusing.
        if (CanCheat() && TryGetStep(out double step))
            _resource.Set(_resource.Amount - step);
    }

    private bool CanCheat()
    {
        if (_cheatingService.IsAdminEnabled)
            return true;

        Debug.LogWarning($"[ResourceCheatRow] The admin mode is off, so {_resource.Id} stays as it is.", this);
        return false;
    }

    private bool TryGetStep(out double step)
    {
        // The decimal field lets a comma in: "2,5" means 2.5 on a phone with a European keyboard.
        string text = _stepInput.text.Trim().Replace(',', '.');
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out step)
            && !double.IsInfinity(step))
        {
            step = _resource.Definition.NormalizeAmount(step);
            if (step > 0)
                return true;
        }

        Debug.LogWarning($"[ResourceCheatRow] \"{_stepInput.text}\" is not an amount of {_resource.Id} to move: " +
                         "type a number above 0.", this);
        return false;
    }

    private void OnChanged(GameResourceChange change)
    {
        // Destroyed with its scene while the resource lives on in the project context.
        if (this == null)
        {
            Unsubscribe();
            return;
        }

        ShowAmount();
    }

    private void ShowAmount()
    {
        _amountText.text = _resource.Format();
    }

    private void Unsubscribe()
    {
        if (_resource != null)
            _resource.Changed -= OnChanged;
    }

    private static string FormatStep(double step) => step.ToString("0.##", CultureInfo.InvariantCulture);
}
