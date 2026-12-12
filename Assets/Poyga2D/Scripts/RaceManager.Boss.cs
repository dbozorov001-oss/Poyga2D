using System.Linq;
using UnityEngine;

/// <summary>
/// Kubok finali — boss bilan yakkama-yakka poyga. Turnirni 1-o'rinda tugatgach "BOSS POYGASI" ochiladi.
/// Boss — maxsus ismli, qora-oltin rangli, kuchaytirilgan raqib. G'alaba: boss mashinasi ochiladi
/// (allaqachon bo'lsa — 1500 tanga).
/// </summary>
public partial class RaceManager
{
    public partial class SaveData
    {
        public int bossWon;   // bitlar: qaysi kubok bossi yengilgan
    }

    struct BossDef { public string name, title, car; public Color body, accent; }
    static readonly BossDef[] Bosses =
    {
        new BossDef { name = "Qora Burgut", title = "Yashil vodiy xo'jayini", car = "lamb",  body = new Color(0.08f, 0.08f, 0.1f), accent = new Color(1f, 0.78f, 0.16f) },
        new BossDef { name = "Temir Xon",   title = "Tog' yo'llari sultoni",  car = "gtr",   body = new Color(0.5f, 0.05f, 0.06f), accent = new Color(0.1f, 0.1f, 0.1f) },
        new BossDef { name = "Chaqmoq Sulton", title = "Eng tez afsona",     car = "fenyr", body = new Color(0.12f, 0.1f, 0.35f), accent = new Color(0.4f, 0.95f, 1f) },
    };

    bool bossActive;
    int bossCup, bossPrevMode;
    CarController bossCar;
    string bossRewardText = "";

    BossDef BossOf(int cup) => Bosses[Mathf.Clamp(cup, 0, Bosses.Length - 1)];
    int BossModel(int cup) { string k = BossOf(cup).car; int i = System.Array.FindIndex(Models, m => m.key == k); return i >= 0 ? i : Models.Length - 1; }

    void StartBoss(int cup)
    {
        bossPrevMode = save.mode;
        bossCup = Mathf.Clamp(cup, 0, Bosses.Length - 1);
        tourActive = false;
        weeklyActive = false;
        freeRoam = testDrive = false;
        bossActive = true;
        save.mode = (int)Mode.Race;
        var ct = CupTracks(bossCup);
        StartRace(ct[ct.Length - 1]);
    }

    void EndBoss()
    {
        if (bossActive) save.mode = bossPrevMode;
        bossActive = false;
        bossCar = null;
    }

    /// <summary>StartRace'dan (racers aniqlangandan keyin): bitta raqib — boss.</summary>
    void BeginBoss()
    {
        bossCar = null;
        if (!bossActive) return;
        var bd = BossOf(bossCup);
        int bi = System.Array.FindIndex(cars, c => !c.isPlayer);
        if (bi < 0) return;
        bossCar = cars[bi];
        foreach (var c in cars) c.gameObject.SetActive(c.isPlayer || c == bossCar);
        racers = cars.Where(c => c.gameObject.activeSelf).ToArray();
        // boss ko'rinishi: o'z modeli, qora-oltin rang
        int bm = BossModel(bossCup);
        if (botLooks != null && bi < botLooks.Length) botLooks[bi] = bm;
        ApplyModels();
        var md = Models[bm];
        bossCar.carName = bd.name;
        bossCar.topMul = md.top * (1.03f + 0.02f * bossCup);
        bossCar.accelMul = md.accel * 1.05f;
        bossCar.turnMul = md.turn * 1.04f;
        bossCar.skill = 1.02f;
        bossCar.cornerMargin = 0.93f;
        bossCar.useNitro = true;
        if (visuals != null && bi < visuals.Length && visuals[bi] != null)
        {
            visuals[bi].SetStyle(DefaultStyleOf(bm));
            visuals[bi].SetColor(bd.body);
            visuals[bi].SetAccent(bd.accent);
            visuals[bi].SetZones(bd.accent, bd.body);
        }
        if (modelSprites != null)
        {
            var sp = CarSprite.Get(DefaultStyleOf(bm), bd.body, bd.accent, 0, spritePpu, bd.accent, bd.body);
            var sr = bossCar.GetComponent<SpriteRenderer>();
            if (sr != null && sp != null) sr.sprite = sp;
            var soya = bossCar.transform.Find("Soya");
            if (soya != null && soya.GetComponent<SpriteRenderer>() != null && sp != null) soya.GetComponent<SpriteRenderer>().sprite = sp;
        }
        carColors.Clear();
        Message(Til.F("BOSS: {0} — {1}", bd.name, Til.T(bd.title)), Gold, 3f);
    }

    /// <summary>FinishRace'dan: g'alaba bo'lsa mukofot.</summary>
    int BossFinished(RaceResult r)
    {
        bossRewardText = "";
        if (!bossActive || !r.win) return 0;
        GainXp(80);
        bool first = (save.bossWon & (1 << bossCup)) == 0;
        save.bossWon |= 1 << bossCup;
        int bm = BossModel(bossCup);
        if (!Owned(bm))
        {
            save.owned = Grow(save.owned, Models.Length, 0);
            save.owned[bm] = 1;
            bossRewardText = Til.F("Yangi mashina: {0}!", Models[bm].name);
            return first ? 300 : 0;
        }
        bossRewardText = Til.T("Boss mukofoti");
        return first ? 1500 : 400;
    }

    void DrawResultBoss()
    {
        Overlay(0.7f);
        var r = result;
        var bd = BossOf(bossCup);
        var p = new Rect(VW / 2 - 320, 80, 640, 540);
        PanelBox(p, 26);
        Outline(p, A(r.win ? Gold : RedC, 0.85f), 3f, 26);
        DrawCoinGain(p);
        Text(new Rect(p.x, p.y + 24, p.width, 30), Til.F("BOSS: {0}", bd.name), 22, Muted, true);
        Text(new Rect(p.x, p.y + 60, p.width, 70), r.win ? "BOSS YENGILDI!" : "BOSS YUTDI", 50, r.win ? Gold : RedC, true);
        Text(new Rect(p.x, p.y + 132, p.width, 26), Til.T(bd.title), 18, Color.white, false, TextAnchor.MiddleCenter, false);
        Text(new Rect(p.x, p.y + 180, p.width, 30), Til.F("Vaqt: {0}", Fmt(r.time)), 22, Color.white, true);
        if (r.win && bossRewardText != "")
        {
            var rr = new Rect(p.center.x - 220, p.y + 232, 440, 64);
            Box(rr, A(Gold, 0.18f), 16);
            Outline(rr, A(Gold, 0.8f), 2f, 16);
            Text(rr, bossRewardText, 24, Gold, true);
            DrawCarSprite(new Rect(p.center.x - 90, p.y + 300, 180, 110), modelSprites != null ? modelSprites[BossModel(bossCup)] : null);
        }
        else if (!r.win)
            Text(new Rect(p.x + 40, p.y + 240, p.width - 80, 60), "Mashinangizni garajda kuchaytiring va qayta urinib ko'ring", 18, Muted, false, TextAnchor.MiddleCenter, false);
        if (Button(new Rect(p.x + 50, p.yMax - 134, p.width - 100, 60), r.win ? "Qayta poyga" : "Qayta urinish", true, true, 24)) { StartRace(trackIndex); return; }
        if (Button(new Rect(p.x + 50, p.yMax - 64, p.width - 100, 52), "Bosh menyu", true, false, 22)) GoMenu();
    }
}
