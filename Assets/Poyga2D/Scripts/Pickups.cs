using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Trassadagi bonuslar: Nitro (bakni to'ldiradi), Qalqon (5 s himoya), Sekinlatish (oldingi raqibni 2.5 s sekinlatadi).
/// Har bir bonus olingandan keyin bir necha soniyada qayta paydo bo'ladi (turi tasodifiy).
/// Tepadan kameralarda — belgili sprite, 3D kameralarda — aylanib turuvchi kub.
/// </summary>
public class RacePickup : MonoBehaviour
{
    public enum Type { Nitro, Shield, Slow }

    public const float Radius = 0.17f;
    const float RespawnTime = 6f;

    public Type type;
    public float respawn;          // > 0 bo'lsa hali qayta paydo bo'lmagan
    SpriteRenderer sr;
    SortedMesh mesh;
    Transform meshT;
    float spin;
    static Sprite[] icons;

    public bool Active => respawn <= 0f;
    public SortedMesh Mesh => mesh;

    public static Color ColorOf(Type t) =>
        t == Type.Nitro ? new Color(0.25f, 0.75f, 1f) : t == Type.Shield ? new Color(1f, 0.78f, 0.16f) : new Color(0.72f, 0.4f, 1f);

    public static string NameOf(Type t) => t == Type.Nitro ? "NITRO" : t == Type.Shield ? "QALQON" : "SEKINLATISH";

    /// <summary>-1 — tasodifiy; aks holda faqat shu turdagi bonus chiqadi ("Turbo" poygada — nitro).</summary>
    public static int ForceType = -1;

    public static RacePickup Create(Transform parent, Vector2 pos, Material spriteMat, Material meshMat, int layer)
    {
        var go = new GameObject("Bonus");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(pos.x, pos.y, -Relyef.At(pos));
        var p = go.AddComponent<RacePickup>();
        p.sr = go.AddComponent<SpriteRenderer>();
        p.sr.sharedMaterial = spriteMat;
        p.sr.sortingLayerID = layer;
        p.sr.sortingOrder = 6;    // trassa va to'siq ustida, mashinalar ostida

        var cube = new MeshBuilder();
        cube.Box(-0.055f, 0.055f, -0.055f, 0.055f, 0f, 0.11f, Color.white, true);
        p.mesh = SortedMesh.Create("Bonus_3D", go.transform, cube, meshMat, layer);
        p.meshT = p.mesh.transform;
        p.Randomize();
        p.respawn = 0f;
        return p;
    }

    public void Randomize()
    {
        type = ForceType >= 0 ? (Type)ForceType : (Type)Random.Range(0, 3);
        sr.sprite = Icon(type);
        mesh.Tint(ColorOf(type));
    }

    /// <summary>Mashina bonusni oldi.</summary>
    public void Take()
    {
        respawn = RespawnTime;
    }

    public void Tick(float dt, bool persp)
    {
        if (respawn > 0f)
        {
            respawn -= dt;
            if (respawn <= 0f) Randomize();
        }
        spin += dt * 120f;
        bool on = Active;
        sr.enabled = on && !persp;
        float pulse = 1f + 0.08f * Mathf.Sin(spin * 0.05f);
        sr.transform.localScale = new Vector3(pulse, pulse, 1f);
        // 3D: yerdan biroz ko'tarilgan, aylanadi va tebranadi (z manfiy — yuqori)
        meshT.localRotation = Quaternion.Euler(0f, 0f, spin);
        meshT.localPosition = new Vector3(0f, 0f, -0.03f - 0.015f * Mathf.Sin(spin * 0.04f));
        meshT.localScale = new Vector3(1f / pulse, 1f / pulse, 1f);
        mesh.SetVisible(on && persp);
    }

    // ---- belgilar: rangli doira + oq shakl (64x64, 260 px/birlik ≈ 0.25 birlik)
    static Sprite Icon(Type t)
    {
        if (icons == null) icons = new Sprite[3];
        int i = (int)t;
        if (icons[i] != null) return icons[i];
        const int S = 64;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[S * S];
        Color bg = ColorOf(t);
        for (int y = 0; y < S; y++)
        for (int x = 0; x < S; x++)
        {
            float a = 0f, w = 0f, edge = 0f;
            for (int sy = 0; sy < 3; sy++)
            for (int sx = 0; sx < 3; sx++)
            {
                float u = (x + (sx + 0.5f) / 3f) / S - 0.5f, v = (y + (sy + 0.5f) / 3f) / S - 0.5f;
                float d = Mathf.Sqrt(u * u + v * v);
                if (d <= 0.48f) a += 1f;
                if (d > 0.42f && d <= 0.48f) edge += 1f;
                if (d <= 0.42f && Symbol(t, u, v)) w += 1f;
            }
            a /= 9f; w /= 9f; edge /= 9f;
            Color c = Color.Lerp(bg, Color.white, w);
            c = Color.Lerp(c, bg * 0.6f, edge);
            c.a = a;
            px[y * S + x] = c;
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        icons[i] = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 260f);
        return icons[i];
    }

    static bool Symbol(Type t, float u, float v)
    {
        switch (t)
        {
            case Type.Nitro:   // ikki ">" o'q (oldinga)
                for (int k = 0; k < 2; k++)
                {
                    float x0 = -0.07f + k * 0.16f;
                    float q = u + Mathf.Abs(v) * 0.8f;
                    if (Mathf.Abs(v) <= 0.2f && q >= x0 && q <= x0 + 0.08f) return true;
                }
                return false;
            case Type.Shield:  // halqa
            {
                float d = Mathf.Sqrt(u * u + v * v);
                return d >= 0.17f && d <= 0.26f;
            }
            default:           // ikki tik chiziq (to'xtatish belgisi)
                return Mathf.Abs(v) <= 0.2f && ((u >= -0.15f && u <= -0.05f) || (u >= 0.05f && u <= 0.15f));
        }
    }
}
