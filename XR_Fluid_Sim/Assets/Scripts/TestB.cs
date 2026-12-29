using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed class TestB : MonoBehaviour
{
    private enum ActionType
    {
        Stir,
        Smash
    }

    [Header("Scene references")]
    [SerializeField] private ParticleSystemGPU _particles;
    [SerializeField] private PbfSimulation _pbf;
    [SerializeField] private WcsphSimulation _wcsph;
    [SerializeField] private SpatulaStirMotion _stirMotion;
    [SerializeField] private ImpactMotion _smashMotion;

    [Header("Speed stages")]
    [SerializeField, Min(2)] private int _speedStages = 5;

    [Header("Stir speed (turns per second)")]
    [SerializeField, Min(0.01f)] private float _stirMinSpeed = 0.1f;
    [SerializeField, Min(0.01f)] private float _stirMaxSpeed = 1f;

    [Header("Slap speed (strikes per second)")]
    [SerializeField, Min(0.01f)] private float _slapMinSpeed = 0.2f;
    [SerializeField, Min(0.01f)] private float _slapMaxSpeed = 1f;

    [Header("Smash speed (strikes per second)")]
    [SerializeField, Min(0.01f)] private float _smashMinSpeed = 0.1f;
    [SerializeField, Min(0.01f)] private float _smashMaxSpeed = 0.5f;

    [Header("Measurement settings")]
    [SerializeField, Min(0f)] private float _warmupSeconds = 5f;
    [SerializeField, Min(1f)] private float _measurementSeconds = 10f;
    [SerializeField, Min(1f)] private float _targetFps = 72f;

    private readonly List<float> _frameTimesMs = new List<float>();
    private Coroutine _run;
    private bool _isMeasuring;
    private string _runId;
    private string _solverName;

    public bool IsRunning => _run != null;
    public event Action<bool> RunningChanged;

    private void Update()
    {
        if (_isMeasuring)
            _frameTimesMs.Add(Time.unscaledDeltaTime * 1000f);
    }

    private void OnDisable()
    {
        Cancel();
    }

    public void Begin(bool usePbf)
    {
        if (IsRunning)
            return;

        if (_particles == null || _pbf == null || _wcsph == null ||
            _stirMotion == null || _smashMotion == null)
        {
            Debug.LogError("Assign all Test B scene references in the Inspector.");
            return;
        }

        if (_particles.Count < 1)
        {
            Debug.LogError("Test B requires at least one particle.");
            return;
        }
        
        _runId = Guid.NewGuid().ToString("N");
        _solverName = usePbf ? "PBF" : "WCSPH";

        _run = StartCoroutine(Run(usePbf));
        RunningChanged?.Invoke(true);
    }

    public void Cancel()
    {
        if (_run == null)
            return;

        StopCoroutine(_run);
        Finish();
    }

    private IEnumerator Run(bool usePbf)
    {
        int particleCount = _particles.Count;
        int stageCount = Mathf.Max(2, _speedStages);

        StopActions();

        _pbf.enabled = false;
        _wcsph.enabled = false;

        _particles.Initialize(particleCount);

        _pbf.enabled = usePbf;
        _wcsph.enabled = !usePbf;

        foreach (ActionType action in Enum.GetValues(typeof(ActionType)))
        {
            GetSpeedRange(action, out float minSpeed, out float maxSpeed);

            for (int stage = 0; stage < stageCount; stage++)
            {
                float speed = Mathf.Lerp(
                    minSpeed,
                    maxSpeed,
                    stage / (float)(stageCount - 1));

                StartAction(action, speed);

                yield return new WaitForSecondsRealtime(_warmupSeconds);

                _frameTimesMs.Clear();
                _isMeasuring = true;

                yield return new WaitForSecondsRealtime(_measurementSeconds);

                _isMeasuring = false;
                StopActions();

                if (_frameTimesMs.Count == 0)
                {
                    Debug.LogWarning("Test B ended without collecting frame samples.");
                    Finish();
                    yield break;
                }

                float p95FrameMs = CalculateP95();
                float frameBudgetMs = 1000f / _targetFps;
                bool passed = p95FrameMs <= frameBudgetMs;

                SaveStage(
                    action,
                    speed,
                    particleCount,
                    p95FrameMs,
                    frameBudgetMs,
                    passed);
            }
        }

        Finish();
    }

    private void PrepareStage(int particleCount, bool usePbf)
    {
        StopActions();

        _pbf.enabled = false;
        _wcsph.enabled = false;

        _particles.Initialize(particleCount);

        _pbf.enabled = usePbf;
        _wcsph.enabled = !usePbf;
    }

    private void StartAction(ActionType action, float speed)
    {
        switch (action)
        {
            case ActionType.Stir:
                _stirMotion.SetTurnsPerSecond(speed);
                _stirMotion.Begin();
                break;

            case ActionType.Smash:
                _smashMotion.Begin(speed);
                break;
        }
    }

    private void StopActions()
    {
        if (_stirMotion != null)
            _stirMotion.Stop();

        if (_smashMotion != null)
            _smashMotion.Stop();
    }

    private void GetSpeedRange(
        ActionType action,
        out float minSpeed,
        out float maxSpeed)
    {
        switch (action)
        {
            case ActionType.Stir:
                minSpeed = _stirMinSpeed;
                maxSpeed = _stirMaxSpeed;
                break;

            default:
                minSpeed = _smashMinSpeed;
                maxSpeed = _smashMaxSpeed;
                break;
        }
    }

    private float CalculateP95()
    {
        var sorted = new List<float>(_frameTimesMs);
        sorted.Sort();

        int index = Mathf.Clamp(
            Mathf.CeilToInt(sorted.Count * 0.95f) - 1,
            0,
            sorted.Count - 1);

        return sorted[index];
    }

    private void SaveStage(
        ActionType action,
        float speed,
        int particleCount,
        float p95FrameMs,
        float frameBudgetMs,
        bool passed)
    {
        string path = Path.Combine(
            Application.persistentDataPath,
            "test-b.csv");

        bool writeHeader = !File.Exists(path);

        try
        {
            using (var writer = new StreamWriter(path, true))
            {
                if (writeHeader)
                {
                    writer.WriteLine(
                        "runId,utcTime,solver,action,speed,speedUnit,particles," +
                        "samples,p95FrameMs,frameBudgetMs,passedTargetFps");
                }

                string speedUnit = action == ActionType.Stir
                    ? "turnsPerSecond"
                    : "strikesPerSecond";

                writer.WriteLine(
                    $"{_runId},{DateTime.UtcNow:O},{_solverName},{action}," +
                    $"{speed:F3},{speedUnit},{particleCount}," +
                    $"{_frameTimesMs.Count},{p95FrameMs:F3}," +
                    $"{frameBudgetMs:F3},{passed}");
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
    }

    private void Finish()
    {
        _isMeasuring = false;
        StopActions();

        _run = null;
        RunningChanged?.Invoke(false);
    }
}