using UnityEngine;

public sealed class SpatulaStirMotion : MonoBehaviour
{
    [Header("Stir path (local space)")]
    [SerializeField, Min(0f)] private float radius = 0.15f;
    [SerializeField] private float turnsPerSecond = 0.25f;
    [SerializeField] private bool _startOnAwake;

    private Vector3 stirCenter;
    private float startTime;
    private bool _isRunning;

    private void Awake()
    {
        stirCenter = transform.localPosition;
        startTime = Time.time;
        _isRunning = _startOnAwake;
    }

    public void Begin()
    {
        startTime = Time.time;
        _isRunning = true;
    }

    public void Stop()
    {
        _isRunning = false;
        transform.localPosition = stirCenter;
    }

    private void Update()
    {
        if (!_isRunning)
            return;

        float phase =
            (Time.time - startTime) * turnsPerSecond * Mathf.PI * 2f;

        transform.localPosition = stirCenter + new Vector3(
            Mathf.Cos(phase) * radius,
            0f,
            Mathf.Sin(phase) * radius);
    }

    public void SetTurnsPerSecond(float speed)
    {
        turnsPerSecond = Mathf.Max(0f, speed);
    }
}