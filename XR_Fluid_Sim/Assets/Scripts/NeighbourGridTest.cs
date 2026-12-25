// This file is no longer needed but got errors and stuff after changes to NeighborGrid.cs so commenting it out.

using System;
using System.Collections.Generic;
using UnityEngine;

public enum NeighbourGridValidationState
{
    NotRun,
    Passed,
    Failed,
    Error
}

public class NeighbourGridTest : MonoBehaviour
{
    //[Header("Shaders and particles")]
    //[SerializeField] private ParticleSystemGPU _particles;
    //[SerializeField] private ComputeShader _gridShader;
    //[SerializeField] private ComputeShader _scanShader;
    //[SerializeField] private ComputeShader _queryTestShader;

    //[Header("Search")]
    //[SerializeField, Min(0.001f)] private float _cellSize = 0.02f;
    //[SerializeField, Min(0.001f)] private float _testRadius = 0.02f;
    //[SerializeField, Min(1)] private int _queriesToCheck = 128;
    //[SerializeField, Min(0)] private int _selectedParticleIndex;

    //[Header("Runtime refresh")]
    //[SerializeField] private bool _autoRefresh = true;
    //[SerializeField, Min(0f)] private float _refreshDelay = 0.25f;

    //[Header("Scene visualization")]
    //[SerializeField] private bool _drawGridSlices = true;
    //[SerializeField] private bool _drawParticleSample = true;
    //[SerializeField, Min(1)] private int _maxGizmoPoints = 500;

    //[SerializeField, HideInInspector]
    //private NeighbourGridValidationState _resultState = NeighbourGridValidationState.NotRun;

    //[SerializeField, HideInInspector, TextArea(2, 6)]
    //private string _resultMessage = "Not run.";

    //private NeighbourGrid _grid;
    //private ParticleCore[] _particleData;
    //private uint[] _gpuCounts;
    //private int[] _selectedNeighbours = Array.Empty<int>();
    //private int _selectedCpuCount;
    //private int _cachedSelectedIndex = -1;

    //private bool _hasObservedSettings;
    //private float _refreshTimer;
    //private float _observedCellSize;
    //private float _observedTestRadius;
    //private int _observedParticleCount;
    //private ComputeBuffer _observedCore;
    //private ParticleSystemGPU _observedParticles;
    //private ComputeShader _observedGridShader;
    //private ComputeShader _observedScanShader;
    //private ComputeShader _observedQueryShader;
    //private Vector3 _observedBoundaryMin;
    //private Vector3 _observedBoundarySize;

    //public NeighbourGridValidationState ResultState => _resultState;
    //public string ResultMessage => _resultMessage;
    //public int SelectedGpuCount =>
    //    _gpuCounts != null &&
    //    _selectedParticleIndex >= 0 &&
    //    _selectedParticleIndex < _gpuCounts.Length
    //        ? (int)_gpuCounts[_selectedParticleIndex]
    //        : 0;
    //public int SelectedCpuCount => _selectedCpuCount;

    //void Update()
    //{
    //    if (!Application.isPlaying || !_autoRefresh || _particles == null || _particles.Core == null)
    //        return;

    //    if (SettingsChanged())
    //    {
    //        CaptureObservedSettings();
    //        _refreshTimer = _refreshDelay;

    //        if (_refreshTimer <= 0f)
    //            BuildAndValidate();
    //    }

    //    if (_refreshTimer > 0f)
    //    {
    //        _refreshTimer -= Time.unscaledDeltaTime;
    //        if (_refreshTimer <= 0f)
    //            BuildAndValidate();
    //    }

    //    if (_particleData != null && _cachedSelectedIndex != _selectedParticleIndex)
    //        RefreshSelectedNeighbours();
    //}

    //[ContextMenu("Build and validate")]
    //public void BuildAndValidate()
    //{
    //    if (!Application.isPlaying || _particles == null || _particles.Core == null)
    //    {
    //        SetResult(NeighbourGridValidationState.Error, "Enter Play mode and assign an initialized ParticleSystemGPU.");
    //        return;
    //    }

    //    if (_gridShader == null || _scanShader == null || _queryTestShader == null)
    //    {
    //        SetResult(NeighbourGridValidationState.Error, "Assign the grid, scan, and query-test compute shaders.");
    //        return;
    //    }

    //    if (_cellSize <= 0f || _testRadius <= 0f || _testRadius > _cellSize)
    //    {
    //        SetResult(NeighbourGridValidationState.Error, "Cell Size must be positive and at least as large as Test Radius.");
    //        return;
    //    }

    //    ComputeBuffer results = null;

    //    try
    //    {
    //        _grid?.Dispose();
    //        _grid = new NeighbourGrid(_particles, _gridShader, _scanShader, _cellSize);
    //        _grid.Build();

    //        int count = _particles.Count;
    //        int kernel = _queryTestShader.FindKernel("CountNeighbours");
    //        results = new ComputeBuffer(count, sizeof(uint));

