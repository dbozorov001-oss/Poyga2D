using UnityEngine;

/// <summary>
/// Drift ochkolari: o'yinchi tezlikda shinalarni sirpantirib burilsa ochko yig'iladi. Drift qancha uzoq davom etsa,
/// ko'paytiruvchi (×2…×5) shuncha oshadi. Drift tugagach ochkolar "bankka" qo'shiladi, to'siqqa urilsa — kombo yo'qoladi.
/// Poyga oxirida drift ochkolari tangaga aylanadi (100 ochko = 1 tanga, ko'pi bilan 150) va eng yaxshi natija saqlanadi.
/// </summary>
public partial class RaceManager
{
    public partial class SaveData
    {
        public int bestDrift;   // bitta poygadagi eng ko'p drift ochkosi
    }

    float driftCombo, driftTime, driftGrace;
    int driftTotal, driftBank;
    float driftBankFlash, driftLostFlash;

    int DriftMult => 1 + Mathf.Min(4, (int)(driftTime / 1.1f));

    void ResetDrift()
    {
        driftCombo = driftTime = driftGrace = 0f;
        driftTotal = driftBank = 0;
        driftBankFlash = driftLostFlash = 0f;
    }

    /// <summary>Har kadr (poyga paytida): o'yinchi drift qilyaptimi — ochko yig'adi yoki bankka qo'shadi.</summary>
    void UpdateDrift(float dt)
    {
        driftBankFlash = Mathf.Max(0f, driftBankFlash - dt);
        driftLostFlash = Mathf.Max(0f, driftLostFlash - dt);
        if (player == null || twoPlayerRace || (autoPilot && !testAllCars)) return;   // F10 sinovida avtopilot driftlari ham hisoblanadi
        bool drifting = player.slip > 0.38f && !player.braking && Mathf.Abs(player.speed) > 2f && player.onTrack && player.wallScrape <= 0f && !player.finished;
        if (drifting)
        {
            driftGrace = 0f;
            driftTime += dt;
            driftCombo += dt * Mathf.Abs(player.speed) * 14f * player.slip * DriftMult;
        }
        else if (driftCombo > 0f)
        {
            driftGrace += dt;
            if (driftGrace > 0.45f) BankDrift();
        }
    }

    void BankDrift()
    {
        int pts = Mathf.RoundToInt(driftCombo);
        if (pts >= 30)
        {
            driftTotal += pts;
            driftBank = pts;
            driftBankFlash = 1.4f;
            if (pts >= 600) Toast(Til.F("Zo'r drift! +{0}", pts), Gold);
        }
        driftCombo = driftTime = driftGrace = 0f;
    }

    /// <summary>To'siqqa urilish — joriy drift kombosi yo'qoladi.</summary>
    void LoseDrift()
    {
        if (driftCombo < 30f) { driftCombo = driftTime = 0f; return; }
        driftCombo = driftTime = driftGrace = 0f;
        driftLostFlash = 1.1f;
    }

    /// <summary>Poyga tugaganda: drift ochkolaridan tanga va rekord.</summary>
    int FinishDrift(RaceResult r)
    {
        if (driftCombo > 0f) BankDrift();
        r.drift = driftTotal;
        r.driftCoins = Mathf.Min(150, driftTotal / 100);
        if (driftTotal > save.bestDrift) { save.bestDrift = driftTotal; r.driftRecord = driftTotal >= 500; }
        return r.driftCoins;
    }

    void DrawDriftHud()
    {
        if (twoPlayerRace) return;
        float cx = VW / 2f;
        if (driftCombo >= 10f)
        {
            float pulse = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 14f);
            int m = DriftMult;
            var col = m >= 4 ? new Color(1f, 0.35f, 0.85f) : m >= 3 ? new Color(1f, 0.55f, 0.2f) : Gold;
            var st = Style(Mathf.RoundToInt(38 * pulse), true, TextAnchor.MiddleCenter);
            st.fontStyle = FontStyle.BoldAndItalic;
            string t = Til.T("DRIFT") + (m > 1 ? "  ×" + m : "");
            st.normal.textColor = new Color(0f, 0f, 0f, 0.6f);
            GUI.Label(new Rect(cx - 300 + 3, 293, 600, 50), t, st);
            st.normal.textColor = col;
            GUI.Label(new Rect(cx - 300, 290, 600, 50), t, st);
            st.fontStyle = FontStyle.Bold;
            Text(new Rect(cx - 200, 336, 400, 34), Mathf.RoundToInt(driftCombo).ToString(), 30, Color.white, true);
            // ko'paytiruvchi chizig'i: keyingi darajagacha
            var bar = new Rect(cx - 80, 374, 160, 6);
            Box(bar, new Color(1f, 1f, 1f, 0.15f), 3);
            float k = m >= 5 ? 1f : (driftTime % 1.1f) / 1.1f;
            Box(new Rect(bar.x, bar.y, Mathf.Max(6f, bar.width * k), bar.height), col, 3);
        }
        else if (driftBankFlash > 0f)
        {
            float a = Mathf.Clamp01(driftBankFlash / 0.4f);
            float up = (1.4f - driftBankFlash) * 24f;
            Text(new Rect(cx - 200, 310 - up, 400, 40), Til.F("+{0} DRIFT", driftBank), 32, A(GreenC, a), true);
        }
        else if (driftLostFlash > 0f)
        {
            float a = Mathf.Clamp01(driftLostFlash / 0.4f);
            Text(new Rect(cx - 200, 310, 400, 40), "DRIFT YO'QOLDI", 28, A(RedC, a), true);
        }
        if (driftTotal > 0 && state == State.Race)
        {
            var r = new Rect(Safe, Safe + (mode == Mode.Tournament && tourActive ? 110 : 76), 190, 28);
            Box(r, new Color(0.05f, 0.06f, 0.09f, 0.75f), 14);
            Text(r, Til.F("Drift: {0}", driftTotal), 15, new Color(1f, 0.6f, 0.9f), true, TextAnchor.MiddleCenter, false);
        }
    }
}
