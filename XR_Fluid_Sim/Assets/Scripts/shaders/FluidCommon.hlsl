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
float4x4 boxWorldToLocal;
float4x4 boxLocalToWorld;
float3 boxInnerSize;
float boxParticleRadius;
uint useFluidBox;

Texture3D<float> spatulaSdf;
SamplerState sampler_linear_clamp;

float4x4 spatulaWorldToLocal;
float3 spatulaSdfCenter;
float3 spatulaSdfSize;
float spatulaParticleRadius;
uint useSpatulaSdf;

bool ResolveSpatulaCollision(inout float3 worldPosition)
{
    if (useSpatulaSdf == 0 || any(spatulaSdfSize <= 0.0))
        return false;

    float3 localPosition =
        mul(spatulaWorldToLocal, float4(worldPosition, 1.0)).xyz;
    float3 uv = (localPosition - spatulaSdfCenter) / spatulaSdfSize + 0.5;

    if (any(uv < 0.0) || any(uv > 1.0))
        return false;

    uint width, height, depth;
    spatulaSdf.GetDimensions(width, height, depth);
    float3 texel = 1.0 / float3(width, height, depth);

    float distanceLocal = spatulaSdf.SampleLevel(sampler_linear_clamp, uv, 0);
    float3 gradientLocal;
    gradientLocal.x =
        (spatulaSdf.SampleLevel(sampler_linear_clamp, uv + float3(texel.x, 0, 0), 0)
       - spatulaSdf.SampleLevel(sampler_linear_clamp, uv - float3(texel.x, 0, 0), 0))
        / (2.0 * spatulaSdfSize.x / width);
    gradientLocal.y =
        (spatulaSdf.SampleLevel(sampler_linear_clamp, uv + float3(0, texel.y, 0), 0)
       - spatulaSdf.SampleLevel(sampler_linear_clamp, uv - float3(0, texel.y, 0), 0))
        / (2.0 * spatulaSdfSize.y / height);
    gradientLocal.z =
        (spatulaSdf.SampleLevel(sampler_linear_clamp, uv + float3(0, 0, texel.z), 0)
       - spatulaSdf.SampleLevel(sampler_linear_clamp, uv - float3(0, 0, texel.z), 0))
        / (2.0 * spatulaSdfSize.z / depth);

    float3 gradientWorld =
        mul(transpose((float3x3) spatulaWorldToLocal), gradientLocal);
    float gradientLength = length(gradientWorld);
    if (gradientLength <= 1e-6)
        return false;

    float signedDistanceWorld = distanceLocal / gradientLength;
    if (signedDistanceWorld >= spatulaParticleRadius)
        return false;

    worldPosition += (gradientWorld / gradientLength)
        * (spatulaParticleRadius - signedDistanceWorld);
    return true;
}

float3 MirrorPosition(float3 position, int3 wallSides, int mask)
{
    if (useFluidBox != 0)
    {
        float3 local = mul(boxWorldToLocal, float4(position, 1.0)).xyz;
        float3 halfSize = boxInnerSize * 0.5;

        if ((mask & 1) != 0)
            local.x = wallSides.x < 0 ? -2.0 * halfSize.x - local.x
                                      : 2.0 * halfSize.x - local.x;
        if ((mask & 2) != 0)
            local.y = -2.0 * halfSize.y - local.y;
        if ((mask & 4) != 0)
            local.z = wallSides.z < 0 ? -2.0 * halfSize.z - local.z
                                      : 2.0 * halfSize.z - local.z;

        return mul(boxLocalToWorld, float4(local, 1.0)).xyz;
    }

    if ((mask & 1) != 0)
        position.x = wallSides.x < 0 ? 2.0 * wallMin.x - position.x
                                     : 2.0 * wallMax.x - position.x;
    if ((mask & 2) != 0)
        position.y = wallSides.y < 0 ? 2.0 * wallMin.y - position.y
                                     : 2.0 * wallMax.y - position.y;
    if ((mask & 4) != 0)
        position.z = wallSides.z < 0 ? 2.0 * wallMin.z - position.z
                                     : 2.0 * wallMax.z - position.z;

    return position;
}

void ConstrainFluidBox(inout float3 worldPosition, inout float3 worldVelocity)
{
    if (useFluidBox == 0)
        return;

    float3 position = mul(boxWorldToLocal, float4(worldPosition, 1.0)).xyz;
    float3 velocity = mul(boxWorldToLocal, float4(worldVelocity, 0.0)).xyz;
    float3 halfSize = boxInnerSize * 0.5;
    float3 limit = max(halfSize - boxParticleRadius, 0.0);

    if (position.x < -limit.x)
    {
        position.x = -limit.x;
        if (velocity.x < 0.0)
            velocity.x = 0.0;
    }
    else if (position.x > limit.x)
    {
        position.x = limit.x;
        if (velocity.x > 0.0)
            velocity.x = 0.0;
    }

    if (position.y < -halfSize.y + boxParticleRadius)
    {
        position.y = -halfSize.y + boxParticleRadius;
        if (velocity.y < 0.0)
            velocity.y = 0.0;
    }

    if (position.z < -limit.z)
    {
        position.z = -limit.z;
        if (velocity.z < 0.0)
            velocity.z = 0.0;
    }
    else if (position.z > limit.z)
    {
        position.z = limit.z;
        if (velocity.z > 0.0)
            velocity.z = 0.0;
    }

    worldPosition = mul(boxLocalToWorld, float4(position, 1.0)).xyz;
    worldVelocity = mul(boxLocalToWorld, float4(velocity, 0.0)).xyz;
}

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

    if (supportRadius <= 0.0)
        return sides;

    if (useFluidBox != 0)
    {
        float3 local = mul(boxWorldToLocal, float4(position, 1.0)).xyz;
        float3 halfSize = boxInnerSize * 0.5;

        if (local.x + halfSize.x <= supportRadius)
            sides.x = -1;
        else if (halfSize.x - local.x <= supportRadius)
            sides.x = 1;

        if (local.y + halfSize.y <= supportRadius)
            sides.y = -1;

        if (local.z + halfSize.z <= supportRadius)
            sides.z = -1;
        else if (halfSize.z - local.z <= supportRadius)
            sides.z = 1;

        return sides;
    }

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

float ComputeMirrorDensity(float3 position, float3 neighborPosition, int3 wallSides, float particleMass, float smoothingRadius)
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
        

        float3 mirrorPosition = MirrorPosition(neighborPosition, wallSides, mask);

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