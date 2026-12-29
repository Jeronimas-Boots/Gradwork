using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed class TestA : MonoBehaviour
{
    [Header("Scene references")]
    [SerializeField] private ParticleSystemGPU _particles;
    [SerializeField] private PbfSimulation _pbf;
    [SerializeField] private WcsphSimulation _wcsph;
    [SerializeField] private SpatulaStirMotion _stirMotion;

    [Header("Test settings")]
    [SerializeField, Min(1)] private int _particleStep = 1000;
    [SerializeField, Min(1)] private int _maximumParticleCount = 100000;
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
            _stirMotion == null)
        {
            return;
        }

        if (_particleStep > _maximumParticleCount)
        {
            Debug.LogError("Test A particle step cannot exceed the maximum particle count.");
            return;
        }

        _runId = Guid.NewGuid().ToString("N");

        if (usePbf)
            _solverName = "PBF";
        else
            _solverName = "WCSPH";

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
        int count = _particleStep;

        while (true)
        {
            PrepareCount(count, usePbf);
            _stirMotion.Begin();

            yield return new WaitForSecondsRealtime(_warmupSeconds);

            _frameTimesMs.Clear();
            _isMeasuring = true;

            yield return new WaitForSecondsRealtime(_measurementSeconds);

            _isMeasuring = false;

            if (_frameTimesMs.Count == 0)
            {
                Finish();
                yield break;
            }

            float p95FrameMs = CalculateP95();
            float frameBudgetMs = 1000f / _targetFps;
            bool passed = p95FrameMs <= frameBudgetMs;

            SaveStage(count, p95FrameMs, frameBudgetMs, passed);

            if (!passed || count >= _maximumParticleCount)
            {
                Finish();
                yield break;
            }

            count = Mathf.Min(
                count + Mathf.Max(1, _particleStep),
                _maximumParticleCount);
        }
    }

    private void PrepareCount(int count, bool usePbf)
    {
        _stirMotion.Stop();

        _pbf.enabled = false;
        _wcsph.enabled = false;

        _particles.Initialize(count);

        _pbf.enabled = usePbf;
        _wcsph.enabled = !usePbf;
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
        int count,
        float p95FrameMs,
        float frameBudgetMs,
        bool passed)
    {
        string path = Path.Combine(
            Application.persistentDataPath,
            "test-a.csv");

        bool writeHeader = !File.Exists(path);

        using (var writer = new StreamWriter(path, true))
        {
            if (writeHeader)
            {
                writer.WriteLine(
                    "runId,utcTime,solver,particles,samples," +
                    "p95FrameMs,frameBudgetMs,passed72");
            }

            writer.WriteLine(
                $"{_runId},{DateTime.UtcNow:O},{_solverName},{count}," +
                $"{_frameTimesMs.Count},{p95FrameMs:F3}," +
                $"{frameBudgetMs:F3},{passed}");
        }
    }

    private void Finish()
    {
        _isMeasuring = false;

        if (_stirMotion != null)
            _stirMotion.Stop();

        _run = null;
        RunningChanged?.Invoke(false);
    }
}