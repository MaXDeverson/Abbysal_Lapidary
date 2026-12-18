using System.Collections.Generic;
using Game.MeshGrinding;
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
/// The gem turns around the centre of mass of its shape. It is found anew when a swipe starts to turn the gem, as grinding
/// moves it, and stays the same until the end of that swipe. The height of the gem is the height of this point.
/// The half is decided where the swipe begins, so a finger that crosses the middle keeps doing what it started.
/// A swipe that begins over the UI is left to the UI.
/// When the finger on the right half is lifted, the gem flies back to the height it had at the start; a new swipe there
/// catches it on the way.
/// Whatever moves the gem back after Update (the resistance of the tool) leaves it behind the finger; it keeps pressing
/// towards where the finger wants it until the finger is lifted.
/// </remarks>
[RequireComponent(typeof(GrindableMesh))]
public sealed class GemSwipeController : MonoBehaviour
{
    private const int MousePointerId = -1;

    // World units: how close to its initial height the gem is put right there.
    private const float ReturnPrecision = 0.0001f;

    [Header("Right half: height")]
    [Tooltip("How far the gem moves, in world units, for a swipe as long as the screen is high.")]
    [SerializeField, Min(0f)] private float _heightPerScreen = 0.35f;
    [Tooltip("World Y the centre of the gem cannot go below.")]
    [SerializeField] private float _minHeight = 0.15f;
    [Tooltip("World Y the centre of the gem cannot go above.")]
    [SerializeField] private float _maxHeight = 0.45f;
    [Tooltip("How smoothly, in seconds, the gem flies back to its initial height once the finger is lifted: less is faster. " +
             "The whole flight takes a few times as long.")]
    [SerializeField, Min(0f)] private float _returnSmoothTime = 0.1f;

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

    private GrindableMesh _gem;
    private Vector2 _mouseStart;

    private float _targetHeight;
    private Quaternion _targetRotation;
    private bool _isTurning;

    private float _initialHeight;
    private float _returnVelocity;
    private bool _isReturning;

    // What the fingers did in this frame, in screen heights; null for a half without a finger.
    private float? _lift;
    private Vector2? _turn;

    // The point the gem turns around, in the world.
    private Vector3 Centre => transform.TransformPoint(_gem.Pivot);

    private void Awake()
    {
        _gem = GetComponent<GrindableMesh>();
    }

    private void Start()
    {
        FindCentre();
        _initialHeight = Centre.y;
        _targetHeight = _initialHeight;
        _targetRotation = transform.rotation;
    }

    private void OnDisable()
    {
        _pointersOnUI.Clear();
        _isTurning = false;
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

        // Before the gem is moved: its height is that of the centre.
        bool isTurning = _turn != null;
        if (isTurning && !_isTurning)
            FindCentre();
        _isTurning = isTurning;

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

    /// <summary>Makes the centre of the shape the gem has now the point it turns around. Does not move the gem.</summary>
    private void FindCentre()
    {
        if (!_gem.TryFindCentre(out Vector3 centre))
            return;

        // How far the finger is ahead stays the same.
        float height = Centre.y;
        _gem.Pivot = centre;
        _targetHeight += Centre.y - height;
    }

    private void Move(float? swipe)
    {
        float height = Centre.y;
        if (swipe == null)
        {
            _targetHeight = height;
            if (_isReturning)
                Return(height);
            return;
        }

        // From a standstill, as soon as the finger is lifted.
        _isReturning = true;
        _returnVelocity = 0f;

        // A centre that was found beyond a limit does not make the gem jump, it just cannot go any further.
        float min = Mathf.Min(_minHeight, height);
        float max = Mathf.Max(_maxHeight, height);
        float lead = Mathf.Clamp(_targetHeight - height, -_maxHeightLead, _maxHeightLead);
        _targetHeight = Mathf.Clamp(height + lead + swipe.Value * _heightPerScreen, min, max);

        // A finger that rests leaves nothing but rounding, which must not count as a move.
        if (!Mathf.Approximately(_targetHeight, height))
            transform.position += Vector3.up * (_targetHeight - height);
    }

    /// <summary>Takes the gem closer to its initial height for this frame, until it is there.</summary>
    private void Return(float height)
    {
        _targetHeight = Mathf.SmoothDamp(height, _initialHeight, ref _returnVelocity, _returnSmoothTime);
        if (Mathf.Abs(_targetHeight - _initialHeight) <= ReturnPrecision)
        {
            _targetHeight = _initialHeight;
            _isReturning = false;
        }

        transform.position += Vector3.up * (_targetHeight - height);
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
        if (_targetRotation.Equals(rotation))
            return;

        Vector3 centre = Centre;
        transform.rotation = _targetRotation;
        transform.position += centre - Centre;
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
