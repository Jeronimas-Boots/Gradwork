using UnityEngine;

[RequireComponent(typeof(ParticleSystemGPU))]
public sealed class PbfSimulation : SharedFluidSimulation
{
    private const int _groupSize = 64;

    [Header("PBF")]
    [SerializeField] private ParticleSystemGPU _particles;
    [SerializeField] private ComputeShader _solverShader;
    [SerializeField] private ComputeShader _gridShader;
    [SerializeField] private ComputeShader _scanShader;

    [SerializeField, Min(1)] private int _solverIterations = 4;
    [SerializeField, Min(0f)] private float _lambdaEpsilon = 100f;
    [SerializeField, Range(0f, 1f)] private float _xsphCoefficient = 0.01f;

    private NeighbourGrid _grid;

    // Predicted positions, lambdas, and corrections.
    private ComputeBuffer _pbfData;

    // Preserves x(t) for the final velocity calculation.
    private ComputeBuffer _originalPositions;

    private int _captureOriginalPositionsKernel = -1;
    private int _predictPositionsKernel = -1;
    private int _computeLambdasKernel = -1;
    private int _computePositionDeltasKernel = -1;
    private int _applyPositionDeltasKernel = -1;
    private int _updateVelocitiesKernel = -1;
    private int _applyXsphViscosityKernel = -1;

    private ComputeShader _cachedSolverShader;
    private ComputeShader _cachedGridShader;
    private ComputeShader _cachedScanShader;
    private float _gridCellSize;
    private int _allocatedParticleCount;

    private void OnEnable()
    {
        if (_particles == null)
            _particles = GetComponent<ParticleSystemGPU>();
    }

    private void OnDisable()
    {
        ReleaseResources();
    }

