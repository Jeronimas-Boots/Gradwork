using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

public sealed class FluidTestPanel : MonoBehaviour
{
    [Header("Simulation")]
    [SerializeField] private ParticleSystemGPU _particles;
    [SerializeField] private PbfSimulation _pbf;
    [SerializeField] private WcsphSimulation _wcsph;
    [SerializeField, Min(1)] private int _particleStep = 100;
    [SerializeField, Min(1)] private int _maximumParticleCount = 100000;

    [SerializeField] private TestA _testA;

    [Header("Panel controls")]
    [SerializeField] private Toggle _solverToggle;
    [SerializeField] private Button _particleLimitButton;
    [SerializeField] private Button _interactionButton;
    [SerializeField] private Button _removeParticlesButton;
    [SerializeField] private Button _addParticlesButton;
    [SerializeField] private Button _startStopButton;

    private Text _startStopLabel;
    private readonly List<float> _frameTimesMs = new List<float>();

    private string _testName = "ParticleLimit";
    private bool _isRecording;
    private double _recordingStartedAt;

    private void Start()
    {
        _solverToggle.onValueChanged.AddListener(OnSolverChanged);
        _particleLimitButton.onClick.AddListener(SelectParticleLimitTest);
        _interactionButton.onClick.AddListener(SelectInteractionTest);
        _removeParticlesButton.onClick.AddListener(RemoveParticles);
        _addParticlesButton.onClick.AddListener(AddParticles);
        _startStopButton.onClick.AddListener(ToggleRecording);

        _startStopLabel = _startStopButton.GetComponentInChildren<Text>(true);
        _testA.RunningChanged += OnTestARunningChanged;

        // Apply the Inspector's initial toggle state and start with a fresh simulation.
        ResetSimulation(_solverToggle.isOn);
        UpdateStartStopLabel();
    }

    private void Update()
    {
        if (_isRecording)
            _frameTimesMs.Add(Time.unscaledDeltaTime * 1000f);
    }

    private void OnDestroy()
    {
        _solverToggle.onValueChanged.RemoveListener(OnSolverChanged);
        _particleLimitButton.onClick.RemoveListener(SelectParticleLimitTest);
        _interactionButton.onClick.RemoveListener(SelectInteractionTest);
        _removeParticlesButton.onClick.RemoveListener(RemoveParticles);
        _addParticlesButton.onClick.RemoveListener(AddParticles);
        _startStopButton.onClick.RemoveListener(ToggleRecording);
        _testA.RunningChanged -= OnTestARunningChanged;
    }

    private void OnSolverChanged(bool usePbf)
    {
        StopRecording();
        ResetSimulation(usePbf);
    }

    private void SelectParticleLimitTest()
    {
        _testName = "ParticleLimit";
        Debug.Log("Selected Test A: Particle limit.");
    }

    private void SelectInteractionTest()
    {
        _testName = "Interaction";
        Debug.Log("Selected Test B: Interaction.");
    }

    private void AddParticles()
    {
        ChangeParticleCount(_particleStep);
    }

    private void RemoveParticles()
    {
        ChangeParticleCount(-_particleStep);
    }

    private void ChangeParticleCount(int change)
    {
        StopRecording();

        int newCount = Mathf.Clamp(
            _particles.Count + change,
            1,
            _maximumParticleCount);

        if (newCount == _particles.Count)
            return;

        _particles.Initialize(newCount);
        Debug.Log($"Particle count set to {newCount}. Simulation reset.");
    }

    private void ResetSimulation(bool usePbf)
    {
        // Release solver-owned buffers before recreating the shared particle buffer.
        _pbf.enabled = false;
        _wcsph.enabled = false;

        _particles.Initialize(_particles.Count);

        _pbf.enabled = usePbf;
        _wcsph.enabled = !usePbf;
    }

    private void ToggleRecording()
    {
        if (_testName == "ParticleLimit")
        {
            if (_testA == null)
            {
                Debug.LogError("Assign TestA in the Inspector.");
                return;
            }

            if (_testA.IsRunning)
                _testA.Cancel();
            else
                _testA.Begin(_solverToggle.isOn);

            UpdateStartStopLabel();
            return;
        }

        if (_isRecording)
            StopRecording();
        else
            StartRecording();
    }

    private void StartRecording()
    {
        if (_particles == null || _particles.Core == null)
        {
            Debug.LogWarning("Cannot start: the particle buffer is unavailable.");
            return;
        }

        _frameTimesMs.Clear();
        _recordingStartedAt = Time.realtimeSinceStartupAsDouble;
        _isRecording = true;
        UpdateStartStopLabel();

        Debug.Log($"Recording {_testName}: {_particles.Count} particles.");
    }

    private void StopRecording()
    {
        if (!_isRecording)
            return;

        _isRecording = false;
        UpdateStartStopLabel();

        if (_frameTimesMs.Count == 0)
        {
            Debug.LogWarning("No frame samples were recorded.");
            return;
        }

        SaveSummary();
    }

    private void SaveSummary()
    {
        float sum = 0f;
        float maximum = 0f;

        foreach (float frameTime in _frameTimesMs)
        {
            sum += frameTime;
            maximum = Mathf.Max(maximum, frameTime);
        }

        float mean = sum / _frameTimesMs.Count;

        var sortedTimes = new List<float>(_frameTimesMs);
        sortedTimes.Sort();

        int p95Index = Mathf.Clamp(
            Mathf.CeilToInt(sortedTimes.Count * 0.95f) - 1,
            0,
            sortedTimes.Count - 1);

        float p95 = sortedTimes[p95Index];
        double durationSeconds =
            Time.realtimeSinceStartupAsDouble - _recordingStartedAt;

        string path = Path.Combine(
            Application.persistentDataPath,
            "fluid-test-runs.csv");

        bool writeHeader = !File.Exists(path);
        string solver = _solverToggle.isOn ? "PBF" : "WCSPH";

        try
        {
            using (var writer = new StreamWriter(path, true))
            {
                if (writeHeader)
                {
                    writer.WriteLine(
                        "utcTime,test,solver,particles,durationSeconds," +
                        "frameSamples,meanFrameMs,p95FrameMs,maxFrameMs");
                }

                writer.WriteLine(
                    $"{DateTime.UtcNow:O},{_testName},{solver},{_particles.Count}," +
                    $"{durationSeconds:F2},{_frameTimesMs.Count}," +
                    $"{mean:F3},{p95:F3},{maximum:F3}");
            }

            Debug.Log($"Test summary saved to: {path}");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
    }

    private void OnTestARunningChanged(bool isRunning)
    {
        UpdateStartStopLabel();
    }

    private void UpdateStartStopLabel()
    {
        if (_startStopLabel == null)
            return;

        bool running = _testName == "ParticleLimit"
            ? _testA != null && _testA.IsRunning
            : _isRecording;

        _startStopLabel.text = running ? "Stop" : "Start";
    }
}