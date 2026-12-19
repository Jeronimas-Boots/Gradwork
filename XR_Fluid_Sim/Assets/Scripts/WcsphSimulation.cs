using UnityEngine;

[RequireComponent(typeof(ParticleSystemGPU))]
public sealed class WcsphSimulation : SharedFluidSimulation
{
    private const int _groupSize = 64;

    [Header("WCSPH")]
    [SerializeField] private ParticleSystemGPU _particles;
    [SerializeField] private ComputeShader _solverShader;
    [SerializeField] private ComputeShader _gridShader;
    [SerializeField] private ComputeShader _scanShader;
    [SerializeField, Min(0.0001f)] private float _soundSpeed = 10f;
    [SerializeField, Min(1.01f)] private float _taitExponent = 7f;
    [SerializeField, Range(0.01f, 0.5f)] private float _cflSafety = 0.25f;

    [SerializeField] private bool _logDensityPressureOnce = true;

    private bool _hasLoggedDensityPressure;

    private NeighbourGrid _grid;
    private ComputeBuffer _workingParticles;
    private ComputeBuffer _wcsphData;
    private int _allocatedParticleCount;

    private int _densityKernel = -1;
    private int _pressureKernel = -1;
    private int _integrateKernel = -1;
    private ComputeShader _cachedSolverShader;

    private void OnEnable()
    {
        if (_particles == null)
            _particles = GetComponent<ParticleSystemGPU>();
    }

    private void OnDisable()
    {
        ReleaseResources();
    }

    protected override void SimulateSubstep(float timestep)
    {
        if (timestep <= 0f || Config == null)
            return;

        float stableTimestep = GetStableTimestep();
        int substepCount = Mathf.Max(1, Mathf.CeilToInt(timestep / stableTimestep));
        float substepTimestep = timestep / substepCount;

        for (int i = 0; i < substepCount; i++)
            base.SimulateSubstep(substepTimestep);
    }

    protected override void SimulateSolverSubstep(float timestep)
    {
        if (!TryEnsureResources())
            return;

        _grid.Build();

        SetCommonParameters(timestep);

        _grid.Bind(_solverShader, _densityKernel);
        _solverShader.SetBuffer(_densityKernel, "sourceParticles", _particles.Core);
        _solverShader.SetBuffer(_densityKernel, "particles", _workingParticles);
        _solverShader.SetBuffer(_densityKernel, "wcsphData", _wcsphData);
        _solverShader.Dispatch(
            _densityKernel,
            Mathf.CeilToInt(_particles.Count / (float)_groupSize),
            1,
            1);

        if (_logDensityPressureOnce && !_hasLoggedDensityPressure)
        {
            LogDensityPressureOnce();
            _hasLoggedDensityPressure = true;
        }

        _grid.Bind(_solverShader, _pressureKernel);
        _solverShader.SetBuffer(_pressureKernel, "particles", _workingParticles);
        _solverShader.SetBuffer(_pressureKernel, "wcsphData", _wcsphData);
        _solverShader.Dispatch(
            _pressureKernel,
            Mathf.CeilToInt(_particles.Count / (float)_groupSize),
            1,
            1);

        _solverShader.SetBuffer(_integrateKernel, "particles", _workingParticles);
        _solverShader.SetBuffer(_integrateKernel, "wcsphData", _wcsphData);
        _solverShader.SetBuffer(_integrateKernel, "outputParticles", _particles.Core);
        _solverShader.Dispatch(
            _integrateKernel,
            Mathf.CeilToInt(_particles.Count / (float)_groupSize),
            1,
            1);
    }


