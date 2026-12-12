using UnityEngine;

/// <summary>
/// Ovoz va musiqa (2-qism):
///  • har trassa uslubiga o'z musiqasi (shahar — synthwave, tog'/qor — epik, cho'l — sharqona, yashil — quvnoq,
///    politsiya — tez va tarang); menyuda — asosiy kuy. Almashishda silliq so'nib-yonadi;
///  • turbo: gaz bosilganda turbina hushtagi ko'tariladi, gaz qo'yib yuborilganda "pshh" (blow-off klapan);
///  • shina ovozi yer turiga qarab: asfaltda chiyillash, ho'l yo'lda shivillash, o'tda shitirlash,
///    qumda shuvullash, qorda g'ijirlash, shag'alda tarsillash;
///  • chaqmoq chaqqanda — momaqaldiroq.
/// </summary>
public partial class RaceManager
{
    readonly AudioClip[] musicStyles = new AudioClip[6];
    AudioSource turboSrc, offSrc;
    AudioClip whistleClip, bovClip, thunderClip, wetSkidClip, dryClip;
    readonly AudioClip[] offClips = new AudioClip[4];   // 0 o't, 1 qum, 2 qor, 3 shag'al
    float spool, bovCd;
    bool lastThr;

    // ------------------------------------------------------------------ trassa uslubi
    /// <summary>Trassa "mavzusi": 0 yashil, 1 tog', 2 qor, 3 shahar, 4 cho'l.</summary>
    int ThemeOf(int ti)
    {
        TrackDecor.Kind k = TrackDecor.Kind.Tree;
        if (ti >= 0 && ti < TrackDecor.Kinds.Length) k = TrackDecor.Kinds[ti];
        else if (IsProc(ti)) k = ProcTracks[ti - procFirst].decor;
        switch (k)
        {
            case TrackDecor.Kind.Pine: case TrackDecor.Kind.Rock: return 1;
            case TrackDecor.Kind.SnowPine: return 2;
            case TrackDecor.Kind.City: return 3;
            case TrackDecor.Kind.Desert: return 4;
            default: return 0;
        }
    }

    /// <summary>Musiqa uslubi: 0 menyu, 1 shahar, 2 tog'/qor, 3 cho'l, 4 yashil, 5 politsiya.</summary>
    int MusicStyleNow()
    {
        bool race = state == State.Race || state == State.Countdown || state == State.Paused || state == State.Replay || state == State.Photo;
        if (!race || track == null) return 0;
        if (PoliceOn) return 5;
        switch (ThemeOf(trackIndex))
        {
            case 3: return 1;
            case 1: case 2: return 2;
            case 4: return 3;
            default: return 4;
        }
    }

    AudioClip MusicClip(int style)
    {
        if (style <= 0) return musicClip;
        if (musicStyles[style] == null) musicStyles[style] = MakeClip("musiqa_" + style, SynthMusic(style));
        return musicStyles[style];
    }

    /// <summary>UpdateEngine'dan: kerakli musiqaga silliq o'tish. true — hozir almashtirilmoqda (ovoz so'nmoqda).</summary>
    bool SwapMusic(float dt)
    {
        var want = MusicClip(MusicStyleNow());
        if (musicSrc.clip == want || want == null) return false;
        musicSrc.volume = Mathf.MoveTowards(musicSrc.volume, 0f, dt * 1.6f);
        if (musicSrc.volume <= 0.01f)
        {
            musicSrc.Stop();
            musicSrc.clip = want;
            if (save.music) musicSrc.Play();
        }
        return true;
    }

    // ------------------------------------------------------------------ musiqa sintezi
    static float Osc(int wave, float ph)
    {
        ph -= Mathf.Floor(ph);
        switch (wave)
        {
            case 1: return 2f * ph - 1f;                                     // arra
            case 2: return ph < 0.5f ? 1f : -1f;                             // kvadrat
            case 3: return Mathf.Sin(2f * Mathf.PI * ph);                    // sinus
            default: return ph < 0.5f ? 4f * ph - 1f : 3f - 4f * ph;         // uchburchak
        }
    }

    static float Hz(float baseHz, int semi) => baseHz * Mathf.Pow(2f, semi / 12f);

