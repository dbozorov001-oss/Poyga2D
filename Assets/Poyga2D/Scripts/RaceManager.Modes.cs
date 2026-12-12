using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Yangi poyga turlari:
///  • Politsiyadan qochish — raqiblar o'rnida qora-oq politsiya mashinalari (migalka, sirena). Ular o'yinchini quvadi:
///    yaqin kelib qolsa yoki urib to'xtatsa "qo'lga tushish" shkalasi to'ladi. 3 aylanani qo'lga tushmay tugatish — g'alaba.
///  • Drift musobaqasi — o'rin marraga kim birinchi kelgani bilan emas, drift ochkolari bilan belgilanadi.
///    Har trassada eng yaxshi 5 natijali drift reytingi saqlanadi.
/// </summary>
public partial class RaceManager
{
    public partial class SaveData
    {
        public int policeEscapes, policeBusts;
        public string[] driftBoard;     // "trassa|ochko|ism" — har trassada eng yaxshi 5 ta
    }

    bool PoliceOn => raceVariant == RaceVariant.Police;
    bool DriftOn => raceVariant == RaceVariant.Drift;

    // ---- politsiya
    float heat, heatMax, policeHold, policeNear = 99f, heatFlash, contactCd;
    float HeatMul => new[] { 0.65f, 1f, 1.35f }[Mathf.Clamp(EffDifficulty, 0, 2)];   // qiyinlik: oson — sekinroq ushlaydi
    bool busted;
    string[] origNames;
    AudioSource sirenSrc;
    AudioClip sirenClip;
    static readonly Color PoliceBody = new Color(0.07f, 0.075f, 0.09f), PoliceWhite = new Color(0.95f, 0.95f, 0.97f);
    const int PoliceModel = 4;   // "Kumush O'q" kuzovi — politsiya sedani

    // ---- drift musobaqasi
    readonly Dictionary<CarController, float> aiDrift = new Dictionary<CarController, float>();
    readonly Dictionary<CarController, float> aiDriftRate = new Dictionary<CarController, float>();
    static readonly float[] AiDriftRate = { 70f, 105f, 145f };   // botlarning burilishdagi drift ochkosi (soniyasiga)
    List<(int score, string name, bool me)> lastBoard;
    int boardRankNow = -1;

    /// <summary>StartRace'dan (modellar va qiyinlik qo'llangandan keyin).</summary>
    void BeginModes()
    {
        EndModes();
        heat = heatMax = 0f;
        heatFlash = 0f;
        busted = false;
        policeNear = 99f;
        policeHold = 0f;
        aiDrift.Clear();
        aiDriftRate.Clear();
        lastBoard = null;
        boardRankNow = -1;
        if (origNames == null || origNames.Length != cars.Length) origNames = cars.Select(c => c.carName).ToArray();
        if (twoPlayerRace) return;
        int dl = Mathf.Clamp(EffDifficulty, 0, DiffSkill.Length - 1);
        if (PoliceOn)
        {
            policeHold = 0.9f;   // o'yinchiga ozgina bosh: politsiya biroz kechikib jo'naydi
            int n = 0;
            var pSprite = modelSprites != null ? CarSprite.Get(DefaultStyleOf(PoliceModel), PoliceBody, PoliceWhite, 0, spritePpu, PoliceWhite, PoliceWhite) : null;
            for (int i = 0; i < cars.Length; i++)
            {
                var c = cars[i];
                if (c.isPlayer || !c.gameObject.activeSelf) continue;
                n++;
                c.chaseTarget = player;
                c.carName = Til.T("Politsiya") + " " + n;
                // politsiya mashinasi o'yinchinikiga teng (tyuning bilan); tezlikni pastda "rezina" qoidasi boshqaradi
                c.topMul = player.topMul;
                c.accelMul = player.accelMul * 1.06f;
                c.turnMul = player.turnMul;
                c.skill = DiffSkill[dl];
                c.useNitro = true;
                c.cornerMargin = Mathf.Max(c.cornerMargin, 0.9f);
                var sr = c.GetComponent<SpriteRenderer>();
                if (sr != null && pSprite != null) sr.sprite = pSprite;
                var soya = c.transform.Find("Soya");
                if (soya != null && soya.GetComponent<SpriteRenderer>() != null && pSprite != null) soya.GetComponent<SpriteRenderer>().sprite = pSprite;
                if (visuals != null && i < visuals.Length && visuals[i] != null)
                {
                    visuals[i].SetStyle(DefaultStyleOf(PoliceModel));
                    visuals[i].SetColor(PoliceBody);
                    visuals[i].SetAccent(PoliceWhite);
                    visuals[i].SetZones(PoliceWhite, PoliceWhite);
                    visuals[i].SetSiren(true);
                }
            }
            Message("Politsiyadan qoching!", new Color(0.45f, 0.65f, 1f), 2.4f);
        }
        else if (DriftOn)
        {
            foreach (var c in cars)
            {
                if (c.isPlayer) continue;
                aiDrift[c] = 0f;
                aiDriftRate[c] = AiDriftRate[dl] * Random.Range(0.8f, 1.2f);
            }
            Message("Drift musobaqasi: eng ko'p ochko yig'ing!", new Color(1f, 0.6f, 0.9f), 2.4f);
        }
    }

