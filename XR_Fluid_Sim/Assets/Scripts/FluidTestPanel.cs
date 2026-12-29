using TMPro;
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

    [Header("Tests")]
    [SerializeField] private TestA _testA;
    [SerializeField] private TestB _testB;

    [Header("Panel controls")]
    [SerializeField] private Toggle _solverToggle;
    [SerializeField] private Button _particleLimitButton;
    [SerializeField] private Button _interactionButton;
    [SerializeField] private Button _removeParticlesButton;
    [SerializeField] private Button _addParticlesButton;
    [SerializeField] private Button _startStopButton;
    [SerializeField] private TMP_Text _particleCountLabel;

    private TMP_Text _startStopLabel;
    private int _displayedParticleCount = -1;
    private string _testName = "ParticleLimit";

    private void Start()
    {
        _solverToggle.onValueChanged.AddListener(OnSolverChanged);
        _particleLimitButton.onClick.AddListener(SelectParticleLimitTest);
        _interactionButton.onClick.AddListener(SelectInteractionTest);
        _removeParticlesButton.onClick.AddListener(RemoveParticles);
        _addParticlesButton.onClick.AddListener(AddParticles);
        _startStopButton.onClick.AddListener(ToggleTest);

        _startStopLabel = _startStopButton.GetComponentInChildren<TMP_Text>(true);

        if (_testA != null)
            _testA.RunningChanged += OnTestRunningChanged;

        if (_testB != null)
            _testB.RunningChanged += OnTestRunningChanged;

        ResetSimulation(_solverToggle.isOn);
        UpdateParticleCountLabel();
        UpdateStartStopLabel();
    }

    private void Update()
    {
        // Tests can change the particle count independently of this panel.
        UpdateParticleCountLabel();
    }

    private void OnDestroy()
    {
        _solverToggle.onValueChanged.RemoveListener(OnSolverChanged);
        _particleLimitButton.onClick.RemoveListener(SelectParticleLimitTest);
        _interactionButton.onClick.RemoveListener(SelectInteractionTest);
        _removeParticlesButton.onClick.RemoveListener(RemoveParticles);
        _addParticlesButton.onClick.RemoveListener(AddParticles);
        _startStopButton.onClick.RemoveListener(ToggleTest);

        if (_testA != null)
            _testA.RunningChanged -= OnTestRunningChanged;

        if (_testB != null)
            _testB.RunningChanged -= OnTestRunningChanged;
    }

    private void OnSolverChanged(bool usePbf)
    {
        CancelTests();
        ResetSimulation(usePbf);
    }

    private void SelectParticleLimitTest()
    {
        CancelTests();
        _testName = "ParticleLimit";
        UpdateStartStopLabel();
        Debug.Log("Selected Test A: Particle limit.");
    }

    private void SelectInteractionTest()
    {
        CancelTests();
        _testName = "Interaction";
        UpdateStartStopLabel();
        Debug.Log("Selected Test B: Stir, slap, and smash.");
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
        CancelTests();

        int newCount = Mathf.Clamp(
            _particles.Count + change,
            1,
            _maximumParticleCount);

        if (newCount == _particles.Count)
            return;

        _particles.Initialize(newCount);
        UpdateParticleCountLabel();
        Debug.Log($"Particle count set to {newCount}. Simulation reset.");
    }

    private void ResetSimulation(bool usePbf)
    {
        _pbf.enabled = false;
        _wcsph.enabled = false;

        _particles.Initialize(_particles.Count);

        _pbf.enabled = usePbf;
        _wcsph.enabled = !usePbf;

        UpdateParticleCountLabel();
    }

    private void ToggleTest()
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
        }
        else
        {
            if (_testB == null)
            {
                Debug.LogError("Assign TestB in the Inspector.");
                return;
            }

            if (_testB.IsRunning)
                _testB.Cancel();
            else
                _testB.Begin(_solverToggle.isOn);
        }

        UpdateStartStopLabel();
    }

    private void CancelTests()
    {
        if (_testA != null && _testA.IsRunning)
            _testA.Cancel();

        if (_testB != null && _testB.IsRunning)
            _testB.Cancel();
    }

    private void OnTestRunningChanged(bool isRunning)
    {
        UpdateStartStopLabel();
    }

    private void UpdateParticleCountLabel()
    {
        if (_particleCountLabel == null || _particles == null)
            return;

        int currentCount = _particles.Count;

        if (currentCount == _displayedParticleCount)
            return;

        _displayedParticleCount = currentCount;
        _particleCountLabel.text = $"Particles: {currentCount:N0}";
    }

    private void UpdateStartStopLabel()
    {
        if (_startStopLabel == null)
            return;

        bool running;

        if (_testName == "ParticleLimit")
        {
            running = _testA != null && _testA.IsRunning;
        }
        else
        {
            running = _testB != null && _testB.IsRunning;
        }

        _startStopLabel.text = running ? "Stop" : "Start";
    }
}