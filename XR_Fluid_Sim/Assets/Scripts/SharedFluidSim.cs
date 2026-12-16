using UnityEngine;

public abstract class SharedFluidSimulation : MonoBehaviour
{
    [SerializeField] private FluidSimulationConfig _config;

    private float _timeAccumulator;

    protected FluidSimulationConfig Config => _config;

    private void Update()
    {
        if (_config == null)
            return;

        _timeAccumulator += Time.deltaTime;

        int substeps = 0;
        while (_timeAccumulator >= _config.FixedTimestep && substeps < _config.MaxSubsteps)
        {
            SimulateSubstep(_config.FixedTimestep);
            _timeAccumulator -= _config.FixedTimestep;
            substeps++;
        }

        if (substeps == _config.MaxSubsteps && _timeAccumulator >= _config.FixedTimestep)
        {
            // Drop excess whole steps to prevent an ever-growing simulation backlog.
            // The remaining fractional time is retained for the next frame.
            _timeAccumulator %= _config.FixedTimestep;
        }
    }

    protected virtual void SimulateSubstep(float timestep)
    {
        if (_config == null || timestep <= 0f)
            return;

        SimulateSolverSubstep(timestep);
        ApplyBoundaryConstraints();
    }

    protected abstract void SimulateSolverSubstep(float timestep);

    protected abstract void ApplyBoundaryConstraints();
}