    /// <summary>Politsiya ko'rinishini va ismlarni asliga qaytaradi.</summary>
    void EndModes()
    {
        foreach (var c in cars) if (c != null) c.chaseTarget = null;
        if (visuals != null) foreach (var v in visuals) if (v != null) v.SetSiren(false);
        if (origNames != null && origNames.Length == cars.Length)
            for (int i = 0; i < cars.Length; i++) cars[i].carName = origNames[i];
        if (sirenSrc != null && sirenSrc.isPlaying) sirenSrc.Stop();
    }

    /// <summary>Joylashtirish tartibi: politsiyada o'yinchi oldinda, politsiya orqada.</summary>
    bool PlayerStartsFirst => raceVariant == RaceVariant.Police && mode == Mode.Race;

    /// <summary>UpdateRace boshida: politsiya tezligini masofaga qarab moslash ("rezina").</summary>
    void UpdatePoliceSkill(float dt)
    {
        if (!PoliceOn || busted) return;
        policeHold = Mathf.Max(0f, policeHold - dt);
        int dl = Mathf.Clamp(EffDifficulty, 0, DiffSkill.Length - 1);
        float baseSkill = DiffSkill[dl] * 1.04f;
        foreach (var c in racers)
        {
            if (c.chaseTarget == null) continue;
            float gap = player.total - c.total;   // musbat — politsiya orqada
            // uzoqda qolsa keskin tezlashadi (yetib oladi), yonida esa o'yinchi bilan deyarli teng — mahorat hal qiladi
            float k = gap > 0f ? Mathf.Clamp(gap * 0.12f, 0f, 0.32f) : Mathf.Clamp(gap * 0.12f, -0.12f, 0f);
            c.skill = baseSkill * (1f + k);
            // burilishlarda ham yetib olsin: orqada qolganda ilashishi va tezlanishi oshadi
            c.turnMul = player.turnMul * (1.04f + Mathf.Max(0f, k) * 0.7f);
            c.accelMul = player.accelMul * (1.06f + Mathf.Max(0f, k));
            c.cornerMargin = 0.95f;
        }
    }

    /// <summary>Politsiya tutib turgan bo'lsa (start kutish) — gaz yo'q.</summary>
    bool PoliceHeld(CarController c) => PoliceOn && c.chaseTarget != null && policeHold > 0f;

    /// <summary>Politsiya bilan urilish (to'qnashuvlar tsiklidan).</summary>
    void PoliceContact(CarController a, CarController b, float closing)
    {
        if (!PoliceOn || busted) return;
        bool hit = (a == player && b.chaseTarget != null) || (b == player && a.chaseTarget != null);
        if (!hit || closing < 0.25f) return;
        if (player.shieldTime > 0f || contactCd > 0f) return;   // qalqon — urilish hisoblanmaydi; ketma-ket tegishlar bitta hisoblanadi
        contactCd = 0.6f;
        heat = Mathf.Min(1f, heat + (0.03f + closing * 0.03f) * HeatMul);
        heatFlash = 0.6f;
    }

