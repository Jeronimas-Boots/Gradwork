using UnityEngine;

[CreateAssetMenu(
    fileName = "FluidSimulationConfig",
    menuName = "Fluid/Simulation Config")]
public sealed class FluidSimulationConfig : ScriptableObject
{
    [Header("SPH")]
    [SerializeField, Min(0.0001f)] private float _particleMass = 0.001f;
    [SerializeField, Min(0.0001f)] private float _restDensity = 1000f;
    [SerializeField, Min(0.0001f)] private float _smoothingRadius = 0.02f;
    [SerializeField, Min(0f)] private float _viscosity = 0.1f;

    [Header("Motion")]
    [SerializeField] private Vector3 _gravity = new Vector3(0f, -9.81f, 0f);
    [SerializeField, Min(0.0001f)] private float _fixedTimestep = 1f / 60f;
    [SerializeField, Min(1)] private int _maxSubsteps = 4;

    public float ParticleMass => _particleMass;
    public float RestDensity => _restDensity;
    public float SmoothingRadius => _smoothingRadius;
    public float Viscosity => _viscosity;
    public Vector3 Gravity => _gravity;
    public float FixedTimestep => _fixedTimestep;
    public int MaxSubsteps => _maxSubsteps;
}