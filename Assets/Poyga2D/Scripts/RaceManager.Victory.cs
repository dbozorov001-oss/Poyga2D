using UnityEngine;

/// <summary>
/// G'alaba sahnasi: o'yinchi marraga sovrinli o'rin (1–3) bilan kelsa yoki vaqt sinovida rekord qo'ysa, natija oynasidan
/// oldin bir necha soniya kamera mashina atrofida 3D da aylanadi, osmonda salyut otiladi, konfetti yog'adi va katta yozuv chiqadi.
/// Istalgan tugma yoki bosish sahnani o'tkazib yuboradi.
/// </summary>
public partial class RaceManager
{
    const float CelebDur = 4.2f;
    float celebT = 99f, celebAngle, nextFirework;
    string celebTitle = "";
    Color celebCol = Color.white;

    bool Celebrating => state == State.Result && celebT < CelebDur && !twoPlayerRace && player != null;

    /// <summary>FinishRace oxirida: sahna kerakmi — boshlaydi.</summary>
    void StartCelebration(RaceResult r)
    {
        celebT = 99f;
        if (twoPlayerRace || player == null || r == null) return;
        bool tt = mode == Mode.TimeTrial;
        bool podium = !tt && player.finished && r.place >= 1 && r.place <= 3;
        if (!(podium || (tt && r.record) || r.win)) return;
        celebT = 0f;
        nextFirework = 0.2f;
        celebAngle = player.angle + Mathf.PI * 0.75f;
        if (tt) { celebTitle = Til.T("YANGI REKORD!"); celebCol = GreenC; }
        else if (r.place == 1) { celebTitle = Til.T("G'ALABA!"); celebCol = Gold; }
        else { celebTitle = Til.F("{0}-O'RIN!", r.place); celebCol = r.place == 2 ? Silver : Bronze; }
        if (fx != null) fx.Confetti(player.transform.position, 0.9f, 140);
    }

    void SkipCelebration()
    {
        celebT = 99f;
        camSnap = true;
    }

    /// <summary>Har kadr (Result holatida): vaqt, salyutlar va konfetti.</summary>
    void UpdateCelebration(float dt)
    {
        if (!Celebrating) return;
        celebT += dt;
        if (celebT >= CelebDur) { camSnap = true; return; }
        Vector2 c = player.transform.position;
        if (celebT >= nextFirework && fx != null)
        {
            nextFirework += Random.Range(0.35f, 0.6f);
            var off = Random.insideUnitCircle.normalized * Random.Range(0.35f, 0.8f);
            var col = Color.HSVToRGB(Random.value, 0.8f, 1f);
            fx.Firework(c + off, Random.Range(0.35f, 0.6f), col);
            Play(pickupClip);
        }
        if (fx != null && Random.value < dt * 6f) fx.Confetti(c, 0.8f, 6);
    }

    /// <summary>Kamera: mashina atrofida aylanib, asta yaqinlashadi (3D).</summary>
    void CelebrationCamera(Camera cam)
    {
        float k = Mathf.Clamp01(celebT / CelebDur);
        float a = celebAngle + celebT * 0.75f;
        float radius = Mathf.Lerp(1.05f, 0.7f, k);
        float h = Mathf.Lerp(0.5f, 0.28f, k);
        Vector2 c = player.transform.position;
        var eye = new Vector3(c.x + Mathf.Cos(a) * radius, c.y + Mathf.Sin(a) * radius, -h);
        cam.orthographic = false;
        SetCamRenderer(cam, true);
        cam.fieldOfView = 48f;
        cam.nearClipPlane = 0.02f;
        cam.farClipPlane = 100f;
        cam.backgroundColor = weather != null ? weather.Sky : SkyColor;
        cam.transform.position = eye;
        cam.transform.rotation = Quaternion.LookRotation(new Vector3(c.x, c.y, -0.07f) - eye, Vector3.back);
    }

    /// <summary>Sahna yozuvi: katta sarlavha, joy, vaqt va "o'tkazib yuborish" ishorasi.</summary>
    void DrawCelebration()
    {
        float t = celebT;
        float pop = Mathf.Clamp01(t / 0.35f);
        float scale = 0.6f + 0.4f * (1f - Mathf.Pow(1f - pop, 3f)) + 0.03f * Mathf.Sin(t * 6f);
        // yuqori va pastki kino chiziqlari
        float bar = Mathf.Lerp(0f, 70f, Mathf.Clamp01(t / 0.4f));
        Box(new Rect(-400, -400, VW + 800, 400 + bar), new Color(0f, 0f, 0f, 0.85f), 0f);
        Box(new Rect(-400, VH - bar, VW + 800, 400 + bar), new Color(0f, 0f, 0f, 0.85f), 0f);

        var st = Style(Mathf.RoundToInt(96 * scale), true, TextAnchor.MiddleCenter);
        st.fontStyle = FontStyle.BoldAndItalic;
        st.normal.textColor = new Color(0f, 0f, 0f, 0.65f);
        GUI.Label(new Rect(5, 112, VW, 140), celebTitle, st);
        st.normal.textColor = celebCol;
        GUI.Label(new Rect(0, 106, VW, 140), celebTitle, st);
        st.fontStyle = FontStyle.Bold;
        if (t > 0.5f)
        {
            float a = Mathf.Clamp01((t - 0.5f) / 0.4f);
            string sub = mode == Mode.TimeTrial ? Fmt(result != null ? result.time : 0f)
                : Til.F("{0}  •  {1}", Til.T(tracks[trackIndex].trackName), Fmt(player.finishTime));
            Text(new Rect(0, 236, VW, 40), sub, 28, new Color(1f, 1f, 1f, a), true);
            if (result != null && result.drift > 0)
                Text(new Rect(0, 276, VW, 30), Til.F("Drift: {0} ochko", result.drift), 20, new Color(1f, 0.6f, 0.9f, a), true);
        }
        float ha = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f);
        Text(new Rect(0, VH - 52, VW, 30), "Davom etish uchun bosing", 18, new Color(1f, 1f, 1f, 0.45f + 0.4f * ha), true);
        if (GUI.Button(new Rect(-400, -400, VW + 800, VH + 800), GUIContent.none, GUIStyle.none)) SkipCelebration();
    }
}