    /// <summary>Qo'lga tushish shkalasi: politsiya yaqin bo'lsa to'ladi, uzoqlashsangiz kamayadi.</summary>
    void UpdateHeat(float dt)
    {
        if (!PoliceOn || busted || player == null || player.finished) return;
        heatFlash = Mathf.Max(0f, heatFlash - dt);
        contactCd = Mathf.Max(0f, contactCd - dt);
        Vector2 pp = player.transform.position;
        float dmin = 99f;
        foreach (var c in racers)
        {
            if (c.chaseTarget == null) continue;
            dmin = Mathf.Min(dmin, Vector2.Distance(pp, c.transform.position));
        }
        policeNear = dmin;
        float slow = Mathf.Abs(player.speed) < 1.1f ? 0.7f : 0f;   // to'xtab qolsangiz tezda ushlaydi
        if (player.shieldTime > 0f) heat -= dt * 0.1f;   // qalqon paytida ushlay olmaydi
        else if (dmin < 0.42f) heat += dt * (0.15f + slow) * HeatMul;
        else if (dmin < 0.9f) heat += dt * (slow * 0.5f - 0.05f);
        else heat -= dt * 0.25f;
        heat = Mathf.Clamp01(heat);
        heatMax = Mathf.Max(heatMax, heat);
        if (heat >= 1f)
        {
            busted = true;
            Message("QO'LGA TUSHDINGIZ!", RedC, 3f);
            Play(loseClip);
            FinishRace();
        }
    }

