using UnityEngine;

public sealed class SpatulaSdfBinding : MonoBehaviour
{
    [SerializeField] private Texture3D sdfTexture;
    [SerializeField] private Vector3 sdfCenterLocal;
    [SerializeField] private Vector3 sdfSizeLocal = Vector3.one;
    [SerializeField, Min(0f)] private float particleRadius = 0.01f;

    public bool Bind(ComputeShader solver, int kernel)
    {
        if (solver == null || sdfTexture == null)
            return false;

        solver.SetTexture(kernel, "spatulaSdf", sdfTexture);
        solver.SetMatrix("spatulaWorldToLocal", transform.worldToLocalMatrix);
        solver.SetVector("spatulaSdfCenter", sdfCenterLocal);
        solver.SetVector("spatulaSdfSize", sdfSizeLocal);
        solver.SetFloat("spatulaParticleRadius", particleRadius);
        solver.SetInt("useSpatulaSdf", 1);

        return true;
    }
}