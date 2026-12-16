using UnityEngine;

public sealed class FluidCommonTestRunner : MonoBehaviour
{
    [SerializeField] private ComputeShader _testShader;

    [ContextMenu("Run FluidCommon GPU tests")]
    public void RunTests()
    {
        if (_testShader == null)
        {
            Debug.LogError("Assign FluidCommonTest.compute first.");
            return;
        }

        if (!SystemInfo.supportsComputeShaders)
        {
            Debug.LogError("This device or graphics backend does not support compute shaders.");
            return;
        }

        ComputeBuffer particleBuffer = null;
        ComputeBuffer resultBuffer = null;

        try
        {
            ParticleCore[] particles =
            {
                new ParticleCore
                {
                    position = Vector3.zero,
                    density = 1f,
                    velocity = Vector3.zero,
                    cell = 0
                },
                new ParticleCore
                {
                    position = new Vector3(0.5f, 0f, 0f),
                    density = 1f,
                    velocity = Vector3.right,
                    cell = 0
                }
            };

            particleBuffer = new ComputeBuffer(2, ParticleSystemGPU.CoreStride);
            resultBuffer = new ComputeBuffer(3, sizeof(float) * 4);
            particleBuffer.SetData(particles);

            int kernel = _testShader.FindKernel("RunTests");
            _testShader.SetBuffer(kernel, "testParticles", particleBuffer);
            _testShader.SetBuffer(kernel, "testResults", resultBuffer);
            _testShader.Dispatch(kernel, 1, 1, 1);

            // GetData is synchronous; this is intended for a manual test only.
            Vector4[] results = new Vector4[3];
            resultBuffer.GetData(results);

            float poly6AtZero = 315f / (64f * Mathf.PI);
            float poly6AtHalf = poly6AtZero * 0.75f * 0.75f * 0.75f;
            float expectedDensity = poly6AtZero + poly6AtHalf;

            Check("Poly6 at r=0", results[0].x, poly6AtZero);
            Check("Poly6 at r=0.5", results[0].y, poly6AtHalf);
            Check("Poly6 at r=h", results[0].z, 0f);
            Check("Viscosity Laplacian at r=0", results[0].w, 45f / Mathf.PI);
            Check("Spiky gradient x", results[1].x, -11.25f / Mathf.PI);
            Check("Viscosity Laplacian at r=0.5", results[1].y, 22.5f / Mathf.PI);
            Check("Density of particle 0", results[1].z, expectedDensity);
            Check("Viscosity acceleration x", results[1].w, 22.5f / Mathf.PI);
            Check("Gravity y", results[2].y, -9.81f);

            Debug.Log("FluidCommon GPU tests completed. Check results above.");
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            particleBuffer?.Release();
            resultBuffer?.Release();
        }
    }

    private static void Check(string testName, float actual, float expected)
    {
        const float tolerance = 0.001f;

        if (float.IsNaN(actual) ||
            float.IsInfinity(actual) ||
            Mathf.Abs(actual - expected) > tolerance)
        {
            Debug.LogError(
                $"{testName} failed: expected {expected}, got {actual}.");
            return;
        }

        Debug.Log($"{testName} passed: {actual}.");
    }
}