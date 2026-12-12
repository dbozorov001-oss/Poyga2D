using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Avtomatik kino-takror: poyga tugagach oxirgi ~12 soniya televizion uslubda qayta ko'rsatiladi —
/// trassa chetidagi "operator" kameralari (teleob'ektiv bilan yaqinlashtirish), past quvish kamerasi, vertolyot aylanishi,
/// old tomondan va yon tomondan kuzatish. Sakrashlar va marra oldida sekinlashadi (slow-motion).
/// Ekran tepasida va pastida kino polosalari. Istalgan payt o'tkazib yuborish mumkin; sozlamalarda o'chiriladi.
/// </summary>
public partial class RaceManager
{
    public partial class SaveData
    {
        public bool cinemaOff;   // true — poygadan keyin kino-takror ko'rsatilmaydi
    }

    bool cinema;
    RaceResult cinemaResult;
    int cinemaShot = -1;
    float shotT, shotLen, cinemaEndHold, cinemaFade;
    Vector3 tvPos;
    float orbitA, camHeadSm;
    Vector3 cinEye, cinLook;
    bool cinSnap;
    float replayStepNow, airT;
    const float CinemaLen = 12f;

    bool CinemaWanted => !save.cinemaOff && HasReplay && !twoPlayerRace && player != null && ReplayLength > 3f;

    void StartCinema(RaceResult r)
    {
        cinemaResult = r;
        cinema = true;
        replayReturn = State.Result;
        state = State.Replay;
        replayTargetIdx = System.Array.IndexOf(cars, player);
        replaySpeed = 1f;
        replayPaused = false;
        replayTime = Mathf.Max(0f, ReplayLength - CinemaLen);
        cinemaEndHold = 0f;
        cinemaFade = 1f;
        if (fx != null) fx.Clear();
        ApplyReplayFrame(replayTime, 0f);
        cinemaShot = -1;
        NextShot();
    }

    void EndCinema()
    {
        if (!cinema) return;
        cinema = false;
        replayPaused = true;
        ApplyReplayFrame(ReplayLength, 0f);
        replayStepNow = 0f;
        state = State.Result;
        camSnap = true;
        StartCelebration(cinemaResult);
    }

    CarVisual VisualOf(CarController c)
    {
        int i = System.Array.IndexOf(cars, c);
        return visuals != null && i >= 0 && i < visuals.Length ? visuals[i] : null;
    }

    /// <summary>Kino-takror tezligi: havoda va marra oldida sekin, qolgan payt odatiy.</summary>
    void CinemaTick(float dt)
    {
        var v = VisualOf(player);
        airT = v != null && v.Airborne ? airT + dt : 0f;
        bool slow = (airT > 0f && airT < 2.5f) || replayTime > ReplayLength - 1.4f;   // sakrash (uzog'i bilan 2.5 s) va marra
        float want = slow ? 0.4f : 1f;
        replaySpeed = Mathf.MoveTowards(replaySpeed, want, dt * 2.5f);
        cinemaFade = Mathf.Max(0f, cinemaFade - dt * 2f);
        shotT += dt;
        if (shotT > shotLen && replayTime < ReplayLength - 0.3f) NextShot();
        if (replayTime >= ReplayLength)
        {
            cinemaEndHold += dt;
            if (cinemaEndHold > 0.9f) EndCinema();
        }
    }

