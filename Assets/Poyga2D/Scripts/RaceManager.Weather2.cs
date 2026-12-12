using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ob-havo hodisalari (2-qism):
///  • qum bo'roni — cho'l trassalarida (tasodifan yoki haftalik shart bo'yicha): sarg'ish tuman ko'rishni qisqartiradi,
///    ekran bo'ylab qum oqimi uchadi, shamol to'lqin-to'lqin kuchayadi, yo'l biroz sirpanchiq;
///  • ko'lmaklar — yomg'irda yo'lda suv ko'lmaklari: ustidan o'tgan mashina rulni yomon tutadi, yon tomonga suzadi,
///    suv sachraydi;
///  • chaqmoq — ObHavo'da (yomg'irda): osmon va 3D yorug'lik bir zum oqaradi, keyin momaqaldiroq (Sound2).
/// </summary>
public partial class RaceManager
{
    bool sandOn;
    float sandLevel, sandMsg;
    bool forceSand;   // haftalik turnir sharti
    readonly List<(Vector2 p, Vector2 dir, float rx, float ry, SpriteRenderer sr)> puddles = new List<(Vector2, Vector2, float, float, SpriteRenderer)>();
    Texture2D puddleTex;
    Sprite puddleSprite;
    readonly List<Vector4> sandStreaks = new List<Vector4>();

    /// <summary>StartRace'dan (ob-havo qo'llangandan keyin).</summary>
    void BeginWeather2()
    {
        ClearPuddles();
        sandLevel = 0f;
        sandMsg = 0f;
        bool clear = weather != null && (weather.kind == ObHavo.Kind.Day || weather.kind == ObHavo.Kind.Dusk || weather.cycle >= 0f);
        sandOn = !twoPlayerRace && ThemeOf(trackIndex) == 4 && clear && (forceSand || (weeklyActive && WeeklyNow.sand) || (!weeklyActive && Random.value < 0.5f));
        if (weather != null) weather.sand = 0f;
        if (weather != null && weather.kind == ObHavo.Kind.Rain) MakePuddles();
    }

    void ClearPuddles()
    {
        foreach (var p in puddles) if (p.sr != null) Destroy(p.sr.gameObject);
        puddles.Clear();
    }

