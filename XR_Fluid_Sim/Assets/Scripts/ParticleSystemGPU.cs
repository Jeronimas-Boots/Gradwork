using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

[StructLayout(LayoutKind.Sequential)]
public struct ParticleCore
{
    public Vector3 position;
    public float density;
    public Vector3 velocity;
    public uint cell;
}

public class ParticleSystemGPU : MonoBehaviour
{
    public const int CoreStride = 32;
    private const int _groupSize = 64;

    [Header("Spawn")]
    [SerializeField] private ComputeShader _spawnShader;
    [SerializeField, Min(1)] private int _particleCount = 20000;
    [SerializeField, Min(0.001f)] private float _particleSpacing = 0.01f;
    [SerializeField, Min(0)] private int _footprintWidth = 0;

    [Header("Boundary")]
    [SerializeField] private ComputeShader _boundaryShader;
    [SerializeField] private bool _confineParticles = true;
    [SerializeField] private Vector3 _boundaryCenterOffset = Vector3.zero;
    [SerializeField] private Vector3 _boundarySize = Vector3.one;
    [SerializeField, Range(0f, 1f)] private float _boundaryRestitution = 1f;

    [Header("Debug (editor only)")]
    [SerializeField] private bool _drawGizmos = true;
    [SerializeField, Min(1)] private int _maxGizmoPoints = 4000;

    public ComputeBuffer Core { get; private set; }
    public int Count => _particleCount;
    public float Spacing => _particleSpacing;

    public long CoreBytes => (long)_particleCount * CoreStride;

    public event Action<int> Reinitialized;

    private Vector3[] _debugPoints;
    private ComputeShader _cachedBoundaryShader;
    private int _boundaryKernel = -1;

    public Vector3 BoundaryMin =>
    transform.position + _boundaryCenterOffset - _boundarySize * 0.5f;
    public Vector3 BoundarySize => _boundarySize;

    void OnEnable() => Initialize(_particleCount);
    void OnDisable() => Release();

    public bool ConfineParticles => _confineParticles;
    public float BoundaryRestitution => Mathf.Clamp01(_boundaryRestitution);

    public Vector3 ConfinementMin
    {
        get
        {
            float radius = Mathf.Max(0f, _particleSpacing * 0.4f);
            Vector3 halfSize = Vector3.Max(_boundarySize * 0.5f, Vector3.one * radius);
            Vector3 center = transform.position + _boundaryCenterOffset;
            return center - halfSize + Vector3.one * radius;
        }
    }

    public Vector3 ConfinementMax
    {
        get
        {
            float radius = Mathf.Max(0f, _particleSpacing * 0.4f);
            Vector3 halfSize = Vector3.Max(_boundarySize * 0.5f, Vector3.one * radius);
            Vector3 center = transform.position + _boundaryCenterOffset;
            return center + halfSize - Vector3.one * radius;
        }
    }

    //void LateUpdate() => ApplyBoundary();

    public void Initialize(int count)
    {
        Release();
        _particleCount = count;

        Debug.Assert(Marshal.SizeOf<ParticleCore>() == CoreStride, "ParticleCore does not match the 32-byte HLSL layout");
        Debug.Assert(Marshal.SizeOf<WcsphData>() == WcsphData.Stride, "WcsphData does not match the 16-byte HLSL layout");

        Core = new ComputeBuffer(_particleCount, CoreStride);
        Spawn();

#if UNITY_EDITOR
        CaptureSnapshot();
#endif
        Reinitialized?.Invoke(_particleCount);
    }

    void Spawn()
    {
        int width = _footprintWidth > 0
            ? _footprintWidth
            : Mathf.Max(1, Mathf.RoundToInt(Mathf.Pow(_particleCount, 1f / 3f)));

        int kernel = _spawnShader.FindKernel("Spawn");
        _spawnShader.SetBuffer(kernel, "particles", Core);
        _spawnShader.SetInt("count", _particleCount);
        _spawnShader.SetInt("width", width);
        _spawnShader.SetFloat("spacing", _particleSpacing);
        _spawnShader.SetVector("origin", transform.position);
        _spawnShader.Dispatch(kernel, Mathf.CeilToInt(_particleCount / (float)_groupSize), 1, 1);
    }

    /// Keeps particles inside the cuboid. Call after the solver updates particle positions.
    public void ApplyBoundary()
    {
        if (!_confineParticles || Core == null || _boundaryShader == null || _particleCount <= 0)
            return;

        if (_cachedBoundaryShader != _boundaryShader)
        {
            _cachedBoundaryShader = _boundaryShader;
            _boundaryKernel = _boundaryShader.FindKernel("Constrain");
        }

        Vector3 min = ConfinementMin;
        Vector3 max = ConfinementMax;

        _boundaryShader.SetBuffer(_boundaryKernel, "particles", Core);
        _boundaryShader.SetInt("count", _particleCount);
        _boundaryShader.SetVector("boundsMin", min);
        _boundaryShader.SetVector("boundsMax", max);
        _boundaryShader.SetFloat("restitution", Mathf.Clamp01(_boundaryRestitution));
        _boundaryShader.Dispatch(
            _boundaryKernel,
            Mathf.CeilToInt(_particleCount / (float)_groupSize),
            1,
            1);
    }

    void Release()
    {
        Core?.Release();
        Core = null;
    }

    /// Reads the buffer back once, logs bounds / invalid values and stores a sample of
    /// positions for the Scene-view gizmos. Debug only: the readback is synchronous,
    /// so never call this inside the simulation loop.
    [ContextMenu("Capture debug snapshot")]
    public void CaptureSnapshot()
    {
        if (Core == null) { Debug.LogWarning("No particle buffer yet. Enter Play mode first."); return; }

        var data = new ParticleCore[_particleCount];
        Core.GetData(data);

        Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
        int invalid = 0;
        int step = Mathf.Max(1, _particleCount / _maxGizmoPoints);
        var sample = new List<Vector3>();

        for (int i = 0; i < data.Length; i++)
        {
            Vector3 p = data[i].position;
            if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z)) { invalid++; continue; }
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
            if (i % step == 0) sample.Add(p);
        }

        _debugPoints = sample.ToArray();
        Debug.Log($"[ParticleSystemGPU] {_particleCount} particles, {invalid} invalid | " +
                  $"min {min} max {max} | block size {max - min} | shared buffer {CoreBytes / 1024f:F0} KB");
    }

    void OnDrawGizmos()
    {
        if (_confineParticles)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(transform.position + _boundaryCenterOffset, _boundarySize);
        }

        if (!_drawGizmos || _debugPoints == null) return;
        Gizmos.color = Color.cyan;
        float r = _particleSpacing * 0.4f;
        foreach (var p in _debugPoints) Gizmos.DrawSphere(p, r);
    }
}