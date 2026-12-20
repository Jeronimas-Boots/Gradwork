#ifndef FLUID_COMMON_INCLUDED
#define FLUID_COMMON_INCLUDED

#include "Particle.hlsl"

#define FLUID_PI 3.14159265359

StructuredBuffer<uint> cellStart;
StructuredBuffer<uint> cellEnd;
StructuredBuffer<uint> sortedIndices;

float3 gridOrigin;
int3 gridDim;
float cellSize;
float3 wallMin;
float3 wallMax;
uint useWallMirrors;

int GetCellIndex(int3 cell)
{
    return cell.x + gridDim.x * (cell.y + gridDim.y * cell.z);
}

int3 GetParticleCell(float3 position)
{
    int3 cell = (int3)floor((position - gridOrigin) / cellSize);
    return clamp(cell, int3(0, 0, 0), gridDim - int3(1, 1, 1));
}

float Poly6Kernel(float distance, float smoothingRadius)
{
    if (smoothingRadius <= 0.0 || distance < 0.0 || distance >= smoothingRadius)
        return 0.0;

    float smoothingRadius2 = smoothingRadius * smoothingRadius;
    float radius2 = distance * distance;
    float difference = smoothingRadius2 - radius2;
    float smoothingRadius9 = smoothingRadius2 * smoothingRadius2 * smoothingRadius2
        * smoothingRadius * smoothingRadius * smoothingRadius;

    return (315.0 / (64.0 * FLUID_PI * smoothingRadius9))
        * difference * difference * difference;
}

float3 SpikyGradient(float3 displacement, float smoothingRadius)
{
    if (smoothingRadius <= 0.0)
        return float3(0.0, 0.0, 0.0);

    float distance = length(displacement);
    if (distance <= 1e-6 || distance >= smoothingRadius)
        return float3(0.0, 0.0, 0.0);

    float difference = smoothingRadius - distance;
    float smoothingRadius6 = smoothingRadius * smoothingRadius * smoothingRadius
        * smoothingRadius * smoothingRadius * smoothingRadius;
    float scale = (-45.0 / (FLUID_PI * smoothingRadius6))
        * difference * difference / distance;

    // displacement is should be position_i - position_j.
    return scale * displacement;
}

float ViscosityLaplacian(float distance, float smoothingRadius)
{
    if (smoothingRadius <= 0.0 || distance < 0.0 || distance >= smoothingRadius)
        return 0.0;

    float smoothingRadius6 = smoothingRadius * smoothingRadius * smoothingRadius
        * smoothingRadius * smoothingRadius * smoothingRadius;

    return (45.0 / (FLUID_PI * smoothingRadius6)) * (smoothingRadius - distance);
}

int3 GetActiveWallSides(float3 position, float supportRadius)
{
    int3 sides = int3(0, 0, 0);

    if (useWallMirrors == 0 || supportRadius <= 0.0)
        return sides;

    float distanceToMin = position.x - wallMin.x;
    float distanceToMax = wallMax.x - position.x;
    if (distanceToMin <= supportRadius && distanceToMin <= distanceToMax)
        sides.x = -1;
    else if (distanceToMax <= supportRadius)
        sides.x = 1;

    distanceToMin = position.y - wallMin.y;
    distanceToMax = wallMax.y - position.y;
    if (distanceToMin <= supportRadius && distanceToMin <= distanceToMax)
        sides.y = -1;
    else if (distanceToMax <= supportRadius)
        sides.y = 1;

    distanceToMin = position.z - wallMin.z;
    distanceToMax = wallMax.z - position.z;
    if (distanceToMin <= supportRadius && distanceToMin <= distanceToMax)
        sides.z = -1;
    else if (distanceToMax <= supportRadius)
        sides.z = 1;

    return sides;
}

float ComputeMirrorDensity(
    float3 position,
    float3 neighborPosition,
    int3 wallSides,
    float particleMass,
    float smoothingRadius)
{
    if (wallSides.x == 0 && wallSides.y == 0 && wallSides.z == 0)
        return 0.0;

    float density = 0.0;

    // Include single-face and combined corner reflections.
    for (int mask = 1; mask < 8; mask++)
    {
        if (((mask & 1) != 0 && wallSides.x == 0) ||
            ((mask & 2) != 0 && wallSides.y == 0) ||
            ((mask & 4) != 0 && wallSides.z == 0))
        {
            continue;
        }

        float3 mirrorPosition = neighborPosition;

        if ((mask & 1) != 0)
            mirrorPosition.x = wallSides.x < 0
            ? 2.0 * wallMin.x - mirrorPosition.x
            : 2.0 * wallMax.x - mirrorPosition.x;

        if ((mask & 2) != 0)
            mirrorPosition.y = wallSides.y < 0
            ? 2.0 * wallMin.y - mirrorPosition.y
            : 2.0 * wallMax.y - mirrorPosition.y;

        if ((mask & 4) != 0)
            mirrorPosition.z = wallSides.z < 0
            ? 2.0 * wallMin.z - mirrorPosition.z
            : 2.0 * wallMax.z - mirrorPosition.z;

        float distance = length(position - mirrorPosition);
        density += particleMass * Poly6Kernel(distance, smoothingRadius);
    }

    return density;
}

