using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bosh menyu oynalari: Bosh oyna (asosiy bo'limlar), Poygaga tayyorlanish (rejim, trassa, mashina, sozlamalar)
/// va Kunlik vazifalar. Har oyna alohida, sahifalar orasida silliq siljish animatsiyasi bor.
/// </summary>
public partial class RaceManager
{
    enum MenuPage { Home, Play, Daily, Gift, Collection, Weekly, Stats, Missions }
    MenuPage menuPage = MenuPage.Home;
    float pageT = 1f;                       // 0 → 1: sahifa kirish animatsiyasi
    int pageDir = 1;                        // siljish yo'nalishi (+1 o'ngdan, -1 chapdan)
    Texture2D gearTex, trophyTex, flagTex, checkTex, powerTex, clockTex, gradTex, glowTex;
    readonly Dictionary<int, Texture2D> trackPreviews = new Dictionary<int, Texture2D>();

    void GoPage(MenuPage p)
    {
        if (p == menuPage) return;
        pageDir = p == MenuPage.Home ? -1 : 1;
        menuPage = p;
        pageT = 0f;
        if (p == MenuPage.Play && save.mode == (int)Mode.Career) { save.mode = (int)Mode.Race; WriteSave(); }
    }

    void BuildMenuIcons()
    {
        // tishli g'ildirak (sozlamalar)
        gearTex = MakeTex(96, (u, v) =>
        {
            float x = u - 0.5f, y = v - 0.5f, d = Mathf.Sqrt(x * x + y * y);
            if (d < 0.13f) return 0f;
            if (d < 0.33f) return 1f;
            float a = Mathf.Repeat(Mathf.Atan2(y, x) * Mathf.Rad2Deg + 22.5f, 45f);
            return d < 0.46f && a > 12f && a < 33f ? 1f : 0f;
        });
        // kubok (yutuqlar)
        trophyTex = MakeTex(96, (u, v) =>
        {
            float bx = (u - 0.5f) / 0.27f, by = (v - 0.86f) / 0.46f;
            if (v <= 0.86f && v >= 0.42f && bx * bx + by * by <= 1f) return 1f;
            if (v > 0.84f && v < 0.9f && Mathf.Abs(u - 0.5f) < 0.29f) return 1f;
            foreach (float hx in new[] { 0.2f, 0.8f })
            {
                float dx = u - hx, dy = v - 0.7f, dd = Mathf.Sqrt(dx * dx + dy * dy);
                if (dd > 0.07f && dd < 0.115f && (hx < 0.5f ? u < 0.3f : u > 0.7f)) return 1f;
            }
            if (Mathf.Abs(u - 0.5f) < 0.05f && v > 0.22f && v < 0.44f) return 1f;
            if (Mathf.Abs(u - 0.5f) < 0.2f && v > 0.1f && v < 0.22f) return 1f;
            return 0f;
        });
        // shashkali bayroq (karyera / poyga)
        flagTex = MakeTex(96, (u, v) =>
        {
            if (u > 0.16f && u < 0.23f && v > 0.06f && v < 0.94f) return 1f;
            if (u >= 0.23f && u <= 0.86f && v >= 0.46f && v <= 0.9f)
            {
                int cx = Mathf.FloorToInt((u - 0.23f) / 0.105f), cy = Mathf.FloorToInt((v - 0.46f) / 0.11f);
                return (cx + cy) % 2 == 0 ? 1f : 0.3f;
            }
            return 0f;
        });
        // belgi (kunlik vazifalar)
        checkTex = MakeTex(96, (u, v) =>
        {
            float x = u - 0.5f, y = v - 0.5f;
            float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y));
            if (edge > 0.36f && edge < 0.43f) return 1f;
            float d1 = SegDist(u, v, 0.28f, 0.52f, 0.44f, 0.34f), d2 = SegDist(u, v, 0.44f, 0.34f, 0.74f, 0.7f);
            return Mathf.Min(d1, d2) < 0.055f ? 1f : 0f;
        });
        // o'chirish belgisi (chiqish)
        powerTex = MakeTex(96, (u, v) =>
        {
            float x = u - 0.5f, y = v - 0.46f, d = Mathf.Sqrt(x * x + y * y);
            float ang = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
            if (d > 0.27f && d < 0.35f && Mathf.Abs(Mathf.DeltaAngle(ang, 90f)) > 38f) return 1f;
            return Mathf.Abs(u - 0.5f) < 0.045f && v > 0.5f && v < 0.92f ? 1f : 0f;
        });
        // soat (vaqt sinovi)
        clockTex = MakeTex(96, (u, v) =>
        {
            float x = u - 0.5f, y = v - 0.5f, d = Mathf.Sqrt(x * x + y * y);
            if (d > 0.36f && d < 0.44f) return 1f;
            if (SegDist(u, v, 0.5f, 0.5f, 0.5f, 0.78f) < 0.04f) return 1f;
            if (SegDist(u, v, 0.5f, 0.5f, 0.7f, 0.4f) < 0.04f) return 1f;
            return d < 0.06f ? 1f : 0f;
        });
        // gorizontal gradient (chapdan o'ngga yo'qolib boradi) va yumshoq dog' (porlash)
        gradTex = new Texture2D(256, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        for (int x = 0; x < 256; x++)
        {
            float t = x / 255f;
            gradTex.SetPixel(x, 0, new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, t)));
        }
        gradTex.Apply(false, true);
        glowTex = MakeTex(128, (u, v) =>
        {
            float x = (u - 0.5f) * 2f, y = (v - 0.5f) * 2f, d = Mathf.Sqrt(x * x + y * y);
            return Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d);
        });
    }

    static float SegDist(float px, float py, float ax, float ay, float bx, float by)
    {
        float dx = bx - ax, dy = by - ay;
        float t = Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy));
        float qx = ax + dx * t - px, qy = ay + dy * t - py;
        return Mathf.Sqrt(qx * qx + qy * qy);
    }

    void DestroyMenuIcons()
    {
        foreach (var t in new[] { gearTex, trophyTex, flagTex, checkTex, powerTex, clockTex, gradTex, glowTex })
            if (t != null) Destroy(t);
        foreach (var t in trackPreviews.Values) if (t != null) Destroy(t);
        trackPreviews.Clear();
    }

    // ------------------------------------------------------------------ umumiy bezaklar
    /// <summary>Shashkali chiziq (poyga bayrog'i naqshi).</summary>
    void Checker(Rect r, int rows, float alpha)
    {
        float s = r.height / rows;
        int cols = Mathf.CeilToInt(r.width / s);
        for (int y = 0; y < rows; y++)
        for (int x = 0; x < cols; x++)
        {
            float w = Mathf.Min(s, r.xMax - (r.x + x * s));
            Box(new Rect(r.x + x * s, r.y + y * s, w, s), (x + y) % 2 == 0 ? new Color(1f, 1f, 1f, alpha) : new Color(0f, 0f, 0f, alpha * 0.8f), 0f);
        }
    }

    /// <summary>Menyu fon qatlami: yengil qorayish + chap tomonda chuqur gradient.</summary>
    void MenuBackdrop(float leftWidth)
    {
        Overlay(0.28f);
        if (gradTex != null)
        {
            var old = GUI.color;
            GUI.color = new Color(0.03f, 0.035f, 0.06f, 0.92f);
            GUI.DrawTexture(new Rect(-400, -400, leftWidth + 400, VH + 800), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(leftWidth, -400, 420, VH + 800), gradTex);
            GUI.color = old;
        }
    }

    /// <summary>Sarlavha: "POYGA" + "2D", qiya qizil chiziq va shashka.</summary>
    void Logo(float x, float y, float size)
    {
        var st = Style(Mathf.RoundToInt(size), true, TextAnchor.UpperLeft);
        st.fontStyle = FontStyle.BoldAndItalic;
        string p = Til.T("POYGA");
        var sz = st.CalcSize(new GUIContent(p));
        st.normal.textColor = new Color(0f, 0f, 0f, 0.6f);
        GUI.Label(new Rect(x + 4, y + 5, sz.x + 10, sz.y), p, st);
        st.normal.textColor = Gold;
        GUI.Label(new Rect(x, y, sz.x + 10, sz.y), p, st);
        var b = new Rect(x + sz.x + 8, y + size * 0.18f, size * 1.25f, size * 0.86f);
        Box(new Rect(b.x + 3, b.y + 4, b.width, b.height), new Color(0, 0, 0, 0.45f), 10);
        Box(b, new Color(0.88f, 0.16f, 0.16f), 10);
        Box(new Rect(b.x + 3, b.y + 3, b.width - 6, b.height * 0.42f), new Color(1f, 1f, 1f, 0.16f), 8);
        st.normal.textColor = Color.white;
        st.alignment = TextAnchor.MiddleCenter;
        GUI.Label(b, "2D", st);
        st.alignment = TextAnchor.UpperLeft;
        st.fontStyle = FontStyle.Bold;
        Checker(new Rect(x + 4, y + size * 1.14f, sz.x + b.width + 4, 12), 2, 0.55f);
    }

    /// <summary>Bosh oynadagi katta tugma: ikonka, sarlavha, izoh, rang chizig'i va o'ng tomonda "›".</summary>
    bool MenuTile(Rect r, Texture2D icon, string title, string sub, Color accent, bool primary, string badge = null)
    {
        bool hover = r.Contains(Event.current.mousePosition);
        bool down = hover && PointerDown();
        float lift = hover && !down ? -2f : down ? 2f : 0f;
        var dr = new Rect(r.x + (hover ? 6f : 0f), r.y + lift, r.width, r.height);
        Box(new Rect(r.x, r.y + 6, r.width, r.height), new Color(0, 0, 0, 0.4f), 14);
        if (primary)
        {
            Box(new Rect(dr.x, dr.y + 4, dr.width, dr.height), new Color(0.62f, 0.42f, 0.02f), 14);
            Box(dr, hover ? new Color(1f, 0.84f, 0.3f) : Gold, 14);
            Box(new Rect(dr.x + 3, dr.y + 3, dr.width - 6, dr.height * 0.42f), new Color(1f, 1f, 1f, 0.24f), 11);
        }
        else
        {
            Box(dr, hover ? new Color(0.2f, 0.23f, 0.33f, 0.97f) : new Color(0.11f, 0.13f, 0.19f, 0.94f), 14);
            Box(new Rect(dr.x + 3, dr.y + 3, dr.width - 6, dr.height * 0.4f), new Color(1f, 1f, 1f, 0.04f), 11);
            Box(new Rect(dr.x, dr.y, 6, dr.height), accent, 3);   // chap rang chizig'i
            if (hover) Outline(dr, A(accent, 0.75f), 2f, 14);
            else Outline(dr, new Color(1f, 1f, 1f, 0.08f), 1.5f, 14);
        }
        Color fg = primary ? new Color(0.16f, 0.11f, 0.02f) : Color.white;
        Color sg = primary ? new Color(0.3f, 0.2f, 0.04f) : Muted;
        float isz = dr.height * (primary ? 0.56f : string.IsNullOrEmpty(sub) ? 0.44f : 0.52f);
        var ib = new Rect(dr.x + 18, dr.center.y - isz / 2f - 2f, isz + 4f, isz + 4f);
        if (!primary) Box(new Rect(ib.x - 4, ib.y - 4, ib.width + 8, ib.height + 8), A(accent, 0.18f), (ib.width + 8) / 2f);
        Icon(new Rect(ib.x + 2, ib.y + 2, isz, isz), icon, primary ? fg : accent);
        float tx = ib.xMax + (string.IsNullOrEmpty(sub) ? 12 : 18);
        bool hasSub = !string.IsNullOrEmpty(sub);
        bool narrow = r.width < 300f;   // yarim kenglikdagi plitka: kichikroq yozuv, belgi burchakda, strelkasiz
        float tw = dr.width - tx + dr.x - (narrow ? 10 : 50);
        Text(new Rect(tx, dr.y + (hasSub ? dr.height * 0.12f : 0f), tw, hasSub ? dr.height * 0.48f : dr.height),
             title, primary ? 30 : narrow ? (r.width < 180f ? 14 : 18) : hasSub ? 21 : 18, fg, true, TextAnchor.MiddleLeft, !primary);
        if (hasSub) Text(new Rect(tx, dr.y + dr.height * 0.55f, tw, dr.height * 0.34f), sub, primary ? 15 : narrow ? 13 : 14, sg, false, TextAnchor.MiddleLeft, false);
        if (!string.IsNullOrEmpty(badge))
        {
            var bb = narrow ? new Rect(dr.xMax - 20, dr.y - 8, 26, 26) : new Rect(dr.xMax - 92, dr.center.y - 13, 44, 26);
            Box(bb, RedC, 13);
            Text(bb, badge, 15, Color.white, true);
        }
        if ((!string.IsNullOrEmpty(sub) || primary) && !narrow)
            Icon(new Rect(dr.xMax - 38, dr.center.y - 11, 22, 22), triTex, primary ? fg : new Color(1f, 1f, 1f, hover ? 0.9f : 0.4f));
        if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { Play(clickClip); return true; }
        return false;
    }

    /// <summary>Tanga va G'alabalar paneli (o'ng yuqorida).</summary>
    void ProfileBar(bool withGarage)
    {
        var gb = new Rect(VW - Safe - 200, Safe, 200, 50);
        if (Button(gb, "", true, false, 20, 25f) && withGarage) { OpenGarage(); return; }
        DrawCoin(new Rect(gb.x + 16, gb.y + 12, 26, 26));
        Text(new Rect(gb.x + 50, gb.y, gb.width - 60, gb.height), save.coins.ToString(), 22, Gold, true, TextAnchor.MiddleLeft);
        DrawLevelBadge(new Rect(gb.x - 230, Safe, 220, 50));   // daraja, unvon va XP chizig'i
    }

    /// <summary>Oyna sarlavhasi: qiya oltin harflar va ostida shashkali chiziq (Garaj, Sozlamalar, Yutuqlar, Karyera).</summary>
    void ScreenTitle(string title, int size = 52)
    {
        var st = Style(size, true, TextAnchor.MiddleCenter);
        st.fontStyle = FontStyle.BoldAndItalic;
        string t = Til.T(title);
        st.normal.textColor = new Color(0, 0, 0, 0.6f);
        GUI.Label(new Rect(3, 13, VW, 64), t, st);
        st.normal.textColor = Gold;
        GUI.Label(new Rect(0, 10, VW, 64), t, st);
        st.fontStyle = FontStyle.Bold;
        Checker(new Rect(VW / 2 - 80, 70, 160, 8), 2, 0.5f);
    }

    void PageHeader(string title, MenuPage back)
    {
        if (Button(new Rect(Safe, Safe, 150, 52), "Orqaga", true, false, 22)) { GoPage(back); return; }
        var st = Style(36, true, TextAnchor.MiddleLeft);
        st.fontStyle = FontStyle.BoldAndItalic;
        string t = Til.T(title);
        float x = Safe + 172;
        st.normal.textColor = new Color(0, 0, 0, 0.6f);
        GUI.Label(new Rect(x + 3, Safe + 3, 560, 52), t, st);
        st.normal.textColor = Gold;
        GUI.Label(new Rect(x, Safe, 560, 52), t, st);
        float tw = st.CalcSize(new GUIContent(t)).x;
        st.fontStyle = FontStyle.Bold;
        Checker(new Rect(x + 2, Safe + 52, Mathf.Min(tw, 420f), 8), 2, 0.5f);
    }

    // ------------------------------------------------------------------ menyu (sahifalar)
    void DrawMenu()
    {
        pageT = Mathf.MoveTowards(pageT, 1f, Time.unscaledDeltaTime * 4.5f);
        float e = 1f - Mathf.Pow(1f - pageT, 3f);
        var m0 = GUI.matrix;
        GUI.matrix = m0 * Matrix4x4.Translate(new Vector3((1f - e) * 70f * pageDir, 0f, 0f));
        switch (menuPage)
        {
            case MenuPage.Play: DrawPlayPage(); break;
            case MenuPage.Daily: DrawDailyPage(); break;
            case MenuPage.Gift: DrawGiftPage(); break;
            case MenuPage.Collection: DrawCollectionPage(); break;
            case MenuPage.Weekly: DrawWeeklyPage(); break;
            case MenuPage.Stats: DrawStatsPage(); break;
            case MenuPage.Missions: DrawMissionsPage(); break;
            default: DrawHome(); break;
        }
        GUI.matrix = m0;
        // qisqa xabar (pastda)
        if (camFlash > 0f)
        {
            var cr = new Rect(VW / 2 - 330, VH - Safe - 34, 660, 34);
            float a = Mathf.Clamp01(camFlash / 0.4f);
            Box(cr, new Color(0.03f, 0.04f, 0.07f, 0.85f * a), 17);
            Text(cr, camFlashText, 17, A(Gold, a), true);
        }
    }

    // ------------------------------------------------------------------ 1. Bosh oyna
    void DrawHome()
    {
        MenuBackdrop(520);
        Logo(64, 40, 84);
        Text(new Rect(70, 168, 460, 24), "Tezlik  •  Mahorat  •  G'alaba", 17, Muted, true, TextAnchor.MiddleLeft, false);

        // til va qo'llanma (yuqori o'ngda)
        ProfileBar(true);
        if (Button(new Rect(VW - Safe - 200 - 230 - 116, Safe, 56, 50), Til.LangCodes[save.lang], true, false, 17, 16f)) CycleLang();
        if (Button(new Rect(VW - Safe - 200 - 230 - 54, Safe, 44, 50), "?", true, false, 20, 16f))
        {
            save.tutorialDone = false;
            WriteSave();
            camFlash = 1.6f;
            camFlashText = Til.T("Qo'llanma qayta ko'rsatiladi");
        }

        // ---- bo'limlar
        float x = 64, w = 440, y = 214;
        if (MenuTile(new Rect(x, y, w, 82), triTex, "O'YNASH", "Poyga, turnir yoki vaqt sinovi", Gold, true)) { GoPage(MenuPage.Play); return; }
        y += 94;
        int cStars = CareerTotalStars, cMax = Career.Length * 3;
        float hw0 = (w - 10f) / 2f;
        if (MenuTile(new Rect(x, y, hw0, 56), flagTex, "KARYERA", Til.F("{0} / {1} yulduz", cStars, cMax), new Color(0.98f, 0.45f, 0.3f), false))
        { save.mode = (int)Mode.Career; WriteSave(); state = State.Career; return; }
        if (MenuTile(new Rect(x + hw0 + 10, y, hw0, 56), trophyTex, "HAFTALIK", Til.T(WeeklyNow.title), Gold, false, save.weekKey != WeekIndex || save.weekBest <= 0f ? "!" : null))
        { GoPage(MenuPage.Weekly); return; }
        y += 64;
        int owned = 0;
        for (int i = 0; i < Models.Length; i++) if (Owned(i)) owned++;
        if (MenuTile(new Rect(x, y, hw0, 56), wheelTex, "GARAJ", Til.F("{0} / {1} mashina", owned, Models.Length), new Color(0.3f, 0.62f, 1f), false))
        { OpenGarage(); return; }
        if (MenuTile(new Rect(x + hw0 + 10, y, hw0, 56), starTex, "STATISTIKA", Til.F("{0}-daraja", Level), new Color(0.55f, 0.85f, 1f), false))
        { GoPage(MenuPage.Stats); return; }
        y += 64;
        float hw = (w - 10f) / 2f;
        EnsureGiftIcons();
        if (MenuTile(new Rect(x, y, hw, 56), trophyTex, "YUTUQLAR", Til.F("{0} / {1}", AchCount, Ach.Length), new Color(1f, 0.78f, 0.2f), false))
        { state = State.Achievements; return; }
        int cr = CollReadyCount;
        if (MenuTile(new Rect(x + hw + 10, y, hw, 56), wheelTex, "KOLLEKSIYA", Til.F("{0} / {1} mashina", CollCount, Models.Length), new Color(1f, 0.62f, 0.25f), false, cr > 0 ? cr.ToString() : null))
        { GoPage(MenuPage.Collection); return; }
        y += 64;
        EnsureDaily();
        int dLeft = 0;
        for (int i = 0; i < 3; i++) if (!save.dailyDone[i]) dLeft++;
        if (MenuTile(new Rect(x, y, hw, 56), checkTex, "VAZIFALAR", dLeft > 0 ? Til.F("yana {0} ta", dLeft) : Til.T("bajarildi!"),
                     GreenC, false, dLeft > 0 ? dLeft.ToString() : null))
        { GoPage(MenuPage.Daily); return; }
        if (MenuTile(new Rect(x + hw + 10, y, hw, 56), giftTex, "SOVG'A", GiftReady ? Til.F("{0}-kun: +{1}", GiftDay + 1, GiftCoins[GiftDay]) : Til.T("ertaga yana"),
                     new Color(1f, 0.45f, 0.75f), false, GiftReady ? "!" : null))
        { GoPage(MenuPage.Gift); return; }
        y += 64;
        int mDone = 0;
        for (int i = 0; i < Missions.Length; i++) if (MissionStars(i) > 0) mDone++;
        if (MenuTile(new Rect(x, y, hw, 52), flagTex, "MISSIYALAR", Til.F("{0} / {1}", mDone, Missions.Length), new Color(0.45f, 0.65f, 1f), false, mDone < Missions.Length ? "!" : null))
        { GoPage(MenuPage.Missions); return; }
        if (MenuTile(new Rect(x + hw + 10, y, hw - 56, 52), gearTex, "SOZLAMALAR", null, new Color(0.7f, 0.74f, 0.85f), false)) { OpenSettings(); return; }
        if (MenuTile(new Rect(x + 2 * hw + 10 - 48, y, 48, 52), powerTex, "", null, RedC, false))
        {
            WriteSave();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---- o'ngda: tanlangan mashina vitrinasi
        DrawShowcase(new Rect(640, 150, 580, 470));

        Box(new Rect(VW / 2 - 330, VH - Safe - 30, 660, 30), new Color(0.03f, 0.04f, 0.07f, 0.6f), 15);
        if (camFlash <= 0f)
            Text(new Rect(0, VH - Safe - 30, VW, 30), "Enter — o'ynash   •   W/S — mashina   •   G — garaj   •   L — til", 15, Muted);
    }

    /// <summary>Mashina vitrinasi: porlayotgan podium, katta rasm, nomi, xususiyatlari va almashtirish strelkalari.</summary>
    void DrawShowcase(Rect r)
    {
        int m = save.car;
        var md = Models[m];
        Color pc = PaintColorOf(m);
        float t = Time.unscaledTime;
        // porlash; 3D vitrina (aylanuvchi model) yoki 2D podium + rasm
        Icon(new Rect(r.center.x - 300, r.y + 40, 600, 360), glowTex, A(pc, 0.35f));
        if (!DrawShowcaseRT(new Rect(r.center.x - 290, r.y + 84, 580, 290)))
        {
            var pod = new Rect(r.center.x - 230, r.y + 268, 460, 70);
            Icon(new Rect(pod.x, pod.y + 8, pod.width, pod.height), circleTex, new Color(0f, 0f, 0f, 0.45f));
            Icon(pod, circleTex, new Color(0.16f, 0.18f, 0.25f, 0.95f));
            Icon(new Rect(pod.x + 18, pod.y + 6, pod.width - 36, pod.height - 16), circleTex, new Color(0.24f, 0.27f, 0.36f, 0.95f));
            float ring = 0.5f + 0.5f * Mathf.Sin(t * 2f);
            Outline(new Rect(pod.x + 4, pod.y + 2, pod.width - 8, pod.height - 6), A(pc, 0.35f + 0.35f * ring), 2.5f, pod.height / 2f);
            float bob = Mathf.Sin(t * 2.2f) * 3f;
            DrawCarSprite(new Rect(r.center.x - 230, r.y + 114 + bob, 460, 158), PlayerSprite(m));
        }
        Text(new Rect(r.x, r.y + 6, r.width, 22), Til.F("MASHINA  {0} / {1}", m + 1, Models.Length), 15, Muted, true);
        var nst = Style(40, true, TextAnchor.MiddleCenter);
        nst.fontStyle = FontStyle.BoldAndItalic;
        nst.normal.textColor = new Color(0, 0, 0, 0.6f);
        GUI.Label(new Rect(r.x + 3, r.y + 31, r.width, 50), Til.T(md.name), nst);
        nst.normal.textColor = Color.white;
        GUI.Label(new Rect(r.x, r.y + 28, r.width, 50), Til.T(md.name), nst);
        nst.fontStyle = FontStyle.Bold;
        if (Owned(m)) Text(new Rect(r.x, r.y + 76, r.width, 22), md.note, 16, A(pc, 1f), true, TextAnchor.MiddleCenter, false);
        else
        {
            DrawCoin(new Rect(r.center.x - 110, r.y + 78, 18, 18));
            Text(new Rect(r.center.x - 86, r.y + 76, 220, 22), Til.F("{0} — garajda oching", md.price), 16, new Color(1f, 0.7f, 0.4f), true, TextAnchor.MiddleLeft, false);
        }
        if (RoundArrow(new Rect(r.x + 10, r.y + 176, 56, 56), true)) SelectCar(-1);
        if (RoundArrow(new Rect(r.xMax - 66, r.y + 176, 56, 56), false)) SelectCar(1);

        // xususiyatlar paneli
        var sp = new Rect(r.center.x - 230, r.y + 356, 460, 104);
        PanelBox(sp, 16, 0.9f);
        for (int si = 0; si < 3; si++)
            StatBar(new Rect(sp.x + 24, sp.y + 12 + si * 28, sp.width - 48, 24), StatNames[si], StatValue(m, si));
        // nuqtalar
        float dx = r.center.x - (Models.Length * 16f) / 2f;
        for (int i = 0; i < Models.Length; i++)
        {
            bool cur = i == m;
            Box(new Rect(dx + (cur ? 0 : 3), sp.yMax + 14, cur ? 16 : 10, 10), cur ? pc : new Color(1f, 1f, 1f, Owned(i) ? 0.45f : 0.18f), 5);
            dx += 16f;
        }
    }

    // ------------------------------------------------------------------ 2. Poygaga tayyorlanish
    static readonly string[] ModeDesc = { "4 mashina, 3 aylana", "3 trassa, ochkolar", "Raqiblarsiz, rekord uchun" };

    void DrawPlayPage()
    {
        Overlay(0.62f);
        PageHeader("POYGAGA TAYYORLANISH", MenuPage.Home);
        ProfileBar(true);
        if (menuPage != MenuPage.Play) return;

        // ---- rejim kartalari
        // vaqt sinovi endi Missiyalar bo'limida: bu yerda Poyga, Turnir va 2 o'yinchi
        if (save.mode == (int)Mode.TimeTrial) { save.mode = (int)Mode.Race; WriteSave(); }
        float cw = 238, gap = 14, fullW = 4 * cw + 3 * gap, mw = (fullW - 2 * gap) / 3f, ch = 92, x0 = VW / 2 - fullW / 2f, y0 = 104;
        var icons = new[] { flagTex, trophyTex };
        var cols = new[] { new Color(0.98f, 0.45f, 0.3f), Gold };
        for (int i = 0; i < 2; i++)
        {
            var r = new Rect(x0 + i * (mw + gap), y0, mw, ch);
            if (ChoiceCard(r, icons[i], ModeNames[i], ModeDesc[i], cols[i], save.mode == i)) { save.mode = i; WriteSave(); }
        }
        bool canTwo = mode == Mode.Race;
        var tr2 = new Rect(x0 + 2 * (mw + gap), y0, mw, ch);
        if (ChoiceCard(tr2, wheelTex, "2 O'YINCHI", canTwo ? (save.twoPlayer ? "Yoqilgan — bitta ekranda" : "Bitta ekranda ikki kishi") : "Faqat oddiy poygada",
                       new Color(0.75f, 0.45f, 1f), canTwo && save.twoPlayer, canTwo))
        { save.twoPlayer = !save.twoPlayer; WriteSave(); }

        // ---- trassa (chapda) va mashina (o'ngda)
        var card = new Rect(x0, 214, 2 * cw + gap + 150, 300);
        bool locked = DrawTrackPanel(card);
        var cc = new Rect(card.xMax + gap, 214, x0 + 4 * cw + 3 * gap - card.xMax - gap, 300);
        DrawCarPanel(cc);

        // ---- pastki qator: qiyinlik, poyga turi, ob-havo, kamera, muharrir
        float by = 530;
        bool tt = mode == Mode.TimeTrial;
        Text(new Rect(x0, by, 300, 20), tt ? "QIYINLIK (raqiblarsiz)" : "QIYINLIK", 14, Muted, true, TextAnchor.MiddleLeft, false);
        int nd = Segmented(new Rect(x0, by + 22, 300, 46), DiffNames, save.difficulty, !tt, 17);
        if (nd != save.difficulty) { save.difficulty = nd; WriteSave(); }
        float vx = x0 + 316, bw = 94f;
        if (mode == Mode.Race)
        {
            Text(new Rect(vx, by, 300, 20), "POYGA TURI", 14, Muted, true, TextAnchor.MiddleLeft, false);
            // 6 tur: 3 ustun × 2 qator (politsiya va drift ikki kishilik o'yinda yo'q)
            float gw = (4 * bw + 18 - 12) / 3f;   // 5 tur + missiyalar: 3 ustun × 2 qator
            if (!VariantInMenu(save.variant)) { save.variant = 0; WriteSave(); }   // politsiya va chiqib ketish — Missiyalarda
            for (int j = 0; j < MenuVariants.Length; j++)
            {
                int i = MenuVariants[j];
                bool okV = i < 4 || !save.twoPlayer;
                var vr = new Rect(vx + (j % 3) * (gw + 6), by + 20 + (j / 3) * 34, gw, 30);
                if (Button(vr, VariantNames[i], okV, save.variant == i, 12, 12f)) { save.variant = i; WriteSave(); }
            }
            // oltinchi katak: missiyalarga yo'llanma
            var mv = new Rect(vx + 2 * (gw + 6), by + 54, gw, 30);
            if (Button(mv, "Missiyalar ›", true, false, 12, 12f)) { GoPage(MenuPage.Missions); return; }
            Text(new Rect(vx, by + 85, 4 * bw + 18, 15), save.twoPlayer && save.variant >= 4 ? "Ikki kishilik o'yinda bu tur yo'q" : VariantDesc[save.variant], 12, Muted, false, TextAnchor.MiddleLeft, false);
        }
        else
        {
            Text(new Rect(vx, by, 300, 20), "TANLANGAN REJIM", 14, Muted, true, TextAnchor.MiddleLeft, false);
            Text(new Rect(vx, by + 22, 4 * bw + 18, 46), ModeDesc[Mathf.Clamp(save.mode, 0, 2)], 18, Color.white, true, TextAnchor.MiddleLeft);
        }
        float ox = x0, oy = by + 100, ow = 140;
        if (Button(new Rect(ox, oy, ow, 46), save.weather <= 0 ? "Havo: Avto" : WeatherOptions[save.weather], true, false, 15, 14f)) CycleWeather();
        if (Button(new Rect(ox + ow + 10, oy, ow, 46), CamNames[save.camMode], true, false, 15, 14f)) CycleCamera();
        if (Button(new Rect(ox + 2 * (ow + 10), oy, ow + 15, 46), "Trassa muharriri", true, false, 14, 14f)) { OpenEditor(); return; }
        if (Button(new Rect(ox + 3 * (ow + 10) + 15, oy, ow + 15, 46), "Erkin haydash", !locked && Owned(save.car), false, 14, 14f)) { StartFreeRoam(selected, false); return; }

        // ---- BOSHLASH
        bool carLocked = !Owned(save.car);
        string startLabel = carLocked ? "MASHINA YOPIQ" : locked ? "QULFLANGAN" : mode == Mode.Tournament ? "TURNIR!" : "BOSHLASH";
        float sx0 = vx + 4 * bw + 18 + 22, sx1 = x0 + 4 * cw + 3 * gap;
        var sb = new Rect(sx0, by + 12, sx1 - sx0, 108);
        bool can = !locked && !carLocked;
        float pulse = can ? 1f + 0.03f * Mathf.Sin(Time.unscaledTime * 4f) : 1f;
        var sbr = new Rect(sb.center.x - sb.width * pulse / 2f, sb.center.y - sb.height * pulse / 2f, sb.width * pulse, sb.height * pulse);
        if (can) Icon(new Rect(sbr.x - 40, sbr.y - 30, sbr.width + 80, sbr.height + 60), glowTex, A(Gold, 0.35f));
        if (Button(sbr, "", can, true, 30, 22f)) MenuStart();
        Icon(new Rect(sbr.x + 18, sbr.center.y - 17, 34, 34), triTex, can ? new Color(0.16f, 0.11f, 0.02f) : new Color(0.58f, 0.6f, 0.65f));
        Text(new Rect(sbr.x + 56, sbr.y, sbr.width - 64, sbr.height), startLabel, carLocked || locked ? 20 : 28,
             can ? new Color(0.16f, 0.11f, 0.02f) : new Color(0.58f, 0.6f, 0.65f), true, TextAnchor.MiddleCenter, false);

    }

    /// <summary>Tanlov kartasi (rejim va h.k.): ikonka, nom, izoh; tanlangani oltin hoshiyali.</summary>
    bool ChoiceCard(Rect r, Texture2D icon, string title, string sub, Color accent, bool on, bool enabled = true)
    {
        bool hover = enabled && r.Contains(Event.current.mousePosition);
        var dr = hover && !on ? new Rect(r.x, r.y - 3, r.width, r.height) : r;
        Box(new Rect(r.x, r.y + 6, r.width, r.height), new Color(0, 0, 0, 0.4f), 16);
        Box(dr, on ? new Color(accent.r * 0.3f + 0.05f, accent.g * 0.3f + 0.05f, accent.b * 0.3f + 0.07f, 0.97f)
                   : hover ? new Color(0.18f, 0.21f, 0.3f, 0.96f) : new Color(0.1f, 0.12f, 0.18f, enabled ? 0.94f : 0.6f), 16);
        Box(new Rect(dr.x + 3, dr.y + 3, dr.width - 6, dr.height * 0.42f), new Color(1f, 1f, 1f, 0.05f), 13);
        if (on)
        {
            Outline(dr, accent, 3f, 16);
            Icon(new Rect(dr.center.x - 120, dr.y - 30, 240, 120), glowTex, A(accent, 0.18f));
        }
        else Outline(dr, new Color(1f, 1f, 1f, hover ? 0.3f : 0.08f), 1.5f, 16);
        var ib = new Rect(dr.x + 16, dr.center.y - 22, 44, 44);
        Box(new Rect(ib.x - 4, ib.y - 4, 52, 52), A(accent, enabled ? (on ? 0.35f : 0.16f) : 0.06f), 26);
        Icon(ib, icon, enabled ? (on ? Color.white : accent) : new Color(0.5f, 0.52f, 0.58f));
        Text(new Rect(ib.xMax + 14, dr.y + 16, dr.width - ib.xMax + dr.x - 20, 30), title, 20, enabled ? Color.white : new Color(0.6f, 0.62f, 0.68f), true, TextAnchor.MiddleLeft);
        Text(new Rect(ib.xMax + 14, dr.y + 48, dr.width - ib.xMax + dr.x - 20, 24), sub, 13, enabled ? Muted : new Color(0.5f, 0.52f, 0.58f), false, TextAnchor.MiddleLeft, false);
        if (on)
        {
            var ck = new Rect(dr.xMax - 30, dr.y + 10, 20, 20);
            Icon(ck, circleTex, accent);
        }
        if (enabled && GUI.Button(r, GUIContent.none, GUIStyle.none)) { Play(clickClip); return true; }
        return false;
    }

    /// <summary>Trassa paneli: nomi, yulduzlar, rekord va trassa xaritasi (kichik rasm). Turnirda — kubok trassalari.</summary>
    bool DrawTrackPanel(Rect card)
    {
        bool locked;
        PanelBox(card, 20);
        if (mode == Mode.Tournament)
        {
            locked = !CupUnlocked(save.cup);
            var ct = CupTracks(save.cup);
            Outline(card, locked ? new Color(1f, 1f, 1f, 0.15f) : A(Gold, 0.9f), 2.5f, 20);
            Text(new Rect(card.x, card.y + 14, card.width, 24), Til.F("{0}-KUBOK  •  {1} TRASSA", save.cup + 1, ct.Length), 17, Gold, true);
            float pw = (card.width - 120f - 2 * 12f) / 3f;
            for (int i = 0; i < ct.Length; i++)
            {
                var pr = new Rect(card.x + 60 + i * (pw + 12), card.y + 52, pw, 150);
                Box(pr, new Color(1f, 1f, 1f, 0.05f), 14);
                var tex = TrackPreview(ct[i]);
                if (tex != null) GUI.DrawTexture(new Rect(pr.x + 8, pr.y + 8, pr.width - 16, pr.height - 50), tex, ScaleMode.ScaleToFit);
                Text(new Rect(pr.x, pr.yMax - 40, pr.width, 34), (i + 1) + ". " + Til.T(tracks[ct[i]].trackName), 16, locked ? Muted : Color.white, true);
            }
            Text(new Rect(card.x, card.y + 214, card.width, 22), locked ? Til.F("QULFLANGAN — {0}-trassani oching", save.cup * 3 + 1) : Til.T("Ochkolar: 10 • 6 • 3 • 1"),
                 16, locked ? new Color(1f, 0.62f, 0.58f) : Muted, true);
            Text(new Rect(card.x, card.y + 240, card.width, 22), Til.F("Yutilgan turnirlar: {0}", save.tourWins), 15, Gold, true, TextAnchor.MiddleCenter, false);
            if (Cups > 1)
            {
                if (RoundArrow(new Rect(card.x + 6, card.y + 100, 48, 48), true)) SelectCup(-1);
                if (RoundArrow(new Rect(card.xMax - 54, card.y + 100, 48, 48), false)) SelectCup(1);
            }
            return locked;
        }
        var tr = tracks[selected];
        locked = selected >= save.unlocked && !testAllCars;
        Outline(card, locked ? new Color(1f, 1f, 1f, 0.15f) : A(Gold, 0.9f), 2.5f, 20);
        // xarita
        var map = new Rect(card.x + 70, card.y + 44, 290, 190);
        Box(map, new Color(tr.grass.r * 0.5f, tr.grass.g * 0.5f, tr.grass.b * 0.5f, 0.9f), 14);
        var tex2 = TrackPreview(selected);
        if (tex2 != null) GUI.DrawTexture(new Rect(map.x + 8, map.y + 8, map.width - 16, map.height - 16), tex2, ScaleMode.ScaleToFit);
        if (locked)
        {
            Box(map, new Color(0f, 0f, 0f, 0.55f), 14);
            Text(map, "QULFLANGAN", 22, new Color(1f, 0.7f, 0.6f), true);
        }
        Text(new Rect(card.x, card.y + 12, card.width, 24), Til.F("TRASSA  {0} / {1}", selected + 1, BuiltinTracks), 15, Muted, true);
        float ix = map.xMax + 22, iw = card.xMax - ix - 64;
        Text(new Rect(ix, card.y + 56, iw, 40), tr.trackName, 26, locked ? new Color(0.75f, 0.77f, 0.82f) : Color.white, true, TextAnchor.MiddleLeft);
        Stars(new Rect(ix, card.y + 100, 3 * 24 + 12, 28), tr.stars, 3, 24);
        Text(new Rect(ix, card.y + 140, iw, 22), "Eng yaxshi vaqt", 15, Muted, false, TextAnchor.MiddleLeft, false);
        Text(new Rect(ix, card.y + 162, iw, 30), Fmt(save.best[selected]), 24, save.best[selected] > 0f ? Gold : Muted, true, TextAnchor.MiddleLeft);
        if (selected < save.bestLap.Length && save.bestLap[selected] > 0f)
            Text(new Rect(ix, card.y + 196, iw, 22), Til.F("Eng yaxshi aylana: {0}", Fmt(save.bestLap[selected])), 14, Muted, false, TextAnchor.MiddleLeft, false);
        if (locked) Text(new Rect(card.x, card.yMax - 52, card.width, 22), "QULFLANGAN — oldingi trassada g'olib bo'ling", 15, new Color(1f, 0.62f, 0.58f), true);
        if (RoundArrow(new Rect(card.x + 8, card.y + 112, 50, 50), true)) SelectTrack(-1);
        if (RoundArrow(new Rect(card.xMax - 58, card.y + 112, 50, 50), false)) SelectTrack(1);
        float dw = BuiltinTracks * 16f, dx = card.center.x - dw / 2f;
        for (int i = 0; i < BuiltinTracks; i++)
        {
            bool cur = i == selected;
            Box(new Rect(dx + (cur ? 0 : 3), card.yMax - 24, cur ? 16 : 10, 10), cur ? Gold : new Color(1f, 1f, 1f, i < save.unlocked ? 0.45f : 0.18f), 5);
            dx += 16f;
        }
        return locked;
    }

    void DrawCarPanel(Rect cc)
    {
        int m = save.car;
        var md = Models[m];
        Color pc = PaintColorOf(m);
        PanelBox(cc, 20);
        Outline(cc, A(pc, 0.85f), 2.5f, 20);
        Text(new Rect(cc.x, cc.y + 12, cc.width, 24), Til.F("MASHINA  {0} / {1}", m + 1, Models.Length), 15, Muted, true);
        Icon(new Rect(cc.center.x - 150, cc.y + 30, 300, 150), glowTex, A(pc, 0.3f));
        float bob = Mathf.Sin(Time.unscaledTime * 2.2f) * 2f;
        DrawCarSprite(new Rect(cc.center.x - 120, cc.y + 44 + bob, 240, 110), PlayerSprite(m));
        Text(new Rect(cc.x, cc.y + 158, cc.width, 30), md.name, 22, Color.white, true);
        if (Owned(m)) Text(new Rect(cc.x, cc.y + 184, cc.width, 20), md.note, 14, A(pc, 1f), true, TextAnchor.MiddleCenter, false);
        else Text(new Rect(cc.x, cc.y + 184, cc.width, 20), Til.F("{0} — garajda oching", md.price), 14, new Color(1f, 0.7f, 0.4f), true, TextAnchor.MiddleCenter, false);
        for (int si = 0; si < 3; si++)
            StatBar(new Rect(cc.x + 24, cc.y + 210 + si * 24, cc.width - 48, 20), StatNames[si], StatValue(m, si));
        if (RoundArrow(new Rect(cc.x + 8, cc.y + 80, 46, 46), true)) SelectCar(-1);
        if (RoundArrow(new Rect(cc.xMax - 54, cc.y + 80, 46, 46), false)) SelectCar(1);
        if (Button(new Rect(cc.xMax - 104, cc.y + 8, 94, 34), "Garaj", true, false, 15, 14f)) OpenGarage();
    }

    /// <summary>Trassaning kichik rasmi (yuqoridan): yo'l, chetlari va start chizig'i. Bir marta chiziladi.</summary>
    Texture2D TrackPreview(int t)
    {
        if (t < 0 || t >= tracks.Length || tracks[t] == null) return null;
        if (trackPreviews.TryGetValue(t, out var tex) && tex != null) return tex;
        var pts = tracks[t].points;
        if (pts == null || pts.Count < 3) return null;
        const int W = 300, H = 190;
        Vector2 mn = pts[0], mx = pts[0];
        foreach (var p in pts) { mn = Vector2.Min(mn, p); mx = Vector2.Max(mx, p); }
        float pad = tracks[t].width * 0.7f;
        mn -= Vector2.one * pad; mx += Vector2.one * pad;
        float s = Mathf.Min((W - 4) / (mx.x - mn.x), (H - 4) / (mx.y - mn.y));
        Vector2 off = new Vector2((W - (mx.x - mn.x) * s) / 2f, (H - (mx.y - mn.y) * s) / 2f);
        var px = new Color32[W * H];
        float rOuter = (tracks[t].width * 0.5f + 0.12f) * s, rRoad = tracks[t].width * 0.5f * s;
        void Stamp(Vector2 c, float r, Color32 col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(c.x - r - 1)), x1 = Mathf.Min(W - 1, Mathf.CeilToInt(c.x + r + 1));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(c.y - r - 1)), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(c.y + r + 1));
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = x + 0.5f - c.x, dy = y + 0.5f - c.y;
                float a = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                if (a <= 0f) continue;
                int i = y * W + x;
                var o = px[i];
                byte A8 = (byte)Mathf.Max(o.a, a * 255f);
                px[i] = new Color32((byte)Mathf.Lerp(o.r, col.r, a), (byte)Mathf.Lerp(o.g, col.g, a), (byte)Mathf.Lerp(o.b, col.b, a), A8);
            }
        }
        Vector2 P(Vector2 w) => (w - mn) * s + off;
        int n = pts.Count;
        // chet (oq-qizil o'rniga yengil oq) va yo'l (to'q kulrang), oraliq nuqtalar bilan uzluksiz
        foreach (var pass in new[] { 0, 1 })
            for (int i = 0; i < n; i++)
            {
                Vector2 a = P(pts[i]), b = P(pts[(i + 1) % n]);
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 1.5f));
                for (int k = 0; k < steps; k++)
                {
                    var c = Vector2.Lerp(a, b, k / (float)steps);
                    if (pass == 0) Stamp(c, rOuter, new Color32(235, 235, 240, 255));
                    else Stamp(c, rRoad, new Color32(52, 55, 64, 255));
                }
            }
        // start chizig'i (oltin)
        Vector2 s0 = P(pts[0]), s1 = P(pts[1 % n]);
        Vector2 dir = (s1 - s0).normalized, nrm = new Vector2(-dir.y, dir.x);
        for (float k = -rRoad; k <= rRoad; k += 1f) Stamp(s0 + nrm * k, 1.8f, new Color32(255, 200, 40, 255));
        tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        tex.SetPixels32(px);
        tex.Apply(false, true);
        trackPreviews[t] = tex;
        return tex;
    }

    // ------------------------------------------------------------------ 3. Kunlik vazifalar
    void DrawDailyPage()
    {
        Overlay(0.66f);
        PageHeader("KUNLIK VAZIFALAR", MenuPage.Home);
        ProfileBar(true);
        if (menuPage != MenuPage.Daily) return;
        EnsureDaily();
        Text(new Rect(0, 100, VW, 24), "Har kuni yangi vazifalar. Bajaring va tanga oling!", 18, Muted, false, TextAnchor.MiddleCenter, false);
        float w = 780, x = VW / 2 - w / 2, y = 146;
        int done = 0;
        for (int i = 0; i < 3; i++)
        {
            var d = DailyPool[Mathf.Clamp(save.dailyIds[i], 0, DailyPool.Length - 1)];
            bool ok = save.dailyDone[i];
            if (ok) done++;
            var r = new Rect(x, y + i * 128, w, 112);
            PanelBox(r, 20);
            Outline(r, ok ? A(GreenC, 0.8f) : new Color(1f, 1f, 1f, 0.1f), 2f, 20);
            var ib = new Rect(r.x + 24, r.center.y - 32, 64, 64);
            Box(ib, ok ? A(GreenC, 0.25f) : A(Gold, 0.14f), 32);
            Icon(new Rect(ib.x + 12, ib.y + 12, 40, 40), ok ? checkTex : flagTex, ok ? GreenC : Gold);
            Text(new Rect(ib.xMax + 22, r.y + 18, w - 300, 32), DailyText(i), 22, ok ? GreenC : Color.white, true, TextAnchor.MiddleLeft);
            float k = Mathf.Clamp01(save.dailyProg[i] / (float)d.target);
            var bar = new Rect(ib.xMax + 22, r.y + 64, w - 330, 14);
            Box(bar, new Color(1f, 1f, 1f, 0.1f), 7);
            Box(new Rect(bar.x, bar.y, Mathf.Max(14f, bar.width * k), bar.height), ok ? GreenC : Gold, 7);
            Text(new Rect(bar.x, bar.yMax + 2, bar.width, 20), Mathf.Min(save.dailyProg[i], d.target) + " / " + d.target, 14, Muted, false, TextAnchor.MiddleRight, false);
            var rw = new Rect(r.xMax - 150, r.center.y - 26, 126, 52);
            Box(rw, ok ? A(GreenC, 0.2f) : A(Gold, 0.15f), 26);
            DrawCoin(new Rect(rw.x + 16, rw.center.y - 12, 24, 24));
            Text(new Rect(rw.x + 46, rw.y, rw.width - 54, rw.height), ok ? Til.T("Olindi") : "+" + d.reward, 20, ok ? GreenC : Gold, true, TextAnchor.MiddleCenter, false);
        }
        Text(new Rect(0, y + 3 * 128 + 6, VW, 26), Til.F("Bugun bajarildi: {0} / 3", done), 19, done == 3 ? GreenC : Color.white, true);
        if (Button(new Rect(VW / 2 - 160, y + 3 * 128 + 44, 320, 58), "O'YNASH", true, true, 26)) GoPage(MenuPage.Play);
    }
}
