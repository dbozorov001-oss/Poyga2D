using UnityEngine;

/// <summary>
/// Chidamlilik poygasi: 6 aylana. Gaz bosilganda benzin sarflanadi (to'la bak ~3.5 aylanaga yetadi), shinalar yeyiladi
/// (burilish sustlashadi). Start chizig'idan keyingi sariq "PIT" zonasida to'xtasangiz benzin va shinalar yangilanadi.
/// Benzin tugasa mashina juda sekin yuradi. Botlar ham o'z vaqtida pit-stopga kiradi.
/// </summary>
public partial class RaceManager
{
    bool EnduranceOn => raceVariant == RaceVariant.Endurance;
    int pitA, pitB;   // pit zonasi (trassa nuqtalari indeksi)
    GameObject pitDecal;
    Texture2D pitTex;
    float pitMsgCd;

    void BeginEndurance()
    {
        foreach (var c in cars) { c.fuel = 1f; c.tire = 1f; c.enduranceMul = 1f; c.tireGrip = 1f; }
        aiPit.Clear();
        if (pitDecal != null) { Destroy(pitDecal); pitDecal = null; }
        if (!EnduranceOn || track == null) return;
        int n = track.Count;
        pitA = Mathf.RoundToInt(n * 0.03f);
        pitB = Mathf.RoundToInt(n * 0.09f);
        // yo'ldagi sariq-oq "PIT" maydoni
        if (pitTex == null)
        {
            const int W = 128, H = 32;
            pitTex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                bool border = y < 3 || y >= H - 3 || x < 3 || x >= W - 3;
                bool stripe = ((x + y) / 8) % 2 == 0 && (y < 7 || y >= H - 7);
                px[y * W + x] = border || stripe ? new Color32(255, 205, 30, 230) : new Color32(255, 205, 30, 60);
            }
            pitTex.SetPixels32(px);
            pitTex.Apply(false, true);
        }
        int mid = (pitA + pitB) / 2;
        float a = track.dirs[mid];
        Vector2 p = track.points[mid];
        float len = (pitB - pitA) * track.step;
        pitDecal = new GameObject("Pit_zona");
        pitDecal.transform.position = new Vector3(p.x, p.y, -track.H(p) - 0.003f);
        pitDecal.transform.rotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
        var sr = pitDecal.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite.Create(pitTex, new Rect(0, 0, 128, 32), new Vector2(0.5f, 0.5f), 128f / len);
        var tsr = track.GetComponent<SpriteRenderer>();
        if (tsr != null) { sr.sharedMaterial = tsr.sharedMaterial; sr.sortingLayerID = tsr.sortingLayerID; }
        sr.sortingOrder = 3;
        pitDecal.transform.localScale = new Vector3(1f, track.width * 0.9f / (len * 32f / 128f), 1f);
    }

    bool InPit(CarController c)
    {
        int i = c.idx;
        return i >= pitA && i <= pitB;
    }

    readonly System.Collections.Generic.HashSet<CarController> aiPit = new System.Collections.Generic.HashSet<CarController>();

    /// <summary>AI: benzin yoki shina kam bo'lsa pit zonasida to'xtab, to'lguncha kutadi.</summary>
    bool PitHold(CarController c)
    {
        if (!EnduranceOn || c.isPlayer || c.finished) return false;
        if (InPit(c)) { if ((c.fuel < 0.3f || c.tire < 0.3f) && c.total > track.Length * 0.5f) aiPit.Add(c); }
        else aiPit.Remove(c);
        if (!aiPit.Contains(c)) return false;
        if (c.fuel > 0.97f && c.tire > 0.97f) { aiPit.Remove(c); return false; }
        return true;
    }

    void UpdateEndurance(float dt)
    {
        if (!EnduranceOn) return;
        pitMsgCd = Mathf.Max(0f, pitMsgCd - dt);
        foreach (var c in racers)
        {
            if (c.finished) continue;
            float k = Mathf.Abs(c.speed) / CarController.MaxSpeed;
            c.fuel = Mathf.Max(0f, c.fuel - dt * ((c.throttling ? 1f / 34f : 1f / 220f) + (c.nitroOn ? 1f / 40f : 0f)));
            c.tire = Mathf.Max(0f, c.tire - dt * (k / 95f + c.slip * 0.012f));
            // pit: to'xtab tursa to'ldiriladi
            if (InPit(c) && Mathf.Abs(c.speed) < 0.9f && (c.fuel < 1f || c.tire < 1f))
            {
                c.fuel = Mathf.Min(1f, c.fuel + dt * 0.42f);
                c.tire = Mathf.Min(1f, c.tire + dt * 0.55f);
                if (c == player && fx != null && Random.value < dt * 8f) fx.Sparks(c.LocalToWorld(-0.15f, 0.1f), Vector2.up, 0.4f);   // pnevmo-kalit uchqunlari
            }
            c.enduranceMul = c.fuel <= 0f ? 0.32f : c.fuel < 0.08f ? Mathf.Lerp(0.6f, 1f, c.fuel / 0.08f) : 1f;   // bak bo'shab qolsa — dvigatel bo'g'iladi
            c.tireGrip = 0.76f + 0.24f * c.tire;
        }
        if (player != null && pitMsgCd <= 0f && (player.fuel < 0.2f || player.tire < 0.2f) && !player.finished)
        {
            Message(player.fuel < 0.2f ? "Benzin kam — PIT zonasida to'xtang!" : "Shinalar yeyildi — PIT zonasida to'xtang!", new Color(1f, 0.75f, 0.2f), 2f);
            pitMsgCd = 7f;
        }
    }

    void DrawEnduranceHud()
    {
        if (!EnduranceOn || player == null) return;
        var r = new Rect(Safe, Safe + 110, 290, 76);
        PanelBox(r, 14, 0.88f);
        void Gauge(float y, string label, float v, Color good)
        {
            Text(new Rect(r.x + 12, y, 80, 22), label, 14, Color.white, true, TextAnchor.MiddleLeft, false);
            var bar = new Rect(r.x + 92, y + 5, r.width - 150, 12);
            Box(bar, new Color(1f, 1f, 1f, 0.12f), 6);
            bool low = v < 0.2f && Mathf.Repeat(Time.unscaledTime * 3f, 1f) < 0.5f;
            Box(new Rect(bar.x, bar.y, Mathf.Max(10f, bar.width * v), bar.height), low ? RedC : Color.Lerp(RedC, good, Mathf.Clamp01(v * 2f)), 6);
            Text(new Rect(bar.xMax + 6, y, 50, 22), Mathf.RoundToInt(v * 100f) + "%", 14, Muted, true, TextAnchor.MiddleLeft, false);
        }
        Gauge(r.y + 10, "BENZIN", player.fuel, new Color(0.35f, 0.85f, 0.4f));
        Gauge(r.y + 42, "SHINA", player.tire, new Color(0.4f, 0.7f, 1f));
        if (InPit(player) && Mathf.Abs(player.speed) < 0.9f && (player.fuel < 0.995f || player.tire < 0.995f))
        {
            var pr = new Rect(VW / 2 - 160, 190, 320, 44);
            Box(pr, new Color(0.1f, 0.08f, 0.02f, 0.88f), 22);
            Outline(pr, Gold, 2f, 22);
            Text(pr, Til.F("PIT-STOP  {0}%", Mathf.RoundToInt(Mathf.Min(player.fuel, player.tire) * 100f)), 22, Gold, true);
        }
        else if (InPit(player) && (player.fuel < 0.9f || player.tire < 0.9f))
            Text(new Rect(0, 196, VW, 30), "PIT: to'xtang — benzin va shinalar yangilanadi", 18, Gold, true);
    }
}
