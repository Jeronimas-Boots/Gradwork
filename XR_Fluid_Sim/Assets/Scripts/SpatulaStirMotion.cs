using UnityEngine;

public sealed class SpatulaStirMotion : MonoBehaviour
{
    [Header("Stir path (local space)")]
    [SerializeField, Min(0f)] private float radius = 0.15f;
    [SerializeField] private float turnsPerSecond = 0.25f;

    private Vector3 stirCenter;
    private float startTime;

    private void Awake()
    {
        stirCenter = transform.localPosition;
        startTime = Time.time;
    }

    private void Update()
    {
        float phase = (Time.time - startTime) * turnsPerSecond * Mathf.PI * 2f;

        transform.localPosition = stirCenter + new Vector3(
            Mathf.Cos(phase) * radius,
            0f,
            Mathf.Sin(phase) * radius);
    }
}