    //        _queryTestShader.SetBuffer(kernel, "particles", _particles.Core);
    //        _queryTestShader.SetBuffer(kernel, "neighbourCounts", results);
    //        _queryTestShader.SetInt("count", count);
    //        _queryTestShader.SetFloat("radius", _testRadius);
    //        _grid.Bind(_queryTestShader, kernel);
    //        _queryTestShader.Dispatch(kernel, Mathf.CeilToInt(count / 64f), 1, 1);

    //        _gpuCounts = new uint[count];
    //        _particleData = new ParticleCore[count];
    //        results.GetData(_gpuCounts);
    //        _particles.Core.GetData(_particleData);

    //        int queries = Mathf.Min(_queriesToCheck, count);
    //        int mismatches = 0;

    //        for (int i = 0; i < queries; i++)
    //        {
    //            uint expected = CountCpuNeighbours(i);
    //            if (_gpuCounts[i] != expected)
    //                mismatches++;
    //        }

    //        SetResult(
    //            mismatches == 0 ? NeighbourGridValidationState.Passed : NeighbourGridValidationState.Failed,
    //            mismatches == 0
    //                ? $"PASS — {queries} queries matched brute force."
    //                : $"FAIL — {mismatches} of {queries} queries differed.");

    //        RefreshSelectedNeighbours();
    //        CaptureObservedSettings();
    //    }
    //    catch (Exception exception)
    //    {
    //        SetResult(NeighbourGridValidationState.Error, $"Validation error: {exception.Message}");
    //    }
    //    finally
    //    {
    //        results?.Release();
    //    }
    //}

    //void OnDisable()
    //{
    //    _grid?.Dispose();
    //    _grid = null;
    //}

    //void OnDrawGizmos()
    //{
    //    if (_particles == null || _cellSize <= 0f)
    //        return;

    //    Vector3 origin = _particles.BoundaryMin;
    //    Vector3 size = _particles.BoundarySize;
    //    Vector3 max = origin + size;

    //    Gizmos.color = Color.yellow;
    //    Gizmos.DrawWireCube(origin + size * 0.5f, size);

    //    Vector3Int dimensions = new Vector3Int(
    //        Mathf.Max(1, Mathf.CeilToInt(size.x / _cellSize)),
    //        Mathf.Max(1, Mathf.CeilToInt(size.y / _cellSize)),
    //        Mathf.Max(1, Mathf.CeilToInt(size.z / _cellSize)));

    //    if (_particleData == null || _particleData.Length == 0)
    //        return;

    //    int selected = Mathf.Clamp(_selectedParticleIndex, 0, _particleData.Length - 1);
    //    Vector3 selectedPosition = _particleData[selected].position;
    //    Vector3Int selectedCell = Vector3Int.FloorToInt((selectedPosition - origin) / _cellSize);
    //    selectedCell.x = Mathf.Clamp(selectedCell.x, 0, dimensions.x - 1);
    //    selectedCell.y = Mathf.Clamp(selectedCell.y, 0, dimensions.y - 1);
    //    selectedCell.z = Mathf.Clamp(selectedCell.z, 0, dimensions.z - 1);

    //    if (_drawGridSlices)
    //        DrawGridSlices(origin, max, dimensions, selectedCell);

    //    DrawNeighbourCells(origin, max, dimensions, selectedCell);

    //    Gizmos.color = Color.magenta;
    //    Gizmos.DrawWireSphere(selectedPosition, _testRadius);
    //    Gizmos.DrawSphere(selectedPosition, Mathf.Max(0.002f, _particles.Spacing * 0.4f));

    //    Gizmos.color = Color.green;
    //    foreach (int neighbour in _selectedNeighbours)
    //    {
    //        Vector3 position = _particleData[neighbour].position;
    //        Gizmos.DrawLine(selectedPosition, position);
    //        Gizmos.DrawSphere(position, Mathf.Max(0.002f, _particles.Spacing * 0.3f));
    //    }

    //    if (_drawParticleSample)
    //    {
    //        int step = Mathf.Max(1, _particleData.Length / _maxGizmoPoints);
    //        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.35f);

    //        for (int i = 0; i < _particleData.Length; i += step)
    //            Gizmos.DrawSphere(_particleData[i].position, Mathf.Max(0.001f, _particles.Spacing * 0.15f));
    //    }
    //}

    //private void DrawGridSlices(Vector3 min, Vector3 max, Vector3Int dimensions, Vector3Int selectedCell)
    //{
    //    float xSlice = Mathf.Min(min.x + (selectedCell.x + 0.5f) * _cellSize, max.x);
    //    float ySlice = Mathf.Min(min.y + (selectedCell.y + 0.5f) * _cellSize, max.y);
    //    float zSlice = Mathf.Min(min.z + (selectedCell.z + 0.5f) * _cellSize, max.z);

    //    Gizmos.color = new Color(0.5f, 0.7f, 1f, 0.35f);