    static float[] SynthMusic(int style)
    {
        // uslub sozlamalari
        float bpm; int[] roots; int[][] chords; float key; int[] scale;
        switch (style)
        {
            case 1:   // shahar: synthwave, Am–F–C–G
                bpm = 112f; key = 110f; roots = new[] { 0, -4, 3, -2 };
                chords = new[] { new[] { 0, 3, 7 }, new[] { -4, 0, 3 }, new[] { 3, 7, 10 }, new[] { -2, 2, 5 } };
                scale = new[] { 0, 2, 3, 5, 7, 8, 10 }; break;
            case 2:   // tog' / qor: epik, Dm–Bb–F–C
                bpm = 96f; key = 146.8f; roots = new[] { 0, -4, 3, -2 };
                chords = new[] { new[] { 0, 3, 7 }, new[] { -4, 0, 3 }, new[] { 3, 7, 10 }, new[] { -2, 2, 5 } };
                scale = new[] { 0, 2, 3, 5, 7, 8, 10 }; break;
            case 3:   // cho'l: frigiy-dominant (sharqona), E
                bpm = 104f; key = 82.4f; roots = new[] { 0, 1, 0, -2 };
                chords = new[] { new[] { 0, 4, 7 }, new[] { 1, 5, 8 }, new[] { 0, 4, 7 }, new[] { -2, 1, 5 } };
                scale = new[] { 0, 1, 4, 5, 7, 8, 10 }; break;
            case 5:   // politsiya: tez, tarang, Em
                bpm = 150f; key = 82.4f; roots = new[] { 0, 0, -4, -2 };
                chords = new[] { new[] { 0, 3, 7 }, new[] { 0, 3, 7 }, new[] { -4, 0, 3 }, new[] { -2, 2, 5 } };
                scale = new[] { 0, 2, 3, 5, 7, 8, 11 }; break;
            default:  // yashil: quvnoq, C–G–Am–F
                bpm = 132f; key = 130.8f; roots = new[] { 0, 7, 9, 5 };
                chords = new[] { new[] { 0, 4, 7 }, new[] { 7, 11, 14 }, new[] { 9, 12, 16 }, new[] { 5, 9, 12 } };
                scale = new[] { 0, 2, 4, 5, 7, 9, 11 }; break;
        }
        float beat = 60f / bpm, bar = beat * 4f, s16 = beat / 4f;
        int bars = 8;
        int n = Mathf.RoundToInt(SR * bar * bars);
        var d = new float[n];
        var rnd = new System.Random(100 + style);
        // kuy: har takt uchun 8 ta nota (gamma pog'onalari, -1 — pauza), takrorlanuvchi motiv
        var mel = new int[bars * 8];
        int deg = 4;
        for (int i = 0; i < mel.Length; i++)
        {
            if (i % 16 >= 8 && i >= 16) { mel[i] = mel[i - 16 + (i % 8 == 7 ? 0 : 0)]; continue; }   // ikkinchi yarmi — motiv takrori
            if (rnd.NextDouble() < (style == 2 ? 0.35 : 0.2)) { mel[i] = -1; continue; }
            deg = Mathf.Clamp(deg + rnd.Next(-2, 3), 0, 9);
            mel[i] = deg;
        }
        float lp = 0f, pad = 0f;   // oddiy past chastotali filtr holatlari
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR;
            int b = (int)(t / bar) % 4;
            float inBar = t % bar, inBeat = t % beat, in16 = t % s16;
            int step16 = (int)(inBar / s16), beatNo = (int)(inBar / beat);
            int root = roots[b];
            float v = 0f;
            float noise = (float)(rnd.NextDouble() * 2 - 1);

            // ---- bass
            int bSemi = root - 12;
            float bEnv;
            int bWave;
            if (style == 1) { bEnv = Mathf.Exp(-(t % (beat / 2f)) * 5f); bWave = 1; }                         // sakkizlik arra
            else if (style == 2) { bEnv = 0.8f + 0.2f * Mathf.Exp(-inBeat * 3f); bWave = 0; }                 // uzun
            else if (style == 3) { bEnv = Mathf.Exp(-inBeat * 2.5f); bWave = 0; if (beatNo % 2 == 1) bSemi += 7; }
            else if (style == 5) { bEnv = Mathf.Exp(-in16 * 18f); bWave = 2; if (step16 % 4 == 3) bSemi += 12; }   // tez o'n oltilik
            else { bEnv = (beatNo % 1 == 0 && (inBeat > beat * 0.5f)) ? Mathf.Exp(-(inBeat - beat * 0.5f) * 8f) : 0f; bWave = 0; } // offbeat
            float bass = Osc(bWave, t * Hz(key, bSemi)) * bEnv * (style == 5 ? 0.18f : 0.26f);
            lp += 0.15f * (bass - lp);
            v += bWave == 1 || bWave == 2 ? lp * 1.4f : bass;

            // ---- akkord (pad)
            var ch = chords[b];
            float p = 0f;
            for (int k = 0; k < 3; k++)
            {
                float f = Hz(key * 2f, ch[k]);
                p += style == 1 ? (Osc(1, t * f) + Osc(1, t * f * 1.006f)) * 0.5f : Osc(style == 2 ? 2 : 3, t * f);
            }
            float padEnv = style == 1 ? 0.55f + 0.45f * Mathf.Exp(-inBeat * 4f)        // "nafas oluvchi" synthwave pad
                         : style == 2 ? Mathf.Clamp01(inBar * 2f) * 0.8f
                         : style == 4 || style == 0 ? (step16 % 4 == 2 ? Mathf.Exp(-(in16) * 10f) : 0f) * 1.6f   // offbeat stab
                         : style == 5 ? (step16 % 8 == 0 || step16 % 8 == 3 || step16 % 8 == 6 ? Mathf.Exp(-in16 * 12f) : 0f) * 1.5f
                         : 0.35f;
            pad += 0.08f * (p - pad);
            v += pad * padEnv * (style == 3 ? 0.03f : 0.045f);

            // ---- kuy (lead)
            int mi = ((int)(t / (beat / 2f))) % mel.Length;
            int dgr = mel[mi];
            if (dgr >= 0)
            {
                float in8 = t % (beat / 2f);
                int semi = scale[dgr % scale.Length] + 12 * (dgr / scale.Length) + 12;
                float f = Hz(key * 2f, semi);
                float vib = style == 3 ? 1f + 0.012f * Mathf.Sin(t * 2f * Mathf.PI * 5.5f) : 1f;   // sharqona titrash
                int lw = style == 1 ? 1 : style == 2 ? 3 : style == 3 ? 0 : 2;
                float env = style == 2 ? Mathf.Min(1f, in8 * 20f) * Mathf.Exp(-in8 * 1.5f) : Mathf.Exp(-in8 * (style == 3 ? 7f : 5f));
                v += Osc(lw, t * f * vib) * env * (lw == 2 || lw == 1 ? 0.045f : 0.07f);
            }

            // ---- barabanlar
            bool kickHit = style == 3 ? (step16 == 0 || step16 == 6 || step16 == 10) : style == 2 ? (step16 == 0 || step16 == 10) : step16 % 4 == 0;
            if (kickHit) v += Mathf.Sin(2f * Mathf.PI * (55f + 90f * Mathf.Exp(-in16 * 30f)) * in16) * Mathf.Exp(-in16 * 12f) * 0.45f;
            if (style == 3)
            {
                // darbuka: "tek" — yuqori qisqa urish, "ka" — shovqinli
                if (step16 == 4 || step16 == 12) v += Mathf.Sin(2f * Mathf.PI * 380f * in16) * Mathf.Exp(-in16 * 40f) * 0.22f;
                if (step16 % 2 == 1 && rnd.NextDouble() < 0.7) v += noise * Mathf.Exp(-in16 * 60f) * 0.05f;
            }
            else if (style == 2)
            {
                // katta "tom"lar
                if (step16 == 8 || step16 == 14 || step16 == 15) v += Mathf.Sin(2f * Mathf.PI * (90f + 40f * Mathf.Exp(-in16 * 20f)) * in16) * Mathf.Exp(-in16 * 9f) * 0.3f;
            }
            else
            {
                bool snare = step16 == 4 || step16 == 12 || (style == 5 && b == 3 && step16 >= 12);
                if (snare) v += noise * Mathf.Exp(-in16 * (style == 1 ? 9f : 16f)) * (style == 1 ? 0.2f : 0.16f);
                if (step16 % 2 == 1 || style == 5) v += noise * Mathf.Exp(-in16 * 80f) * 0.04f;
            }
            d[i] = Mathf.Clamp(v * 0.8f, -1f, 1f);
        }
        // sikl chokini yumshatish
        for (int i = 0; i < 300; i++) { float k = i / 300f; d[i] *= k; d[n - 1 - i] *= k; }
        return d;
    }

    // ------------------------------------------------------------------ turbo, yer, momaqaldiroq
    static float[] WhistleLoop()
    {
        int n = SR;
        var d = new float[n];
        var rnd = new System.Random(21);
        float y = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR;
            y += 0.5f * ((float)(rnd.NextDouble() * 2 - 1) - y);
            d[i] = (Mathf.Sin(2f * Mathf.PI * 2400f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 4800f * t) * 0.15f + y * 0.25f) * 0.25f;
        }
        return d;
    }

    static float[] BlowOff()
    {
        int n = (int)(SR * 0.45f);
        var d = new float[n];
        var rnd = new System.Random(22);
        float y = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            y += Mathf.Lerp(0.6f, 0.15f, t) * ((float)(rnd.NextDouble() * 2 - 1) - y);
            float flutter = 1f - 0.35f * Mathf.Max(0f, Mathf.Sin(t * 70f));     // "chu-chu-chu" titrashi
            d[i] = y * Mathf.Exp(-t * 4f) * Mathf.Min(1f, t * 40f) * flutter * 0.7f;
        }
        return d;
    }

    static float[] Thunder()
    {
        int n = SR * 3;
        var d = new float[n];
        var rnd = new System.Random(23);
        float y = 0f, y2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR;
            y += 0.04f * ((float)(rnd.NextDouble() * 2 - 1) - y);
            y2 += 0.3f * ((float)(rnd.NextDouble() * 2 - 1) - y2);
            float crack = t < 0.25f ? y2 * Mathf.Exp(-t * 14f) : 0f;
            float rumble = y * Mathf.Exp(-t * 1.1f) * (1f + 0.5f * Mathf.Sin(t * 9f));
            d[i] = (crack * 0.8f + rumble * 6f) * 0.5f;
        }
        return d;
    }

    /// <summary>Yer turi ovozlari: 0 o't (yumshoq shitirlash), 1 qum (shuvullash), 2 qor (g'ijirlash), 3 shag'al (tarsillash).</summary>
    static float[] GroundLoop(int kind)
    {
        int n = SR;
        var d = new float[n];
        var rnd = new System.Random(30 + kind);
        float y = 0f;
        float smooth = kind == 0 ? 0.08f : kind == 1 ? 0.35f : kind == 2 ? 0.25f : 0.2f;
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < n; i++)
            {
                y += smooth * ((float)(rnd.NextDouble() * 2 - 1) - y);
                if (pass == 0) continue;
                float v = y * 2.2f;
                if (kind == 2 && rnd.NextDouble() < 0.004) v += (float)(rnd.NextDouble() - 0.5) * 1.6f;     // qor: g'ijir
                if (kind == 3 && rnd.NextDouble() < 0.012) v += (float)(rnd.NextDouble() - 0.5) * 2.2f;     // shag'al: tosh urilishi
                if (kind == 0) v *= 0.7f + 0.3f * Mathf.Sin(i / (float)SR * 2f * Mathf.PI * 7f);              // o't: to'lqinli shitirlash
                d[i] = v * 0.22f;
            }
        return d;
    }

    static float[] WetSkid()
    {
        int n = SR;
        var d = new float[n];
        var rnd = new System.Random(24);
        float y = 0f;
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < n; i++)
            {
                y += 0.55f * ((float)(rnd.NextDouble() * 2 - 1) - y);
                if (pass == 1) d[i] = (y * 0.8f + Mathf.Sin(2f * Mathf.PI * 900f * i / SR) * 0.06f) * 0.22f;
            }
        return d;
    }

    void BuildAudio2()
    {
        if (turboSrc != null) return;
        turboSrc = gameObject.AddComponent<AudioSource>();
        offSrc = gameObject.AddComponent<AudioSource>();
        whistleClip = MakeClip("turbo", WhistleLoop());
        bovClip = MakeClip("blow_off", BlowOff());
        thunderClip = MakeClip("momaqaldiroq", Thunder());
        wetSkidClip = MakeClip("hol_shina", WetSkid());
        for (int k = 0; k < offClips.Length; k++) offClips[k] = MakeClip("yer_" + k, GroundLoop(k));
        foreach (var s in new[] { turboSrc, offSrc }) { s.loop = true; s.playOnAwake = false; s.volume = 0f; }
        turboSrc.clip = whistleClip;
    }

    /// <summary>Turbo bor mashinalar (V8 muskul-karlarda yo'q).</summary>
    bool HasTurbo(int m) => m >= 0 && m < Models.Length && Models[m].key != "muscle" && Models[m].key != "camaro";

    void UpdateAudio2(float dt)
    {
        if (engineSrc == null) return;
        BuildAudio2();
        // momaqaldiroq: chaqmoqdan biroz keyin
        if (weather != null && weather.TakeLightning() && save.sound) StartCoroutine(ThunderLater(Random.Range(0.25f, 1.1f)));

        bool on = save.sound && (state == State.Race || state == State.Countdown) && player != null;
        if (!on)
        {
            if (turboSrc.isPlaying) turboSrc.Stop();
            if (offSrc.isPlaying) offSrc.Stop();
            spool = 0f;
            return;
        }
        // ---- turbo
        bool turbo = PlayerTurbo;
        float k = Mathf.Clamp01(Mathf.Abs(player.speed) / (CarController.MaxSpeed * player.topMul));
        bool thr = player.throttling && state == State.Race;
        spool = Mathf.MoveTowards(spool, thr ? 0.35f + 0.65f * k : 0f, dt * (thr ? 0.9f : 4f));
        bovCd = Mathf.Max(0f, bovCd - dt);
        if (turbo)
        {
            if (!turboSrc.isPlaying) turboSrc.Play();
            turboSrc.volume = spool * spool * 0.16f * (player.nitroOn ? 1.3f : 1f);
            turboSrc.pitch = 0.6f + spool * 0.75f;
            if (lastThr && !thr && spool > 0.5f && bovCd <= 0f)   // gaz qo'yib yuborildi — klapan "pshh"
            {
                sfxSrc.PlayOneShot(bovClip, 0.55f * spool);
                bovCd = 0.8f;
            }
        }
        else if (turboSrc.isPlaying) turboSrc.Stop();
        lastThr = thr;

        // ---- yer: trassadan chiqqanda
        int th = ThemeOf(trackIndex);
        int gk = th == 4 ? 1 : th == 2 ? 2 : th == 3 ? 3 : 0;
        if (weather != null && weather.kind == ObHavo.Kind.Snow) gk = 2;
        if (offSrc.clip != offClips[gk]) { offSrc.Stop(); offSrc.clip = offClips[gk]; }
        float offV = !player.onTrack && state == State.Race ? Mathf.Clamp01(Mathf.Abs(player.speed) / 2.2f) * 0.5f : 0f;
        if (!offSrc.isPlaying) offSrc.Play();
        offSrc.volume = Mathf.MoveTowards(offSrc.volume, offV, dt * 4f);
        offSrc.pitch = 0.75f + 0.4f * k;

        // ---- asfaltda: quruq — chiyillash, ho'l — shivillash
        bool wet = weather != null && (weather.kind == ObHavo.Kind.Rain || weather.kind == ObHavo.Kind.Snow);
        if (dryClip == null) dryClip = skidSrc.clip;
        var want = wet ? wetSkidClip : dryClip;
        if (skidSrc.clip != want) { skidSrc.Stop(); skidSrc.clip = want; skidSrc.Play(); }
        if (!player.onTrack) skidSrc.volume = Mathf.MoveTowards(skidSrc.volume, 0f, dt * 6f);   // o'tda chiyillamaydi
    }

    System.Collections.IEnumerator ThunderLater(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (save.sound && thunderClip != null) sfxSrc.PlayOneShot(thunderClip, 0.9f);
    }
}