    void MakePuddles()
    {
        if (track == null || track.Count < 20) return;
        if (puddleTex == null)
        {
            const int S = 64;
            puddleTex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[S * S];
            var rnd = new System.Random(5);
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S * 2f - 1f, v = (y + 0.5f) / S * 2f - 1f;
                float ang = Mathf.Atan2(v, u);
                float edge = 0.82f + 0.1f * Mathf.Sin(ang * 3f + 1f) + 0.06f * Mathf.Sin(ang * 7f);   // notekis chekka
                float d = Mathf.Sqrt(u * u + v * v) / edge;
                if (d >= 1f) { px[y * S + x] = new Color32(0, 0, 0, 0); continue; }
                float a = Mathf.Clamp01((1f - d) * 5f);
                // osmon aksi: yuzada yorqinroq kulrang-ko'k, chetida yupqa yorug' halqa, bir burchakda yaltirash
                float rim = Mathf.Clamp01(1f - Mathf.Abs(d - 0.88f) * 12f) * 0.35f;
                float glint = Mathf.Clamp01(1f - new Vector2(u + 0.3f, v - 0.3f).magnitude * 3f) * 0.35f;
                float ripple = 0.04f * Mathf.Sin(d * 26f);
                var c = new Color(0.4f + rim + glint + ripple, 0.47f + rim + glint + ripple, 0.58f + rim + glint + ripple, a * 0.88f);
                px[y * S + x] = c;
            }
            puddleTex.SetPixels32(px);
            puddleTex.Apply(false, true);
            puddleSprite = Sprite.Create(puddleTex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), S);
        }
        var tsr = track.GetComponent<SpriteRenderer>();
        int n = track.Count;
        var rnd2 = new System.Random(trackIndex * 31 + System.DateTime.Now.Minute);
        for (int k = 0; k < 7; k++)
        {
            int i = (int)(n * (0.12f + 0.8f * (k + (float)rnd2.NextDouble() * 0.6f) / 7f)) % n;
            float a = track.dirs[i];
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), nrm = new Vector2(-dir.y, dir.x);
            Vector2 p = track.points[i] + nrm * ((float)rnd2.NextDouble() * 2f - 1f) * track.HalfWidth * 0.55f;
            float rx = 0.2f + (float)rnd2.NextDouble() * 0.14f, ry = rx * (0.5f + (float)rnd2.NextDouble() * 0.25f);
            var go = new GameObject("Ko'lmak");
            go.transform.SetParent(track.transform, true);
            go.transform.position = new Vector3(p.x, p.y, -track.H(p) - 0.004f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
            go.transform.localScale = new Vector3(rx * 2f, ry * 2f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = puddleSprite;
            if (tsr != null) { sr.sharedMaterial = tsr.sharedMaterial; sr.sortingLayerID = tsr.sortingLayerID; }
            sr.sortingOrder = 3;
            puddles.Add((p, dir, rx, ry, sr));
        }
    }

    /// <summary>Har kadr poyga paytida: ko'lmak ta'siri va qum bo'roni kuchi.</summary>
    void UpdateWeather2(float dt)
    {
        // ko'lmaklar
        foreach (var c in racers)
        {
            Vector2 cp = c.transform.position;
            foreach (var pd in puddles)
            {
                Vector2 d = cp - pd.p;
                float u = Vector2.Dot(d, pd.dir) / pd.rx, v = Vector2.Dot(d, new Vector2(-pd.dir.y, pd.dir.x)) / pd.ry;
                if (u * u + v * v > 1f) continue;
                if (c.puddle <= 0f) c.puddleSkew = Random.Range(-1f, 1f) * 0.9f;   // qaysi tomonga suzishi tasodifiy
                c.puddle = 0.35f;
                if (fx != null && Mathf.Abs(c.speed) > 1.2f && Random.value < dt * 30f)
                    fx.EmitSmoke(c.LocalToWorld(-0.12f, Random.Range(-0.08f, 0.08f)), 0.45f, new Color(0.78f, 0.86f, 0.95f));   // suv sachrashi
                if (c == player && c.puddle > 0.34f && shake < 0.012f && save.shakeOn) shake = 0.012f;
                break;
            }
        }
        // qum bo'roni: shamol to'lqinlari
        if (weather != null)
        {
            float want = sandOn ? Mathf.Clamp01(0.5f + 0.3f * Mathf.Sin(raceTime * 0.4f) + 0.2f * Mathf.Sin(raceTime * 1.3f + 1f)) : 0f;
            sandLevel = Mathf.MoveTowards(sandLevel, want, dt * 0.35f);
            weather.sand = sandLevel;
            if (sandOn && sandMsg <= 0f && sandLevel > 0.3f) { sandMsg = 99f; Message("QUM BO'RONI!", new Color(1f, 0.75f, 0.4f), 2.2f); }
        }
    }

    /// <summary>OnGUI'dan (poyga, pauza): qum oqimi chiziqlari va tuman qatlami.</summary>
    void DrawSandstorm()
    {
        if (sandLevel <= 0.01f || Event.current.type != EventType.Repaint) return;
        bool moving = state == State.Race;
        float dt = moving ? Time.unscaledDeltaTime : 0f;
        int target = Mathf.RoundToInt(90 * sandLevel);
        while (sandStreaks.Count < target) sandStreaks.Add(new Vector4(Random.Range(-200f, VW), Random.Range(0f, VH), Random.Range(700f, 1400f), Random.Range(0.5f, 1.3f)));
        // gorizontal tuman yo'lagi (ufqda quyuqroq)
        GUI.DrawTexture(new Rect(-50, VH * 0.15f, VW + 100, VH * 0.5f), glowTex, ScaleMode.StretchToFill, true, 0, new Color(0.9f, 0.68f, 0.4f, 0.35f * sandLevel), 0, 0);
        for (int i = 0; i < sandStreaks.Count; i++)
        {
            var s = sandStreaks[i];
            s.x += s.z * dt;
            s.y += s.z * 0.08f * dt;
            if (s.x > VW + 60f) { s.x = Random.Range(-260f, -40f); s.y = Random.Range(0f, VH); }
            sandStreaks[i] = s;
            if (i >= target) continue;
            GUI.DrawTexture(new Rect(s.x, s.y, 40f * s.w, 2f * s.w), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
                            new Color(0.95f, 0.78f, 0.5f, 0.35f * sandLevel), 0, 0);
        }
    }
}
