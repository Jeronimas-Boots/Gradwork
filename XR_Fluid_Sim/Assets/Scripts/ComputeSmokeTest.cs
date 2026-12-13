using TMPro;
using UnityEngine;

public class ComputeSmokeTest : MonoBehaviour
{
    [SerializeField] ComputeShader shader;
    [SerializeField] TMP_Text output;

    const int N = 1024;

    void Start()
    {
        string info =
            $"API: {SystemInfo.graphicsDeviceType}\n" +
            $"Compute supported: {SystemInfo.supportsComputeShaders}\n" +
            $"Max group size X: {SystemInfo.maxComputeWorkGroupSizeX}";
        Show(info);

        if (!SystemInfo.supportsComputeShaders) return;

        var result = new ComputeBuffer(N, sizeof(uint));
        var counter = new ComputeBuffer(1, sizeof(uint));
        counter.SetData(new uint[] { 0 });

        int k = shader.FindKernel("Fill");
        shader.SetBuffer(k, "result", result);
        shader.SetBuffer(k, "counter", counter);
        shader.Dispatch(k, N / 64, 1, 1);

        var resultData = new uint[N];
        var counterData = new uint[1];
        result.GetData(resultData);   // synchronous, fine for a one-off test
        counter.GetData(counterData);

        bool ok = resultData[100] == 200
               && resultData[N - 1] == (N - 1) * 2
               && counterData[0] == N;

        Show(info + $"\nKernel + atomics: {(ok ? "PASS" : "FAIL")}"
                  + $"\n(counter = {counterData[0]}, expected {N})");

        result.Release();
        counter.Release();
    }

    void Show(string s)
    {
        Debug.Log(s);
        if (output) output.text = s;
    }
}