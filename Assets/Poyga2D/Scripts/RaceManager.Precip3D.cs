using UnityEngine;

/// <summary>
/// 3D kameralarda haqiqiy chuqurlikka ega yomg'ir va qor: kamera atrofidagi qutida yuzlab tomchi/parcha
/// dunyo koordinatasida tushadi (yaqindagilari kattaroq, uzoqdagilari kichikroq ko'rinadi, binolar ortida yashiringan).
/// Har kadrda bitta dinamik mesh yangilanadi; ekranga chiziladigan 2D yomg'ir shu payt o'chiriladi.
/// </summary>
public partial class RaceManager
{
    Mesh precipMesh;
    MeshRenderer precipMr;
    Vector3[] pPos;          // (x, y, h) — h balandlik (Unity'da z = -h)
    float[] pSeed;
    Vector3[] pVerts;
    Color[] pCols;
    int pCount;
    bool pRain;

    void InitPrecip(int n)
    {
        if (precipMesh == null)
        {
            precipMesh = new Mesh { name = "Yogin_3D" };
            precipMesh.MarkDynamic();
            var go = new GameObject("Yogin_3D");
            go.AddComponent<MeshFilter>().sharedMesh = precipMesh;
            precipMr = go.AddComponent<MeshRenderer>();
            precipMr.sharedMaterial = meshMat;
            precipMr.sortingLayerID = spriteLayer;
            precipMr.sortingOrder = 460;
            precipMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            precipMr.receiveShadows = false;
        }
        pCount = n;
        pPos = new Vector3[n];
        pSeed = new float[n];
        pVerts = new Vector3[n * 4];
        pCols = new Color[n * 4];
        var tris = new int[n * 6];
        for (int i = 0; i < n; i++)
        {
            pSeed[i] = Random.value;
            int v = i * 4, t = i * 6;
            tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
            tris[t + 3] = v; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
        }
        precipMesh.Clear();
        precipMesh.vertices = pVerts;
        precipMesh.colors = pCols;
        precipMesh.triangles = tris;
        precipMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
        pPos[0] = new Vector3(float.NaN, 0f, 0f);   // birinchi kadrda hammasi qayta joylanadi
    }

    void UpdatePrecip3D(Camera cam, bool lit)
    {
        bool rain = weather != null && weather.kind == ObHavo.Kind.Rain;
        bool snow = weather != null && weather.kind == ObHavo.Kind.Snow;
        bool on = lit && cam != null && !cam.orthographic && (rain || snow) && meshMat != null;
        ObHavo.Suppress2D = on;
        if (!on) { if (precipMr != null) precipMr.enabled = false; return; }

        int want = Mathf.RoundToInt((rain ? 900 : 650) * Mathf.Clamp(ObHavo.Density, 0.3f, 1f));
        if (pPos == null || pCount != want || pRain != rain) { InitPrecip(want); pRain = rain; }
        precipMr.enabled = true;

        float dt = state == State.Paused || state == State.Photo ? 0f : Mathf.Min(Time.deltaTime, 0.05f);
        Vector3 cp = cam.transform.position;
        Vector3 fwd = cam.transform.forward;
        Vector2 f2 = new Vector2(fwd.x, fwd.y);
        if (f2.sqrMagnitude > 1e-4f) f2.Normalize();
        // quti: kameraning old tomoniga surilgan, 5 x 5 birlik, balandligi 1.6
        Vector2 c = new Vector2(cp.x, cp.y) + f2 * 1.8f;
        const float half = 2.6f, top = 1.6f;
        float t = Time.time;
        Vector3 right = cam.transform.right, up = cam.transform.up;
        bool reset = float.IsNaN(pPos[0].x);
        for (int i = 0; i < pCount; i++)
        {
            var p = pPos[i];
            if (reset) p = new Vector3(c.x + Random.Range(-half, half), c.y + Random.Range(-half, half), Random.Range(0f, top));
            if (rain)
            {
                p.z -= (5.5f + pSeed[i] * 2f) * dt;
                p.x += 0.9f * dt;   // shamol
            }
            else
            {
                p.z -= (0.45f + pSeed[i] * 0.3f) * dt;
                p.x += Mathf.Sin(t * 1.2f + pSeed[i] * 20f) * 0.25f * dt;
                p.y += Mathf.Cos(t * 0.9f + pSeed[i] * 13f) * 0.2f * dt;
            }
            if (p.z < 0f) { p.z += top; p.x = c.x + Random.Range(-half, half); p.y = c.y + Random.Range(-half, half); }
            // kamera siljisa — quti ichiga o'raymiz
            if (p.x < c.x - half) p.x += 2f * half; else if (p.x > c.x + half) p.x -= 2f * half;
            if (p.y < c.y - half) p.y += 2f * half; else if (p.y > c.y + half) p.y -= 2f * half;
            pPos[i] = p;

            Vector3 w = new Vector3(p.x, p.y, -p.z);
            int v = i * 4;
            Color col;
            if (rain)
            {
                // tushish yo'nalishi bo'ylab cho'zilgan ingichka chiziq, kameraga qaragan
                Vector3 dir = new Vector3(0.16f, 0f, 1f).normalized;   // pastga (+z) va shamol tomonga
                Vector3 side = Vector3.Cross(dir, (w - cp).normalized).normalized * 0.0032f;
                Vector3 a = w, b = w + dir * 0.075f;
                pVerts[v] = a - side; pVerts[v + 1] = b - side; pVerts[v + 2] = b + side; pVerts[v + 3] = a + side;
                col = new Color(0.78f, 0.85f, 0.97f, 0.42f);
            }
            else
            {
                float s = 0.006f + pSeed[i] * 0.005f;
                // romb shaklidagi parcha (kvadratga qaraganda yumshoqroq ko'rinadi)
                pVerts[v] = w - up * s; pVerts[v + 1] = w + right * s;
                pVerts[v + 2] = w + up * s; pVerts[v + 3] = w - right * s;
                col = new Color(1f, 1f, 1f, 0.92f);
            }
            col = MeshBuilder.ToSpace(col);
            pCols[v] = pCols[v + 1] = pCols[v + 2] = pCols[v + 3] = col;
        }
        precipMesh.vertices = pVerts;
        precipMesh.colors = pCols;
    }
}
