#ifndef PARTICLE_INCLUDED
#define PARTICLE_INCLUDED

// Shared by both solvers. 32 bytes per particle.
struct ParticleCore
{
    float3 position;   // x(t), current position
    float  density;    // rho

    float3 velocity;   // v
    uint   cell;       // grid cell index, written by the neighbour search
};

// WCSPH only. 16 bytes per particle.
struct WcsphData
{
    float3 force;      // pressure + viscosity + gravity (force or acceleration)
    float  pressure;   // p, from the Tait equation of state
};

// PBF only. 32 bytes per particle.
struct PbfData
{
    float3 predicted;
    float lambda;

    float3 deltaP;
    float pad;

    float3 impactVelocity;
    uint impactMask;
};
#endif