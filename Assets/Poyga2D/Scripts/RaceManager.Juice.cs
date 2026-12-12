using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "Sezgi" effektlari va raqiblar xarakteri:
///  • nitro: kamera titraydi, ko'rish burchagi kengayadi, ekran chetlaridan tezlik chiziqlari oqadi;
///  • kuchli to'qnashuvda o'yin bir zum "qotib qoladi" (hit-stop) — zarba sezilsin;
///  • shikast: kuzov urilgan joyidan eziladi, oldi urilsa faralar sinadi, qattiq shikastlanganda kapotdan tutun chiqadi;
///  • raqiblarning xarakteri (tajovuzkor / ehtiyotkor / yo'l to'suvchi) va mashinalar ustida ism yorliqlari.
/// </summary>
public partial class RaceManager
{
    float hitStop, nitroFov, speedLineA;
    readonly Dictionary<CarController, float> smokeAcc = new Dictionary<CarController, float>();
    static readonly string[] PersonaNames = { "Tajovuzkor", "Ehtiyotkor", "To'suvchi" };
    static readonly Color[] PersonaCols = { new Color(1f, 0.35f, 0.3f), new Color(0.45f, 0.9f, 0.55f), new Color(1f, 0.65f, 0.2f) };

    /// <summary>Zarbada qisqa qotish (sekundlarda, kattasi saqlanadi).</summary>
    void HitStop(float t) { if (save.shakeOn) hitStop = Mathf.Max(hitStop, t); }

    /// <summary>Update'dan: poyga qadami qotish paytida juda sekinlashadi.</summary>
    float RaceStep(float dt)
    {
        if (hitStop <= 0f) return dt;
        hitStop -= Time.unscaledDeltaTime;
        return dt * 0.05f;
    }

    /// <summary>StartRace'dan: xarakterlar va shikast ko'rinishini tiklash.</summary>
    void BeginPersonas()
    {
        hitStop = 0f;
        smokeAcc.Clear();
        if (visuals != null) foreach (var v in visuals) if (v != null) v.ResetDamage();
        var pool = new List<int> { 0, 1, 2, 0, 1, 2 };
        int k = Random.Range(0, 3);
        foreach (var c in cars)
        {
            c.rival = c.isPlayer ? null : player;
            c.persona = c.isPlayer || c.chaseTarget != null || twoPlayerRace || mode == Mode.TimeTrial ? -1 : pool[k++ % pool.Count];
            if (c.persona == 0) { c.cornerMargin = Mathf.Min(0.98f, c.cornerMargin * 1.04f); c.useNitro = true; c.skill *= 1.01f; }
            else if (c.persona == 1) { c.cornerMargin *= 0.95f; }
        }
    }

    /// <summary>To'qnashuv (mashina–mashina) — ezilish va zarba hissi.</summary>
    void CarImpact(CarController a, CarController b, Vector2 point, float closing)
    {
        var va = VisualOf(a); var vb = VisualOf(b);
        if (va != null) va.Dent(point, closing * 1.3f);
        if (vb != null) vb.Dent(point, closing * 1.3f);
        if ((a == player || b == player) && closing > 1.1f) HitStop(Mathf.Clamp(closing * 0.035f, 0.04f, 0.09f));
    }

    /// <summary>To'siqqa urilish — ezilish va (o'yinchida) qotish.</summary>
    void WallImpact(CarController c, float impact)
    {
        var v = VisualOf(c);
        if (v != null) v.Dent(c.lastWallPoint, impact);
        if (c == player && impact > 1.6f) HitStop(Mathf.Clamp(impact * 0.025f, 0.04f, 0.1f));
    }

    /// <summary>Har kadr poyga paytida: shikastlangan mashinalar kapotidan tutun.</summary>
    void UpdateDamageSmoke(float dt)
    {
        if (fx == null || !CarController.DamageEnabled) return;
        foreach (var c in racers)
        {
            if (c.damage < 0.45f) continue;
            smokeAcc.TryGetValue(c, out float acc);
            acc += dt * (4f + 14f * (c.damage - 0.45f));
            while (acc >= 1f)
            {
                acc -= 1f;
                Vector2 hood = c.LocalToWorld(0.12f, Random.Range(-0.03f, 0.03f));
                float g = Mathf.Lerp(0.55f, 0.18f, (c.damage - 0.45f) / 0.55f);   // ko'proq shikast — qoraroq tutun
                fx.EmitSmoke(hood, 0.35f + 0.4f * c.damage, new Color(g, g, g));
            }
            smokeAcc[c] = acc;
        }
    }

