using UnityEngine;

[DisallowMultipleComponent]
public sealed class FluidBox : MonoBehaviour
{
    [SerializeField, Min(0.0001f)]
    private Vector3 _innerSize = new Vector3(1f, 1f, 1f);

    public Vector3 InnerSize => _innerSize;

    public Vector3 WorldBoundsMin
    {
        get
        {
            GetWorldAabb(out Vector3 min, out _);
            return min;
        }
    }

    public Vector3 WorldBoundsMax
    {
        get
        {
            GetWorldAabb(out _, out Vector3 max);
            return max;
        }
    }

    public void Bind(ComputeShader shader, float particleRadius)
    {
        Quaternion rotation = transform.rotation;
        Matrix4x4 localToWorld = Matrix4x4.TRS(transform.position, rotation, Vector3.one);

        shader.SetInt("useFluidBox", 1);
        shader.SetMatrix("boxWorldToLocal", localToWorld.inverse);
        shader.SetMatrix("boxLocalToWorld", localToWorld);
        shader.SetVector("boxInnerSize", _innerSize);
        shader.SetFloat("boxParticleRadius", Mathf.Max(0f, particleRadius));
    }

    private void GetWorldAabb(out Vector3 min, out Vector3 max)
    {
        Vector3 halfSize = _innerSize * 0.5f;
        Quaternion rotation = transform.rotation;
        Vector3 extent =
            Abs(rotation * Vector3.right) * halfSize.x +
            Abs(rotation * Vector3.up) * halfSize.y +
            Abs(rotation * Vector3.forward) * halfSize.z;

        min = transform.position - extent;
        max = transform.position + extent;
    }

    private static Vector3 Abs(Vector3 value) =>
        new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));

    private Vector3 TransformLocalPoint(Vector3 point) =>
        transform.position + transform.rotation * point;

    private void OnDrawGizmos()
    {
        Vector3 half = _innerSize * 0.5f;
        Vector3 p000 = new Vector3(-half.x, -half.y, -half.z);
        Vector3 p100 = new Vector3(half.x, -half.y, -half.z);
        Vector3 p010 = new Vector3(-half.x, -half.y, half.z);
        Vector3 p110 = new Vector3(half.x, -half.y, half.z);
        Vector3 p001 = new Vector3(-half.x, half.y, -half.z);
        Vector3 p101 = new Vector3(half.x, half.y, -half.z);
        Vector3 p011 = new Vector3(-half.x, half.y, half.z);
        Vector3 p111 = new Vector3(half.x, half.y, half.z);

        Gizmos.color = Color.cyan;

        Draw(p000, p100);
        Draw(p100, p110);
        Draw(p110, p010);
        Draw(p010, p000);

        Draw(p000, p001);
        Draw(p100, p101);
        Draw(p010, p011);
        Draw(p110, p111);
    }

    private void Draw(Vector3 a, Vector3 b) =>
        Gizmos.DrawLine(TransformLocalPoint(a), TransformLocalPoint(b));
}