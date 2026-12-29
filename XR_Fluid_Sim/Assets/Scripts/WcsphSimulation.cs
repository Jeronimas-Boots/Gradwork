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

    [SerializeField, Range(0f, 1f)]
    private float _sdfCollisionVelocityScale = 0.25f;

    [SerializeField] private FluidBox _fluidBox;
    [SerializeField] private SpatulaSdfBinding[] _collisonSdf;

    [Header("Solver Diagnostics")]
    [SerializeField] private bool _warnOnHighDensity = true;
    [SerializeField, Min(1f)] private float _highDensityRatio = 1.1f;
    [SerializeField, Min(0.1f)] private float _densityWarningInterval = 0.1f;
    [SerializeField, Min(0f)] private float _wallAccelerationWarningThreshold = 25f;
    [SerializeField, Min(0f)] private float _wallCheckDistanceInSmoothingRadii = 1f;

    private float _densityWarningElapsed;
    private bool _densityWarningActive;
    private int _wallAccelerationHighSampleCount;
    private bool _wallAccelerationWarningActive;
    private ParticleCore[] _densityReadback;
    private WcsphData[] _solverDataReadback;


    [SerializeField] private bool _logDensityPressureOnce = true;

    private bool _hasLoggedDensityPressure;

    [SerializeField, Min(0f)] private float _densityPressureLogAfterSeconds = 0.5f;

    private float _diagnosticElapsed;


    private NeighbourGrid _grid;
    private ComputeBuffer _workingParticles;
    private ComputeBuffer _wcsphData;
    private int _allocatedParticleCount;

    private int _densityKernel = -1;
    private int _pressureKernel = -1;
    private int _integrateKernel = -1;

    private int _resolveSdfCollisionKernel = -1;
    private ComputeShader _cachedSolverShader;

    private void OnEnable()
    {
        if (_particles == null)
            _particles = GetComponent<ParticleSystemGPU>();

        if (_fluidBox == null)
            _fluidBox = GetComponent<FluidBox>();

        _diagnosticElapsed = 0f;
        _hasLoggedDensityPressure = false;

        _densityWarningElapsed = 0f;
        _densityWarningActive = false;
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

        bool runSolverDiagnostics = false;

        if (!_warnOnHighDensity)
        {
            _densityWarningElapsed = 0f;
            _densityWarningActive = false;
            _wallAccelerationHighSampleCount = 0;
            _wallAccelerationWarningActive = false;
        }
        else
        {
            _densityWarningElapsed += timestep;
            float warningInterval = Mathf.Max(_densityWarningInterval, 0.1f);

            if (_densityWarningElapsed >= warningInterval)
            {
                _densityWarningElapsed %= warningInterval;
                runSolverDiagnostics = true;
            }
        }

        _grid.Bind(_solverShader, _pressureKernel);
        _solverShader.SetBuffer(_pressureKernel, "particles", _workingParticles);
        _solverShader.SetBuffer(_pressureKernel, "wcsphData", _wcsphData);
        _solverShader.Dispatch(
            _pressureKernel,
            Mathf.CeilToInt(_particles.Count / (float)_groupSize),
            1,
            1);

        if (runSolverDiagnostics)
            CheckSolverDiagnostics();

        _solverShader.SetBuffer(_integrateKernel, "particles", _workingParticles);
        _solverShader.SetBuffer(_integrateKernel, "wcsphData", _wcsphData);
        _solverShader.SetBuffer(_integrateKernel, "outputParticles", _particles.Core);
        _solverShader.Dispatch(
            _integrateKernel,
            Mathf.CeilToInt(_particles.Count / (float)_groupSize),
            1,
            1);

        ResolveCollisionSdfs(timestep);
    }

    private void CheckSolverDiagnostics()
    {
        if (_workingParticles == null ||
            _wcsphData == null ||
            _particles == null ||
            Config == null)
        {
            return;
        }

        if (_densityReadback == null || _densityReadback.Length != _particles.Count)
            _densityReadback = new ParticleCore[_particles.Count];

        if (_solverDataReadback == null || _solverDataReadback.Length != _particles.Count)
            _solverDataReadback = new WcsphData[_particles.Count];

        // These readbacks synchronize with the GPU; this diagnostic is throttled.
        _workingParticles.GetData(_densityReadback);
        _wcsphData.GetData(_solverDataReadback);

        float densityThreshold = Config.RestDensity * Mathf.Max(_highDensityRatio, 1f);
        float maxDensity = float.NegativeInfinity;
        int maxDensityParticle = -1;
        Vector3 maxDensityPosition = Vector3.zero;

        float maxWallInwardAcceleration = 0f;
        int maxWallParticle = -1;
        Vector3 maxWallPosition = Vector3.zero;
        string maxWallName = string.Empty;

        float particleRadius = Mathf.Max(0f, _particles.Spacing * 0.4f);
        Vector3 boundsMin = _particles.BoundaryMin + Vector3.one * particleRadius;
        Vector3 boundsMax = _particles.BoundaryMin + _particles.BoundarySize
            - Vector3.one * particleRadius;
        float nearWallDistance = Mathf.Max(
            particleRadius,
            Config.SmoothingRadius * Mathf.Max(_wallCheckDistanceInSmoothingRadii, 0f));

        for (int i = 0; i < _densityReadback.Length; i++)
        {
            ParticleCore particle = _densityReadback[i];
            float density = particle.density;

            if (!float.IsNaN(density) && density > maxDensity)
            {
                maxDensity = density;
                maxDensityParticle = i;
                maxDensityPosition = particle.position;
            }

            Vector3 acceleration = _solverDataReadback[i].Force;
            if (float.IsNaN(acceleration.x) || float.IsInfinity(acceleration.x) ||
                float.IsNaN(acceleration.y) || float.IsInfinity(acceleration.y) ||
                float.IsNaN(acceleration.z) || float.IsInfinity(acceleration.z))
            {
                continue;
            }

            ConsiderWallAcceleration(
                particle.position.x - boundsMin.x,
                boundsMax.x - particle.position.x,
                acceleration.x,
                "X-min",
                "X-max",
                nearWallDistance,
                i,
                particle.position,
                ref maxWallInwardAcceleration,
                ref maxWallParticle,
                ref maxWallPosition,
                ref maxWallName);

            ConsiderWallAcceleration(
                particle.position.y - boundsMin.y,
                boundsMax.y - particle.position.y,
                acceleration.y,
                "Y-min",
                "Y-max",
                nearWallDistance,
                i,
                particle.position,
                ref maxWallInwardAcceleration,
                ref maxWallParticle,
                ref maxWallPosition,
                ref maxWallName);

            ConsiderWallAcceleration(
                particle.position.z - boundsMin.z,
                boundsMax.z - particle.position.z,
                acceleration.z,
                "Z-min",
                "Z-max",
                nearWallDistance,
                i,
                particle.position,
                ref maxWallInwardAcceleration,
                ref maxWallParticle,
                ref maxWallPosition,
                ref maxWallName);
        }

        bool densityAboveThreshold =
            maxDensityParticle >= 0 &&
            maxDensity >= densityThreshold;

        if (densityAboveThreshold && !_densityWarningActive)
        {
            Debug.LogWarning(
                $"WCSPH density is high: particle {maxDensityParticle} has density " +
                $"{maxDensity:F3}, above threshold {densityThreshold:F3} " +
                $"({_highDensityRatio:F2}x rest density), at {maxDensityPosition}.",
                this);
        }

        _densityWarningActive = densityAboveThreshold;

        bool wallAccelerationAboveThreshold =
            maxWallParticle >= 0 &&
            maxWallInwardAcceleration >= _wallAccelerationWarningThreshold;

        if (wallAccelerationAboveThreshold)
        {
            _wallAccelerationHighSampleCount++;

            if (!_wallAccelerationWarningActive &&
                _wallAccelerationHighSampleCount >= 2)
            {
                Debug.LogWarning(
                    $"WCSPH net acceleration points into {maxWallName}: " +
                    $"{maxWallInwardAcceleration:F3} units/s² for particle " +
                    $"{maxWallParticle} at {maxWallPosition}. " +
                    $"This exceeded the threshold for at least two diagnostic samples.",
                    this);

                _wallAccelerationWarningActive = true;
            }
        }
        else
        {
            _wallAccelerationHighSampleCount = 0;
            _wallAccelerationWarningActive = false;
        }
    }

    private static void ConsiderWallAcceleration(
        float distanceToMinWall,
        float distanceToMaxWall,
        float accelerationComponent,
        string minWallName,
        string maxWallName,
        float nearWallDistance,
        int particleIndex,
        Vector3 particlePosition,
        ref float maxInwardAcceleration,
        ref int maxParticle,
        ref Vector3 maxPosition,
        ref string selectedWallName)
    {
        if (distanceToMinWall >= -nearWallDistance &&
            distanceToMinWall <= nearWallDistance &&
            accelerationComponent < 0f)
        {
            float inwardAcceleration = -accelerationComponent;
            if (inwardAcceleration > maxInwardAcceleration)
            {
                maxInwardAcceleration = inwardAcceleration;
                maxParticle = particleIndex;
                maxPosition = particlePosition;
                selectedWallName = minWallName;
            }
        }

        if (distanceToMaxWall >= -nearWallDistance &&
            distanceToMaxWall <= nearWallDistance &&
            accelerationComponent > 0f &&
            accelerationComponent > maxInwardAcceleration)
        {
            maxInwardAcceleration = accelerationComponent;
            maxParticle = particleIndex;
            maxPosition = particlePosition;
            selectedWallName = maxWallName;
        }
    }

    private void CheckForHighDensity()
    {
        if (_workingParticles == null || Config == null)
            return;

        if (_densityReadback == null || _densityReadback.Length != _particles.Count)
            _densityReadback = new ParticleCore[_particles.Count];

        // GetData synchronizes with the GPU; this check is intentionally throttled.
        _workingParticles.GetData(_densityReadback);

        float threshold = Config.RestDensity * Mathf.Max(_highDensityRatio, 1f);
        float maxDensity = float.NegativeInfinity;
        int maxDensityParticle = -1;
        Vector3 maxDensityPosition = Vector3.zero;

        for (int i = 0; i < _densityReadback.Length; i++)
        {
            float density = _densityReadback[i].density;

            if (float.IsNaN(density))
                continue;

            if (density > maxDensity)
            {
                maxDensity = density;
                maxDensityParticle = i;
                maxDensityPosition = _densityReadback[i].position;
            }
        }

        bool aboveThreshold =
            maxDensityParticle >= 0 &&
            maxDensity >= threshold;

        if (aboveThreshold && !_densityWarningActive)
        {
            Debug.LogWarning(
                $"WCSPH density is high: particle {maxDensityParticle} has density " +
                $"{maxDensity:F3}, above the warning threshold {threshold:F3} " +
                $"({_highDensityRatio:F2}x rest density), at {maxDensityPosition}.",
                this);
        }

        _densityWarningActive = aboveThreshold;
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
        if (_fluidBox == null && _particles != null)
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
            _resolveSdfCollisionKernel = _solverShader.FindKernel("ResolveSdfCollision");
        }

        if (_grid == null)
        {
            _grid = new NeighbourGrid(
                _particles,
                _gridShader,
                _scanShader,
                Config.SmoothingRadius, _fluidBox);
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
        _solverShader.SetFloat("sdfCollisionVelocityScale", Mathf.Clamp01(_sdfCollisionVelocityScale));
        _solverShader.SetVector("gravity", Config.Gravity);
        _solverShader.SetVector("wallMin", _particles.ConfinementMin);
        _solverShader.SetVector("wallMax", _particles.ConfinementMax);
        _solverShader.SetInt(
                "useWallMirrors",
                _fluidBox != null || _particles.ConfineParticles ? 1 : 0);

        _solverShader.SetInt("useFluidBox", _fluidBox != null ? 1 : 0);

        if (_fluidBox != null)
        {
            _fluidBox.Bind(_solverShader, _particles.Spacing * 0.4f);
        }
        else
        {
            _solverShader.SetFloat("boxParticleRadius", 0f);
        }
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

    private void ResolveCollisionSdfs(float substepTimestep)
{
    if (_collisonSdf == null)
        return;

    foreach (SpatulaSdfBinding binding in _collisonSdf)
    {
        if (binding == null ||
            !binding.Bind(_solverShader, _resolveSdfCollisionKernel))
        {
            continue;
        }

        _solverShader.SetInt("particleCount", _particles.Count);
        _solverShader.SetFloat("timestep", substepTimestep);
        _solverShader.SetBuffer(
            _resolveSdfCollisionKernel,
            "outputParticles",
            _particles.Core);

        _solverShader.Dispatch(
            _resolveSdfCollisionKernel,
            Mathf.CeilToInt(_particles.Count / (float)_groupSize),
            1,
            1);
    }
}
}