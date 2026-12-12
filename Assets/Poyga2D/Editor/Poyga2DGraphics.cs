using UnityEditor;
using UnityEngine.Rendering;

/// <summary>
/// Windows uchun grafika API: DirectX 11 birinchi (barqarorroq), DirectX 12 zaxira.
/// Muharrir ham shu ro'yxatdagi birinchi API bilan ishga tushadi (qayta ishga tushirish kerak).
/// </summary>
public static class Poyga2DGraphics
{
    [MenuItem("Poyga2D/Grafika: DirectX 11 ga o'tkazish")]
    public static void UseDx11()
    {
        var t = BuildTarget.StandaloneWindows64;
        PlayerSettings.SetUseDefaultGraphicsAPIs(t, false);
        PlayerSettings.SetGraphicsAPIs(t, new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Direct3D12 });
        AssetDatabase.SaveAssets();
        UnityEngine.Debug.Log("Poyga2D: Windows grafika API — DirectX 11 (keyin DirectX 12). Muharrirni qayta ishga tushiring.");
    }
}
