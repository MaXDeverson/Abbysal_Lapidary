using System;
using System.Collections.Generic;
using DG.Tweening;
using Game.GameResources;

using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

/// <summary>
/// Shows the player's resources (the icon and the amount of each) and follows <see cref="IGameResources.Changed"/>: the
/// number counts up or down to the new amount and the row pulses. The icon comes from the resource's definition.
/// </summary>
public class ResourcesUI : MonoBehaviour
{
    [Serializable]
    private class Slot
    {
        [Tooltip("The resource this row shows.")]
        public GameResourceId Id;

        [Tooltip("Optional. Gets the icon of the resource from the config.")]
        public Image Icon;

        public TMP_Text Label;

        [Tooltip("Scaled on every change. Empty: the icon, else the label.")]
        public RectTransform Pulse;

        [NonSerialized] public GameResource Resource;
        [NonSerialized] public double Shown;
        [NonSerialized] public Tween Count;
        [NonSerialized] public Tween Punch;
    }

    [Inject] private IGameResources _resources;

    [SerializeField] private List<Slot> _slots = new List<Slot>();

    [Header("Animation")]
    [Tooltip("How long the number takes to reach the new amount.")]
    [SerializeField, Min(0f)] private float _countDuration = 0.5f;

    [SerializeField] private Ease _countEase = Ease.OutCubic;

    [Tooltip("How much bigger the row gets on a change. 0: no pulse.")]
    [SerializeField, Min(0f)] private float _punchScale = 0.25f;

    [SerializeField, Min(0f)] private float _punchDuration = 0.3f;

    private bool _isInited;

    private void Start()
    {
        if (_resources == null)
        {
            Debug.LogError($"[ResourcesUI] {name} was not injected, so it shows nothing. " +
                           "Put it in a scene with a SceneContext.", this);
            return;
        }

        _isInited = true;

        foreach (Slot slot in _slots)
        {
            if (!_resources.TryGet(slot.Id, out slot.Resource))
            {
                Debug.LogError($"[ResourcesUI] There is no resource \"{slot.Id}\" in the config.", this);
                continue;
            }

            if (slot.Icon != null)
                slot.Icon.sprite = slot.Resource.Icon;

            slot.Shown = slot.Resource.Amount;
            Show(slot);
        }

        // The service lives in the project context and outlives this scene: OnDestroy lets go of it.
        _resources.Changed += OnChanged;
    }

    private void OnDestroy()
    {
        if (!_isInited)
            return;

        _resources.Changed -= OnChanged;
        foreach (Slot slot in _slots)
        {
            slot.Count?.Kill();
            slot.Punch?.Kill();
        }
    }

    private void OnChanged(GameResourceChange change)
    {
        foreach (Slot slot in _slots)
        {
            if (slot.Resource == change.Resource)
                Animate(slot, change);
        }
    }

    private void Animate(Slot slot, GameResourceChange change)
    {
        slot.Count?.Kill();
        if (_countDuration > 0f && isActiveAndEnabled)
        {
            // Starts from what is on screen, not from the old amount: a change in the middle of a count carries on smoothly.
            slot.Count = DOTween.To(() => slot.Shown, value =>
                {
                    slot.Shown = value;
                    Show(slot);
                }, change.NewAmount, _countDuration)
                .SetEase(_countEase)
                .SetUpdate(true)
                .SetLink(gameObject);
        }
        else
        {
            slot.Shown = change.NewAmount;
            Show(slot);
        }

        PunchRow(slot);
    }

    private void PunchRow(Slot slot)
    {
        RectTransform target = slot.Pulse != null ? slot.Pulse
            : slot.Icon != null ? slot.Icon.rectTransform
            : slot.Label != null ? slot.Label.rectTransform
            : null;
        if (target == null || _punchScale <= 0f || !isActiveAndEnabled)
            return;

        slot.Punch?.Complete();
        slot.Punch = target.DOPunchScale(Vector3.one * _punchScale, _punchDuration, 1, 0f)
            .SetUpdate(true)
            .SetLink(gameObject);
    }

    private void Show(Slot slot)
    {
        if (slot.Label == null)
            return;

        slot.Label.text = slot.Resource.IsInteger
            ? ((long)Math.Round(slot.Shown, MidpointRounding.AwayFromZero)).ToString()
            : slot.Shown.ToString("0.##");
    }
}