float ComputeParticleDensity(StructuredBuffer<ParticleCore> particles, int particleIndex, int particleCount, float particleMass, float smoothingRadius)
{
    if (particleIndex < 0 || particleIndex >= particleCount ||
        particleMass <= 0.0 || smoothingRadius <= 0.0 ||
        cellSize <= 0.0 || any(gridDim <= 0))
    {
        return 0.0;
    }

    float3 position = particles[particleIndex].position;
    int3 centerCell = GetParticleCell(position);
    int3 wallSides = GetActiveWallSides(position, smoothingRadius);
    int cellReach = (int)ceil(smoothingRadius / cellSize);
    float density = 0.0;

    for (int z = -cellReach; z <= cellReach; z++)
    {
        for (int y = -cellReach; y <= cellReach; y++)
        {
            for (int x = -cellReach; x <= cellReach; x++)
            {
                int3 cell = centerCell + int3(x, y, z);
                if (any(cell < 0) || any(cell >= gridDim))
                    continue;

                int cellIndex = GetCellIndex(cell);
                int start = (int)cellStart[cellIndex];
                int end = (int)cellEnd[cellIndex];

                for (int entry = start; entry < end; entry++)
                {
                    int neighborIndex = (int)sortedIndices[entry];
                    if (neighborIndex < 0 || neighborIndex >= particleCount)
                        continue;

                    ParticleCore neighbor = particles[neighborIndex];
                    float distance = length(position - neighbor.position);

                    density += particleMass * Poly6Kernel(distance, smoothingRadius);
                    density += ComputeMirrorDensity(
                        position,
                        neighbor.position,
                        wallSides,
                        particleMass,
                        smoothingRadius);
                }
            }
        }
    }

    return density;
}

float3 ComputeViscosityAcceleration(StructuredBuffer<ParticleCore> particles, int particleIndex, int particleCount, float particleMass, float kinematicViscosity, float smoothingRadius)
{
    if (particleIndex < 0 || particleIndex >= particleCount ||
        particleMass <= 0.0 || kinematicViscosity <= 0.0 || smoothingRadius <= 0.0 ||
        cellSize <= 0.0 || any(gridDim <= 0))
    {
        return float3(0.0, 0.0, 0.0);
    }

    ParticleCore particle = particles[particleIndex];
    int3 centerCell = GetParticleCell(particle.position);
    int cellReach = (int)ceil(smoothingRadius / cellSize);
    float3 acceleration = float3(0.0, 0.0, 0.0);

    // Kinematic-viscosity SPH acceleration; kinematicViscosity is in m^2/s.
    // a_i = nu * sum_j [m_j * (v_j - v_i) / rho_j * laplacian(W_ij)].
    for (int z = -cellReach; z <= cellReach; z++)
    {
        for (int y = -cellReach; y <= cellReach; y++)
        {
            for (int x = -cellReach; x <= cellReach; x++)
            {
                int3 cell = centerCell + int3(x, y, z);
                if (any(cell < 0) || any(cell >= gridDim))
                    continue;

                int cellIndex = GetCellIndex(cell);
                int start = (int)cellStart[cellIndex];
                int end = (int)cellEnd[cellIndex];

                for (int entry = start; entry < end; entry++)
                {
                    int neighborIndex = (int)sortedIndices[entry];
                    if (neighborIndex < 0 || neighborIndex >= particleCount ||
                        neighborIndex == particleIndex)
                    {
                        continue;
                    }

                    ParticleCore neighbor = particles[neighborIndex];
                    float distance = length(particle.position - neighbor.position);

                    if (distance >= smoothingRadius || neighbor.density <= 1e-6)
                        continue;

                    float laplacian = ViscosityLaplacian(distance, smoothingRadius);
                    acceleration += kinematicViscosity * particleMass
                        * (neighbor.velocity - particle.velocity)
                        * (laplacian / neighbor.density);
                }
            }
        }
    }

    return acceleration;
}

float3 GravityAcceleration(float3 gravity)
{
    return gravity;
}

#endif