using System;
using UnityEngine;

public sealed class NeighbourGrid : IDisposable
{
    private const int _cellGroupSize = 256;
    private const int _particleGroupSize = 64;

    private readonly ParticleSystemGPU _particles;
    private readonly ComputeShader _gridShader;
    private readonly int _clearKernel;
    private readonly int _countKernel;
    private readonly int _scatterKernel;
    private readonly float _cellSize;
    private readonly GpuPrefixSum _prefixSum;
    private readonly FluidBox _fluidBox;

    private ComputeBuffer _cellCounts;
    private ComputeBuffer _cellStart;
    private ComputeBuffer _cellEnd;
    private ComputeBuffer _cellCursor;
    private ComputeBuffer _sortedIndices;

    private int _allocatedCellCount;
    private int _allocatedParticleCount;
    private Vector3 _gridOrigin;
    private Vector3Int _gridDim;

    public ComputeBuffer CellStart => _cellStart;
    public ComputeBuffer CellEnd => _cellEnd;
    public ComputeBuffer SortedIndices => _sortedIndices;


    public NeighbourGrid(ParticleSystemGPU particles, ComputeShader gridShader, ComputeShader scanShader, float cellSize, FluidBox fluidBox)
    {
        _particles = particles;
        _gridShader = gridShader;
        _cellSize = Mathf.Max(cellSize, 0.0001f);
        _fluidBox = fluidBox;

        _clearKernel = _gridShader.FindKernel("ClearCells");
        _countKernel = _gridShader.FindKernel("CountParticles");
        _scatterKernel = _gridShader.FindKernel("Scatter");
        _prefixSum = new GpuPrefixSum(scanShader);
    }

    public void Build()
    {
        if (_particles.Core == null || _particles.Count <= 0)
            throw new InvalidOperationException("The particle buffer must be initialized before building the grid.");

        Vector3 min = _particles.BoundaryMin;
        Vector3 max = min + _particles.BoundarySize;

        if (_fluidBox != null)
        {
            min = Vector3.Min(min, _fluidBox.WorldBoundsMin);
            max = Vector3.Max(max, _fluidBox.WorldBoundsMax);
        }

        _gridOrigin = min;
        Vector3 size = max - min;

        _gridDim = new Vector3Int(
            Mathf.Max(1, Mathf.CeilToInt(size.x / _cellSize)),
            Mathf.Max(1, Mathf.CeilToInt(size.y / _cellSize)),
            Mathf.Max(1, Mathf.CeilToInt(size.z / _cellSize)));

        int cellCount = _gridDim.x * _gridDim.y * _gridDim.z;
        Allocate(cellCount, _particles.Count);

        _gridShader.SetInt("cellCount", cellCount);
        _gridShader.SetBuffer(_clearKernel, "cellCounts", _cellCounts);
        _gridShader.Dispatch(_clearKernel, Mathf.CeilToInt(cellCount / (float)_cellGroupSize), 1, 1);

        _gridShader.SetInt("count", _particles.Count);
        _gridShader.SetFloat("cellSize", _cellSize);
        _gridShader.SetVector("gridOrigin", _gridOrigin);
        _gridShader.SetInts("gridDim", _gridDim.x, _gridDim.y, _gridDim.z);
        _gridShader.SetBuffer(_countKernel, "particles", _particles.Core);
        _gridShader.SetBuffer(_countKernel, "cellCounts", _cellCounts);
        _gridShader.Dispatch(_countKernel, Mathf.CeilToInt(_particles.Count / (float)_particleGroupSize), 1, 1);

        _prefixSum.Scan(_cellCounts, _cellStart, _cellEnd, _cellCursor, cellCount);

        _gridShader.SetBuffer(_scatterKernel, "particles", _particles.Core);
        _gridShader.SetBuffer(_scatterKernel, "cellCursor", _cellCursor);
        _gridShader.SetBuffer(_scatterKernel, "sortedIndices", _sortedIndices);
        _gridShader.Dispatch(_scatterKernel, Mathf.CeilToInt(_particles.Count / (float)_particleGroupSize), 1, 1);
    }

    public void Bind(ComputeShader shader, int kernel)
    {
        if (_cellStart == null)
            throw new InvalidOperationException("Build the neighbor grid before binding it.");

        shader.SetBuffer(kernel, "cellStart", _cellStart);
        shader.SetBuffer(kernel, "cellEnd", _cellEnd);
        shader.SetBuffer(kernel, "sortedIndices", _sortedIndices);
        shader.SetVector("gridOrigin", _gridOrigin);
        shader.SetInts("gridDim", _gridDim.x, _gridDim.y, _gridDim.z);
        shader.SetFloat("cellSize", _cellSize);
    }

    private void Allocate(int cellCount, int particleCount)
    {
        if (_allocatedCellCount == cellCount && _allocatedParticleCount == particleCount)
            return;

        ReleaseBuffers();

        _cellCounts = new ComputeBuffer(cellCount, sizeof(uint));
        _cellStart = new ComputeBuffer(cellCount, sizeof(uint));
        _cellEnd = new ComputeBuffer(cellCount, sizeof(uint));
        _cellCursor = new ComputeBuffer(cellCount, sizeof(uint));
        _sortedIndices = new ComputeBuffer(particleCount, sizeof(uint));

        _allocatedCellCount = cellCount;
        _allocatedParticleCount = particleCount;
    }

    private void ReleaseBuffers()
    {
        _cellCounts?.Release();
        _cellStart?.Release();
        _cellEnd?.Release();
        _cellCursor?.Release();
        _sortedIndices?.Release();

        _cellCounts = null;
        _cellStart = null;
        _cellEnd = null;
        _cellCursor = null;
        _sortedIndices = null;

        _allocatedCellCount = 0;
        _allocatedParticleCount = 0;
    }

    public void Dispose()
    {
        ReleaseBuffers();
        _prefixSum.Dispose();
    }
}
