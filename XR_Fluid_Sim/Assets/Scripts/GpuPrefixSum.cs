using UnityEngine;

public sealed class GpuPrefixSum
{
    private const int _groupSize = 256;

    private readonly ComputeShader _shader;
    private readonly int _scanBlocksKernel;
    private readonly int _scanBlockSumsKernel;
    private readonly int _addOffsetsKernel;

    private ComputeBuffer _blockSums;
    private ComputeBuffer _blockOffsets;
    private int _allocatedBlockCount;

    public GpuPrefixSum(ComputeShader shader)
    {
        _shader = shader;
        _scanBlocksKernel = _shader.FindKernel("ScanBlocks");
        _scanBlockSumsKernel = _shader.FindKernel("ScanBlockSums");
        _addOffsetsKernel = _shader.FindKernel("AddOffsets");
    }

    public void Scan(
        ComputeBuffer counts,
        ComputeBuffer starts,
        ComputeBuffer ends,
        ComputeBuffer cursors,
        int elementCount)
    {
        int blockCount = Mathf.CeilToInt(elementCount / (float)_groupSize);
        Allocate(blockCount);

        _shader.SetInt("elementCount", elementCount);
        _shader.SetInt("blockCount", blockCount);
        _shader.SetBuffer(_scanBlocksKernel, "cellCounts", counts);
        _shader.SetBuffer(_scanBlocksKernel, "cellStart", starts);
        _shader.SetBuffer(_scanBlocksKernel, "blockSums", _blockSums);
        _shader.Dispatch(_scanBlocksKernel, blockCount, 1, 1);

        _shader.SetBuffer(_scanBlockSumsKernel, "blockSums", _blockSums);
        _shader.SetBuffer(_scanBlockSumsKernel, "blockOffsets", _blockOffsets);
        _shader.Dispatch(_scanBlockSumsKernel, 1, 1, 1);

        _shader.SetBuffer(_addOffsetsKernel, "cellCounts", counts);
        _shader.SetBuffer(_addOffsetsKernel, "cellStart", starts);
        _shader.SetBuffer(_addOffsetsKernel, "cellEnd", ends);
        _shader.SetBuffer(_addOffsetsKernel, "cellCursor", cursors);
        _shader.SetBuffer(_addOffsetsKernel, "blockOffsets", _blockOffsets);
        _shader.Dispatch(_addOffsetsKernel, blockCount, 1, 1);
    }

    private void Allocate(int blockCount)
    {
        if (_allocatedBlockCount == blockCount)
            return;

        _blockSums?.Release();
        _blockOffsets?.Release();

        _blockSums = new ComputeBuffer(blockCount, sizeof(uint));
        _blockOffsets = new ComputeBuffer(blockCount, sizeof(uint));
        _allocatedBlockCount = blockCount;
    }

    public void Dispose()
    {
        _blockSums?.Release();
        _blockOffsets?.Release();
        _blockSums = null;
        _blockOffsets = null;
        _allocatedBlockCount = 0;
    }
}