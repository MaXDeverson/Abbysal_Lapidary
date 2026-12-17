using Game.MeshGrinding;
using UnityEngine;

/// <summary>
/// Raises dust where the gem is being ground: goes to the cut, spreads the particles around its rim and lets out the more
/// of them, the more of the gem is taken away.
/// </summary>
/// <remarks>
/// The particle systems are children that emit from a cone along their Z axis, away from the tool, and simulate in world
/// space. Their own emission rates are those of a full cut.
/// </remarks>
public sealed class GrindingDust : MonoBehaviour
{
    private const float CubicCentimetre = 1e-6f;

    // Seconds without a cut that do not stop the dust: the tool does not take something away in every frame.
    private const float HoldTime = 0.08f;

    // Per second, for the dust to swell and settle rather than switch.
    private const float IntensityChange = 8f;

    [SerializeField] private GrindableMesh _gem;
    [SerializeField] private ParticleSystem[] _particles;

    [Tooltip("Cubic centimetres (a world unit is a metre) ground away in a second that raise the full amount of dust.")]
    [SerializeField, Min(0.01f)] private float _fullCut = 15f;
    [Tooltip("Part of the dust that even the lightest touch raises.")]
    [SerializeField, Range(0f, 1f)] private float _lightestTouch = 0.35f;
    [Tooltip("The dust never comes from a spot narrower than this, in world units.")]
    [SerializeField, Min(0f)] private float _minRadius = 0.003f;

    private float[] _rates;
    private float _intensity;
    private float _targetIntensity;
    private float _lastCutTime = float.NegativeInfinity;

    private void Awake()
    {
        _rates = new float[_particles.Length];
        for (int i = 0; i < _particles.Length; i++)
            _rates[i] = _particles[i].emission.rateOverTimeMultiplier;

        SetIntensity(0f);
    }

    private void OnEnable()
    {
        _gem.Ground += OnGround;
    }

    private void OnDisable()
    {
        _gem.Ground -= OnGround;
        _lastCutTime = float.NegativeInfinity;
        SetIntensity(0f);
    }

    private void Update()
    {
        float target = Time.time - _lastCutTime <= HoldTime ? _targetIntensity : 0f;
        if (_intensity != target)
            SetIntensity(Mathf.MoveTowards(_intensity, target, IntensityChange * Time.deltaTime));
    }

    private void OnGround()
    {
        GrindingContact contact = _gem.Contact;
        if (contact.Volume <= 0f || Time.deltaTime <= 0f)
            return;

        transform.SetPositionAndRotation(contact.Point, Quaternion.LookRotation(-contact.Normal));
        foreach (ParticleSystem particles in _particles)
        {
            ParticleSystem.ShapeModule shape = particles.shape;
            shape.radius = Mathf.Max(contact.Radius, _minRadius);
        }

        // The root lifts the small cuts: a corner raises less dust than a face, but it can still be seen.
        float cut = contact.Volume / (Time.deltaTime * _fullCut * CubicCentimetre);
        _targetIntensity = Mathf.Lerp(_lightestTouch, 1f, Mathf.Sqrt(Mathf.Clamp01(cut)));
        _lastCutTime = Time.time;
    }

    private void SetIntensity(float intensity)
    {
        _intensity = intensity;
        for (int i = 0; i < _particles.Length; i++)
        {
            ParticleSystem.EmissionModule emission = _particles[i].emission;
            emission.rateOverTimeMultiplier = _rates[i] * intensity;
        }
    }
}
