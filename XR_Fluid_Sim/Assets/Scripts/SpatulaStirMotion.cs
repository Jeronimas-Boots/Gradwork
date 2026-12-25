using UnityEngine;

public sealed class SpatulaStirMotion : MonoBehaviour
{
    [Header("Stir path (local space)")]
    [SerializeField] private Vector3 stirCenter;
    [SerializeField, Min(0f)] private float radius = 0.15f;
    [SerializeField] private float turnsPerSecond = 0.25f;
    [SerializeField] private float verticalBob = 0.02f;

    [Header("Motion intensity")]
    [SerializeField] private float tiltDegrees = 8f;
    [SerializeField] private float tiltWobble = 5f;

    private Quaternion initialRotation;
    private float startTime;

    private void Awake()
    {
        initialRotation = transform.localRotation;
        startTime = Time.time;
    }

    private void Update()
    {
        float phase = (Time.time - startTime) * turnsPerSecond * Mathf.PI * 2f;

        transform.localPosition = stirCenter + new Vector3(
            Mathf.Cos(phase) * radius,
            Mathf.Sin(phase * 2f) * verticalBob,
            Mathf.Sin(phase) * radius);

        float wobble = Mathf.Sin(phase) * tiltWobble;
        transform.localRotation = initialRotation
            * Quaternion.AngleAxis(phase * Mathf.Rad2Deg, Vector3.up)
            * Quaternion.Euler(tiltDegrees + wobble, 0f, wobble);
    }
}