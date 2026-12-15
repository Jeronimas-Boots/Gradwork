#ifndef NEIGHBOUR_GRID_INCLUDED
#define NEIGHBOUR_GRID_INCLUDED

StructuredBuffer<uint> cellStart;
StructuredBuffer<uint> cellEnd;
StructuredBuffer<uint> sortedIndices;

uint3 gridDim;
float cellSize;
float3 gridOrigin;

struct NeighbourIterator
{
    int3 center;
    int3 offset;
    uint cursor;
    uint end;
};

NeighbourIterator InitNeighbourIterator(float3 position)
{
    NeighbourIterator iterator;
    iterator.center = (int3)floor((position - gridOrigin) / cellSize);
    iterator.center = clamp(iterator.center, int3(0, 0, 0), (int3)gridDim - 1);
    iterator.offset = int3(-1, -1, -1);
    iterator.cursor = 0;
    iterator.end = 0;
    return iterator;
}

bool NextNeighbour(inout NeighbourIterator iterator, out uint particleIndex)
{
    if (iterator.cursor < iterator.end)
    {
        particleIndex = sortedIndices[iterator.cursor++];
        return true;
    }

    for (int attempt = 0; attempt < 27; attempt++)
    {
        if (iterator.offset.z > 1)
            break;

        int3 cell = iterator.center + iterator.offset;

        iterator.offset.x++;
        if (iterator.offset.x > 1)
        {
            iterator.offset.x = -1;
            iterator.offset.y++;

            if (iterator.offset.y > 1)
            {
                iterator.offset.y = -1;
                iterator.offset.z++;
            }
        }

        if (cell.x < 0 || cell.y < 0 || cell.z < 0 ||
            cell.x >= (int)gridDim.x ||
            cell.y >= (int)gridDim.y ||
            cell.z >= (int)gridDim.z)
            continue;

        uint3 cellCoord = (uint3)cell;
        uint cellIndex = cellCoord.x +
            gridDim.x * (cellCoord.y + gridDim.y * cellCoord.z);

        iterator.cursor = cellStart[cellIndex];
        iterator.end = cellEnd[cellIndex];

        if (iterator.cursor < iterator.end)
        {
            particleIndex = sortedIndices[iterator.cursor++];
            return true;
        }
    }

    particleIndex = 0;
    return false;
}

#endif