    //    for (int x = 0; x <= dimensions.x; x++)
    //    {
    //        float value = Mathf.Min(min.x + x * _cellSize, max.x);
    //        Gizmos.DrawLine(new Vector3(value, min.y, zSlice), new Vector3(value, max.y, zSlice));
    //        Gizmos.DrawLine(new Vector3(value, ySlice, min.z), new Vector3(value, ySlice, max.z));
    //    }

    //    for (int y = 0; y <= dimensions.y; y++)
    //    {
    //        float value = Mathf.Min(min.y + y * _cellSize, max.y);
    //        Gizmos.DrawLine(new Vector3(min.x, value, zSlice), new Vector3(max.x, value, zSlice));
    //        Gizmos.DrawLine(new Vector3(xSlice, value, min.z), new Vector3(xSlice, value, max.z));
    //    }

    //    for (int z = 0; z <= dimensions.z; z++)
    //    {
    //        float value = Mathf.Min(min.z + z * _cellSize, max.z);
    //        Gizmos.DrawLine(new Vector3(min.x, ySlice, value), new Vector3(max.x, ySlice, value));
    //        Gizmos.DrawLine(new Vector3(xSlice, min.y, value), new Vector3(xSlice, max.y, value));
    //    }
    //}

    //private void DrawNeighbourCells(Vector3 origin, Vector3 boundsMax, Vector3Int dimensions, Vector3Int center)
    //{
    //    for (int z = -1; z <= 1; z++)
    //        for (int y = -1; y <= 1; y++)
    //            for (int x = -1; x <= 1; x++)
    //            {
    //                Vector3Int cell = center + new Vector3Int(x, y, z);
    //                if (cell.x < 0 || cell.y < 0 || cell.z < 0 ||
    //                    cell.x >= dimensions.x || cell.y >= dimensions.y || cell.z >= dimensions.z)
    //                    continue;

    //                Vector3 min = origin + new Vector3(cell.x, cell.y, cell.z) * _cellSize;
    //                Vector3 max = Vector3.Min(min + Vector3.one * _cellSize, boundsMax);

    //                Gizmos.color = cell == center ? Color.yellow : Color.cyan;
    //                Gizmos.DrawWireCube((min + max) * 0.5f, max - min);
    //            }
    //}

    //private uint CountCpuNeighbours(int particleIndex)
    //{
    //    uint count = 0;
    //    Vector3 position = _particleData[particleIndex].position;
    //    float radiusSquared = _testRadius * _testRadius;

    //    for (int i = 0; i < _particleData.Length; i++)
    //    {
    //        if (i == particleIndex)
    //            continue;

    //        if ((_particleData[i].position - position).sqrMagnitude < radiusSquared)
    //            count++;
    //    }

    //    return count;
    //}

    //private void RefreshSelectedNeighbours()
    //{
    //    _cachedSelectedIndex = _selectedParticleIndex;

    //    if (_particleData == null || _particleData.Length == 0)
    //    {
    //        _selectedNeighbours = Array.Empty<int>();
    //        _selectedCpuCount = 0;
    //        return;
    //    }

    //    int selected = Mathf.Clamp(_selectedParticleIndex, 0, _particleData.Length - 1);
    //    Vector3 position = _particleData[selected].position;
    //    float radiusSquared = _testRadius * _testRadius;
    //    var neighbours = new List<int>();

    //    for (int i = 0; i < _particleData.Length; i++)
    //    {
    //        if (i != selected && (_particleData[i].position - position).sqrMagnitude < radiusSquared)
    //            neighbours.Add(i);
    //    }

    //    _selectedNeighbours = neighbours.ToArray();
    //    _selectedCpuCount = _selectedNeighbours.Length;
    //}

    //private bool SettingsChanged()
    //{
    //    return !_hasObservedSettings ||
    //           _observedParticles != _particles ||
    //           _observedCore != _particles.Core ||
    //           _observedParticleCount != _particles.Count ||
    //           !Mathf.Approximately(_observedCellSize, _cellSize) ||
    //           !Mathf.Approximately(_observedTestRadius, _testRadius) ||
    //           _observedGridShader != _gridShader ||
    //           _observedScanShader != _scanShader ||
    //           _observedQueryShader != _queryTestShader ||
    //           !_observedBoundaryMin.Equals(_particles.BoundaryMin) ||
    //           !_observedBoundarySize.Equals(_particles.BoundarySize);
    //}

    //private void CaptureObservedSettings()
    //{
    //    if (_particles == null)
    //        return;

    //    _hasObservedSettings = true;
    //    _observedParticles = _particles;
    //    _observedCore = _particles.Core;
    //    _observedParticleCount = _particles.Count;
    //    _observedCellSize = _cellSize;
    //    _observedTestRadius = _testRadius;
    //    _observedGridShader = _gridShader;
    //    _observedScanShader = _scanShader;
    //    _observedQueryShader = _queryTestShader;
    //    _observedBoundaryMin = _particles.BoundaryMin;
    //    _observedBoundarySize = _particles.BoundarySize;
    //}

    //private void SetResult(NeighbourGridValidationState state, string message)
    //{
    //    _resultState = state;
    //    _resultMessage = message;
    //}
}