    protected override void SimulateSolverSubstep(float timestep)
    {
        if (timestep <= 0f || Config == null || !TryEnsureResources())
            return;

        SetCommonParameters(timestep);

        CaptureOriginalPositions();
        PredictPositions(timestep);

        SolveDensityConstraints();
        UpdatePositionsAndVelocities(timestep);
        ApplyXsphViscosity();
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

        if (_particles == null || _particles.Core == null || _particles.Count <= 0)
            return false;

        if (_solverShader == null || _gridShader == null || _scanShader == null)
        {
            Debug.LogError(
                "Assign the PBF solver, neighbor-grid, and scan compute shaders.",
                this);
            enabled = false;
            return false;
        }

        if (!SystemInfo.supportsComputeShaders)
        {
            Debug.LogError("PBF requires compute shader support on this device.", this);
            enabled = false;
            return false;
        }

        if (_cachedSolverShader != _solverShader)
        {
            _cachedSolverShader = _solverShader;
            _captureOriginalPositionsKernel =
                _solverShader.FindKernel("CaptureOriginalPositions");
            _predictPositionsKernel = _solverShader.FindKernel("PredictPositions");
            _computeLambdasKernel = _solverShader.FindKernel("ComputeLambdas");
            _computePositionDeltasKernel =
                _solverShader.FindKernel("ComputePositionDeltas");
            _applyPositionDeltasKernel =
                _solverShader.FindKernel("ApplyPositionDeltas");
            _updateVelocitiesKernel =
                _solverShader.FindKernel("UpdatePositionsAndVelocities");
            _applyXsphViscosityKernel =
                _solverShader.FindKernel("ApplyXsphViscosity");
        }

        float cellSize = Mathf.Max(Config.SmoothingRadius, 0.0001f);
        bool gridNeedsRecreation =
            _grid == null ||
            _cachedGridShader != _gridShader ||
            _cachedScanShader != _scanShader ||
            !Mathf.Approximately(_gridCellSize, cellSize);

        if (gridNeedsRecreation)
        {
            _grid?.Dispose();
            _grid = new NeighbourGrid(_particles, _gridShader, _scanShader, cellSize);
            _cachedGridShader = _gridShader;
            _cachedScanShader = _scanShader;
            _gridCellSize = cellSize;
        }

        if (_allocatedParticleCount != _particles.Count ||
            _pbfData == null ||
            _originalPositions == null)
        {
            ReleaseParticleBuffers();

            _pbfData = new ComputeBuffer(_particles.Count, PbfData.Stride);
            _originalPositions = new ComputeBuffer(
                _particles.Count,
                sizeof(float) * 3);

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
        _solverShader.SetFloat("timestep", timestep);
        _solverShader.SetVector("gravity", Config.Gravity);
        _solverShader.SetFloat("lambdaEpsilon", Mathf.Max(_lambdaEpsilon, 0.000001f));
        _solverShader.SetFloat("xsphCoefficient", _xsphCoefficient);
        _solverShader.SetVector("wallMin", _particles.ConfinementMin);
        _solverShader.SetVector("wallMax", _particles.ConfinementMax);
        _solverShader.SetInt(
            "useWallMirrors",
            _particles.ConfineParticles ? 1 : 0);
    }

    private void CaptureOriginalPositions()
    {
        _solverShader.SetInt("particleCount", _particles.Count);
        _solverShader.SetBuffer(
            _captureOriginalPositionsKernel,
            "particles",
            _particles.Core);
        _solverShader.SetBuffer(
            _captureOriginalPositionsKernel,
            "originalPositions",
            _originalPositions);

        Dispatch(_captureOriginalPositionsKernel);
    }

    private void PredictPositions(float timestep)
    {
        _solverShader.SetFloat("timestep", timestep);
        BindParticleBuffers(_predictPositionsKernel);
        Dispatch(_predictPositionsKernel);
    }

    private void BuildPredictedPositionGrid()
    {
        // PredictPositions and ApplyPositionDeltas keep Core.position synchronized
        // with PbfData.predicted so the existing grid indexes predicted positions.
        _grid.Build();
    }

    private void SolveDensityConstraints()
    {
        int iterations = Mathf.Max(1, _solverIterations);

        for (int iteration = 0; iteration < iterations; iteration++)
        {
            BuildPredictedPositionGrid();

            BindGridAndParticleBuffers(_computeLambdasKernel);
            Dispatch(_computeLambdasKernel);

            BindGridAndParticleBuffers(_computePositionDeltasKernel);
            Dispatch(_computePositionDeltasKernel);

            BindParticleBuffers(_applyPositionDeltasKernel);
            Dispatch(_applyPositionDeltasKernel);
        }

        // Rebuild using the final corrected positions for the XSPH pass.
        BuildPredictedPositionGrid();
    }

    private void UpdatePositionsAndVelocities(float timestep)
    {
        _solverShader.SetFloat("timestep", timestep);
        BindParticleBuffers(_updateVelocitiesKernel);
        _solverShader.SetBuffer(
            _updateVelocitiesKernel,
            "originalPositions",
            _originalPositions);

        Dispatch(_updateVelocitiesKernel);
    }

    private void ApplyXsphViscosity()
    {
        BindGridAndParticleBuffers(_applyXsphViscosityKernel);
        Dispatch(_applyXsphViscosityKernel);
    }

    private void BindParticleBuffers(int kernel)
    {
        _solverShader.SetInt("particleCount", _particles.Count);
        _solverShader.SetBuffer(kernel, "particles", _particles.Core);
        _solverShader.SetBuffer(kernel, "pbfData", _pbfData);
    }

    private void BindGridAndParticleBuffers(int kernel)
    {
        BindParticleBuffers(kernel);
        _grid.Bind(_solverShader, kernel);
    }

    private void Dispatch(int kernel)
    {
        _solverShader.Dispatch(
            kernel,
            Mathf.CeilToInt(_particles.Count / (float)_groupSize),
            1,
            1);
    }

    private void ReleaseParticleBuffers()
    {
        _pbfData?.Release();
        _pbfData = null;

        _originalPositions?.Release();
        _originalPositions = null;

        _allocatedParticleCount = 0;
    }

    private void ReleaseResources()
    {
        ReleaseParticleBuffers();

        _grid?.Dispose();
        _grid = null;

        _cachedSolverShader = null;
        _cachedGridShader = null;
        _cachedScanShader = null;
        _gridCellSize = 0f;
    }
}