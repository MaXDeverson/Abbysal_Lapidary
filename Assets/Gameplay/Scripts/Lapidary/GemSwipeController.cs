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

    private readonly HashSet<int> _pointersOnUI = new HashSet<int>();
    private readonly List<RaycastResult> _uiHits = new List<RaycastResult>();

    private Vector2 _mouseStart;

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
        if (!ReadTouches())
            ReadMouse();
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

        if (_pointersOnUI.Contains(pointerId) || delta == Vector2.zero)
            return;

        // In screen heights, so that a swipe does the same on every resolution.
        Vector2 swipe = delta / Screen.height;

        if (start.x >= Screen.width * 0.5f)
            Move(swipe.y);
        else
            Rotate(swipe);
    }

    private void Move(float swipe)
    {
        Vector3 position = transform.position;
        position.y = Mathf.Clamp(position.y + swipe * _heightPerScreen, _minHeight, _maxHeight);
        transform.position = position;
    }

    private void Rotate(Vector2 swipe)
    {
        // The side of the gem that faces the camera follows the finger.
        Quaternion turn = Quaternion.AngleAxis(swipe.y * _degreesPerScreen, Vector3.right)
                          * Quaternion.AngleAxis(-swipe.x * _degreesPerScreen, Vector3.up);
        transform.rotation = turn * transform.rotation;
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