    // ---- sirena ovozi: ikki tonli "uu-aa" + tez "vu-vu-vu" navbat bilan
    static float[] SirenWave()
    {
        int n = SR * 4;
        var d = new float[n];
        float ph = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR;
            float f;
            if (t < 2f) f = 700f + 520f * (0.5f - 0.5f * Mathf.Cos(t * Mathf.PI));          // sekin "wail"
            else f = 900f + 380f * Mathf.Abs(Mathf.Sin((t - 2f) * Mathf.PI * 3.5f));       // tez "yelp"
            ph += 2f * Mathf.PI * f / SR;
            float s = Mathf.Sin(ph) * 0.6f + Mathf.Sin(ph * 2f) * 0.15f + Mathf.Sign(Mathf.Sin(ph)) * 0.08f;
            d[i] = s * 0.32f;
        }
        // chok yumshatish
        for (int i = 0; i < 400; i++) { float k = i / 400f; d[i] *= k; d[n - 1 - i] *= k; }
        return d;
    }

    void UpdateSirenAudio(float dt)
    {
        bool want = PoliceOn && save.sound && (state == State.Race || state == State.Countdown) && !busted && player != null && !player.finished;
        if (!want)
        {
            if (sirenSrc != null && sirenSrc.isPlaying) { sirenSrc.volume = Mathf.MoveTowards(sirenSrc.volume, 0f, dt * 2f); if (sirenSrc.volume <= 0.001f) sirenSrc.Stop(); }
            return;
        }
        if (sirenSrc == null)
        {
            sirenSrc = gameObject.AddComponent<AudioSource>();
            sirenClip = MakeClip("sirena", SirenWave());
            sirenSrc.clip = sirenClip;
            sirenSrc.loop = true;
            sirenSrc.playOnAwake = false;
            sirenSrc.volume = 0f;
        }
        if (!sirenSrc.isPlaying) { sirenSrc.time = Random.Range(0f, 3f); sirenSrc.Play(); }
        float v = Mathf.Clamp01(1.25f - policeNear * 0.45f) * 0.36f * save.volMaster;
        sirenSrc.volume = Mathf.MoveTowards(sirenSrc.volume, v, dt * 1.5f);
        sirenSrc.pitch = 1f + Mathf.Clamp(player.speed * 0.01f, -0.05f, 0.05f);
    }

    /// <summary>Politsiya natijasi: tangalar va statistika.</summary>
    int PoliceCoins(RaceResult r)
    {
        r.busted = busted;
        r.heatMax = heatMax;
        float dm = DiffCoins[Mathf.Clamp(EffDifficulty, 0, DiffCoins.Length - 1)];
        if (busted || !player.finished) { save.policeBusts++; return 15; }
        save.policeEscapes++;
        int clean = Mathf.RoundToInt((1f - heatMax) * 120f);   // politsiyani yaqinlashtirmagan bo'lsangiz — qo'shimcha
        return Mathf.RoundToInt((160 + clean) * dm);
    }

    // ------------------------------------------------------------------ drift musobaqasi
    int DriftScore(CarController c)
    {
        if (c == player) return driftTotal + Mathf.RoundToInt(driftCombo);
        return aiDrift.TryGetValue(c, out var v) ? Mathf.RoundToInt(v) : 0;
    }

    /// <summary>Botlarning drift ochkolari: burilishda tezlik va burilish keskinligiga qarab.</summary>
    void UpdateAiDrift(float dt)
    {
        if (!DriftOn || track == null || track.curv == null) return;
        foreach (var c in racers)
        {
            if (c.isPlayer || c.finished || !aiDriftRate.ContainsKey(c)) continue;
            float k = Mathf.Abs(track.curv[Mathf.Clamp(c.idx, 0, track.curv.Length - 1)]);
            if (k < 0.45f || Mathf.Abs(c.speed) < 1.4f) continue;
            float f = Mathf.Clamp01((k - 0.45f) / 1.1f + 0.35f) * Mathf.Clamp01(Mathf.Abs(c.speed) / 3f);
            aiDrift[c] += dt * aiDriftRate[c] * f;
        }
    }

    /// <summary>Drift reytingi: trassa bo'yicha eng yaxshi 5 natija (botlar ham kiradi).</summary>
    List<(int score, string name, bool me)> DriftBoard(int ti)
    {
        var l = new List<(int, string, bool)>();
        if (save.driftBoard == null) return l;
        foreach (var e in save.driftBoard)
        {
            var parts = e.Split('|');
            if (parts.Length < 3 || !int.TryParse(parts[0], out int t) || t != ti || !int.TryParse(parts[1], out int sc)) continue;
            bool me = parts.Length > 3 && parts[3] == "1";
            l.Add((sc, parts[2], me));
        }
        return l.OrderByDescending(x => x.Item1).Take(5).ToList();
    }

    void FinishDriftContest(RaceResult r)
    {
        var all = (save.driftBoard ?? new string[0]).ToList();
        int myScore = DriftScore(player);
        r.driftScore = myScore;
        foreach (var c in racers)
        {
            int sc = DriftScore(c);
            if (sc <= 0) continue;
            string nm = c == player ? Til.T("Siz") + " (" + Til.T(Models[save.car].name) + ")" : c.carName;
            all.Add(trackIndex + "|" + sc + "|" + nm.Replace("|", "/") + "|" + (c == player ? "1" : "0"));
        }
        // har trassada faqat 5 ta eng yaxshisi qoladi
        var keep = new List<string>();
        foreach (var g in all.GroupBy(e => e.Split('|')[0]))
            keep.AddRange(g.OrderByDescending(e => { var p = e.Split('|'); return p.Length > 1 && int.TryParse(p[1], out int v) ? v : 0; }).Take(5));
        save.driftBoard = keep.ToArray();
        lastBoard = DriftBoard(trackIndex);
        boardRankNow = lastBoard.FindIndex(x => x.me && x.score == myScore) + 1;
        if (myScore > save.bestDrift) save.bestDrift = myScore;
    }

    // ------------------------------------------------------------------ HUD
    /// <summary>O'ng tomondagi jadval o'rniga: politsiya — qo'lga tushish shkalasi.</summary>
    void DrawPoliceHud(Rect tbl)
    {
        var r = new Rect(VW - Safe - 230, Safe + 76, 230, 104);
        bool danger = heat > 0.6f || heatFlash > 0f;
        float blink = danger ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 14f) : 0f;
        PanelBox(r, 14, 0.88f);
        Outline(r, Color.Lerp(new Color(0.3f, 0.45f, 1f, 0.7f), new Color(1f, 0.25f, 0.2f, 0.9f), blink), 2f, 14);
        // migalka chiroqchalari
        bool red = Mathf.Repeat(Time.unscaledTime * 2f, 1f) < 0.5f;
        Icon(new Rect(r.x + 14, r.y + 12, 16, 16), circleTex, red ? new Color(1f, 0.2f, 0.15f) : new Color(0.4f, 0.1f, 0.1f));
        Icon(new Rect(r.x + 34, r.y + 12, 16, 16), circleTex, !red ? new Color(0.25f, 0.45f, 1f) : new Color(0.1f, 0.15f, 0.4f));
        Text(new Rect(r.x + 58, r.y + 6, r.width - 66, 28), "POLITSIYA", 17, Color.white, true, TextAnchor.MiddleLeft);
        var bar = new Rect(r.x + 14, r.y + 42, r.width - 28, 16);
        Box(bar, new Color(1f, 1f, 1f, 0.12f), 8);
        var hc = Color.Lerp(new Color(1f, 0.8f, 0.2f), new Color(1f, 0.2f, 0.15f), heat);
        Box(new Rect(bar.x, bar.y, Mathf.Max(12f, bar.width * heat), bar.height), hc, 8);
        Text(new Rect(r.x + 14, r.y + 62, r.width - 28, 18), Til.F("Qo'lga tushish: {0}%", Mathf.RoundToInt(heat * 100f)), 13, Muted, true, TextAnchor.MiddleLeft, false);
        string near = policeNear < 0.42f ? Til.T("Juda yaqin!") : policeNear < 0.9f ? Til.T("Yaqinlashmoqda") : policeNear < 98f ? Til.F("Masofa: {0} m", Mathf.RoundToInt(policeNear * 10f)) : "";
        Text(new Rect(r.x + 14, r.y + 80, r.width - 28, 20), near, 14, policeNear < 0.42f ? RedC : Color.white, true, TextAnchor.MiddleLeft, false);
        if (policeHold > 0f && state == State.Race)
            Text(new Rect(VW / 2 - 300, 200, 600, 40), Til.F("Politsiya {0} soniyadan keyin jo'naydi!", Mathf.CeilToInt(policeHold)), 24, new Color(0.5f, 0.7f, 1f), true);
        if (danger && heat > 0.6f)
        {
            float a = 0.18f * blink;   // ekran chetida qizil-ko'k porlash
            Icon(new Rect(-200, -100, 500, VH + 200), glowTex, new Color(1f, 0.15f, 0.1f, a));
            Icon(new Rect(VW - 300, -100, 500, VH + 200), glowTex, new Color(0.2f, 0.35f, 1f, a));
        }
    }

    // ------------------------------------------------------------------ natija oynalari
    void DrawResultPolice()
    {
        Overlay(0.66f);
        var r = result;
        bool esc = !r.busted && r.win;
        var p = new Rect(VW / 2 - 320, 70, 640, 580);
        PanelBox(p, 26);
        Outline(p, esc ? A(Gold, 0.7f) : A(RedC, 0.7f), 2.5f, 26);
        DrawCoinGain(p);
        DrawReplayBadge(p);
        Icon(new Rect(p.center.x - 46, p.y + 26, 36, 36), circleTex, new Color(1f, 0.2f, 0.15f));
        Icon(new Rect(p.center.x + 10, p.y + 26, 36, 36), circleTex, new Color(0.25f, 0.45f, 1f));
        Text(new Rect(p.x, p.y + 66, p.width, 84), esc ? "QOCHIB QUTULDINGIZ!" : "QO'LGA TUSHDINGIZ", esc ? 54 : 52, esc ? Gold : RedC, true);
        Text(new Rect(p.x, p.y + 150, p.width, 30), esc ? Til.F("Vaqt: {0}", Fmt(r.time)) : Til.F("{0}/{1} aylana o'tildi", player.Lap(Laps), Laps), 24, Color.white, true);
        float y = p.y + 200;
        var st = new Rect(p.x + 60, y, p.width - 120, 150);
        Box(st, new Color(1f, 1f, 1f, 0.05f), 16);
        Text(new Rect(st.x + 24, st.y + 12, st.width - 48, 30), Til.F("Eng yuqori xavf: {0}%", Mathf.RoundToInt(r.heatMax * 100f)), 20, Color.white, true, TextAnchor.MiddleLeft);
        Text(new Rect(st.x + 24, st.y + 48, st.width - 48, 30), Til.F("Qochishlar: {0}     Qo'lga tushish: {1}", save.policeEscapes, save.policeBusts), 20, Muted, true, TextAnchor.MiddleLeft);
        Text(new Rect(st.x + 24, st.y + 84, st.width - 48, 50),
             esc ? "Politsiyani qanchalik uzoqda ushlasangiz, shuncha ko'p tanga!" : "Maslahat: nitroni to'g'ri yo'lda ishlating, to'siqlarga urilmang.", 16, A(Muted, 0.9f), false, TextAnchor.MiddleLeft, false);
        float y1 = p.yMax - 138, y2 = p.yMax - 66;
        if (Button(new Rect(p.x + 50, y1, p.width - 100, 62), "Qayta qochish", true, true, 28)) { StartRace(trackIndex); return; }
        if (Button(new Rect(p.x + 50, y2, p.width - 100, 52), "Bosh menyu", true, false, 22)) GoMenu();
    }

    void DrawResultDrift()
    {
        Overlay(0.66f);
        var r = result;
        var p = new Rect(VW / 2 - 340, 50, 680, 630);
        PanelBox(p, 26);
        Outline(p, r.win ? A(Gold, 0.7f) : A(new Color(1f, 0.5f, 0.85f), 0.7f), 2.5f, 26);
        DrawCoinGain(p);
        DrawReplayBadge(p);
        var pink = new Color(1f, 0.55f, 0.88f);
        if (r.win) Stars(new Rect(p.x, p.y + 18, p.width, 30), 3, 3, 26);
        var nst = Style(56, true, TextAnchor.MiddleCenter);
        nst.fontStyle = FontStyle.BoldAndItalic;
        nst.normal.textColor = new Color(0, 0, 0, 0.6f);
        string title = Til.T(r.win ? "DRIFT QIROLI!" : "DRIFT MUSOBAQASI");
        GUI.Label(new Rect(p.x + 3, p.y + 47, p.width, 70), title, nst);
        nst.normal.textColor = r.win ? Gold : pink;
        GUI.Label(new Rect(p.x, p.y + 44, p.width, 70), title, nst);
        nst.fontStyle = FontStyle.Bold;
        Text(new Rect(p.x, p.y + 112, p.width, 30), Til.F("Siz {0}-o'rinni egalladingiz  •  {1} ochko", r.place, r.driftScore), 22, Color.white, true);

        // poyga natijasi (ochko bo'yicha)
        float y = p.y + 152;
        var rank = Ranking();
        for (int i = 0; i < rank.Count; i++)
        {
            var c = rank[i];
            var row = new Rect(p.x + 50, y + i * 38, p.width - 100, 34);
            Box(row, c == player ? A(Gold, 0.2f) : new Color(1f, 1f, 1f, 0.05f), 10);
            var b = new Rect(row.x + 8, row.center.y - 12, 24, 24);
            Icon(b, circleTex, PlaceColor(i + 1));
            Text(b, (i + 1).ToString(), 14, new Color(0.1f, 0.1f, 0.12f), true, TextAnchor.MiddleCenter, false);
            Text(new Rect(row.x + 44, row.y, 260, row.height), c.carName, 18, c == player ? Gold : Color.white, true, TextAnchor.MiddleLeft);
            Text(new Rect(row.xMax - 200, row.y, 186, row.height), Til.F("{0} ochko", DriftScore(c)), 18, pink, true, TextAnchor.MiddleRight);
        }
        // trassa reytingi
        y += rank.Count * 38 + 12;
        Text(new Rect(p.x, y, p.width, 26), Til.F("DRIFT REYTINGI — {0}", Til.T(tracks[trackIndex].trackName)), 17, Gold, true);
        y += 30;
        var board = lastBoard ?? DriftBoard(trackIndex);
        for (int i = 0; i < board.Count; i++)
        {
            var e = board[i];
            bool now = i + 1 == boardRankNow;
            var row = new Rect(p.x + 90, y + i * 30, p.width - 180, 28);
            if (now) Box(row, A(pink, 0.22f), 9);
            Text(new Rect(row.x + 10, row.y, 40, row.height), (i + 1) + ".", 16, i == 0 ? Gold : Muted, true, TextAnchor.MiddleLeft, false);
            Text(new Rect(row.x + 50, row.y, 300, row.height), e.name, 16, e.me ? Gold : Color.white, e.me, TextAnchor.MiddleLeft, false);
            Text(new Rect(row.xMax - 150, row.y, 140, row.height), e.score.ToString(), 16, pink, true, TextAnchor.MiddleRight, false);
        }
        if (boardRankNow > 0)
            Text(new Rect(p.x, y + board.Count * 30 + 2, p.width, 24), Til.F("Reytingda {0}-o'rin!", boardRankNow), 17, GreenC, true);

        float y1 = p.yMax - 76;
        float bw = (p.width - 112) / 2f;
        if (Button(new Rect(p.x + 50, y1, bw, 58), "Qayta drift", true, true, 24)) { StartRace(trackIndex); return; }
        if (Button(new Rect(p.center.x + 6, y1, bw, 58), "Bosh menyu", true, false, 22)) GoMenu();
    }
}