    void NextShot()
    {
        int n;
        do n = Random.Range(0, 5); while (n == cinemaShot);
        if (cinemaShot < 0) n = 0;                                 // birinchi kadr — trassa chetidagi kamera
        if (replayTime > ReplayLength - 3.2f) n = n == 2 ? 2 : 0;  // marra: vertolyot yoki operator
        cinemaShot = n;
        shotT = 0f;
        shotLen = Random.Range(2.4f, 3.6f);
        cinSnap = true;
        orbitA = player.angle + Mathf.PI * (Random.value < 0.5f ? 0.5f : -0.5f);
        if (n == 0)
        {
            // operator: mashina ~1.6 soniyadan keyin yetib keladigan nuqta yonida, trassa chetida
            var tr = track;
            if (tr != null && tr.Count > 0)
            {
                int ahead = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(player.speed) * 1.6f / Mathf.Max(0.001f, tr.step)), 8, tr.Count / 3);
                int i = (player.idx + ahead) % tr.Count;
                float a = tr.dirs[i];
                Vector2 nrm = new Vector2(-Mathf.Sin(a), Mathf.Cos(a));
                float side = Random.value < 0.5f ? 1f : -1f;
                Vector2 p = tr.points[i] + nrm * side * (tr.HalfWidth + 0.55f);
                // to'siqlar ustidan ko'rinsin: yo'l va kamera ostidagi yerdan balandroq
                float baseH = Mathf.Max(Relyef.At(p), Relyef.At(tr.points[i]));
                tvPos = new Vector3(p.x, p.y, -(baseH + 0.34f + Random.Range(0f, 0.16f)));
            }
        }
    }

    void UpdateCinemaCamera(Camera cam, float dt)
    {
        var c = player;
        var v = VisualOf(c);
        Vector2 p = c.transform.position;
        float h = v != null ? v.VisualHeight : Relyef.At(p);
        float hd = cinSnap ? c.angle : camHeadSm + CarController.WrapAngle(c.angle - camHeadSm) * (1f - Mathf.Exp(-4f * dt));
        camHeadSm = hd;
        Vector2 f = new Vector2(Mathf.Cos(hd), Mathf.Sin(hd));
        Vector2 sd = new Vector2(-f.y, f.x);
        Vector3 carPt = new Vector3(p.x, p.y, -(h + 0.04f));
        Vector3 eye, look;
        float fov = 50f;
        switch (cinemaShot)
        {
            case 0:   // operator: joyida turadi, mashinaga burilib, teleob'ektiv bilan yaqinlashtiradi
            {
                eye = tvPos;
                look = carPt;
                float dist = Vector3.Distance(eye, look);
                fov = Mathf.Clamp(2f * Mathf.Atan(0.32f / Mathf.Max(0.05f, dist)) * Mathf.Rad2Deg, 9f, 55f);
                break;
            }
            case 1:   // past quvish kamerasi (bamper balandligida)
            {
                Vector2 e = p - f * 0.55f;
                eye = new Vector3(e.x, e.y, -(Mathf.Max(h, Relyef.At(e)) + 0.085f));
                Vector2 l = p + f * 0.9f;
                look = new Vector3(l.x, l.y, -(h + 0.05f));
                fov = 64f;
                break;
            }
            case 2:   // vertolyot: mashina atrofida sekin aylanadi
            {
                orbitA += dt * 0.45f;
                Vector2 e = p + new Vector2(Mathf.Cos(orbitA), Mathf.Sin(orbitA)) * 1.15f;
                eye = new Vector3(e.x, e.y, -(h + 0.62f));
                look = carPt;
                fov = 46f;
                break;
            }
            case 3:   // old tomondan: mashina kameraga qarab keladi
            {
                Vector2 e = p + f * 0.78f + sd * 0.12f;
                eye = new Vector3(e.x, e.y, -(Mathf.Max(h, Relyef.At(e)) + 0.11f));
                look = carPt;
                fov = 52f;
                break;
            }
            default:  // yon tomondan yonma-yon kuzatish
            {
                Vector2 e = p + sd * 0.62f - f * 0.08f;
                eye = new Vector3(e.x, e.y, -(Mathf.Max(h, Relyef.At(e)) + 0.24f));   // to'siq ustidan
                Vector2 l = p + f * 0.18f;
                look = new Vector3(l.x, l.y, -(h + 0.04f));
                fov = 48f;
                break;
            }
        }
        if (cinSnap) { cinEye = eye; cinLook = look; cinSnap = false; }
        else
        {
            float k = 1f - Mathf.Exp(-(cinemaShot == 0 ? 30f : 9f) * dt);
            cinEye = Vector3.Lerp(cinEye, eye, k);
            cinLook = Vector3.Lerp(cinLook, look, 1f - Mathf.Exp(-14f * dt));
        }
        cam.orthographic = false;
        SetCamRenderer(cam, true);
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, cinemaShot == 0 ? 1f : 1f - Mathf.Exp(-6f * dt));
        cam.nearClipPlane = 0.02f;
        cam.farClipPlane = 100f;
        cam.backgroundColor = weather != null ? weather.Sky : SkyColor;
        cam.transform.position = cinEye;
        cam.transform.rotation = Quaternion.LookRotation(cinLook - cinEye, Vector3.back);
    }

    void HandleCinemaKeys(Keyboard k)
    {
        if (k.escapeKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame)
            EndCinema();
    }

    void DrawCinemaHud()
    {
        // kino polosalari
        float bar = 62f;
        Box(new Rect(-10, -10, VW + 20, bar + 10), Color.black, 0);
        Box(new Rect(-10, VH - bar, VW + 20, bar + 10), Color.black, 0);
        if (cinemaFade > 0f) Box(new Rect(-10, -10, VW + 20, VH + 20), new Color(0f, 0f, 0f, cinemaFade), 0);
        bool rec = Mathf.Repeat(Time.unscaledTime, 1f) < 0.6f;
        Icon(new Rect(Safe + 6, 21, 18, 18), circleTex, rec ? RedC : A(RedC, 0.3f));
        Text(new Rect(Safe + 32, 12, 400, 36), "KINO TAKROR", 22, Color.white, true, TextAnchor.MiddleLeft);
        Text(new Rect(VW - Safe - 420, 12, 400, 36), Til.T(tracks[trackIndex].trackName) + "   " + Fmt(Mathf.Max(0.0001f, replayTime)), 18, Gold, true, TextAnchor.MiddleRight);
        if (replaySpeed < 0.8f) Text(new Rect(0, VH - bar - 44, VW, 36), "SEKIN HARAKAT", 20, A(Color.white, 0.75f), true);
        if (Button(new Rect(VW - Safe - 260, VH - bar + 8, 250, 46), "O'tkazib yuborish  ▶", true, false, 18, 14f)) EndCinema();
        Text(new Rect(Safe, VH - bar + 8, 520, 46), "Enter / Esc — natijaga o'tish", 15, Muted, false, TextAnchor.MiddleLeft, false);
    }
}
