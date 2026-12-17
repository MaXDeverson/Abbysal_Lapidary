using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>
/// Moves the gem with swipes: one that starts on the right half of the screen raises and lowers it along the world Y axis,
/// one that starts on the left half turns it around the world X (vertical swipe) and Y (horizontal swipe) axes. Both
/// halves work at the same time, a finger each; in the editor the mouse does one at a time.
/// </summary>
/// <remarks>
/// The half is decided where the swipe begins, so a finger that crosses the middle keeps doing what it started.
/// A swipe that begins over the UI is left to the UI.
/// Whatever moves the gem back after Update (the resistance of the tool) leaves it behind the finger; it keeps pressing
/// towards where the finger wants it until the finger is lifted.
/// </remarks>
public sealed class GemSwipeController : MonoBehaviour
{
    private const int MousePointerId = -1;

    [Header("Right half: height")]
    [Tooltip("How far the gem moves, in world units, for a swipe as long as the screen is high.")]
    [SerializeField, Min(0f)] private float _heightPerScreen = 0.35f;
    [Tooltip("World Y the gem cannot go below.")]
    [SerializeField] private float _minHeight = 0.15f;
    [Tooltip("World Y the gem cannot go above.")]
    [SerializeField] private float _maxHeight = 0.45f;

    [Header("Left half: rotation")]
    [Tooltip("How far the gem turns, in degrees, for a swipe as long as the screen is high.")]
    [SerializeField, Min(0f)] private float _degreesPerScreen = 360f;

    [Header("Pressing on the tool")]
    [Tooltip("How far, in world units, the finger may get ahead of a gem that is held back: it is the way the finger has to " +
             "go back before the gem comes off the tool.")]
    [SerializeField, Min(0f)] private float _maxHeightLead = 0.01f;
    [Tooltip("The same for turning, in degrees.")]
    [SerializeField, Min(0f)] private float _maxTurnLead = 12f;

    private readonly HashSet<int> _pointersOnUI = new HashSet<int>();
    private readonly List<RaycastResult> _uiHits = new List<RaycastResult>();

    private Vector2 _mouseStart;

    private float _targetHeight;
    private Quaternion _targetRotation;

    // What the fingers did in this frame, in screen heights; null for a half without a finger.
    private float? _lift;
    private Vector2? _turn;

    private void OnEnable()
    {
        _targetHeight = transform.position.y;
        _targetRotation = transform.rotation;
    }

    private void OnDisable()
    {
        _pointersOnUI.Clear();
    }

    private void OnValidate()
    {
        _maxHeight = Mathf.Max(_minHeight, _maxHeight);
    }

    private void Update()
    {
        _lift = null;
        _turn = null;
        if (!ReadTouches())
            ReadMouse();

        Move(_lift);
        Rotate(_turn);
    }

    private bool ReadTouches()
    {
        Touchscreen touchscreen = Touchscreen.current;
        if (touchscreen == null)
            return false;

        bool anyTouch = false;
        foreach (TouchControl touch in touchscreen.touches)
        {
            if (!touch.press.isPressed)
                continue;

            anyTouch = true;
            Vector2 start = touch.startPosition.ReadValue();
            Drag(touch.touchId.ReadValue(), touch.press.wasPressedThisFrame, start, touch.delta.ReadValue());
        }

        return anyTouch;
    }

    private void ReadMouse()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.isPressed)
            return;

        bool began = mouse.leftButton.wasPressedThisFrame;
        if (began)
            _mouseStart = mouse.position.ReadValue();

        Drag(MousePointerId, began, _mouseStart, mouse.delta.ReadValue());
    }

    private void Drag(int pointerId, bool began, Vector2 start, Vector2 delta)
    {
        if (began)
        {
            if (IsOverUI(start))
                _pointersOnUI.Add(pointerId);
            else
                _pointersOnUI.Remove(pointerId);

            // The delta of the first frame is how far the pointer came before it was pressed.
            return;
        }

        if (_pointersOnUI.Contains(pointerId))
            return;

        // In screen heights, so that a swipe does the same on every resolution.
        Vector2 swipe = delta / Screen.height;

        if (start.x >= Screen.width * 0.5f)
            _lift = _lift.GetValueOrDefault() + swipe.y;
        else
            _turn = _turn.GetValueOrDefault() + swipe;
    }

    private void Move(float? swipe)
    {
        Vector3 position = transform.position;
        if (swipe == null)
        {
            _targetHeight = position.y;
            return;
        }

        float lead = Mathf.Clamp(_targetHeight - position.y, -_maxHeightLead, _maxHeightLead);
        _targetHeight = Mathf.Clamp(position.y + lead + swipe.Value * _heightPerScreen, _minHeight, _maxHeight);
        position.y = _targetHeight;
        transform.position = position;
    }

    private void Rotate(Vector2? swipe)
    {
        Quaternion rotation = transform.rotation;
        if (swipe == null)
        {
            _targetRotation = rotation;
            return;
        }

        // The side of the gem that faces the camera follows the finger.
        Quaternion turn = Quaternion.AngleAxis(swipe.Value.y * _degreesPerScreen, Vector3.right)
                          * Quaternion.AngleAxis(-swipe.Value.x * _degreesPerScreen, Vector3.up);
        _targetRotation = turn * Quaternion.RotateTowards(rotation, _targetRotation, _maxTurnLead);
        transform.rotation = _targetRotation;
    }

    private bool IsOverUI(Vector2 screenPosition)
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
            return false;

        var eventData = new PointerEventData(eventSystem) { position = screenPosition };
        eventSystem.RaycastAll(eventData, _uiHits);
        return _uiHits.Count > 0;
    }
}