    private void LogDensityPressureOnce()
    {
        var particles = new ParticleCore[_particles.Count];
        var solverData = new WcsphData[_particles.Count];

        // GetData synchronizes with the GPU, so keep this diagnostic one-shot.
        _workingParticles.GetData(particles);
        _wcsphData.GetData(solverData);

        float minDensity = float.PositiveInfinity;
        float maxDensity = float.NegativeInfinity;
        float minPressure = float.PositiveInfinity;
        float maxPressure = float.NegativeInfinity;
        double densitySum = 0.0;
        int validCount = 0;
        int invalidCount = 0;

        for (int i = 0; i < particles.Length; i++)
        {
            float density = particles[i].density;
            float pressure = solverData[i].Pressure;

            if (float.IsNaN(density) || float.IsInfinity(density) ||
                float.IsNaN(pressure) || float.IsInfinity(pressure))
            {
                invalidCount++;
                continue;
            }

            minDensity = Mathf.Min(minDensity, density);
            maxDensity = Mathf.Max(maxDensity, density);
            minPressure = Mathf.Min(minPressure, pressure);
            maxPressure = Mathf.Max(maxPressure, pressure);
            densitySum += density;
            validCount++;
        }

        if (validCount == 0)
        {
            Debug.LogError($"WCSPH density/pressure readback: no valid values; invalid particles={invalidCount}.", this);
            return;
        }

        Debug.Log(
            $"WCSPH after density pass: density min/avg/max=" +
            $"{minDensity:F3}/{densitySum / validCount:F3}/{maxDensity:F3}; " +
            $"pressure min/max={minPressure:F3}/{maxPressure:F3}; " +
            $"invalid={invalidCount}/{particles.Length}.",
            this);

        int sampleCount = Mathf.Min(8, particles.Length);
        for (int i = 0; i < sampleCount; i++)
        {
            Debug.Log(
                $"WCSPH particle {i}: density={particles[i].density:F3}, " +
                $"pressure={solverData[i].Pressure:F3}.",
                this);
        }
    }



    protected override void ApplyBoundaryConstraints()
    {
        if (_particles != null)
            _particles.ApplyBoundary();
    }

    private bool TryEnsureResources()
    {
        if (_particles == null)
            _particles = GetComponent<ParticleSystemGPU>();

        if (_particles == null || _particles.Core == null)
            return false;

        if (_solverShader == null || _gridShader == null || _scanShader == null)
        {
            Debug.LogError(
                "Assign the WCSPH solver, neighbor-grid, and scan compute shaders.",
                this);
            enabled = false;
            return false;
        }

        if (!SystemInfo.supportsComputeShaders)
        {
            Debug.LogError("WCSPH requires compute shader support on this device.", this);
            enabled = false;
            return false;
        }

        if (_cachedSolverShader != _solverShader)
        {
            _cachedSolverShader = _solverShader;
            _densityKernel = _solverShader.FindKernel("ComputeDensityPressure");
            _pressureKernel = _solverShader.FindKernel("ComputePressureForces");
            _integrateKernel = _solverShader.FindKernel("Integrate");
        }

        if (_grid == null)
        {
            _grid = new NeighbourGrid(
                _particles,
                _gridShader,
                _scanShader,
                Config.SmoothingRadius);
        }

        if (_allocatedParticleCount != _particles.Count ||
            _workingParticles == null ||
            _wcsphData == null)
        {
            ReleaseParticleBuffers();

            _workingParticles = new ComputeBuffer(
                _particles.Count,
                ParticleSystemGPU.CoreStride);
            _wcsphData = new ComputeBuffer(
                _particles.Count,
                WcsphData.Stride);
            _allocatedParticleCount = _particles.Count;
        }

        return true;
    }

    private void SetCommonParameters(float timestep)
    {
        _solverShader.SetInt("particleCount", _particles.Count);
        _solverShader.SetFloat("particleMass", Config.ParticleMass);
        _solverShader.SetFloat("restDensity", Config.RestDensity);
        _solverShader.SetFloat("smoothingRadius", Config.SmoothingRadius);
        _solverShader.SetFloat("soundSpeed", _soundSpeed);
        _solverShader.SetFloat("taitExponent", _taitExponent);
        _solverShader.SetFloat("kinematicViscosity", Config.Viscosity);
        _solverShader.SetFloat("timestep", timestep);
        _solverShader.SetVector("gravity", Config.Gravity);
    }

    private float GetStableTimestep()
    {
        float smoothingRadius = Mathf.Max(Config.SmoothingRadius, 0.0001f);
        float soundSpeed = Mathf.Max(_soundSpeed, 0.0001f);

        float acousticLimit = _cflSafety * smoothingRadius / soundSpeed;
        float stableTimestep = acousticLimit;

        if (Config.Viscosity > 0f)
        {
            float viscousLimit =
                0.125f * smoothingRadius * smoothingRadius / Config.Viscosity;
            stableTimestep = Mathf.Min(stableTimestep, viscousLimit);
        }

        return Mathf.Max(stableTimestep, 0.000001f);
    }

    private void ReleaseParticleBuffers()
    {
        _workingParticles?.Release();
        _workingParticles = null;

        _wcsphData?.Release();
        _wcsphData = null;

        _allocatedParticleCount = 0;
    }

    private void ReleaseResources()
    {
        ReleaseParticleBuffers();

        _grid?.Dispose();
        _grid = null;
    }
}