using UnityEngine;

/// <summary>
/// Spins the faceting wheel around one of its own axes at a steady speed.
/// </summary>
/// <remarks>
/// Changes of the speed, and turning the spin on and off, are eased in over <see cref="_spinUpTime"/>,
/// so the wheel speeds up and runs down like a real one.
/// </remarks>
public sealed class WheelSpin : MonoBehaviour
{
    [Tooltip("Axis in the local space of this object the wheel turns around.")]
    [SerializeField] private Vector3 _localAxis = Vector3.forward;
    [Tooltip("Turns per minute. A negative value spins the other way.")]
    [SerializeField] private float _rpm = 120f;
    [Tooltip("Whether the wheel is driven. When off it runs down to a stop.")]
    [SerializeField] private bool _spinning = true;
    [Tooltip("Roughly how long, in seconds, the wheel takes to reach a new speed: less is faster. 0 changes it at once.")]
    [SerializeField, Min(0f)] private float _spinUpTime = 0.5f;

    private float _currentDegreesPerSecond;
    private float _acceleration;

    /// <summary>Whether the wheel is driven. When off it runs down to a stop.</summary>
    public bool Spinning
    {
        get => _spinning;
        set => _spinning = value;
    }

    /// <summary>Turns per minute the wheel goes towards while it is driven.</summary>
    public float Rpm
    {
        get => _rpm;
        set => _rpm = value;
    }

    private void OnEnable()
    {
        _currentDegreesPerSecond = _spinning ? TargetDegreesPerSecond() : 0f;
        _acceleration = 0f;
    }

    private void Update()
    {
        float target = _spinning ? TargetDegreesPerSecond() : 0f;
        _currentDegreesPerSecond = _spinUpTime > 0f
            ? Mathf.SmoothDamp(_currentDegreesPerSecond, target, ref _acceleration, _spinUpTime)
            : target;

        if (_currentDegreesPerSecond == 0f || _localAxis == Vector3.zero)
            return;

        transform.localRotation *= Quaternion.AngleAxis(_currentDegreesPerSecond * Time.deltaTime, _localAxis.normalized);
    }

    private float TargetDegreesPerSecond() => _rpm * 6f; // 360 degrees / 60 seconds
}
