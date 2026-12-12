using UnityEngine;

/// <summary>
/// Garaj — "DVIGATEL" bo'limi: har mashinaga V6, V8, V12 yoki Turbo dvigatel o'rnatish mumkin.
/// Har birining o'z ovozi (dvigatel sintezi uslubi) va kuchi bor: maksimal tezlik, tezlanish, boshqaruvga ta'sir qiladi.
/// Bir marta sotib olingan dvigatelga keyin bepul qaytish mumkin.
/// </summary>
public partial class RaceManager
{
    public partial class SaveData
    {
        public int[] engineOf;      // har mashina: 0 — asl dvigatel, 1 V6, 2 V8, 3 V12, 4 Turbo
        public int[] engineOwned;   // har mashina: sotib olingan dvigatellar (bitlar)
    }

    struct EngineDef { public string name, note; public int price, voice; public float top, accel, turn; }
    static readonly EngineDef[] Engines =
    {
        new EngineDef { name = "Asl dvigatel", note = "Zavod dvigateli", price = 0, voice = -1, top = 1f, accel = 1f, turn = 1f },
        new EngineDef { name = "V6", note = "Yengil va chaqqon", price = 900, voice = 3, top = 1.02f, accel = 1.05f, turn = 1.01f },
        new EngineDef { name = "V8", note = "Kuchli, past gurillash", price = 1500, voice = 4, top = 1.04f, accel = 1.09f, turn = 0.98f },
        new EngineDef { name = "V12", note = "Eng yuqori tezlik, chinqiriq ovoz", price = 2400, voice = 6, top = 1.08f, accel = 1.06f, turn = 0.97f },
        new EngineDef { name = "Turbo", note = "Turbina hushtagi va \"pshh\"", price = 2000, voice = 7, top = 1.06f, accel = 1.08f, turn = 1f },
    };

    int EngineOf(int m) => save.engineOf != null && m >= 0 && m < save.engineOf.Length ? Mathf.Clamp(save.engineOf[m], 0, Engines.Length - 1) : 0;
    bool EngineOwned(int m, int e) => e == 0 || testAllCars || (save.engineOwned != null && m < save.engineOwned.Length && (save.engineOwned[m] & (1 << e)) != 0);

    /// <summary>O'yinchi mashinasining dvigatel ovozi.</summary>
    int PlayerVoice { get { int e = EngineOf(save.car); return e > 0 ? Engines[e].voice : Models[save.car].voice; } }

    float EngineMul(int m, int stat)
    {
        var e = Engines[EngineOf(m)];
        return stat == 0 ? e.top : stat == 1 ? e.accel : e.turn;
    }

    /// <summary>Turbo hushtagi: Turbo dvigatelda doim, boshqa o'rnatilgan dvigatellarda yo'q, asl dvigatelda — mashinaga qarab.</summary>
    bool PlayerTurbo { get { int e = EngineOf(save.car); return e == 4 || (e == 0 && HasTurbo(save.car)); } }

    void PickEngine(int e)
    {
        int m = save.car;
        if (EngineOf(m) == e) return;
        if (!Owned(m)) { Message("Avval mashinani sotib oling", RedC); return; }
        if (!EngineOwned(m, e))
        {
            if (save.coins < Engines[e].price) { Message("Tanga yetarli emas", RedC); return; }
            save.coins -= Engines[e].price;
            save.engineOwned = Grow(save.engineOwned, Models.Length, 0);
            save.engineOwned[m] |= 1 << e;
        }
        save.engineOf = Grow(save.engineOf, Models.Length, 0);
        save.engineOf[m] = e;
        ApplyModels();
        WriteSave();
        // yangi dvigatel ovozini eshittirish
        if (save.sound && sfxSrc != null) sfxSrc.PlayOneShot(EngineClipFor(PlayerVoice), 0.8f);
        Play(pickupClip);
    }

    void DrawEngineTab(Rect R)
    {
        int m = save.car;
        int cur = EngineOf(m);
        float y = R.y + 74;
        for (int e = 0; e < Engines.Length; e++)
        {
            var d = Engines[e];
            var r = new Rect(R.x + 24, y + e * 88, R.width - 48, 80);
            bool on = e == cur, own = EngineOwned(m, e);
            PanelBox(r, 14, 0.9f);
            Outline(r, on ? Gold : new Color(1f, 1f, 1f, 0.08f), on ? 2.5f : 1.5f, 14);
            Text(new Rect(r.x + 16, r.y + 6, 220, 30), d.name, 22, on ? Gold : Color.white, true, TextAnchor.MiddleLeft);
            Text(new Rect(r.x + 16, r.y + 34, 260, 20), d.note, 13, Muted, false, TextAnchor.MiddleLeft, false);
            // kuch ko'rsatkichlari
            string Pct(float v) => (v >= 1f ? "+" : "") + Mathf.RoundToInt((v - 1f) * 100f) + "%";
            Text(new Rect(r.x + 16, r.y + 54, 300, 20), Til.F("Tezlik {0}   Tezlanish {1}   Boshqaruv {2}", Pct(d.top), Pct(d.accel), Pct(d.turn)), 12,
                 new Color(0.7f, 0.92f, 0.75f), true, TextAnchor.MiddleLeft, false);
            var b = new Rect(r.xMax - 150, r.y + 18, 134, 44);
            string lbl = on ? Til.T("O'rnatilgan") : own ? Til.T("O'rnatish") : "";
            bool can = Owned(m) && (on || own || save.coins >= d.price || testAllCars);
            if (Button(b, lbl, !on && can, true, 16, 14f)) PickEngine(e);
            if (!on && !own)
            {
                DrawCoin(new Rect(b.x + 14, b.center.y - 10, 20, 20));
                Text(new Rect(b.x + 38, b.y, b.width - 44, b.height), d.price.ToString(), 18, can || !Owned(m) && save.coins >= d.price ?  new Color(0.16f, 0.11f, 0.02f) : new Color(1f, 0.62f, 0.58f), true, TextAnchor.MiddleCenter, false);
            }
        }
    }
}
