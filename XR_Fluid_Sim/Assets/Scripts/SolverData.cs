using System.Runtime.InteropServices;
using UnityEngine;

// WCSPH only: 16 bytes per particle.
[StructLayout(LayoutKind.Sequential)]
public struct WcsphData
{
    public const int Stride = 16;

    public Vector3 Force;
    public float Pressure;
}

// PBF only: 48 bytes per particle.
[StructLayout(LayoutKind.Sequential)]
public struct PbfData
{
    public const int Stride = 48;

    public Vector3 predicted;
    public float lambda;

    public Vector3 deltaP;
    public float pad;

    public Vector3 impactVelocity;
    public uint impactMask;
}