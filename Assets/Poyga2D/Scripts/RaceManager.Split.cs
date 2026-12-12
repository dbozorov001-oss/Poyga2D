using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 2-bosqich (2D): ikki kishilik o'yin — ekran ikkiga bo'linadi (chapda 1-o'yinchi, o'ngda 2-o'yinchi).
/// 1-o'yinchi: W A S D + chap Shift (nitro); 2-o'yinchi: strelkalar + o'ng Shift yoki o'ng Ctrl (nitro).
/// Ikki kamera bo'lgani uchun faqat tepadan ko'rinishlar ishlatiladi (C va V — kamerani almashtirish).
/// Do'stona poyga: tanga, rekord va yutuqlar hisoblanmaydi.
/// </summary>
public partial class RaceManager
{
    public partial class SaveData
    {
        public bool twoPlayer;
    }

    bool twoPlayerRace;
    CarController player2;
    string p2OrigName;
    Camera cam2;
    int camMode2P1 = 1, camMode2P2 = 1;
    float firstHumanFinish = -1f;

    void BeginTwoPlayer()
    {
        EndTwoPlayer();
        twoPlayerRace = save.twoPlayer && mode == Mode.Race && !weeklyActive && !freeRoam && !bossActive && !missionActive && !missionRace;
        if (!twoPlayerRace) return;
        player2 = cars.FirstOrDefault(c => !c.isPlayer);
        if (player2 == null) { twoPlayerRace = false; return; }
        p2OrigName = player2.carName;
        player2.carName = "2-o'yinchi";
        player2.skill = 1f;
        player2.useNitro = true;
        camMode2P1 = save.camMode == 2 ? 2 : 1;
        camMode2P2 = camMode2P1;
        firstHumanFinish = -1f;
    }

    void EndTwoPlayer()
    {
        if (player2 != null && p2OrigName != null) player2.carName = p2OrigName;
        p2OrigName = null;
        player2 = null;
        twoPlayerRace = false;
        if (cam2 != null) cam2.enabled = false;
        var cam = Camera.main;
        if (cam != null) cam.rect = new Rect(0f, 0f, 1f, 1f);
    }

    /// <summary>Har kadr: ikki kishilik poygada ekranni ikkiga bo'ladi.</summary>
    void UpdateSplit(Camera cam)
    {
        bool split = twoPlayerRace && player2 != null && !InMenu && state != State.Replay && state != State.Photo;
        if (!split)
        {
            if (cam.rect.width < 0.99f) cam.rect = new Rect(0f, 0f, 1f, 1f);
            if (cam2 != null && cam2.enabled) cam2.enabled = false;
            return;
        }
        if (cam2 == null)
        {
            var go = new GameObject("Kamera_2");
            cam2 = go.AddComponent<Camera>();
            cam2.CopyFrom(cam);
            cam2.depth = cam.depth + 1;
        }
        cam.rect = new Rect(0f, 0f, 0.5f, 1f);
        cam2.rect = new Rect(0.5f, 0f, 0.5f, 1f);
        cam2.enabled = true;
        cam2.clearFlags = cam.clearFlags;
        cam2.backgroundColor = cam.backgroundColor;
        cam2.cullingMask = cam.cullingMask;
    }

    void PlayerInput2(out bool thr, out bool brk, out float steer, out bool nitro)
    {
        var k = Keyboard.current;
        thr = brk = nitro = false;
        steer = 0f;
        if (k == null) return;
        thr = k.upArrowKey.isPressed;
        brk = k.downArrowKey.isPressed;
        nitro = k.rightShiftKey.isPressed || k.rightCtrlKey.isPressed || k.slashKey.isPressed;
        if (k.leftArrowKey.isPressed) steer -= 1f;
        if (k.rightArrowKey.isPressed) steer += 1f;
    }

    /// <summary>Ikki kishilik poygani tugatish sharti: ikkalasi marraga yetdi yoki biri yetganidan 15 soniya o'tdi.</summary>
    bool TwoPlayerShouldFinish()
    {
        bool a = player.finished, b = player2.finished;
        if ((a || b) && firstHumanFinish < 0f) firstHumanFinish = raceTime;
        return (a && b) || (firstHumanFinish >= 0f && raceTime - firstHumanFinish > 15f);
    }

    void FinishTwoPlayer()
    {
        var rank = Ranking();
        int p1 = rank.IndexOf(player), p2 = rank.IndexOf(player2);
        result = new RaceResult { place = p1 + 1, win = p1 < p2, time = player.finished ? player.finishTime : 0f };
        save.races++;
        WriteSave();
        Play(rank[0] == player || rank[0] == player2 ? winClip : loseClip);
        state = State.Result;
    }

    void HandleSplitKeys(Keyboard k)
    {
        if (!twoPlayerRace) return;
        if (k.vKey.wasPressedThisFrame) camMode2P2 = camMode2P2 == 1 ? 2 : 1;
    }

    // ------------------------------------------------------------------ HUD
    void DrawHud2P()
    {
        Box(new Rect(VW / 2 - 2, -50, 4, VH + 100), new Color(0.05f, 0.06f, 0.09f, 0.95f), 0);
        var rank = Ranking();
        DrawHalfHud(player, new Rect(0, 0, VW / 2, VH), "1-O'YINCHI", "W A S D  •  Shift", rank, true);
        DrawHalfHud(player2, new Rect(VW / 2, 0, VW / 2, VH), "2-O'YINCHI", "Strelkalar  •  o'ng Shift", rank, false);
        var tRect = new Rect(VW / 2 - 110, Safe, 220, 62);
        StatPanel(tRect, "VAQT", Fmt(raceTime > 0 ? raceTime : 0.0001f), Color.white);
        if (state == State.Race || state == State.Countdown)
        {
            if (Button(new Rect(VW / 2 - 33, tRect.yMax + 10, 66, 52), "", true, false, 22, 16f)) Pause();
            var pc = new Vector2(VW / 2, tRect.yMax + 36);
            Box(new Rect(pc.x - 9, pc.y - 11, 6, 22), Color.white, 2);
            Box(new Rect(pc.x + 3, pc.y - 11, 6, 22), Color.white, 2);
        }
    }

    void DrawHalfHud(CarController c, Rect half, string title, string keys, System.Collections.Generic.List<CarController> rank, bool left)
    {
        if (c == null) return;
        int place = rank.IndexOf(c) + 1;
        float x = left ? half.x + Safe : half.xMax - Safe - 290;
        var tag = new Rect(x, Safe, 290, 30);
        Box(tag, new Color(0.05f, 0.06f, 0.09f, 0.8f), 15);
        Icon(new Rect(tag.x + 10, tag.y + 8, 14, 14), circleTex, CarColor(c));
        Text(new Rect(tag.x + 32, tag.y, 140, tag.height), title, 15, Gold, true, TextAnchor.MiddleLeft, false);
        Text(new Rect(tag.x + 150, tag.y, 132, tag.height), keys, 12, Muted, false, TextAnchor.MiddleRight, false);
        StatPanel(new Rect(x, Safe + 38, 140, 62), "AYLANA", $"{c.Lap(Laps)}/{Laps}", Color.white);
        StatPanel(new Rect(x + 150, Safe + 38, 140, 62), "O'RIN", $"{place}/{rank.Count}", PlaceColor(place));
        if (c.finished)
        {
            var f = new Rect(half.center.x - 150, 200, 300, 60);
            PanelBox(f, 18, 0.9f);
            Text(f, Til.F("MARRA!  {0}-o'rin", place), 26, PlaceColor(place), true);
        }
        // tezlik va nitro
        var r = new Rect(half.center.x - 110, VH - Safe - 96, 220, 96);
        PanelBox(r, 16, 0.9f);
        int v = (int)(Mathf.Abs(c.speed) * 60f * (save.mph ? 0.621f : 1f));
        Text(new Rect(r.x, r.y + 4, r.width, 44), v.ToString(), 38, c.nitroOn ? new Color(0.55f, 0.88f, 1f) : Color.white, true);
        Text(new Rect(r.x, r.y + 44, r.width, 16), save.mph ? "mph" : "km/soat", 13, Muted, true, TextAnchor.MiddleCenter, false);
        var nb = new Rect(r.x + 64, r.y + 70, r.width - 82, 12);
        Text(new Rect(r.x + 14, nb.y - 5, 50, 22), "NITRO", 12, Muted, true, TextAnchor.MiddleLeft, false);
        Box(nb, new Color(1f, 1f, 1f, 0.1f), 6);
        Box(new Rect(nb.x, nb.y, Mathf.Max(8f, nb.width * c.nitro), nb.height), new Color(0.25f, 0.7f, 1f), 6);
    }

    void DrawResult2P()
    {
        Overlay(0.66f);
        var p = new Rect(VW / 2 - 320, 70, 640, 580);
        PanelBox(p, 26);
        Outline(p, A(Gold, 0.7f), 2.5f, 26);
        DrawReplayBadge(p);
        var rank = Ranking();
        bool p1Wins = rank.IndexOf(player) < rank.IndexOf(player2);
        Text(new Rect(p.x, p.y + 30, p.width, 70), p1Wins ? "1-O'YINCHI YUTDI!" : "2-O'YINCHI YUTDI!", 50, Gold, true);
        Text(new Rect(p.x, p.y + 100, p.width, 28), "Do'stona poyga", 18, Muted, true);
        float by = p.y + 150;
        for (int i = 0; i < rank.Count; i++)
        {
            var c = rank[i];
            bool human = c == player || c == player2;
            var row = new Rect(p.x + 50, by + i * 46, p.width - 100, 42);
            Box(row, human ? new Color(Gold.r, Gold.g, Gold.b, 0.18f) : new Color(1f, 1f, 1f, 0.05f), 12);
            var badgeR = new Rect(row.x + 10, row.center.y - 14, 28, 28);
            Icon(badgeR, circleTex, PlaceColor(i + 1));
            Text(badgeR, (i + 1).ToString(), 16, new Color(0.1f, 0.1f, 0.12f), true, TextAnchor.MiddleCenter, false);
            Icon(new Rect(row.x + 52, row.center.y - 7, 14, 14), circleTex, CarColor(c));
            string nm = c == player ? Til.T("1-o'yinchi") : c == player2 ? Til.T("2-o'yinchi") : Til.T(c.carName);
            Text(new Rect(row.x + 76, row.y, 220, row.height), nm, 20, human ? Gold : Color.white, true, TextAnchor.MiddleLeft);
            string time = c.finished ? Fmt(c.finishTime) : Til.F("{0}/{1} aylana", c.Lap(Laps), Laps);
            Text(new Rect(row.xMax - 180, row.y, 166, row.height), time, 19, c.finished ? Color.white : Muted, c.finished, TextAnchor.MiddleRight);
        }
        if (Button(new Rect(p.x + 50, p.yMax - 138, p.width - 100, 62), "Qayta poyga", true, true, 28)) { StartRace(trackIndex); return; }
        if (Button(new Rect(p.x + 50, p.yMax - 66, p.width - 100, 52), "Bosh menyu", true, false, 22)) GoMenu();
    }
}
