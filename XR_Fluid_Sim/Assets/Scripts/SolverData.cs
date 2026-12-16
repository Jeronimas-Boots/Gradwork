using System.Runtime.InteropServices;
using UnityEngine;

// WCSPH only: 16 bytes per particle.
[StructLayout(LayoutKind.Sequential)]
public struct WcsphData
{
    public const int Stride = 16;

    public Vector3 Force;       // pressure + viscosity + gravity
    public float Pressure;      // Tait equation of state
}

// PBF only: 32 bytes per particle.
[StructLayout(LayoutKind.Sequential)]
public struct PbfData
{
    public const int Stride = 32;

    public Vector3 predicted;  // x*
    public float lambda;       // constraint scaling factor

    public Vector3 deltaP;     // position correction
    public float pad;
}