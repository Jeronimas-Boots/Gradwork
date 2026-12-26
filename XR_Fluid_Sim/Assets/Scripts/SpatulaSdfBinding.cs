using UnityEngine;

public sealed class SpatulaSdfBinding : MonoBehaviour
{
    [SerializeField] private Texture3D sdfTexture;
    [SerializeField] private Vector3 sdfCenterLocal;
    [SerializeField] private Vector3 sdfSizeLocal = Vector3.one;
    [SerializeField, Min(0f)] private float particleRadius = 0.01f;

    public void Bind(ComputeShader solver, int applyPositionDeltasKernel)
    {
        if (solver == null)
            return;

        if (sdfTexture == null)
        {
            solver.SetInt("useSpatulaSdf", 0);
            return;
        }

        solver.SetTexture(applyPositionDeltasKernel, "spatulaSdf", sdfTexture);
        solver.SetMatrix("spatulaWorldToLocal", transform.worldToLocalMatrix);
        solver.SetVector("spatulaSdfCenter", sdfCenterLocal);
        solver.SetVector("spatulaSdfSize", sdfSizeLocal);
        solver.SetFloat("spatulaParticleRadius", particleRadius);
        solver.SetInt("useSpatulaSdf", 1);
    }
}