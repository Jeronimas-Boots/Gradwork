using UnityEngine;

public class ImpactMotion : MonoBehaviour
{
    [Header("Impact path (local space)")]
    [SerializeField] private Vector3 _impactLocalPosition;
    [SerializeField, Range(0.05f, 0.5f)] private float _impactFraction = 0.25f;

    private Vector3 _restLocalPosition;
    private float _cyclesPerSecond;
    private bool _isRunning;

    private void Awake()
    {
        _restLocalPosition = transform.localPosition;
    }

    public void Begin(float cyclesPerSecond)
    {
        _cyclesPerSecond = Mathf.Max(0.01f, cyclesPerSecond);
        _isRunning = true;
    }

    public void Stop()
    {
        _isRunning = false;
        transform.localPosition = _restLocalPosition;
    }

    private void Update()
    {
        if (!_isRunning)
            return;

        float phase = Mathf.Repeat(Time.time * _cyclesPerSecond, 1f);
        float progress;

        if (phase < _impactFraction)
        {
            progress = phase / _impactFraction;
        }
        else
        {
            progress = (1f - phase) / (1f - _impactFraction);
        }

        progress = Mathf.SmoothStep(0f, 1f, progress);
        transform.localPosition = Vector3.Lerp(
            _restLocalPosition,
            _impactLocalPosition,
            progress);
    }
}
