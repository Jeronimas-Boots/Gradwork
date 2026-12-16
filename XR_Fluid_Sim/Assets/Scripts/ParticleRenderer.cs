using UnityEngine;
using UnityEngine.Rendering;

public sealed class ParticleRenderer : MonoBehaviour
{
    [Header("Particle source")]
    [SerializeField] private ParticleSystemGPU _particles;

    [Header("Rendering")]
    [SerializeField] private Material _material;
    [SerializeField, Min(0.001f)] private float _particleDiameter = 0.01f;
    [SerializeField]
    private Bounds _drawBounds =
        new Bounds(Vector3.zero, Vector3.one * 10f);

    private MaterialPropertyBlock _properties;

    private static readonly int _particlesId =
        Shader.PropertyToID("_Particles");
    private static readonly int _particleCountId =
        Shader.PropertyToID("_ParticleCount");
    private static readonly int _particleDiameterId =
        Shader.PropertyToID("_ParticleDiameter");

    private void OnEnable()
    {
        _properties = new MaterialPropertyBlock();
        RenderPipelineManager.beginCameraRendering += RenderForCamera;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= RenderForCamera;
    }

    private void RenderForCamera(ScriptableRenderContext context, Camera camera)
    {
        // Skip editor previews and reflection probes
        if (camera.cameraType == CameraType.Preview ||
            camera.cameraType == CameraType.Reflection)
        {
            return;
        }

        // Respect the camera's culling mask via this object's layer
        if ((camera.cullingMask & (1 << gameObject.layer)) == 0)
        {
            return;
        }

        if (_particles == null || _material == null)
        {
            return;
        }

        var buffer = _particles.Core;
        if (buffer == null || !buffer.IsValid() || _particles.Count <= 0)
        {
            return;
        }

        DrawParticles(camera);
    }

    private void DrawParticles(Camera camera)
    {
        int count = _particles.Count;

        _properties.SetBuffer(_particlesId, _particles.Core);
        _properties.SetInt(_particleCountId, count);
        _properties.SetFloat(_particleDiameterId, _particleDiameter);

        var renderParams = new RenderParams(_material)
        {
            worldBounds = _drawBounds,
            matProps = _properties,
            camera = camera,
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false,
            layer = gameObject.layer
        };

        Graphics.RenderPrimitives(
            renderParams,
            MeshTopology.Triangles,
            6,
            count);
    }
}