    /// <summary>Nitro paytida kamera titrashi (dunyo birligida).</summary>
    Vector2 NitroShake(CarController ct, bool persp)
    {
        if (ct == null || !ct.nitroOn || state != State.Race || !save.shakeOn) return Vector2.zero;
        return Random.insideUnitCircle * (persp ? 0.007f : 0.012f);
    }

    /// <summary>Nitro paytida ko'rish burchagi kengayadi (silliq).</summary>
    float NitroFov(CarController ct, float dt)
    {
        nitroFov = Mathf.MoveTowards(nitroFov, ct != null && ct.nitroOn && state == State.Race ? 8f : 0f, dt * 30f);
        return nitroFov;
    }

    // ------------------------------------------------------------------ HUD: tezlik chiziqlari va ism yorliqlari
    void DrawSpeedLines()
    {
        var cam = Camera.main;
        if (cam == null || cam.orthographic || player == null || state != State.Race) { speedLineA = 0f; return; }
        float k = Mathf.Abs(player.speed) / (CarController.MaxSpeed * player.topMul);
        float want = player.nitroOn ? 1f : Mathf.Clamp01((k - 0.9f) / 0.15f) * 0.45f;
        speedLineA = Mathf.MoveTowards(speedLineA, want, Time.unscaledDeltaTime * 3f);
        if (speedLineA <= 0.01f || Event.current.type != EventType.Repaint) return;
        Vector2 c = new Vector2(VW / 2f, VH * 0.42f);
        float t = Time.unscaledTime;
        var old = GUI.matrix;
        for (int i = 0; i < 38; i++)
        {
            float a = i * 2.399963f;                                  // oltin burchak — teng taqsimot
            float ph = Mathf.Repeat(t * (1.6f + (i % 5) * 0.25f) + i * 0.37f, 1f);
            float r0 = 300f + ph * 520f, len = 60f + ph * 160f;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.62f);
            Vector2 p = c + dir * r0;
            float alpha = speedLineA * Mathf.Sin(ph * Mathf.PI) * 0.45f;
            GUI.matrix = old;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg, p);
            GUI.DrawTexture(new Rect(p.x, p.y - 1f, len, 2.2f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0,
                            new Color(1f, 1f, 1f, alpha), 0, 0);
        }
        GUI.matrix = old;
    }

    void DrawNameTags()
    {
        var cam = Camera.main;
        if (cam == null || cam.orthographic || player == null || (state != State.Race && state != State.Countdown) || twoPlayerRace) return;
        Vector3 cp = cam.transform.position;
        foreach (var c in racers)
        {
            if (c == player || !c.gameObject.activeSelf) continue;
            var v = VisualOf(c);
            float h = v != null ? v.VisualHeight : 0f;
            Vector3 wp = new Vector3(c.transform.position.x, c.transform.position.y, -(h + 0.2f));
            float dist = Vector3.Distance(cp, wp);
            if (dist > 3.2f || dist < 0.25f) continue;
            Vector3 sp = cam.WorldToScreenPoint(wp);
            if (sp.z <= 0f) continue;
            Vector2 vp = ScreenToVirtual(sp);
            float a = Mathf.Clamp01((3.2f - dist) / 0.8f);
            float sc = Mathf.Clamp(1.7f / dist, 0.9f, 1.35f);
            string nm = Til.T(c.carName);
            bool police = c.chaseTarget != null;
            string sub = police ? "" : c.persona >= 0 ? Til.T(PersonaNames[c.persona]) : "";
            Color col = police ? new Color(0.45f, 0.65f, 1f) : c.persona >= 0 ? PersonaCols[c.persona] : Color.white;
            var st = Style(Mathf.RoundToInt(15 * sc), true, TextAnchor.MiddleCenter);
            float w = st.CalcSize(new GUIContent(nm)).x + 24f;
            var r = new Rect(vp.x - w / 2f, vp.y - 30f * sc, w, 22f * sc);
            Box(r, new Color(0.04f, 0.05f, 0.08f, 0.7f * a), 10f * sc);
            Box(new Rect(r.x, r.y, 4f, r.height), A(col, a), 2f);
            Text(r, nm, Mathf.RoundToInt(15 * sc), new Color(1f, 1f, 1f, a), true, TextAnchor.MiddleCenter, false);
            if (sub.Length > 0) Text(new Rect(r.x - 20, r.yMax, r.width + 40, 16f * sc), sub, Mathf.RoundToInt(12 * sc), A(col, a), true, TextAnchor.MiddleCenter, true);
        }
    }

    // ------------------------------------------------------------------ kabina tafsilotlari
    readonly List<Vector4> glassDrops = new List<Vector4>();   // x, y, o'lcham, yosh
    float wiperT = -1f, wiperCd;

    /// <summary>DrawCockpit oxirida: oynadagi tomchilar va "dvornik", raqamli tezlik, uzatma, ogohlantirish chiroqlari, orqa ko'zgu.</summary>
    void DrawCockpitExtras()
    {
        float dt = state == State.Race || state == State.Countdown ? Time.unscaledDeltaTime : 0f;
        bool rain = weather != null && weather.kind == ObHavo.Kind.Rain, snow = weather != null && weather.kind == ObHavo.Kind.Snow;
        // ---- oynadagi tomchilar (yomg'ir/qor)
        if (rain || snow)
        {
            if (dt > 0f && Random.value < dt * (rain ? 26f : 10f) && glassDrops.Count < 90)
                glassDrops.Add(new Vector4(Random.Range(60f, VW - 60f), Random.Range(20f, VH - 170f), Random.Range(rain ? 5f : 4f, rain ? 13f : 9f), 0f));
            // dvornik: har 1.6 soniyada o'tadi va tomchilarni artadi
            wiperCd -= dt;
            if (wiperCd <= 0f && wiperT < 0f) { wiperT = 0f; wiperCd = rain ? 1.6f : 2.4f; }
            float wa = -1f;
            if (wiperT >= 0f)
            {
                wiperT += dt / 0.7f;
                float u = wiperT < 0.5f ? wiperT * 2f : (1f - wiperT) * 2f;
                wa = Mathf.Lerp(-80f, 80f, Mathf.SmoothStep(0f, 1f, u));
                if (wiperT >= 1f) wiperT = -1f;
            }
            Vector2 piv = new Vector2(VW * 0.5f, VH - 120f);
            for (int i = glassDrops.Count - 1; i >= 0; i--)
            {
                var d = glassDrops[i];
                d.w += dt;
                if (rain && d.z > 9f) d.y += dt * 25f * (d.z / 10f);   // katta tomchi pastga oqadi
                Vector2 rel = new Vector2(d.x, d.y) - piv;
                float ang = Mathf.Atan2(rel.x, -rel.y) * Mathf.Rad2Deg;
                if (wa > -90f && Mathf.Abs(ang - wa) < 6f && rel.magnitude < 560f) { glassDrops.RemoveAt(i); continue; }
                glassDrops[i] = d;
                float a = Mathf.Clamp01(d.w * 4f) * (rain ? 0.55f : 0.85f);
                var r = new Rect(d.x - d.z / 2f, d.y - d.z / 2f, d.z, d.z * (rain ? 1.15f : 1f));
                Icon(r, circleTex, rain ? new Color(0.75f, 0.82f, 0.92f, a * 0.5f) : new Color(1f, 1f, 1f, a));
                if (rain) Icon(new Rect(r.x + r.width * 0.2f, r.y + r.height * 0.15f, r.width * 0.35f, r.height * 0.35f), circleTex, new Color(1f, 1f, 1f, a * 0.8f));
            }
            if (wa > -90f)
            {
                var old = GUI.matrix;
                GUIUtility.RotateAroundPivot(wa, piv);
                Box(new Rect(piv.x - 3f, piv.y - 560f, 6f, 560f), new Color(0.03f, 0.03f, 0.035f, 0.95f), 3f);
                Box(new Rect(piv.x - 6f, piv.y - 540f, 12f, 470f), new Color(0.08f, 0.08f, 0.09f, 0.95f), 4f);
                GUI.matrix = old;
            }
        }
        else glassDrops.Clear();

        // ---- raqamli tezlik va uzatma
        int kmh = (int)(Mathf.Abs(player.speed) * 60f * (save.mph ? 0.621f : 1f));
        var lg = new Vector2(VW / 2f - 330f, VH - 62f);
        Box(new Rect(lg.x - 26f, lg.y + 22f, 52f, 18f), new Color(0f, 0f, 0f, 0.8f), 4f);
        Text(new Rect(lg.x - 26f, lg.y + 21f, 52f, 20f), kmh.ToString(), 14, new Color(0.45f, 1f, 0.6f), true, TextAnchor.MiddleCenter, false);
        var voice = Voices[Mathf.Clamp(PlayerVoice, 0, Voices.Length - 1)];
        float kk = Mathf.Clamp01(Mathf.Abs(player.speed) / (CarController.MaxSpeed * player.topMul));
        int gear = player.speed < -0.05f ? -1 : Mathf.Min((int)(kk * voice.gears), voice.gears - 1) + 1;
        var rg = new Vector2(VW / 2f + 330f, VH - 62f);
        Box(new Rect(rg.x - 18f, rg.y + 20f, 36f, 22f), new Color(0f, 0f, 0f, 0.8f), 4f);
        Text(new Rect(rg.x - 18f, rg.y + 19f, 36f, 24f), gear < 0 ? "R" : gear.ToString(), 17, Gold, true, TextAnchor.MiddleCenter, false);

        // ---- ogohlantirish chiroqlari (rul tepasida)
        float lx = VW / 2f - 266f, ly = VH - 112f;   // chap o'lchagich bilan tezlik paneli orasida
        void Lamp(int i, bool on, Color col, string label)
        {
            var r = new Rect(lx + i * 46f, ly, 40f, 18f);
            Box(r, on ? A(col, 0.9f) : new Color(0.12f, 0.12f, 0.14f, 0.9f), 5f);
            Text(r, label, 10, on ? new Color(0.05f, 0.05f, 0.06f) : new Color(0.4f, 0.4f, 0.45f), true, TextAnchor.MiddleCenter, false);
        }
        bool blink = Mathf.Repeat(Time.unscaledTime * 2.5f, 1f) < 0.55f;
        Lamp(0, player.nitroOn || player.nitro >= 0.99f, new Color(0.35f, 0.75f, 1f), "NOS");
        Lamp(1, player.damage > 0.45f && (player.damage < 0.75f || blink), player.damage > 0.75f ? RedC : new Color(1f, 0.7f, 0.2f), "DVG");
        Lamp(2, weather != null && weather.Lights, new Color(0.4f, 1f, 0.5f), "FARA");

        // ---- orqa ko'zgu: orqadagi mashinalar nuqta bo'lib ko'rinadi
        var mr = new Rect(VW / 2f - 130f, 112f, 260f, 46f);   // vaqt paneli ostida
        Box(new Rect(mr.x - 4f, mr.y - 4f, mr.width + 8f, mr.height + 8f), new Color(0.03f, 0.03f, 0.04f, 0.95f), 16f);
        var sky = weather != null ? weather.Sky : SkyColor;
        Box(mr, new Color(sky.r * 0.8f, sky.g * 0.8f, sky.b * 0.8f, 0.95f), 13f);
        Box(new Rect(mr.x, mr.center.y + 2f, mr.width, mr.height / 2f - 2f), new Color(0.22f, 0.22f, 0.25f, 0.95f), 10f);
        Vector2 pp = player.transform.position;
        Vector2 f = new Vector2(Mathf.Cos(player.angle), Mathf.Sin(player.angle));
        Vector2 rt = new Vector2(f.y, -f.x);
        foreach (var c in racers)
        {
            if (c == player || !c.gameObject.activeSelf) continue;
            Vector2 d = (Vector2)c.transform.position - pp;
            float back = -Vector2.Dot(d, f);
            if (back < 0.05f || back > 3.5f) continue;
            float side = -Vector2.Dot(d, rt) / back;                  // ko'zguda chap-o'ng teskari
            float sz = Mathf.Clamp(26f / (back * 3f), 6f, 24f);
            float x = mr.center.x + Mathf.Clamp(side * 120f, -mr.width / 2f + 10f, mr.width / 2f - 10f);
            var cc = c.chaseTarget != null ? (Mathf.Repeat(Time.unscaledTime * 3f, 1f) < 0.5f ? new Color(1f, 0.2f, 0.15f) : new Color(0.25f, 0.45f, 1f)) : CarColor(c);
            Box(new Rect(x - sz / 2f, mr.center.y - sz * 0.25f, sz, sz * 0.55f), cc, sz * 0.2f);
        }
    }
}
