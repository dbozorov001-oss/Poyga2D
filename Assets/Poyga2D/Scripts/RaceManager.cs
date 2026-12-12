using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// O'yin mantig'i: holatlar mashinasi, poyga qoidalari, HUD/menyu (IMGUI), audio va progressni saqlash.
/// </summary>
public partial class RaceManager : MonoBehaviour
{
    public enum State { Menu, Countdown, Race, Paused, Result, Garage, Settings, Achievements, Career, Replay, Photo, Editor }
    public enum Mode { Race, Tournament, TimeTrial, Career }

    public int Laps => raceVariant == RaceVariant.Endurance ? 6 : 3;   // chidamlilik poygasi uzunroq
    const float VW = 1280f, VH = 720f, Safe = 24f;

    [Header("Sahna obyektlari")]
    public TrackData[] tracks;
    public CarController[] cars;

    [Header("Holat")]
    public State state = State.Menu;
    public int selected;

    [System.Serializable]
    public partial class SaveData
    {
        public int unlocked = 1;
        public float[] best = new float[3];
        public int wins, races;
        public bool sound = true, touch = true, music = true;
        public int car;              // tanlangan mashina modeli (Models indeksi)
        public int difficulty = 1;   // 0 oson, 1 o'rta, 2 qiyin
        public int camMode;          // 0 umumiy, 1 kuzatuv, 2 tepadan, 3 orqadan 3D, 4 yaqin 3D, 5 kabina
        public int mode;             // Mode: 0 poyga, 1 turnir, 2 vaqt sinovi
        public float[] bestLap = new float[3];   // har trassadagi eng yaxshi aylana
        public int tourWins;
        // garaj
        public int coins;
        public int[] upg;             // [model*3 + xususiyat]: 0 dvigatel, 1 tezlanish, 2 boshqaruv (0..5)
        public int[] paint;           // har model uchun rang (CarPaint.Palette indeksi, -1 — asl)
        public int[] owned;           // sotib olingan mashinalar (1 — bor); dastlabki 4 tasi bepul
        public int number;            // kapotdagi raqam (0 — asl)
        public bool damageOn = true;  // shikastlanish yoqilganmi
        public int weather;           // 0 — avto (trassaga mos), 1.. — ObHavo.Kind + 1
        public int cup;               // turnir kubogi: 0 — 1-3 trassalar, 1 — 4-6 trassalar
        public int lang;              // 0 — o'zbekcha, 1 — ruscha
        public bool tilt;             // telefonni egib boshqarish
        public bool tutorialDone;     // qo'llanma ko'rsatilganmi
    }

    class RaceResult { public bool win, record, driftRecord, busted; public int place, coins, careerStars, drift, driftCoins, driftScore; public float time, heatMax; public string unlocked; }

    int trackIndex;
    TrackData track;
    CarController player;
    float countdown, raceTime, goFlash, hitCd, lapFlash, aiDoneAt = -1f, fps = 60f;
    int lastBeep, lastLap;
    string lapFlashText = "";
    State pausedFrom;
    RaceResult result;
    bool showFps, autoPilot;
    int racePickups;          // shu poygada o'yinchi olgan bonuslar (tanga uchun)
    ObHavo weather;
    TrackProps[] props = new TrackProps[0];
    // "Avto" ob-havo: har trassaning o'z kayfiyati
    static readonly ObHavo.Kind[] AutoWeather = { ObHavo.Kind.Day, ObHavo.Kind.Day, ObHavo.Kind.Day, ObHavo.Kind.Night, ObHavo.Kind.Snow, ObHavo.Kind.Day };
    static readonly string[] WeatherOptions = { "Avto", "Kun", "Shom", "Tun", "Yomg'ir", "Qor", "Kun → Tun" };
    const int CycleWeatherOption = 6;   // poyga davomida kun tunga aylanadi
    float cycleDur = 45f;               // shuncha soniyada to'liq tun tushadi (poyga boshida hisoblanadi)
    int[] tourTracks = { 0, 1, 2 };
    // qo'llanma (birinchi poygada)
    bool tutActive, tutThr, tutBrk, tutNitro;
    float tutSteer, tutTime, tutProgress;
    int tutStep;
    const int TutSteps = 7;   // F8: o'yinchi mashinasini AI boshqaradi (sinov uchun)
    SaveData save;
    AudioSource engineSrc, sfxSrc, musicSrc, nitroSrc, skidSrc;
    AudioClip beepClip, goClip, hitClip, winClip, loseClip, clickClip, engineClip, musicClip, nitroClip, skidClip, nitroStartClip, pickupClip;
    RaceEffects fx;
    SpriteRenderer groundBg;
    float shake, camFlash;
    string camFlashText = "";
    bool lastPlayerNitro;
    class CamRig { public Vector2 pos; public float angle, size = 3.6f, heading, lift; public bool snap = true; }
    readonly CamRig rig1 = new CamRig(), rig2 = new CamRig();
    bool camSnap { get => rig1.snap; set { rig1.snap = value; rig2.snap = value; } }
    Color groundColor = Color.black;
    float camNear = -1f, camFar;
    static readonly Color SkyColor = new Color(0.55f, 0.77f, 0.97f);

    // ---- mashina modellari (rang bo'yicha) va qiyinlik
    public struct CarModel
    {
        public string key, name, note;
        public float top, accel, turn;
        public int style, price, voice;   // 3D mashina (CarModels3D), garajdagi narxi (0 — bepul) va dvigatel ovozi
        public Color color, accent;       // asosiy rang va chiziqlar (ikkinchi) rangi
    }
    // Garaj: tayyor 3D mashinalar (CarModels3D). style — CarModels3D'dagi mashina raqami, voice — dvigatel ovozi.
    public static readonly CarModel[] Models =
    {
        new CarModel { key = "muscle",  name = "Lochin",        note = "Klassik muskul-kar",       top = 1.00f, accel = 1.06f, turn = 0.98f, style = 0, voice = 4, price = 0,
                       color = new Color(1f, 0.5f, 0.08f), accent = new Color(0.08f, 0.08f, 0.09f) },
        new CarModel { key = "italia",  name = "Alanga",        note = "Muvozanatli superkar",     top = 1.03f, accel = 1.04f, turn = 1.04f, style = 1, voice = 0, price = 900,
                       color = new Color(0.86f, 0.06f, 0.06f), accent = new Color(0.08f, 0.08f, 0.09f) },
        new CarModel { key = "porsche", name = "Yoqut",         note = "Burilishda epchil klassika", top = 1.02f, accel = 1.08f, turn = 1.10f, style = 5, voice = 3, price = 1300,
                       color = new Color(0.9f, 0.12f, 0.1f), accent = new Color(0.08f, 0.08f, 0.09f) },
        new CarModel { key = "lamb",    name = "Sariq Chaqmoq", note = "Tez qo'zg'aladi",          top = 1.05f, accel = 1.14f, turn = 1.04f, style = 2, voice = 6, price = 1800,
                       color = new Color(1f, 0.76f, 0.06f), accent = new Color(0.08f, 0.08f, 0.09f) },
        new CarModel { key = "amg",     name = "Kumush O'q",    note = "Poyga GT — eng yaxshi boshqaruv", top = 1.07f, accel = 1.08f, turn = 1.14f, style = 4, voice = 1, price = 2400,
                       color = new Color(0.36f, 0.37f, 0.41f), accent = new Color(0.55f, 0.82f, 0.24f) },
        new CarModel { key = "fenyr",   name = "Ko'k Bo'ron",   note = "Giperkar — eng yuqori tezlik", top = 1.12f, accel = 1.10f, turn = 1.02f, style = 3, voice = 6, price = 3000,
                       color = new Color(0.15f, 0.22f, 0.96f), accent = new Color(0.08f, 0.08f, 0.09f) },
        // ikkinchi to'plam (Poly Pizza va Cosmo)
        new CarModel { key = "qsport",  name = "Qum Bo'roni",   note = "Yengil sport mashina",     top = 1.02f, accel = 1.06f, turn = 1.04f, style = 10, voice = 2, price = 800,
                       color = new Color(0.85f, 0.55f, 0.25f), accent = new Color(0.08f, 0.08f, 0.09f) },
        new CarModel { key = "coupe",   name = "Qora Tun",      note = "Biznes-kupe, muvozanatli", top = 1.04f, accel = 1.06f, turn = 1.06f, style = 11, voice = 0, price = 1200,
                       color = new Color(0.16f, 0.16f, 0.18f), accent = new Color(0.08f, 0.08f, 0.09f) },
        new CarModel { key = "camaro",  name = "Bo'ri",         note = "Zamonaviy muskul-kar, V8", top = 1.06f, accel = 1.12f, turn = 1.00f, style = 7, voice = 4, price = 1600,
                       color = new Color(0.78f, 0.06f, 0.08f), accent = new Color(0.08f, 0.08f, 0.09f) },
        new CarModel { key = "gtr",     name = "Samuray",       note = "Yapon afsonasi — kuchli va epchil", top = 1.08f, accel = 1.10f, turn = 1.08f, style = 6, voice = 1, price = 2200,
                       color = new Color(0.08f, 0.22f, 0.75f), accent = new Color(0.08f, 0.08f, 0.09f) },
    };
    const int FreeModels = 1;
    static readonly string[] DiffNames = { "Oson", "O'rta", "Qiyin" };
    // Simulyatsiya va o'yindagi o'lchov bo'yicha: "Shahar halqasi"da bot aylanasi taxminan
    // Oson ~9,0 s, O'rta ~8,4 s, Qiyin ~6,8 s (nitro bilan).
    static readonly float[] DiffSkill = { 0.85f, 0.92f, 1f };     // botlarning maksimal tezligi
    static readonly float[] DiffMargin = { 0.72f, 0.80f, 0.88f }; // botlarning burilishdagi botirligi
    static readonly bool[] DiffNitro = { false, false, true };
    static readonly string[] CamNames = { "Umumiy", "Kuzatuv", "Tepadan", "Orqadan 3D", "Yaqin 3D", "Kabina", "Dron" };
    Sprite[] modelSprites;
    float spritePpu;
    int[] origModel, carModel;
    CarVisual[] visuals;

    // ---- rejimlar, aylanalar, turnir, arvoh, bonuslar
    Mode mode => (Mode)save.mode;
    CarController[] racers = new CarController[0];   // shu poygada qatnashayotganlar (vaqt sinovida faqat o'yinchi)
    float lapStart;
    readonly List<float> lapTimes = new List<float>();
    string lapFlashSub = "";
    Color lapFlashSubCol = Color.white;
    bool playerWasFinished;
    static readonly int[] PointsTable = { 10, 6, 3, 1 };
    bool tourActive, tourFinal;
    int tourRace;
    readonly Dictionary<CarController, int> tourPoints = new Dictionary<CarController, int>();
    readonly Dictionary<CarController, int> racePoints = new Dictionary<CarController, int>();
    [System.Serializable] class GhostData { public float step = 0.05f, time; public float[] xs, ys, angs; }
    GhostData ghost;                                  // shu trassadagi eng yaxshi aylana yozuvi
    readonly List<Vector3> ghostRec = new List<Vector3>();
    float ghostRecAcc;
    GameObject ghostGo;
    SpriteRenderer ghostSr;
    SortedMesh ghostMesh;
    List<RacePickup>[] pickups = new List<RacePickup>[0];
    Material spriteMat;
    int spriteLayer;
    Texture2D ringTex;
    readonly Dictionary<CarController, SpriteRenderer> rings = new Dictionary<CarController, SpriteRenderer>();
    float msgTime;
    string msgText = "";
    Color msgCol = Color.white;
    Material meshMat;
    List<SortedMesh>[] decor;
    readonly List<SortedMesh> visible3D = new List<SortedMesh>();
    readonly List<float> dist3D = new List<float>();
    readonly HashSet<string> held = new HashSet<string>();

    static readonly Rect TLeft = new Rect(Safe + 16, VH - Safe - 140, 130, 130);
    static readonly Rect TRight = new Rect(Safe + 166, VH - Safe - 140, 130, 130);
    static readonly Rect TBrake = new Rect(VW - Safe - 306, VH - Safe - 140, 130, 130);
    static readonly Rect TGas = new Rect(VW - Safe - 156, VH - Safe - 160, 140, 150);
    static readonly Rect PauseBtn = new Rect(VW - Safe - 66, Safe, 66, 66);
    static readonly Rect CamBtn = new Rect(VW - Safe - 142, Safe, 66, 66);
    static readonly Rect TNitro = new Rect(VW - Safe - 142, VH - Safe - 290, 112, 112);

    // ------------------------------------------------------------------ hayot sikli
    void Awake()
    {
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;   // telefonda poyga paytida ekran o'chmasin
        racers = cars;
        CreateProcTracks();    // kod bilan quriladigan yangi trassalar ("Shahar ko'chalari", "Tog' yo'li")
        CreateCustomTrack();   // "Mening trassam" (muharrir) — tracks massivining oxirida
        foreach (var t in tracks) t.Prepare();
        LoadSave();
        ApplyCustomFromSave();
        ApplySettings();
        selected = Mathf.Clamp(save.unlocked - 1, 0, BuiltinTracks - 1);
        BuildAudio();
        BuildIcons();
        InitModels();
        InitEffects();
        RebuildCustomRoad();
        BuildProcRoads();
        InitWorld3D();
        CheckAchievements();   // oldingi progress bo'yicha bajarilgan yutuqlar ham ochiladi
        ShowTrack(selected);
        PlaceCars(selected);
        state = State.Menu;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        fps = Mathf.Lerp(fps, 1f / Mathf.Max(dt, 0.0001f), 0.05f);
        HandleKeys();
        ReadPointers();

        if (state == State.Countdown)
        {
            countdown -= Mathf.Min(dt, 0.1f);   // qotishlar sanoqni o'tkazib yubormasin
            int n = (int)countdown + 1;
            if (n != lastBeep && n >= 1) { lastBeep = n; Play(beepClip); }
            if (countdown <= 0f) { Play(goClip); goFlash = 0.8f; state = State.Race; }
        }
        else if (state == State.Race)
        {
            goFlash = Mathf.Max(0f, goFlash - dt);
            lapFlash = Mathf.Max(0f, lapFlash - dt);
            float rdt = RaceStep(Mathf.Min(dt, 1f / 30f)) * SlowMoScale;   // zarbada qisqa qotish; T — sekin harakat
            UpdateRace(rdt);
            if (state == State.Race) UpdateDrift(rdt);
        }
        camFlash = Mathf.Max(0f, camFlash - dt);
        TickToasts(dt);
        if (state == State.Replay) UpdateReplay(Mathf.Min(dt, 0.1f));
        if (state != State.Paused) msgTime = Mathf.Max(0f, msgTime - dt);
        UpdatePickups(Mathf.Min(dt, 0.1f));
        if (player != null && ghostGo != null) UpdateGhost(state == State.Race ? Mathf.Min(dt, 1f / 30f) : 0f);
        UpdateRings();
        if (state != State.Race) playerSteer = 0f;
        wheelVis = Mathf.MoveTowards(wheelVis, playerSteer, dt * 4.5f);
        if (fx != null) fx.SetPaused(state == State.Paused || state == State.Photo);
        UpdateCelebration(Mathf.Min(dt, 0.1f));
        UpdateCamera(Mathf.Min(dt, 0.1f));
        if (weather != null) weather.Tick(Camera.main, cars, Mathf.Min(dt, 0.1f));
        Update3D();
        UpdateShowcase();
        UpdateEngine();
        UpdateAudio2(Mathf.Min(dt, 0.1f));
        UpdateSirenAudio(dt);
        UpdateCrowd(Mathf.Min(dt, 0.1f));
        UpdateSlowMo(Mathf.Min(dt, 0.1f));
    }

    void OnEnable() => CarController.WallHit += OnWallHit;
    void OnDisable() => CarController.WallHit -= OnWallHit;

    void OnWallHit(CarController car, float impact)
    {
        if (state != State.Race) return;
        if (fx != null) fx.Sparks(car.lastWallPoint, car.lastWallNormal, impact);   // aynan tegish nuqtasidan
        if (car.isPlayer) LoseDrift();
        WallImpact(car, impact);
        if (!car.isPlayer) return;
        playerWallHits++;
        lapWallHit = true;
        shake = Mathf.Max(shake, Mathf.Clamp(impact * 0.035f, 0.02f, 0.09f));
        if (hitCd > 0f) return;
        Play(hitClip);
        hitCd = 0.35f;
    }

    void OnApplicationPause(bool paused) { if (paused) Pause(); }
    void OnApplicationFocus(bool focus) { if (!focus) Pause(); }
    void OnApplicationQuit() => WriteSave();

    // ------------------------------------------------------------------ trassa va mashinalar
    public void ShowTrack(int i)
    {
        for (int j = 0; j < tracks.Length; j++) tracks[j].gameObject.SetActive(j == i);
        Relyef.Current = tracks[i].relyef;
        var cam = Camera.main;
        var g = tracks[i].grass * (tracks[i].grass.r > 0.6f ? 0.922f : 0.942f);   // rasm cheti shu rangga silliq o'tadi
        g.a = 1f;
        groundColor = g;
        if (cam != null) cam.backgroundColor = g;
        // Trassa rasmi ostidagi katta fon: trassa bilan bir xil materialda chiziladi, shuning uchun
        // kamera rasm chetidan chiqqanda rang farqi (chok) ko'rinmaydi.
        if (groundBg == null)
        {
            var tsr = tracks[i].GetComponent<SpriteRenderer>();
            if (tsr != null)
            {
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                var px = new Color32[16];
                for (int p = 0; p < 16; p++) px[p] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(px);
                tex.Apply();
                var go = new GameObject("Fon");
                groundBg = go.AddComponent<SpriteRenderer>();
                groundBg.sprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
                groundBg.sharedMaterial = tsr.sharedMaterial;
                groundBg.sortingLayerID = tsr.sortingLayerID;
                groundBg.sortingOrder = tsr.sortingOrder - 1;
                go.transform.localScale = new Vector3(160f, 160f, 1f);
            }
        }
        if (groundBg != null) groundBg.color = g;
        ApplyWeather(i);
    }

    ObHavo.Kind WeatherFor(int ti) =>
        CareerActive && Career[careerEvent].track == ti ? Career[careerEvent].weather :
        weeklyActive ? WeeklyNow.weather :
        save.weather <= 0 ? (IsProc(ti) ? ProcTracks[ti - procFirst].weather : AutoWeather[Mathf.Clamp(ti, 0, AutoWeather.Length - 1)]) :
        save.weather == CycleWeatherOption ? ObHavo.Kind.Day : (ObHavo.Kind)(save.weather - 1);

    bool CycleOn => save.weather == CycleWeatherOption && !CareerActive && !weeklyActive;

    void ApplyWeather(int ti)
    {
        if (weather == null) return;
        weather.kind = WeatherFor(ti);
        weather.cycle = CycleOn ? 0f : -1f;
        weather.SetLamps(ti < props.Length && props[ti] != null ? props[ti].lampPositions : null);
    }

    void CycleWeather()
    {
        save.weather = (save.weather + 1) % WeatherOptions.Length;
        ApplyWeather(ViewTrack);
        camFlash = 1.4f;
        camFlashText = Til.F("Ob-havo: {0}", WeatherLabel());
        WriteSave();
    }

    string WeatherLabel() => save.weather <= 0 ? Til.F("Avto ({0})", Til.T(ObHavo.Names[(int)WeatherFor(ViewTrack)])) : Til.T(WeatherOptions[save.weather]);

    /// <summary>Mashinalarni start chizig'i orqasiga 2x2 tartibda joylaydi (o'yinchi oxirgi qatorda).</summary>
    public void PlaceCars(int ti)
    {
        var tr = tracks[ti];
        tr.Prepare();
        int n = tr.Count;
        bool pf = PlayerStartsFirst;   // politsiyadan qochish: o'yinchi oldinda, politsiya orqada
        var ordered = pf ? cars.Where(c => c.isPlayer).Concat(cars.Where(c => !c.isPlayer)).ToList()
                         : cars.Where(c => !c.isPlayer).Concat(cars.Where(c => c.isPlayer)).ToList();
        for (int slot = 0; slot < ordered.Count; slot++)
        {
            float back = 0.36f + (slot / 2) * 0.52f + (pf && slot > 0 ? 0.25f : 0f);
            float lat = (slot % 2 == 0 ? -0.22f : 0.22f) * tr.width;
            int idx = ((n - (int)(back / tr.step)) % n + n) % n;
            float a = tr.dirs[idx];
            Vector2 p = tr.points[idx] + new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * lat;
            ordered[slot].ResetOn(tr, p, a);
        }
    }

    // ------------------------------------------------------------------ kamera
    /// <summary>
    /// 0 — butun trassa; 1 — o'yinchini kuzatadi (shimol tepada); 2 — tepadan-orqadan: kamera mashina bilan buriladi;
    /// 3 — orqadan 3D: perspektiv kamera mashina orqasida va yuqorida, oldinga qaraydi;
    /// 4 — yaqin 3D: kamera mashinaga yaqin va past (haydovchi ko'zi). Silliq harakat + urilishda silkinish.
    /// </summary>
    void UpdateCamera(float dt)
    {
        var cam = Camera.main;
        if (cam == null) return;
        if (camNear < 0f) { camNear = cam.nearClipPlane; camFar = cam.farClipPlane; }
        if (state == State.Photo && player != null) { UpdatePhotoCamera(cam, dt); return; }
        if (state == State.Replay && cinema && player != null) { UpdateCinemaCamera(cam, dt); return; }
        UpdateSplit(cam);
        UpdateCameraRig(cam, CamTarget, twoPlayerRace ? camMode2P1 : save.camMode, rig1, dt, true);
        if (twoPlayerRace && cam2 != null) UpdateCameraRig(cam2, player2, camMode2P2, rig2, dt, false);
    }

    /// <summary>Bitta kamerani nishon mashinaga qarab boshqaradi (ikki kishilik o'yinda har o'yinchining o'z kamerasi bor).</summary>
    void UpdateCameraRig(Camera cam, CarController ct, int camSel, CamRig r, float dt, bool main)
    {
        if (main && Celebrating) { CelebrationCamera(cam); return; }   // g'alaba sahnasi
        bool racing = state == State.Countdown || state == State.Race || state == State.Paused || state == State.Replay || state == State.Result && twoPlayerRace;
        int mode = racing && ct != null ? camSel : 0;
        bool persp = mode >= 3;
        bool moving = state != State.Paused;

        Vector2 sh = Vector2.zero;
        if (main && shake > 0f && state == State.Race && save.shakeOn)
        {
            sh = Random.insideUnitCircle * shake;
            shake = Mathf.Max(0f, shake - dt * 0.35f);
        }
        else if (main) shake = 0f;
        if (main) sh += NitroShake(ct, persp);   // nitro — kamera titraydi

        if (persp)
        {
            // --- 3D ko'rinish: mashina orqasidan, biroz yuqoridan, yo'l bo'ylab oldinga qaraydi
            // mashina ekranning taxminan 60-65% balandligida turadi (pastdagi tezlik paneli ortida qolmaydi).
            // 5 — kabina: kamera haydovchi boshi joyida (mashina ichida), oldinda kapot ko'rinadi.
            bool cockpit = mode == 5;
            bool drone = mode == 6;                                       // dron: baland va orqada, sekin ergashadi, pastga qaraydi
            float d = mode == 3 ? 1.5f : mode == 4 ? 0.72f : drone ? 1.9f : -0.05f;     // mashinadan orqaga masofa (kabinada — old oyna yonida)
            float h = mode == 3 ? 0.7f : mode == 4 ? 0.3f : drone ? 1.75f : 0.097f;     // balandlik
            float ahead = mode == 3 ? 0.9f : mode == 4 ? 0.75f : drone ? 0.35f : 2.2f;  // qayerga qaraydi (mashinadan oldinda)
            float targetH = cockpit ? 0.075f : 0f;                       // qarash nuqtasi balandligi
            float fov = mode == 3 ? 58f : mode == 4 ? 62f : drone ? 52f : 60f;
            Vector2 car = ct.transform.position;
            if (r.snap || cam.orthographic) { r.pos = car; r.heading = ct.angle; r.snap = false; }
            else if (moving)
            {
                r.pos = cockpit ? car : Vector2.Lerp(r.pos, car, 1f - Mathf.Exp(-14f * dt));
                r.heading += CarController.WrapAngle(ct.angle - r.heading) * (1f - Mathf.Exp((cockpit ? -14f : drone ? -1.6f : -4.5f) * dt));
            }
            cam.orthographic = false;
            SetCamRenderer(cam, true);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov + Mathf.Clamp01(ct.speed / 4.7f) * 8f + (main ? NitroFov(ct, dt) : 0f), 1f - Mathf.Exp(-4f * dt));
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 100f;
            cam.backgroundColor = weather != null ? weather.Sky : SkyColor;
            Vector2 fwd = new Vector2(Mathf.Cos(r.heading), Mathf.Sin(r.heading));
            Vector2 basePos = r.pos - fwd * d + sh;
            // relyef: kamera mashina (va orqasidagi yer) balandligiga ko'tariladi
            float liftWant = 0f;
            if (Relyef.Current != null && ct != null)
            {
                var cv = ct.GetComponent<CarVisual>();
                liftWant = Mathf.Max(cv != null ? cv.VisualHeight : Relyef.At(r.pos), Relyef.At(basePos));
            }
            r.lift = Mathf.Lerp(r.lift, liftWant, 1f - Mathf.Exp(-6f * dt));
            var eye = new Vector3(basePos.x, basePos.y, -h - r.lift);
            Vector2 tgt = r.pos + fwd * ahead;
            cam.transform.position = eye;
            cam.transform.rotation = Quaternion.LookRotation(new Vector3(tgt.x, tgt.y, -targetH - r.lift) - eye, Vector3.back);
            return;
        }

        // --- tepadan (ortografik) ko'rinishlar
        float full = Mathf.Max(3.6f, 6.4f / cam.aspect);
        if (!cam.orthographic)
        {
            cam.orthographic = true;
            cam.nearClipPlane = camNear;
            cam.farClipPlane = camFar;
            r.snap = true;
        }
        cam.backgroundColor = groundColor;
        SetCamRenderer(cam, false);
        Vector2 tPos = Vector2.zero;
        float tAng = 0f, tSize = full;
        if (mode == 1)
        {
            Vector2 fwd = new Vector2(Mathf.Cos(ct.angle), Mathf.Sin(ct.angle));
            tPos = (Vector2)ct.transform.position + fwd * ct.speed * 0.22f;
            tSize = 2.3f;
        }
        else if (mode == 2)
        {
            Vector2 fwd = new Vector2(Mathf.Cos(ct.angle), Mathf.Sin(ct.angle));
            tPos = (Vector2)ct.transform.position + fwd * (0.55f + ct.speed * 0.08f);
            tAng = ct.angle * Mathf.Rad2Deg - 90f;
            tSize = 1.95f;
        }

        if (r.snap) { r.pos = tPos; r.angle = tAng; r.size = tSize; r.snap = false; }
        else if (moving)
        {
            r.pos = Vector2.Lerp(r.pos, tPos, 1f - Mathf.Exp(-7f * dt));
            r.angle = Mathf.LerpAngle(r.angle, tAng, 1f - Mathf.Exp(-5f * dt));
            r.size = Mathf.Lerp(r.size, tSize, 1f - Mathf.Exp(-4f * dt));
        }
        cam.transform.position = new Vector3(r.pos.x + sh.x, r.pos.y + sh.y, -10f);
        cam.transform.rotation = Quaternion.Euler(0f, 0f, r.angle);
        cam.orthographicSize = r.size;
    }

    // ------------------------------------------------------------------ bonuslar, arvoh, halqalar
    /// <summary>Har trassada 3 joyda, yo'l bo'ylab 3 tadan bonus (jami 9).</summary>
    void BuildPickups()
    {
        pickups = new List<RacePickup>[tracks.Length];
        for (int t = 0; t < tracks.Length; t++) BuildPickupsFor(t);
    }

    void BuildPickupsFor(int t)
    {
        {
            pickups[t] = new List<RacePickup>();
            var tr = tracks[t];
            tr.Prepare();
            var parent = new GameObject("Bonuslar").transform;
            parent.SetParent(tr.transform, false);
            foreach (float f in new[] { 0.22f, 0.55f, 0.8f })
            {
                int i = Mathf.RoundToInt(f * tr.Count) % tr.Count;
                float a = tr.dirs[i];
                var nrm = new Vector2(-Mathf.Sin(a), Mathf.Cos(a));
                foreach (float lat in new[] { -0.5f, 0f, 0.5f })
                    pickups[t].Add(RacePickup.Create(parent, tr.points[i] + nrm * lat * tr.HalfWidth, spriteMat, meshMat, spriteLayer));
            }
        }
    }

    void BuildGhost()
    {
        ghostGo = new GameObject("Arvoh");
        ghostSr = ghostGo.AddComponent<SpriteRenderer>();
        ghostSr.sharedMaterial = spriteMat;
        ghostSr.sortingLayerID = spriteLayer;
        ghostSr.sortingOrder = 8;
        ghostSr.color = new Color(1f, 1f, 1f, 0.42f);
        ghostMesh = SortedMesh.Create("Arvoh_3D", ghostGo.transform, MeshBuilder.Car(), meshMat, spriteLayer);
        ghostGo.SetActive(false);
    }

    void BuildRings()
    {
        ringTex = MakeTex(128, (u, v) =>
        {
            float d = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f));
            return d >= 0.4f && d <= 0.48f ? 1f : d < 0.4f ? 0.18f : 0f;
        });
        var sp = Sprite.Create(ringTex, new Rect(0, 0, 128, 128), new Vector2(0.5f, 0.5f), 128f / 0.56f);
        foreach (var c in cars)
        {
            var go = new GameObject("Halqa");
            go.transform.SetParent(c.transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sp;
            r.sharedMaterial = spriteMat;
            r.sortingLayerID = spriteLayer;
            r.sortingOrder = 11;
            r.enabled = false;
            rings[c] = r;
        }
    }

    void UpdateRings()
    {
        foreach (var kv in rings)
        {
            var c = kv.Key;
            var r = kv.Value;
            bool on = c.gameObject.activeInHierarchy && (c.shieldTime > 0f || c.slowTime > 0f) && !InMenu;
            r.enabled = on;
            if (!on) continue;
            float t = c.shieldTime > 0f ? c.shieldTime : c.slowTime;
            float blink = t < 1f ? (Mathf.Sin(Time.time * 25f) > 0f ? 1f : 0.3f) : 1f;   // tugashidan oldin miltillaydi
            var col = c.shieldTime > 0f ? RacePickup.ColorOf(RacePickup.Type.Shield) : RacePickup.ColorOf(RacePickup.Type.Slow);
            col.a = (0.65f + 0.25f * Mathf.Sin(Time.time * 8f)) * blink;
            r.color = col;
            r.transform.rotation = Quaternion.identity;
        }
    }

    void Message(string text, Color col, float time = 1.6f)
    {
        msgText = text;
        msgCol = col;
        msgTime = time;
    }

    /// <summary>Mashina bonus oldi: ta'sirini qo'llash.</summary>
    void ApplyPickup(CarController c, RacePickup.Type t)
    {
        switch (t)
        {
            case RacePickup.Type.Nitro:
                c.nitro = 1f;
                if (c.isPlayer) Message("NITRO TO'LDI!", RacePickup.ColorOf(t));
                break;
            case RacePickup.Type.Shield:
                c.shieldTime = 5f;
                c.slowTime = 0f;
                if (c.isPlayer) Message("QALQON — 5 soniya", RacePickup.ColorOf(t));
                break;
            case RacePickup.Type.Slow:
                var rank = Ranking();
                int me = rank.IndexOf(c);
                var target = me > 0 ? rank[me - 1] : (rank.Count > 1 ? rank[1] : null);   // oldingi raqib (yetakchi bo'lsa — ikkinchisi)
                if (target == null || target.finished) break;
                if (target.shieldTime > 0f)
                {
                    if (c.isPlayer) Message(Til.F("{0} qalqon bilan himoyalandi", Til.T(target.carName)), Muted);
                    break;
                }
                target.slowTime = 2.5f;
                if (c.isPlayer) Message(Til.F("SEKINLATISH: {0}", Til.T(target.carName)), RacePickup.ColorOf(t));
                else if (target.isPlayer) Message(Til.F("{0} sizni sekinlatdi!", Til.T(c.carName)), RedC);
                break;
        }
        if (c.isPlayer) { Play(pickupClip); racePickups++; save.pickupsTotal++; DailyEvent("pickup"); CheckAchievements(); }
    }

    void UpdatePickups(float dt)
    {
        var cam = Camera.main;
        bool persp = cam != null && !cam.orthographic;
        int ti = ViewTrack;
        if (ti >= pickups.Length || pickups[ti] == null) return;
        bool enabledHere = mode != Mode.TimeTrial && !InMenu;
        foreach (var p in pickups[ti])
        {
            if (!enabledHere) { p.gameObject.SetActive(false); continue; }
            if (!p.gameObject.activeSelf) p.gameObject.SetActive(true);
            p.Tick(state == State.Paused ? 0f : dt, persp);
            if (state != State.Race || !p.Active) continue;
            Vector2 pp = p.transform.position;
            foreach (var c in racers)
            {
                if (c.finished || (missionActive && !c.isPlayer)) continue;   // missiyada qochoq bonus olmaydi
                if (((Vector2)c.transform.position - pp).sqrMagnitude < RacePickup.Radius * RacePickup.Radius)
                {
                    var t = p.type;
                    p.Take();
                    ApplyPickup(c, t);
                    break;
                }
            }
        }
    }

    // ------------------------------------------------------------------ arvoh (vaqt sinovi)
    string GhostPath(int ti) => Path.Combine(Application.persistentDataPath, $"poyga2d_arvoh_{ti}.json");

    void LoadGhost(int ti)
    {
        ghost = null;
        try
        {
            if (File.Exists(GhostPath(ti))) ghost = JsonUtility.FromJson<GhostData>(File.ReadAllText(GhostPath(ti)));
        }
        catch (System.Exception e) { Debug.LogWarning("Arvohni o'qib bo'lmadi: " + e.Message); }
        if (ghost != null && (ghost.xs == null || ghost.xs.Length < 2)) ghost = null;
    }

    void SaveGhost(int ti, float lapTime)
    {
        if (ghostRec.Count < 2) return;
        var g = new GhostData { step = 0.05f, time = lapTime, xs = new float[ghostRec.Count], ys = new float[ghostRec.Count], angs = new float[ghostRec.Count] };
        for (int i = 0; i < ghostRec.Count; i++) { g.xs[i] = ghostRec[i].x; g.ys[i] = ghostRec[i].y; g.angs[i] = ghostRec[i].z; }
        ghost = g;
        try { File.WriteAllText(GhostPath(ti), JsonUtility.ToJson(g)); }
        catch (System.Exception e) { Debug.LogWarning("Arvohni saqlab bo'lmadi: " + e.Message); }
    }

    /// <summary>Aylana boshidan beri o'tgan vaqtga ko'ra arvohni joylash; yozuvni davom ettirish.</summary>
    void UpdateGhost(float dt)
    {
        bool show = mode == Mode.TimeTrial && ghost != null && (state == State.Race || state == State.Paused) && !player.finished;
        if (ghostGo.activeSelf != show) ghostGo.SetActive(show);
        if (state == State.Race && mode == Mode.TimeTrial && !player.finished)
        {
            ghostRecAcc += dt;
            while (ghostRecAcc >= 0.05f)
            {
                ghostRecAcc -= 0.05f;
                ghostRec.Add(new Vector3(player.transform.position.x, player.transform.position.y, player.angle));
            }
        }
        if (!show) return;
        float t = (raceTime - lapStart) / ghost.step;
        int i = Mathf.Clamp((int)t, 0, ghost.xs.Length - 1);
        int j = Mathf.Min(i + 1, ghost.xs.Length - 1);
        float f = Mathf.Clamp01(t - i);
        var pos = new Vector2(Mathf.Lerp(ghost.xs[i], ghost.xs[j], f), Mathf.Lerp(ghost.ys[i], ghost.ys[j], f));
        float ang = ghost.angs[i] + CarController.WrapAngle(ghost.angs[j] - ghost.angs[i]) * f;
        bool over = t >= ghost.xs.Length - 1;    // arvoh aylanani tugatgan
        ghostGo.transform.position = new Vector3(pos.x, pos.y, 0f);
        ghostGo.transform.rotation = Quaternion.Euler(0f, 0f, ang * Mathf.Rad2Deg);
        var cam = Camera.main;
        bool persp = cam != null && !cam.orthographic;
        ghostSr.enabled = !persp && !over;
        ghostMesh.SetVisible(persp && !over);
    }

    void PrepareGhost()
    {
        var psr = player.GetComponent<SpriteRenderer>();
        if (psr != null) ghostSr.sprite = psr.sprite;
        ghostMesh.Tint(new Color(0.85f, 0.9f, 1f), 0.38f);
        ghostRec.Clear();
        ghostRecAcc = 0f;
    }

    /// <summary>Trassa rasmidagi har bir daraxt/tosh joyiga 3D model (faqat 3D kameralarda ko'rinadi).</summary>
    void BuildDecor(int sortingLayer)
    {
        decor = new List<SortedMesh>[tracks.Length];
        props = new TrackProps[tracks.Length];
        for (int t = 0; t < tracks.Length; t++)
        {
            decor[t] = new List<SortedMesh>();
            var tp = props[t] = TrackProps.Build(tracks[t], t, tracks[t].GetComponent<SpriteRenderer>().sharedMaterial, meshMat, sortingLayer);
            decor[t].AddRange(tp.meshes);
            if (t >= TrackDecor.Items.Length) continue;
            var parent = new GameObject("3D_bezak").transform;
            parent.SetParent(tracks[t].transform, false);
            var items = TrackDecor.Items[t];
            var kind = TrackDecor.Kinds[t];
            for (int i = 0; i + 2 < items.Length; i += 3)
            {
                float r = items[i + 2];
                if (tp.Blocks(new Vector2(items[i], items[i + 1]), r)) continue;   // tribuna joyida bezak bo'lmaydi
                int seed = t * 1000 + i;
                var b = kind == TrackDecor.Kind.Pine ? MeshBuilder.Pine(r, seed)
                      : kind == TrackDecor.Kind.SnowPine ? MeshBuilder.SnowPine(r, seed)
                      : kind == TrackDecor.Kind.Rock ? MeshBuilder.Rock(r, seed)
                      : MeshBuilder.Tree(r, seed);
                var sm = SortedMesh.Create(kind + "_" + i / 3, parent, b, meshMat, sortingLayer);
                sm.transform.position = new Vector3(items[i], items[i + 1], 0f);
                sm.transform.rotation = Quaternion.Euler(0f, 0f, (seed * 37) % 360);
                sm.SetVisible(false);
                decor[t].Add(sm);
            }
            if (t < TrackDecor.Rocks.Length)
            {
                var rk = TrackDecor.Rocks[t];
                for (int i = 0; i + 2 < rk.Length; i += 3)
                {
                    if (tp.Blocks(new Vector2(rk[i], rk[i + 1]), rk[i + 2])) continue;
                    var sm = SortedMesh.Create("Tosh_" + i / 3, parent, MeshBuilder.SnowRock(rk[i + 2], t * 1000 + 500 + i), meshMat, sortingLayer);
                    sm.transform.position = new Vector3(rk[i], rk[i + 1], 0f);
                    sm.transform.rotation = Quaternion.Euler(0f, 0f, (i * 53) % 360);
                    sm.SetVisible(false);
                    decor[t].Add(sm);
                }
            }
            if (t < TrackDecor.Buildings.Length)
            {
                var bl = TrackDecor.Buildings[t];
                for (int i = 0; i + 5 < bl.Length; i += 6)
                {
                    var sm = SortedMesh.Create("Bino_" + i / 6, parent,
                        MeshBuilder.Building(bl[i + 2], bl[i + 3], bl[i + 4], (int)bl[i + 5], t * 1000 + i), meshMat, sortingLayer);
                    sm.transform.position = new Vector3(bl[i], bl[i + 1], 0f);
                    sm.SetVisible(false);
                    decor[t].Add(sm);
                }
            }
        }
        for (int t = 0; t < tracks.Length; t++) if (IsProc(t)) AddProcDecor(t, sortingLayer);
    }

    /// <summary>
    /// 3D kameralarda: mashina va bezak modellarini ko'rsatadi, ularni kameradan uzoqligi bo'yicha
    /// tartiblaydi (yaqinroq narsa uzoqdagini to'sadi) va har birining uchburchaklarini saralaydi.
    /// </summary>
    void Update3D()
    {
        if (visuals == null) return;
        var cam = Camera.main;
        bool persp = cam != null && !cam.orthographic;
        foreach (var v in visuals) if (v != null) v.SetPersp(persp);
        int ti = ViewTrack;
        if (decor != null)
            for (int t = 0; t < decor.Length; t++)
                foreach (var d in decor[t]) d.SetVisible(persp && t == ti);
        UpdateWorld3D(persp, ti);
        UpdatePrecip3D(cam, persp && lit3DNow);
        UpdateProcDecor2D(ti, persp, cam != null ? cam.transform.position : Vector3.zero);
        if (ti < props.Length && props[ti] != null)
        {
            bool racing = !InMenu && player != null;
            props[ti].Tick(persp, racing && (props[ti].InTunnel(player.idx) || (twoPlayerRace && player2 != null && props[ti].InTunnel(player2.idx))), Time.time, Time.unscaledDeltaTime);
        }
        SyncExtras3D(lit3DNow, persp);
        SyncRoam3D(lit3DNow, persp);
        SyncMission3D(lit3DNow, persp);
        if (!persp) return;

        Vector3 cp = cam.transform.position;
        Vector2 c2 = cp;
        Vector2 look = cam.transform.forward;
        visible3D.Clear();
        dist3D.Clear();
        void Add(SortedMesh m)
        {
            Vector2 p = m.transform.position;
            Vector2 d = p - c2;
            // kamera orqasidagi narsalarni chizmaymiz
            if (!m.noCull)
            {
                if (Vector2.Dot(d, look) < -0.5f && d.sqrMagnitude > 1f) { m.SetVisible(false); return; }
                if (d.sqrMagnitude > DrawDist * DrawDist) { m.SetVisible(false); return; }   // grafika sozlamasi: uzoqdagilar chizilmaydi
            }   // grafika sozlamasi: uzoqdagilar chizilmaydi
            m.SetVisible(true);
            visible3D.Add(m);
            dist3D.Add(d.sqrMagnitude);
        }
        foreach (var v in visuals) if (v != null && v.Model != null && v.gameObject.activeInHierarchy) Add(v.Model);
        if (decor != null && ti < decor.Length) foreach (var d in decor[ti]) Add(d);
        if (ti < pickups.Length && pickups[ti] != null)
            foreach (var pk in pickups[ti]) if (pk.gameObject.activeSelf && pk.Active) Add(pk.Mesh);
        if (ghostGo != null && ghostGo.activeSelf && ghostMesh.Renderer.enabled) Add(ghostMesh);

        var idx = Enumerable.Range(0, visible3D.Count).OrderByDescending(i => dist3D[i]).ToList();
        for (int r = 0; r < idx.Count; r++)
        {
            var m = visible3D[idx[r]];
            m.ApplyLit(lit3DNow);
            if (m.IsLit) continue;   // chuqurlik buferi bor — saralash shart emas
            m.SetOrder(20 + r);
            m.Sort(cp);
        }
        float syncDt = state == State.Replay ? replayStepNow : state == State.Race || state == State.Countdown ? Time.deltaTime : 0f;   // natija va pauzada g'ildiraklar aylanmaydi
        foreach (var v in visuals) if (v != null) v.Sync(lit3DNow, syncDt);
    }

    void CycleCamera()
    {
        if (twoPlayerRace && !InMenu) { camMode2P1 = camMode2P1 == 1 ? 2 : 1; return; }   // ikki kishilikda faqat tepadan
        save.camMode = (save.camMode + 1) % CamNames.Length;
        camFlash = 1.4f;
        camFlashText = Til.F("Kamera: {0}", Til.T(CamNames[save.camMode]));
        WriteSave();
    }

    // ------------------------------------------------------------------ mashina modellari va effektlar
    void InitModels()
    {
        modelSprites = new Sprite[Models.Length];
        origModel = new int[cars.Length];
        carModel = new int[cars.Length];
        for (int i = 0; i < cars.Length; i++)
        {
            var sr = cars[i].GetComponent<SpriteRenderer>();
            string n = sr != null && sr.sprite != null ? sr.sprite.name.ToLowerInvariant() : "";
            int m = System.Array.FindIndex(Models, md => n.Contains(md.key));
            if (m < 0) m = i % Models.Length;
            origModel[i] = m;
            if (sr != null && sr.sprite != null && spritePpu <= 0f) spritePpu = sr.sprite.pixelsPerUnit;
        }
        if (spritePpu <= 0f) spritePpu = 800f;
        // tepadan ko'rinadigan rasmlar 3D modelning o'zidan chiziladi (2D va 3D bir xil ko'rinadi)
        for (int m = 0; m < Models.Length; m++)
            modelSprites[m] = CarSprite.Get(DefaultStyleOf(m), Models[m].color, Models[m].accent, m + 1, spritePpu);
        save.car = Mathf.Clamp(save.car, 0, Models.Length - 1);
        // 3D kameralar uchun: mashinalar va daraxt/toshlarning 3D modellari
        var tsr = tracks.Length > 0 ? tracks[0].GetComponent<SpriteRenderer>() : null;
        if (tsr != null)
        {
            meshMat = new Material(tsr.sharedMaterial) { name = "3D_model_material", mainTexture = Texture2D.whiteTexture };
            visuals = new CarVisual[cars.Length];
            for (int i = 0; i < cars.Length; i++)
            {
                visuals[i] = cars[i].gameObject.AddComponent<CarVisual>();
                visuals[i].Build(meshMat);
            }
            BuildDecor(tsr.sortingLayerID);
            spriteMat = tsr.sharedMaterial;
            spriteLayer = tsr.sortingLayerID;
            BuildPickups();
            BuildGhost();
            BuildRings();
        }
        ApplyModels();
    }

    int[] lookModel, botLooks;

    /// <summary>Poyga boshida raqiblarga har xil mashina ko'rinishlarini beradi (o'yinchinikidan boshqa, takrorlanmasdan).</summary>
    void AssignBotLooks()
    {
        if (tourActive && botLooks != null && botLooks.Length == cars.Length) return;   // turnir davomida raqiblar o'zgarmaydi
        var pool = Enumerable.Range(0, Models.Length).Where(m => m != save.car).OrderBy(_ => Random.value).ToList();
        botLooks = new int[cars.Length];
        int k = 0;
        for (int i = 0; i < cars.Length; i++)
            botLooks[i] = cars[i].isPlayer ? -1 : pool[k++ % pool.Count];
    }

    /// <summary>O'yinchi tanlagan modelni oladi; shu model egasi bo'lgan bot o'yinchining eski modeliga o'tadi.</summary>
    void ApplyModels()
    {
        if (origModel == null) return;
        int pi = System.Array.FindIndex(cars, c => c.isPlayer);
        for (int i = 0; i < cars.Length; i++) carModel[i] = origModel[i];
        if (pi >= 0)
        {
            int other = System.Array.IndexOf(origModel, save.car);
            if (other >= 0 && other != pi) carModel[other] = origModel[pi];
            carModel[pi] = save.car;
        }
        if (lookModel == null || lookModel.Length != cars.Length) lookModel = new int[cars.Length];
        for (int i = 0; i < cars.Length; i++)
        {
            var md = Models[carModel[i]];
            var c = cars[i];
            bool me = c.isPlayer;
            c.topMul = me ? StatValue(carModel[i], 0) : md.top;        // garajdagi yaxshilashlar faqat o'yinchiga
            c.accelMul = me ? StatValue(carModel[i], 1) : md.accel;
            c.turnMul = me ? StatValue(carModel[i], 2) : md.turn;
            // ko'rinish: poygada raqiblar har xil (yangi mashinalar ham), xususiyatlari esa o'zgarmaydi (muvozanat)
            int mi = !me && botLooks != null && i < botLooks.Length && botLooks[i] >= 0 ? botLooks[i] : carModel[i];
            lookModel[i] = mi;
            var sp = me ? PlayerSprite(mi) : modelSprites[mi];
            if (sp != null)
            {
                var rootSr = c.GetComponent<SpriteRenderer>();
                if (rootSr != null) rootSr.sprite = sp;
                var soya = c.transform.Find("Soya");
                if (soya != null && soya.GetComponent<SpriteRenderer>() != null) soya.GetComponent<SpriteRenderer>().sprite = sp;
            }
            if (visuals != null && visuals[i] != null)
            {
                visuals[i].SetStyle(me ? StyleOf(mi) : DefaultStyleOf(mi));   // har bir model o'z 3D kuzov shaklida (o'yinchida — tyuning bilan)
                visuals[i].SetAccent(me ? AccentOf(mi) : Models[mi].accent);
                visuals[i].SetColor(me ? PaintColorOf(mi) : CarColorOf(mi));
                visuals[i].SetZones(me ? RoofColorOf(mi) : null, me ? HoodColorOf(mi) : null);
                c.sportExhaust = me && TExh(mi);
            }
        }
        carColors.Clear();
        ApplyCustomVisuals();
    }

    void SelectCar(int dir)
    {
        save.car = (save.car + dir + Models.Length) % Models.Length;
        ApplyModels();
        WriteSave();
    }

    void InitEffects()
    {
        var sr = tracks.Length > 0 ? tracks[0].GetComponent<SpriteRenderer>() : null;
        if (sr == null) return;
        fx = new GameObject("Effektlar").AddComponent<RaceEffects>();
        fx.Init(sr.sharedMaterial, sr.sortingLayerID);
        weather = new GameObject("Ob-havo").AddComponent<ObHavo>();
        weather.Init(sr.sharedMaterial, sr.sortingLayerID);
        ApplyWeather(selected);
    }

    // ------------------------------------------------------------------ poyga
    void StartRace(int ti)
    {
        cinema = false;
        trackIndex = ti;
        track = tracks[ti];
        Relyef.Current = track.relyef;
        ReplayReset();
        BeginVariant(ti);   // poyga turi (teskari yo'nalish trassani aylantiradi — joylashtirishdan oldin)
        ShowTrack(ti);
        PlaceCars(ti);
        ResetDrift();
        AssignBotLooks();
        ApplyModels();
        // Qiyinlik: botlarning maksimal tezligi va burilishdagi botirligi. Botlar orasida biroz farq bor.
        int dl = Mathf.Clamp(EffDifficulty, 0, DiffNames.Length - 1);
        var mult = new List<float> { 1f, 0.96f, 0.92f }.OrderBy(_ => Random.value).ToList();
        int k = 0;
        foreach (var c in cars)
        {
            if (c.isPlayer) { c.skill = 1f; c.useNitro = true; player = c; }
            else
            {
                c.skill = DiffSkill[dl];
                c.cornerMargin = DiffMargin[dl] * mult[k++ % mult.Count];
                c.useNitro = DiffNitro[dl];
            }
        }
        BeginTwoPlayer();
        // vaqt sinovida faqat o'yinchi qatnashadi
        foreach (var c in cars) c.gameObject.SetActive(c.isPlayer || (mode != Mode.TimeTrial && !freeRoam && !missionActive));   // erkin haydashda ham yolg'iz
        racers = cars.Where(c => c.gameObject.activeSelf).ToArray();
        if (mode == Mode.TimeTrial && !freeRoam) LoadGhost(ti);
        PrepareGhost();
        BeginModes();   // politsiya / drift musobaqasi
        BeginBoss();    // kubok bossi bilan yakkama-yakka
        BeginPersonas();   // raqiblar xarakteri, shikast ko'rinishini tiklash
        BeginWeather2();   // qum bo'roni, ko'lmaklar
        BeginExtras();     // tezlik kameralari, fasl, sekin harakat
        BeginEndurance();  // benzin, shinalar, pit-stop
        BeginRoam();       // erkin haydash tangalari
        BeginMission();    // missiyalar: pochta, qochoqni ushlash
        if (ti < pickups.Length && pickups[ti] != null)
            foreach (var pk in pickups[ti]) { pk.respawn = 0f; pk.Randomize(); }
        CarController.DamageEnabled = save.damageOn;
        tutActive = !save.tutorialDone && !twoPlayerRace;
        tutStep = 0;
        tutTime = tutProgress = 0f;
        racePickups = 0;
        lapStart = 0f;
        lapTimes.Clear();
        playerWasFinished = false;
        racePoints.Clear();
        msgTime = 0f;
        if (fx != null) fx.Clear();
        camSnap = true;
        shake = 0f;
        countdown = 3.999f;
        lastBeep = 4;
        raceTime = 0f;
        // kun → tun: poyganing taxminan 80 foizida to'liq tun tushadi (rekord bo'yicha, bo'lmasa 45 s)
        float bestT = trackIndex >= 0 && trackIndex < save.best.Length ? save.best[trackIndex] : 0f;
        cycleDur = Mathf.Max(20f, (bestT > 0f ? bestT : 45f) * (raceVariant == RaceVariant.Turbo ? 0.65f : 0.8f));
        if (weather != null) weather.cycle = CycleOn ? 0f : -1f;
        aiDoneAt = -1f;
        result = null;
        lastLap = 1;
        lapFlash = 0f;
        state = State.Countdown;
    }

    /// <summary>Qo'llanma bosqichlari: harakat bajarilsa yoki vaqt o'tsa keyingisiga o'tadi.</summary>
    void UpdateTutorial(float dt)
    {
        if (!tutActive) return;
        tutTime += dt;
        bool done = false;
        switch (tutStep)
        {
            case 0: tutProgress += tutThr ? dt : 0f; done = tutProgress > 0.8f || tutTime > 9f; break;
            case 1: tutProgress += Mathf.Abs(tutSteer) > 0.3f ? dt : 0f; done = tutProgress > 0.6f || tutTime > 9f; break;
            case 2: done = (tutBrk && tutTime > 0.3f) || tutTime > 8f; break;
            case 3: done = player.nitroOn || tutTime > 9f; break;
            case 4: done = tutTime > 6f; break;
            case 5: done = tutTime > 5f; break;
            default: done = tutTime > 3.5f; break;
        }
        if (!done) return;
        tutStep++;
        tutTime = tutProgress = 0f;
        Play(clickClip);
        if (tutStep >= TutSteps) FinishTutorial();
    }

    void FinishTutorial()
    {
        tutActive = false;
        save.tutorialDone = true;
        WriteSave();
    }

    string TutText()
    {
        bool touch = save.touch;
        switch (tutStep)
        {
            case 0: return touch ? "Gaz bosing: GAZ tugmasi" : "Gaz bosing: W yoki ↑";
            case 1: return save.tilt && touch ? "Buriling: telefonni rul kabi egib" : touch ? "Buriling: chap / o'ng tugmalar" : "Buriling: A / D yoki ← / →";
            case 2: return touch ? "Tormoz: TORMOZ tugmasi" : "Tormoz: S yoki Probel";
            case 3: return touch ? "Nitro: NITRO tugmasi — keskin tezlashadi" : "Nitro: Shift — bak to'lganda keskin tezlashadi";
            case 4: return "Bonuslar: ko'k — nitro, sariq — qalqon, binafsha — raqibni sekinlatadi";
            case 5: return "Kamera: C — 6 xil ko'rinish, kabinadan ham";
            default: return "Omad! Birinchi bo'lib marraga yeting";
        }
    }

    void DrawTutorial()
    {
        if (!tutActive || (state != State.Race && state != State.Countdown)) return;
        var r = new Rect(VW / 2 - 330, 470, 660, 76);
        PanelBox(r, 18, 0.95f);
        Outline(r, A(Gold, 0.8f), 2f, 18);
        Text(new Rect(r.x + 18, r.y + 8, 200, 18), Til.T("QO'LLANMA") + $"  {Mathf.Min(tutStep + 1, TutSteps)}/{TutSteps}", 13, Gold, true, TextAnchor.MiddleLeft, false);
        Text(new Rect(r.x + 18, r.y + 28, r.width - 170, 40), TutText(), 19, Color.white, true, TextAnchor.MiddleLeft);
        for (int i = 0; i < TutSteps; i++)
            Box(new Rect(r.x + 220 + i * 16, r.y + 13, 10, 10), i <= tutStep ? Gold : new Color(1f, 1f, 1f, 0.2f), 5);
        if (Button(new Rect(r.xMax - 144, r.y + 18, 130, 40), "O'tkazib yuborish", true, false, 14, 12f)) FinishTutorial();
    }

    List<CarController> Ranking()
    {
        if (DriftOn && !twoPlayerRace) return racers.OrderByDescending(DriftScore).ThenByDescending(c => c.total).ToList();   // drift musobaqasi: ochko bo'yicha
        var r = racers.OrderBy(c => c.finished ? 0 : 1).ThenBy(c => c.finished ? c.finishTime : -c.total).ToList();
        for (int i = eliminated.Count - 1; i >= 0; i--) if (!r.Contains(eliminated[i])) r.Add(eliminated[i]);   // chiqib ketganlar oxirida
        return r;
    }

    void UpdateRace(float dt)
    {
        raceTime += dt;
        if (weather != null && CycleOn) weather.cycle = Mathf.Clamp01(raceTime / cycleDur);
        UpdateTutorial(dt);
        UpdatePoliceSkill(dt);
        foreach (var c in racers)
        {
            bool thr, brk;
            float st;
            if (c.finished && !c.isPlayer)
            {
                c.AiControls(racers, out _, out _, out st);
                c.UpdateNitro(dt, false);
                c.Drive(dt, false, c.speed > 0.6f, st);
                continue;
            }
            bool wantNitro;
            if (c.isPlayer && !autoPilot) { PlayerInput(out thr, out brk, out st, out wantNitro); playerSteer = st; }
            else if (twoPlayerRace && c == player2) PlayerInput2(out thr, out brk, out st, out wantNitro);
            else if (c.isPlayer) { c.AiControls(racers, out thr, out brk, out st); wantNitro = c.aiWantNitro; playerSteer = st; }
            else { c.AiControls(racers, out thr, out brk, out st); wantNitro = c.aiWantNitro; }
            if (PoliceHeld(c) || PitHold(c) || MissionHold(c)) { thr = false; brk = c.speed > 0.02f; wantNitro = false; }   // to'xtaguncha tormoz, orqaga yurmasin
            c.UpdateNitro(dt, wantNitro);
            c.Drive(dt, thr, brk, st);
            if (!c.finished && !freeRoam && !missionActive && c.total >= Laps * track.Length && c.chaseTarget == null)   // politsiya marraga "yetmaydi"
            {
                c.finished = true;
                c.finishTime = raceTime;
            }
        }

        hitCd = Mathf.Max(0f, hitCd - dt);
        for (int i = 0; i < racers.Length; i++)
        for (int j = i + 1; j < racers.Length; j++)
        {
            var a = racers[i];
            var b = racers[j];
            Vector2 d = b.transform.position - a.transform.position;
            float dist = d.magnitude;
            if (dist <= 0f || dist >= CarController.Radius * 2f) continue;
            Vector2 nrm = d / dist;
            Vector3 push = (Vector3)(nrm * (CarController.Radius * 2f - dist) / 2f);
            a.transform.position -= push;
            b.transform.position += push;
            Vector2 va = new Vector2(Mathf.Cos(a.angle), Mathf.Sin(a.angle)) * a.speed;
            Vector2 vb = new Vector2(Mathf.Cos(b.angle), Mathf.Sin(b.angle)) * b.speed;
            float closing = -Vector2.Dot(vb - va, nrm);
            if (closing > 0.2f)          // faqat haqiqiy urilishda tezlik yo'qotiladi
            {
                PoliceContact(a, b, closing);
                if (a.shieldTime <= 0f) a.speed *= 0.92f;     // qalqon urilishdan himoya qiladi
                if (b.shieldTime <= 0f) b.speed *= 0.92f;
                if (closing > 0.6f) { a.AddDamage(closing * 0.03f); b.AddDamage(closing * 0.03f); CarImpact(a, b, (Vector2)a.transform.position + nrm * CarController.Radius, closing); }
                if (fx != null && closing > 0.6f)
                    fx.Sparks((Vector2)a.transform.position + nrm * CarController.Radius, nrm, closing * 0.6f);
                if (a.isPlayer || b.isPlayer)
                {
                    shake = Mathf.Max(shake, Mathf.Clamp(closing * 0.03f, 0.015f, 0.07f));
                    if (hitCd <= 0f) { Play(hitClip); hitCd = 0.4f; }
                }
            }
        }
        foreach (var c in racers) c.ResolveWalls();   // itarilgan mashinalar ham to'siqdan o'tib ketmasin
        if (fx != null)
        {
            if (fx.OnBackfire == null) fx.OnBackfire = c => { if (c == player || (twoPlayerRace && c != null && c.isPlayer)) Play(popClip); };
            if (CarVisual.OnLand == null) CarVisual.OnLand = (cv, impact) =>
            {
                // tramplindan keyin yerga tushish: chang, uchqun va (o'yinchi uchun) silkinish + zarb ovozi
                if (impact < 0.25f || fx == null) return;
                Vector2 p = cv.transform.position;
                fx.EmitSmoke(p, Mathf.Clamp01(impact * 0.6f), track != null && track.grass.r > 0.6f ? new Color(0.9f, 0.78f, 0.55f) : new Color(0.75f, 0.72f, 0.66f));
                var pc = cv.GetComponent<CarController>();
                if (pc != null && (pc == player || (twoPlayerRace && pc.isPlayer)))
                {
                    shake = Mathf.Max(shake, Mathf.Clamp(impact * 0.03f, 0.015f, 0.05f));
                    Play(hitClip);
                }
            };
            fx.Tick(racers, dt);
        }
        UpdateAiDrift(dt);
        UpdateWeather2(dt);
        UpdateHeat(dt);
        UpdateEndurance(dt);
        UpdateSpeedCams(dt);
        TrackStats(dt);
        UpdateRoam(dt);
        UpdateMission(dt);
        if (state != State.Race) return;   // qo'lga tushdi yoki sinov tugadi
        ReplayRecord(dt);
        if (player.nitroOn && !lastPlayerNitro) { Play(nitroStartClip); DailyEvent("nitro"); }
        lastPlayerNitro = player.nitroOn;

        int lap = freeRoam || missionActive ? lastLap : player.Lap(Laps);
        if (lap > lastLap && !player.finished)
        {
            CompleteLap(raceTime);
            lapFlash = 2.6f;
            lapFlashText = lap == Laps ? "OXIRGI AYLANA!" : Til.F("{0}-AYLANA", lap);
            Play(beepClip);
        }
        lastLap = lap;
        if (player.finished && !playerWasFinished) CompleteLap(player.finishTime);
        playerWasFinished = player.finished;

        int kmhNow = (int)(Mathf.Abs(player.speed) * 60f);
        if (kmhNow > save.maxKmh) save.maxKmh = kmhNow;
        DailyMax("speed", kmhNow);
        if (twoPlayerRace) { if (TwoPlayerShouldFinish()) FinishRace(); return; }
        if (raceVariant == RaceVariant.Eliminator && !player.finished) { UpdateEliminator(); if (state != State.Race) return; }
        if (player.finished) FinishRace();
        else if (racers.Length > 1 && racers.Where(c => !c.isPlayer).All(c => c.finished))
        {
            if (aiDoneAt < 0f) aiDoneAt = raceTime;
            else if (raceTime - aiDoneAt > 10f) FinishRace();
        }
    }

    /// <summary>O'yinchi aylanani tugatdi: vaqtni yozish, eng yaxshi aylana va arvohni yangilash.</summary>
    void CompleteLap(float now)
    {
        float lt = now - lapStart;
        lapStart = now;
        if (lt <= 0.5f) return;
        lapTimes.Add(lt);
        float best = save.bestLap[trackIndex];
        if (best > 0f)
        {
            float d = lt - best;
            lapFlashSub = $"{Fmt(lt)}   ({(d < 0 ? "−" : "+")}{Mathf.Abs(d):0.00})";
            lapFlashSubCol = d < 0 ? GreenC : new Color(1f, 0.6f, 0.5f);
        }
        else
        {
            lapFlashSub = Fmt(lt);
            lapFlashSubCol = Color.white;
        }
        if (raceVariant == RaceVariant.Classic && (best <= 0f || lt < best))   // rekordlar faqat oddiy poygada
        {
            save.bestLap[trackIndex] = Mathf.Round(lt * 100f) / 100f;
            if (best > 0f) lapFlashSub += "   " + Til.T("ENG YAXSHI AYLANA!");
        }
        if (mode == Mode.TimeTrial)
        {
            if (ghost == null || lt < ghost.time) SaveGhost(trackIndex, lt);
            ghostRec.Clear();
            ghostRecAcc = 0f;
        }
        if (lapFlash <= 0f) { lapFlash = 2.6f; lapFlashText = ""; }
        if (!lapWallHit) DailyEvent("cleanlap");
        lapWallHit = false;
        if (mode == Mode.TimeTrial) DailyEvent("ttlap");
    }

    void FinishRace()
    {
        if (twoPlayerRace) { FinishTwoPlayer(); return; }
        var rank = Ranking();
        int place = rank.IndexOf(player) + 1;
        bool win = mode != Mode.TimeTrial && player.finished && place == 1;
        var r = new RaceResult { win = win, place = place, time = player.finished ? player.finishTime : 0f };
        save.races++;
        if (win && (mode == Mode.Race || mode == Mode.Career)) save.wins++;
        if (player.finished && raceVariant == RaceVariant.Classic && (save.best[trackIndex] <= 0f || player.finishTime < save.best[trackIndex]))
        {
            save.best[trackIndex] = Mathf.Round(player.finishTime * 100f) / 100f;
            r.record = true;
        }
        if (mode == Mode.Race && win && !weeklyActive && !bossActive && !missionRace && trackIndex + 1 < BuiltinTracks && save.unlocked < trackIndex + 2)
        {
            save.unlocked = trackIndex + 2;
            r.unlocked = tracks[trackIndex + 1].trackName;
        }
        if (mode == Mode.Tournament && tourActive)
        {
            for (int i = 0; i < rank.Count; i++)
            {
                int pts = i < PointsTable.Length ? PointsTable[i] : 0;
                racePoints[rank[i]] = pts;
                tourPoints[rank[i]] = (tourPoints.TryGetValue(rank[i], out var old) ? old : 0) + pts;
            }
            tourFinal = tourRace >= tourTracks.Length - 1;
            if (tourFinal)
            {
                var standing = TourStanding();
                r.win = standing[0] == player;
                if (r.win) save.tourWins++;
            }
        }
        // tangalar: o'rin, qiyinlik, rekord, bonuslar, turnir yakuni
        int coins;
        if (mode == Mode.TimeTrial) coins = player.finished ? 60 : 0;
        else
        {
            float dm = DiffCoins[Mathf.Clamp(EffDifficulty, 0, DiffCoins.Length - 1)];
            int bse = player.finished ? PlaceCoins[Mathf.Clamp(place - 1, 0, PlaceCoins.Length - 1)] : 10;
            coins = Mathf.RoundToInt(bse * dm);
        }
        if (PoliceOn) coins = PoliceCoins(r);
        if (DriftOn) { FinishDriftContest(r); coins += 40 * (racers.Length - place); }   // drift: har oshib o'tilgan raqib uchun +40
        if (r.record) coins += 40;
        coins += racePickups * 5;
        if (mode == Mode.Tournament && tourActive && tourFinal)
        {
            int tp = TourStanding().IndexOf(player) + 1;
            coins += tp == 1 ? 250 : tp == 2 ? 100 : 40;
        }
        coins += FinishDrift(r);
        coins += WeeklyFinished(r);
        coins += BossFinished(r);
        coins += MissionRaceFinished(r);
        r.coins = coins;
        AddCoins(coins);
        RaceXp(r, place);
        CareerFinished(r, place);
        OnRaceFinished(r, place);
        WriteSave();
        result = r;
        if (!busted) Play((mode == Mode.TimeTrial ? r.record : r.win) ? winClip : loseClip);
        CrowdCelebrate(r.win);
        if (CinemaWanted) StartCinema(r);   // avval avtomatik kino-takror, keyin natija
        else
        {
            state = State.Result;
            StartCelebration(r);
        }
    }

    // ------------------------------------------------------------------ turnir
    void StartTournament()
    {
        save.mode = (int)Mode.Tournament;
        tourActive = true;
        botLooks = null;
        tourFinal = false;
        tourRace = 0;
        tourPoints.Clear();
        foreach (var c in cars) tourPoints[c] = 0;
        tourTracks = CupTracks(save.cup);
        StartRace(tourTracks[0]);
    }

    // ---- kuboklar: har biri ketma-ket 3 trassa
    const int CupCount = 3;
    int Cups => Mathf.Clamp((BuiltinTracks + 2) / 3, 1, CupCount);

    int[] CupTracks(int cup)
    {
        cup = Mathf.Clamp(cup, 0, Cups - 1);
        var l = new List<int>();
        for (int i = cup * 3; i < Mathf.Min(cup * 3 + 3, BuiltinTracks); i++) l.Add(i);
        if (l.Count == 0) l.Add(0);
        return l.ToArray();
    }

    /// <summary>Kubok ochiqmi: birinchisi doim, keyingisi — uning birinchi trassasi ochilganda.</summary>
    bool CupUnlocked(int cup) => cup <= 0 || save.unlocked > cup * 3;

    void SelectCup(int dir)
    {
        save.cup = (save.cup + dir + Cups) % Cups;
        var ct = CupTracks(save.cup);
        selected = ct[0];
        ShowTrack(selected);
        PlaceCars(selected);
        WriteSave();
    }

    void NextTourRace()
    {
        if (!tourActive || tourFinal) { StartTournament(); return; }
        tourRace++;
        StartRace(tourTracks[Mathf.Min(tourRace, tourTracks.Length - 1)]);
    }

    List<CarController> TourStanding() =>
        cars.OrderByDescending(c => tourPoints.TryGetValue(c, out var p) ? p : 0)
            .ThenBy(c => Ranking().IndexOf(c)).ToList();

    /// <summary>Natija oynasidagi asosiy tugma (va Enter).</summary>
    void ResultPrimary()
    {
        if (missionActive || missionRace) { StartRace(trackIndex); return; }
        if (twoPlayerRace) StartRace(trackIndex);
        else if (mode == Mode.Tournament) NextTourRace();
        else if (CareerActive)
        {
            if (careerEvent + 1 < Career.Length && CareerUnlocked(careerEvent + 1)) StartCareerEvent(careerEvent + 1);
            else StartRace(trackIndex);
        }
        else if (mode == Mode.Race && result != null && result.win && trackIndex + 1 < BuiltinTracks)
        {
            selected = trackIndex + 1;
            StartRace(selected);
        }
        else StartRace(trackIndex);
    }

    void Pause()
    {
        if (state != State.Race && state != State.Countdown) return;
        pausedFrom = state;
        state = State.Paused;
        WriteSave();
    }

    // ------------------------------------------------------------------ kiritish
    void PlayerInput(out bool thr, out bool brk, out float steer, out bool nitro)
    {
        var k = Keyboard.current;
        bool up = false, down = false, left = false, right = false;
        nitro = held.Contains("nitro");
        bool solo = !twoPlayerRace;   // ikki kishilikda strelkalar 2-o'yinchiniki
        if (k != null) nitro |= k.leftShiftKey.isPressed || (solo && (k.rightShiftKey.isPressed || k.nKey.isPressed));
        if (k != null)
        {
            up = (solo && k.upArrowKey.isPressed) || k.wKey.isPressed;
            down = (solo && k.downArrowKey.isPressed) || k.sKey.isPressed || k.spaceKey.isPressed;
            left = (solo && k.leftArrowKey.isPressed) || k.aKey.isPressed;
            right = (solo && k.rightArrowKey.isPressed) || k.dKey.isPressed;
        }
        thr = up || held.Contains("gas");
        brk = down || held.Contains("brake");
        steer = 0f;
        if (left || held.Contains("left")) steer -= 1f;
        if (right || held.Contains("right")) steer += 1f;
        if (save.tilt && save.touch && steer == 0f) steer = TiltSteer();
        tutThr = thr; tutBrk = brk; tutSteer = steer; tutNitro = nitro;
    }

    /// <summary>Telefonni rul kabi egish: ~25° da to'liq burilish, o'rtada kichik o'lik zona.</summary>
    float TiltSteer()
    {
        var acc = Accelerometer.current;
        if (acc == null) return 0f;
        if (!acc.enabled) InputSystem.EnableDevice(acc);
        Vector3 a = acc.acceleration.ReadValue();
        float x;
        if (InputSystem.settings.compensateForScreenOrientation) x = a.x;
        else x = Screen.orientation == ScreenOrientation.LandscapeRight ? a.y : -a.y;
        const float dead = 0.04f, full = 0.42f;
        float m = Mathf.Abs(x);
        if (m < dead) return 0f;
        return Mathf.Sign(x) * Mathf.Clamp01((m - dead) / (full - dead));
    }

    void ReadPointers()
    {
        held.Clear();
        if (!save.touch || twoPlayerRace || (state != State.Race && state != State.Countdown)) return;
        var pts = new List<Vector2>();
        if (Touchscreen.current != null)
            foreach (var t in Touchscreen.current.touches)
                if (t.press.isPressed) pts.Add(t.position.ReadValue());
        if (Mouse.current != null && Mouse.current.leftButton.isPressed) pts.Add(Mouse.current.position.ReadValue());
        foreach (var sp in pts)
        {
            Vector2 v = ScreenToVirtual(sp);
            if (!save.tilt && Grow(TLeft).Contains(v)) held.Add("left");
            if (!save.tilt && Grow(TRight).Contains(v)) held.Add("right");
            if (Grow(TBrake).Contains(v)) held.Add("brake");
            if (Grow(TGas).Contains(v)) held.Add("gas");
            if (Grow(TNitro).Contains(v)) held.Add("nitro");
        }
    }

    static Rect Grow(Rect r) => new Rect(r.x - 10, r.y - 10, r.width + 20, r.height + 20);

    void HandleKeys()
    {
        var k = Keyboard.current;
        if (k == null) return;
        if (k.f3Key.wasPressedThisFrame) showFps = !showFps;
        HandleSplitKeys(k);
        if (state == State.Race) HandleExtraKeys(k);
#if UNITY_EDITOR
        if (k.f9Key.wasPressedThisFrame)   // faqat muharrirda sinov uchun: hamma trassalar ochiladi, +1000 tanga
        {
            save.unlocked = BuiltinTracks;
            save.coins += 1000;
            WriteSave();
        }
        if (k.f7Key.wasPressedThisFrame && Application.isEditor && player != null) { var sv = VisualOf(player); if (sv != null) sv.SetSiren(!sv.SirenOn); }   // sinov: o'yinchi mashinasiga migalka
        if (k.f4Key.wasPressedThisFrame && InMenu) StartBoss(save.cup);   // sinov: kubok bossi bilan poyga
        if (k.f10Key.wasPressedThisFrame) { testAllCars = !testAllCars; Message(testAllCars ? "Sinov: hamma mashinalar ochiq" : "Sinov o'chdi", Color.white); }
        if (k.f11Key.wasPressedThisFrame && state == State.Race && player != null)   // sinov: g'alaba sahnasi (saqlanmaydi)
        {
            if (driftCombo > 0f) BankDrift();
            var tr = new RaceResult { win = true, place = 1, time = raceTime, drift = driftTotal };
            player.finishTime = raceTime;
            result = tr;
            state = State.Result;
            StartCelebration(tr);
        }
#endif
        if (k.f7Key.wasPressedThisFrame) Shader.SetGlobalFloat("_PoygaDebug", Shader.GetGlobalFloat("_PoygaDebug") > 0.5f ? 0f : 1f);   // sinov
        if (k.f8Key.wasPressedThisFrame) { autoPilot = !autoPilot; Message(autoPilot ? "Avtopilot yoqildi" : "Avtopilot o'chdi", Color.white); }
        if (k.mKey.wasPressedThisFrame) { save.music = !save.music; WriteSave(); }
        if (k.cKey.wasPressedThisFrame && state != State.Result && state != State.Garage) CycleCamera();
        if (k.hKey.wasPressedThisFrame && (state == State.Menu || state == State.Paused)) CycleWeather();
        switch (state)
        {
            case State.Menu:
                if (menuPage == MenuPage.Home)
                {
                    if (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame) GoPage(MenuPage.Play);
                    if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) SelectCar(1);
                    if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) SelectCar(-1);
                    if (k.gKey.wasPressedThisFrame) OpenGarage();
                    if (k.lKey.wasPressedThisFrame) CycleLang();
                    break;
                }
                if (menuPage == MenuPage.Daily)
                {
                    if (k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame) GoPage(MenuPage.Home);
                    if (k.enterKey.wasPressedThisFrame) GoPage(MenuPage.Play);
                    break;
                }
                if (k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame) { GoPage(MenuPage.Home); break; }
                if (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) SelectTrack(-1);
                if (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) SelectTrack(1);
                if (k.tabKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) SelectCar(1);
                if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) SelectCar(-1);
                if (k.digit1Key.wasPressedThisFrame) save.difficulty = 0;
                if (k.digit2Key.wasPressedThisFrame) save.difficulty = 1;
                if (k.digit3Key.wasPressedThisFrame) save.difficulty = 2;
                if (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame) MenuStart();
                if (k.tKey.wasPressedThisFrame) { save.mode = (save.mode + 1) % 3; WriteSave(); }
                if (k.gKey.wasPressedThisFrame) OpenGarage();
                if (k.lKey.wasPressedThisFrame) CycleLang();
                break;
            case State.Replay:
                if (cinema) HandleCinemaKeys(k); else HandleReplayKeys(k);
                break;
            case State.Editor:
                if (k.escapeKey.wasPressedThisFrame) CloseEditor();
                break;
            case State.Photo:
                HandlePhotoKeys(k);
                break;
            case State.Settings:
            case State.Achievements:
            case State.Career:
                if (k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame) { WriteSave(); state = State.Menu; }
                break;
            case State.Garage:
                if (k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame || k.gKey.wasPressedThisFrame) CloseGarage();
                if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) SelectCar(1);
                if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) SelectCar(-1);
                break;
            case State.Race:
            case State.Countdown:
                if (k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame) Pause();
                break;
            case State.Paused:
                if (k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame)
                    state = pausedFrom;
                break;
            case State.Result:
                if (Celebrating)
                {
                    if (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame) SkipCelebration();
                    break;
                }
                if (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame) ResultPrimary();
                else if (k.escapeKey.wasPressedThisFrame) GoMenu();
                break;
        }
    }

    static readonly string[] ControlNames = { "Tugmasiz", "Tugmalar", "Egish" };

    int ControlScheme => !save.touch ? 0 : save.tilt ? 2 : 1;

    string ControlLabel() => ControlNames[ControlScheme];

    void CycleControls()
    {
        int c = (ControlScheme + 1) % 3;
        save.touch = c > 0;
        save.tilt = c == 2;
        if (save.tilt && Accelerometer.current != null) InputSystem.EnableDevice(Accelerometer.current);
        WriteSave();
    }

    void CycleLang()
    {
        save.lang = (save.lang + 1) % Til.LangCodes.Length;
        Til.Lang = save.lang;
        camFlash = 1.4f;
        camFlashText = Til.LangNames[save.lang];   // oldingi xabar eski tilda qolib ketmasin
        WriteSave();
    }

    void MenuStart()
    {
        if (!Owned(save.car))
        {
            camFlash = 2f;
            camFlashText = Til.F("{0} hali sotib olinmagan — garajda oching", Til.T(Models[save.car].name));
            return;
        }
        EndWeekly();
        if (mode == Mode.Career) { state = State.Career; return; }
        if (mode == Mode.Tournament) { if (CupUnlocked(save.cup)) StartTournament(); }
        else if (selected < save.unlocked || testAllCars)
        {
            tourActive = false;
            StartRace(selected);
        }
    }

    string cupTrackHint(int cup) => $"{cup * 3 + 1}-trassani oching";

    void SelectTrack(int dir)
    {
        if (mode == Mode.Tournament) { SelectCup(dir); return; }
        selected = (selected + dir + BuiltinTracks) % BuiltinTracks;
        ShowTrack(selected);
        PlaceCars(selected);
    }

    void GoMenu()
    {
        bool wasTest = EndFreeRoam();
        bool wasMission = EndMissionMode();
        EndBoss();
        EndExtras();
        if (pitDecal != null) { Destroy(pitDecal); pitDecal = null; }
        cinema = false;
        weeklyActive = false;
        ClearPuddles();
        sandLevel = 0f;
        if (weather != null) weather.sand = 0f;
        state = State.Menu;
        menuPage = save.mode == (int)Mode.Career ? MenuPage.Home : MenuPage.Play;   // poygadan keyin — tayyorlanish oynasiga
        pageT = 1f;
        tourActive = false;
        EndVariant();
        EndTwoPlayer();
        foreach (var c in cars) c.gameObject.SetActive(true);
        racers = cars;
        if (fx != null) fx.Clear();
        ShowTrack(selected);
        PlaceCars(selected);
        botLooks = null;
        ApplyModels();
        if (wasTest) OpenGarage();   // mashina sinovidan keyin — garajga
        else if (wasMission) menuPage = MenuPage.Missions;
    }

    // ------------------------------------------------------------------ saqlash
    string SavePath => Path.Combine(Application.persistentDataPath, "poyga2d_save.json");

    void LoadSave()
    {
        save = null;
        try
        {
            if (File.Exists(SavePath)) save = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
        }
        catch (System.Exception e) { Debug.LogWarning("Saqlangan faylni o'qib bo'lmadi: " + e.Message); }
        if (save == null) save = new SaveData();
        MigrateTrackLayout();
        if (save.best == null || save.best.Length < tracks.Length)
        {
            var b = new float[tracks.Length];
            if (save.best != null) System.Array.Copy(save.best, b, save.best.Length);
            save.best = b;
        }
        save.unlocked = Mathf.Clamp(save.unlocked, 1, BuiltinTracks);
        save.camMode = Mathf.Clamp(save.camMode, 0, CamNames.Length - 1);
        save.mode = Mathf.Clamp(save.mode, 0, 3);
        if (save.bestLap == null || save.bestLap.Length < tracks.Length)
        {
            var b = new float[tracks.Length];
            if (save.bestLap != null) System.Array.Copy(save.bestLap, b, save.bestLap.Length);
            save.bestLap = b;
        }
        save.difficulty = Mathf.Clamp(save.difficulty, 0, 2);
        if (save.upg == null || save.upg.Length < Models.Length * 3)
        {
            var u = new int[Models.Length * 3];
            if (save.upg != null) System.Array.Copy(save.upg, u, save.upg.Length);
            save.upg = u;
        }
        for (int i = 0; i < save.upg.Length; i++) save.upg[i] = Mathf.Clamp(save.upg[i], 0, UpgMax);
        if (save.paint == null || save.paint.Length < Models.Length)
        {
            var pt = new int[Models.Length];
            for (int i = 0; i < pt.Length; i++) pt[i] = save.paint != null && i < save.paint.Length ? save.paint[i] : -1;
            save.paint = pt;
        }
        for (int i = 0; i < save.paint.Length; i++) save.paint[i] = Mathf.Clamp(save.paint[i], -1, CarPaint.Palette.Length - 1);
        if (save.owned == null || save.owned.Length < Models.Length)
        {
            var ow = new int[Models.Length];
            if (save.owned != null) System.Array.Copy(save.owned, ow, save.owned.Length);
            save.owned = ow;
        }
        for (int i = 0; i < FreeModels && i < save.owned.Length; i++) save.owned[i] = 1;
        save.number = Mathf.Clamp(save.number, 0, 99);
        MigrateGarage();
        ValidateKit();
        save.weather = Mathf.Clamp(save.weather, 0, WeatherOptions.Length - 1);
        save.lang = Mathf.Clamp(save.lang, 0, Til.LangCodes.Length - 1);
        Til.Lang = save.lang;
        save.cup = Mathf.Clamp(save.cup, 0, CupCount - 1);
        save.coins = Mathf.Max(0, save.coins);
        NormalizeProgress();
    }

    void WriteSave()
    {
        if (save == null) return;
        try
        {
            string tmp = SavePath + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(save, true));
            File.Copy(tmp, SavePath, true);
            File.Delete(tmp);
        }
        catch (System.Exception e) { Debug.LogWarning("Saqlab bo'lmadi: " + e.Message); }
    }

    // ------------------------------------------------------------------ audio
    void BuildAudio()
    {
        engineSrc = gameObject.AddComponent<AudioSource>();
        sfxSrc = gameObject.AddComponent<AudioSource>();
        musicSrc = gameObject.AddComponent<AudioSource>();
        nitroSrc = gameObject.AddComponent<AudioSource>();
        skidSrc = gameObject.AddComponent<AudioSource>();
        beepClip = Tone("beep", 660, 160);
        goClip = Tone("go", 990, 380);
        clickClip = Tone("click", 1200, 40, false, 0.25f);
        winClip = Melody("win", new[] { 523f, 659f, 784f, 1046f, 784f, 1046f }, 130);
        loseClip = Melody("lose", new[] { 392f, 330f, 262f }, 220);
        hitClip = MakeClip("hit", Crash());
        nitroStartClip = MakeClip("nitro_start", Whoosh());
        pickupClip = Melody("pickup", new[] { 880f, 1320f }, 70);
        popClip = MakeClip("backfire", Backfire());

        engineClip = MakeClip("engine", EngineLoop());
        nitroClip = MakeClip("nitro", NoiseLoop(1f, 0.12f, 0.22f, 7));
        skidClip = MakeClip("skid", SkidLoop());
        musicClip = MakeClip("music", Music());
        foreach (var (src, clip) in new[] { (engineSrc, engineClip), (nitroSrc, nitroClip), (skidSrc, skidClip), (musicSrc, musicClip) })
        {
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.volume = 0f;
        }
    }

    const int SR = 22050;
    AudioClip popClip;

    /// <summary>Chiqindi quvuridagi "portlash": past chastotali zarba + qisqa shovqin, 2–3 marta ketma-ket.</summary>
    static float[] Backfire()
    {
        int n = (int)(SR * 0.32f);
        var d = new float[n];
        var rnd = new System.Random(11);
        float lp = 0f;
        float[] starts = { 0f, 0.09f, 0.17f };
        float[] amps = { 1f, 0.65f, 0.4f };
        for (int k = 0; k < starts.Length; k++)
        {
            int s0 = (int)(starts[k] * SR);
            for (int i = 0; i < (int)(0.11f * SR) && s0 + i < n; i++)
            {
                float t = i / (float)SR;
                float env = Mathf.Exp(-t * 38f);
                lp += 0.35f * ((float)(rnd.NextDouble() * 2 - 1) - lp);
                float thump = Mathf.Sin(2f * Mathf.PI * (70f - t * 200f) * t);
                d[s0 + i] += (lp * 1.2f + thump * 0.9f) * env * amps[k] * 0.55f;
            }
        }
        return d;
    }

    static AudioClip MakeClip(string name, float[] d)
    {
        var c = AudioClip.Create(name, d.Length, 1, SR, false);
        c.SetData(d, 0);
        return c;
    }

    /// <summary>Dvigatel: ikki arra to'lqini + pastki garmonika, 60 Hz asosda (pitch bilan aylanish soni beriladi).</summary>
    // Dvigatel ovozi har kuzov uslubiga o'zicha: asosiy davr (Hz), arra/pastki oktava/impuls ulushi, impuls kengligi,
    // "gurillash" (har ikkinchi siklda kuchsizroq portlash — V8), shovqin (xirillash), yuqori ohang (turbina/elektr g'ichirlashi).
    struct EngineVoice { public int hz; public float saw, saw2, pulse, duty, burble, noise, whine, pitchMul; public int gears; }
    static readonly EngineVoice[] Voices =
    {
        new EngineVoice { hz = 60, saw = 0.45f, saw2 = 0.25f, pulse = 0.35f, duty = 0.18f, burble = 0f,    noise = 0f,    whine = 0f,    pitchMul = 1f,    gears = 5 },   // GT
        new EngineVoice { hz = 66, saw = 0.5f,  saw2 = 0.4f,  pulse = 0.15f, duty = 0.2f,  burble = 0f,    noise = 0.02f, whine = 0.12f, pitchMul = 1.08f, gears = 6 },   // prototip
        new EngineVoice { hz = 70, saw = 0.3f,  saw2 = 0.2f,  pulse = 0.5f,  duty = 0.1f,  burble = 0f,    noise = 0.1f,  whine = 0f,    pitchMul = 1.14f, gears = 5 },   // ralli xetchbek — xirildoq
        new EngineVoice { hz = 58, saw = 0.5f,  saw2 = 0.3f,  pulse = 0.25f, duty = 0.22f, burble = 0.15f, noise = 0.03f, whine = 0f,    pitchMul = 0.97f, gears = 5 },   // rodster
        new EngineVoice { hz = 42, saw = 0.4f,  saw2 = 0.45f, pulse = 0.5f,  duty = 0.3f,  burble = 0.55f, noise = 0.04f, whine = 0f,    pitchMul = 0.82f, gears = 4 },   // muscle V8 — past gurillash
        new EngineVoice { hz = 90, saw = 0.55f, saw2 = 0.15f, pulse = 0.1f,  duty = 0.15f, burble = 0f,    noise = 0f,    whine = 0.3f,  pitchMul = 1.22f, gears = 7 },   // bolid — baland chinqiriq
        new EngineVoice { hz = 74, saw = 0.4f,  saw2 = 0.3f,  pulse = 0.15f, duty = 0.2f,  burble = 0f,    noise = 0.01f, whine = 0.35f, pitchMul = 1.1f,  gears = 6 },   // giperkar — gibrid g'ichirlash
        new EngineVoice { hz = 62, saw = 0.45f, saw2 = 0.2f,  pulse = 0.3f,  duty = 0.16f, burble = 0.1f,  noise = 0.06f, whine = 0.08f, pitchMul = 1.02f, gears = 5 },   // retro turbo
    };
    AudioClip[] engineClips;

    static float[] EngineLoop(int style = 0)
    {
        var v = Voices[Mathf.Clamp(style, 0, Voices.Length - 1)];
        int period = SR / v.hz;                 // sikl uzilishsiz takrorlanadi (uzunlik — ikki davrga karrali)
        var d = new float[period * 2 * 16];
        var rnd = new System.Random(17 + style);
        float nz = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float ph = (i % period) / (float)period;
            float ph2 = (i % (period / 2)) / (float)(period / 2);
            float ph8 = (i % Mathf.Max(2, period / 8)) / (float)Mathf.Max(2, period / 8);
            float saw = 2f * ph - 1f, saw2 = 2f * ph2 - 1f;
            float pulse = ph < v.duty ? 1f : -0.25f;
            bool weak = (i / period) % 2 == 1;   // V8 gurillashi: har ikkinchi portlash kuchsizroq
            float amp = weak ? 1f - v.burble : 1f;
            nz += 0.35f * ((float)(rnd.NextDouble() * 2 - 1) - nz);
            float whine = Mathf.Sin(ph8 * Mathf.PI * 2f);
            d[i] = (saw * v.saw + saw2 * v.saw2 + pulse * v.pulse * amp + nz * v.noise * 3f + whine * v.whine) * 0.2f;
        }
        return d;
    }

    AudioClip EngineClipFor(int style)
    {
        style = Mathf.Clamp(style, 0, Voices.Length - 1);
        if (engineClips == null || engineClips.Length < Voices.Length) engineClips = new AudioClip[Voices.Length];   // o'yin paytida qayta kompilyatsiyada eski massiv qolib ketmasin
        if (engineClips[style] == null) engineClips[style] = style == 0 && engineClip != null ? engineClip : MakeClip("engine_" + style, EngineLoop(style));
        return engineClips[style];
    }

    /// <summary>Past chastotali shovqin (bir qutbli filtr) — nitro guvillashi.</summary>
    static float[] NoiseLoop(float seconds, float smooth, float vol, int seed)
    {
        int n = (int)(SR * seconds);
        var d = new float[n];
        var rnd = new System.Random(seed);
        float y = 0f;
        for (int pass = 0; pass < 2; pass++)          // ikkinchi o'tish sikl boshini oxiriga moslaydi
            for (int i = 0; i < n; i++)
            {
                y += smooth * ((float)(rnd.NextDouble() * 2 - 1) - y);
                if (pass == 1) d[i] = y * vol * 3f;
            }
        return d;
    }

    /// <summary>Shina chiyillashi: yuqori chastotali, sal tebranuvchi ohang.</summary>
    static float[] SkidLoop()
    {
        int n = SR;                                     // 1 s
        var d = new float[n];
        var rnd = new System.Random(3);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR;
            float wob = 1f + 0.04f * Mathf.Sin(2f * Mathf.PI * 6f * t);
            float v = Mathf.Sin(2f * Mathf.PI * 1400f * wob * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 2150f * t) * 0.25f;
            v += (float)(rnd.NextDouble() * 2 - 1) * 0.25f;
            d[i] = v * 0.16f;
        }
        return d;
    }

    static float[] Crash()
    {
        int n = SR / 5;
        var d = new float[n];
        var rnd = new System.Random(11);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR;
            float thump = Mathf.Sin(2f * Mathf.PI * (95f - 300f * t) * t) * Mathf.Exp(-t * 18f);
            float crunch = (float)(rnd.NextDouble() * 2 - 1) * Mathf.Exp(-t * 28f);
            d[i] = (thump * 0.6f + crunch * 0.45f) * 0.55f;
        }
        return d;
    }

    static float[] Whoosh()
    {
        int n = (int)(SR * 0.45f);
        var d = new float[n];
        var rnd = new System.Random(5);
        float y = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float cutoff = Mathf.Lerp(0.03f, 0.35f, t);
            y += cutoff * ((float)(rnd.NextDouble() * 2 - 1) - y);
            d[i] = y * Mathf.Sin(Mathf.PI * t) * 0.9f;
        }
        return d;
    }

    /// <summary>
    /// Fon musiqasi: 124 BPM, 8 takt (Am–F–C–G ikki marta), bass, arpedjio, baraban — kod bilan sintez qilinadi.
    /// </summary>
    static float[] Music()
    {
        const float bpm = 124f;
        float beat = 60f / bpm;
        int bars = 8;
        int n = Mathf.RoundToInt(SR * beat * 4 * bars);
        var d = new float[n];
        int[][] chords = { new[] { 0, 3, 7 }, new[] { -4, 0, 3 }, new[] { 3, 7, 10 }, new[] { -2, 2, 5 } };
        int[] roots = { 0, -4, 3, -2 };
        var rnd = new System.Random(9);
        float eighth = beat / 2f, sixteenth = beat / 4f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR;
            int bar = (int)(t / (beat * 4f)) % 4;
            float inBeat = t % beat, in8 = t % eighth, in16 = t % sixteenth;
            int beatNo = (int)(t / beat) % 4;
            int step8 = (int)(t / eighth) % 8;
            int step16 = (int)(t / sixteenth);

            // bass: sakkizliklar, asos va kvinta
            int bassSemi = roots[bar] + (step8 % 4 == 3 ? 7 : 0) - 12;
            float bf = 110f * Mathf.Pow(2f, bassSemi / 12f);
            float bph = (t * bf) % 1f;
            float bass = (bph < 0.5f ? 4f * bph - 1f : 3f - 4f * bph) * Mathf.Exp(-in8 * 6f) * 0.32f;

            // arpedjio: o'n oltiliklar, akkord tovushlari bir oktava yuqorida
            var ch = chords[bar];
            int semi = ch[step16 % 3] + 12 * (1 + (step16 / 3) % 2);
            float af = 220f * Mathf.Pow(2f, semi / 12f);
            float aph = (t * af) % 1f;
            float arp = (aph < 0.25f ? 1f : -1f) * Mathf.Exp(-in16 * 14f) * 0.07f;

            // baraban: kik har zarbda, snare 2 va 4-da, hi-hat yarim zarbda
            float kick = Mathf.Sin(2f * Mathf.PI * (60f + 90f * Mathf.Exp(-inBeat * 30f)) * inBeat) * Mathf.Exp(-inBeat * 14f) * 0.5f;
            float noise = (float)(rnd.NextDouble() * 2 - 1);
            float snare = (beatNo == 1 || beatNo == 3) ? noise * Mathf.Exp(-inBeat * 16f) * 0.16f : 0f;
            float hat = (step8 % 2 == 1) ? noise * Mathf.Exp(-in8 * 70f) * 0.05f : 0f;

            d[i] = (bass + arp + kick + snare + hat) * 0.75f;
        }
        return d;
    }

    static float[] ToneData(float freq, float ms, bool noise, float vol)
    {
        const int sr = 22050;
        int n = (int)(sr * ms / 1000f);
        var d = new float[n];
        var rnd = new System.Random(1);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float v = noise ? (float)(rnd.NextDouble() * 2 - 1) : (Mathf.Sin(2f * Mathf.PI * freq * t) > 0f ? 1f : -1f);
            d[i] = v * Mathf.Pow(1f - i / (float)n, 1.5f) * vol;
        }
        return d;
    }

    static AudioClip Tone(string name, float freq, float ms, bool noise = false, float vol = 0.35f)
    {
        var d = ToneData(freq, ms, noise, vol);
        var c = AudioClip.Create(name, d.Length, 1, 22050, false);
        c.SetData(d, 0);
        return c;
    }

    static AudioClip Melody(string name, float[] freqs, float ms)
    {
        var all = freqs.SelectMany(f => ToneData(f, ms, false, 0.35f)).ToArray();
        var c = AudioClip.Create(name, all.Length, 1, 22050, false);
        c.SetData(all, 0);
        return c;
    }

    void Play(AudioClip c)
    {
        if (save.sound && c != null) sfxSrc.PlayOneShot(c);
    }

    void UpdateEngine()
    {
        if (musicSrc == null || engineSrc == null) return;
        float dt = Time.unscaledDeltaTime;
        // musiqa: menyuda balandroq, poygada pastroq (dvigatel eshitilsin), pauzada jim
        float musicVol = !save.music || state == State.Paused ? 0f : InMenu || state == State.Result ? 0.55f * save.volMusic : 0.32f * save.volMusic;
        if (!SwapMusic(dt))   // trassaga mos musiqaga o'tish (silliq)
        {
            musicSrc.volume = Mathf.MoveTowards(musicSrc.volume, musicVol, dt * 0.8f);
            if (musicSrc.volume > 0.001f && !musicSrc.isPlaying) musicSrc.Play();
        }
        else if (musicSrc.volume <= 0.001f && musicSrc.isPlaying && !save.music) musicSrc.Stop();

        bool on = save.sound && (state == State.Race || state == State.Countdown) && player != null;
        if (!on)
        {
            foreach (var src in new[] { engineSrc, nitroSrc, skidSrc })
                if (src.isPlaying) src.Stop();
            return;
        }
        // o'yinchi mashinasining o'z dvigatel ovozi
        int vs = PlayerVoice;
        var want = EngineClipFor(vs);
        if (engineSrc.clip != want) { engineSrc.Stop(); engineSrc.clip = want; }
        foreach (var src in new[] { engineSrc, nitroSrc, skidSrc })
            if (!src.isPlaying) src.Play();

        // uzatmalar: har uzatmada aylanish ko'tariladi, keyingisiga o'tganda tushadi (bolidda 7 ta, muscle'da 4 ta)
        var voice = Voices[Mathf.Clamp(vs, 0, Voices.Length - 1)];
        float k = Mathf.Clamp01(Mathf.Abs(player.speed) / (CarController.MaxSpeed * player.topMul));
        float gears = voice.gears;
        int gear = Mathf.Min((int)(k * gears), (int)gears - 1);
        float rpm = k * gears - gear;
        float pitch = (0.62f + gear * (0.65f / gears) + rpm * 0.75f + (player.nitroOn ? 0.15f : 0f)) * voice.pitchMul;
        if (state == State.Countdown) pitch = (0.6f + (player.throttling ? 0.5f : 0f)) * voice.pitchMul;
        engineSrc.pitch = Mathf.Lerp(engineSrc.pitch, pitch, 1f - Mathf.Exp(-12f * dt));
        engineSrc.volume = (0.3f + (player.throttling ? 0.22f : 0.05f) + 0.15f * k) * (player.sportExhaust ? 1.3f : 1f);
        if (player.sportExhaust) engineSrc.pitch *= 0.94f;   // sport quvur — pastroq va qalinroq ovoz

        nitroSrc.volume = Mathf.MoveTowards(nitroSrc.volume, player.nitroOn ? 0.55f : 0f, dt * 4f);
        nitroSrc.pitch = 0.9f + 0.3f * k;
        float sk = state == State.Race ? Mathf.Clamp01((player.slip - 0.3f) / 0.5f) : 0f;
        skidSrc.volume = Mathf.MoveTowards(skidSrc.volume, sk * 0.5f, dt * 5f);
        skidSrc.pitch = 0.85f + 0.3f * k;
    }

    // ------------------------------------------------------------------ UI (IMGUI, 1280x720 virtual ekran)
    float Scale => Mathf.Min(Screen.width / VW, Screen.height / VH);
    Vector2 Offset => new Vector2((Screen.width - VW * Scale) / 2f, (Screen.height - VH * Scale) / 2f);

    Vector2 ScreenToVirtual(Vector2 sp) =>
        new Vector2((sp.x - Offset.x) / Scale, (Screen.height - sp.y - Offset.y) / Scale);

    static readonly Color Gold = new Color(1f, 0.78f, 0.16f);
    static readonly Color Silver = new Color(0.82f, 0.85f, 0.9f);
    static readonly Color Bronze = new Color(0.86f, 0.55f, 0.3f);
    static readonly Color PanelCol = new Color(0.07f, 0.08f, 0.12f, 0.84f);
    static readonly Color Muted = new Color(0.66f, 0.7f, 0.78f);
    static readonly Color GreenC = new Color(0.33f, 0.86f, 0.45f);
    static readonly Color RedC = new Color(0.95f, 0.36f, 0.32f);

    Texture2D circleTex, starTex, triTex, triDownTex, wheelTex;
    float playerSteer, wheelVis;   // rul: o'yinchi buyrug'i va ekrandagi silliq burilish
    readonly Dictionary<CarController, Color> carColors = new Dictionary<CarController, Color>();
    readonly Dictionary<string, GUIStyle> styles = new Dictionary<string, GUIStyle>();

    // --- protsedural ikonkalar (tashqi rasm fayllarisiz)
    void BuildIcons()
    {
        circleTex = MakeTex(128, (u, v) => (u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f) <= 0.24f ? 1f : 0f);
        triTex = MakeTex(96, (u, v) => u >= 0.22f && u <= 0.84f && Mathf.Abs(v - 0.5f) <= 0.34f * (0.84f - u) / 0.62f ? 1f : 0f);
        // rul: halqa + 3 ta kegay + markaz
        wheelTex = MakeTex(256, (u, v) =>
        {
            float x = u - 0.5f, y = v - 0.5f, d = Mathf.Sqrt(x * x + y * y);
            if (d >= 0.405f && d <= 0.5f) return 1f;
            if (d <= 0.12f) return 1f;
            if (d > 0.405f) return 0f;
            float ang = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
            foreach (float sa in new[] { -90f, 200f, -20f })
            {
                float da = Mathf.Abs(Mathf.DeltaAngle(ang, sa));
                if (da * Mathf.Deg2Rad * d < 0.045f && da < 90f) return 1f;
            }
            return 0f;
        });
        triDownTex = MakeTex(64, (u, v) => v >= 0.16f && v <= 0.8f && Mathf.Abs(u - 0.5f) <= 0.36f * (v - 0.16f) / 0.64f ? 1f : 0f);
        var star = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float a = Mathf.PI / 2f + i * Mathf.PI / 5f;
            float r = i % 2 == 0 ? 0.48f : 0.2f;
            star[i] = new Vector2(0.5f + Mathf.Cos(a) * r, 0.47f + Mathf.Sin(a) * r);
        }
        starTex = MakeTex(96, (u, v) => InPoly(star, u, v) ? 1f : 0f);
        BuildMenuIcons();
    }

    static bool InPoly(Vector2[] poly, float x, float y)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            if ((poly[i].y > y) != (poly[j].y > y) &&
                x < (poly[j].x - poly[i].x) * (y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                inside = !inside;
        }
        return inside;
    }

    static Texture2D MakeTex(int size, System.Func<float, float, float> alpha)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        var c = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float a = 0f;
            for (int sy = 0; sy < 4; sy++)
            for (int sx = 0; sx < 4; sx++)
                a += alpha((x + (sx + 0.5f) / 4f) / size, (y + (sy + 0.5f) / 4f) / size);
            c[y * size + x] = new Color32(255, 255, 255, (byte)(a / 16f * 255f));
        }
        t.SetPixels32(c);
        t.Apply(false, true);
        return t;
    }

    void OnDestroy()
    {
        foreach (var t in new[] { circleTex, starTex, triTex, triDownTex, wheelTex })
            if (t != null) Destroy(t);
        DestroyMenuIcons();
        DestroyShowcase();
    }

    Color CarColor(CarController c)
    {
        if (c.isPlayer) return PaintColorOf(save.car);
        int i = System.Array.IndexOf(cars, c);
        if (i >= 0 && lookModel != null && i < lookModel.Length) return CarColorOf(lookModel[i]);
        return Color.white;
    }

    // --- chizish yordamchilari
    GUIStyle Style(int size, bool bold, TextAnchor anchor)
    {
        string key = size + "_" + bold + "_" + anchor;
        if (!styles.TryGetValue(key, out var st))
        {
            st = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = anchor, wordWrap = false, clipping = TextClipping.Overflow };
            st.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            st.padding = new RectOffset(0, 0, 0, 0);
            st.margin = new RectOffset(0, 0, 0, 0);
            styles[key] = st;
        }
        return st;
    }

    void Text(Rect r, string s, int size, Color col, bool bold = false, TextAnchor anchor = TextAnchor.MiddleCenter, bool shadow = true)
    {
        s = Til.T(s);
        var st = Style(size, bold, anchor);
        if (shadow)
        {
            float o = Mathf.Max(1.5f, size / 22f);
            st.normal.textColor = st.hover.textColor = new Color(0, 0, 0, 0.7f * col.a);
            GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), s, st);
        }
        st.normal.textColor = st.hover.textColor = col;   // sichqoncha ustida bo'lsa ham rang o'zgarmasin
        GUI.Label(r, s, st);
    }

    static void Box(Rect r, Color c, float radius = 14f) =>
        GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, radius);

    static void Outline(Rect r, Color c, float width, float radius) =>
        GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, width, radius);

    static void Icon(Rect r, Texture2D t, Color c, bool flipX = false)
    {
        if (t == null) return;
        var old = GUI.color;
        GUI.color = c;
        if (flipX) GUI.DrawTextureWithTexCoords(r, t, new Rect(1f, 0f, -1f, 1f));
        else GUI.DrawTexture(r, t);
        GUI.color = old;
    }

    static void PanelBox(Rect r, float radius = 16f, float alpha = 1f)
    {
        Box(new Rect(r.x, r.y + 5, r.width, r.height), new Color(0, 0, 0, 0.35f * alpha), radius);
        Box(r, new Color(PanelCol.r, PanelCol.g, PanelCol.b, PanelCol.a * alpha), radius);
        Box(new Rect(r.x + 2, r.y + 2, r.width - 4, Mathf.Min(r.height * 0.45f, 36f)), new Color(1f, 1f, 1f, 0.035f * alpha), radius - 2f);
        Outline(r, new Color(1f, 1f, 1f, 0.09f * alpha), 1.5f, radius);
    }

    static bool PointerDown() =>
        (Mouse.current != null && Mouse.current.leftButton.isPressed) ||
        (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed);

    bool Button(Rect r, string label, bool enabled = true, bool primary = false, int size = 26, float radius = 16f)
    {
        bool hover = enabled && r.Contains(Event.current.mousePosition);
        bool down = hover && PointerDown();
        Rect dr = down ? new Rect(r.x, r.y + 3, r.width, r.height) : r;
        Color bg = !enabled ? new Color(0.24f, 0.25f, 0.3f, 0.95f)
            : primary ? (hover ? new Color(1f, 0.82f, 0.25f) : Gold)
            : (hover ? new Color(0.27f, 0.31f, 0.43f, 0.97f) : new Color(0.17f, 0.2f, 0.29f, 0.95f));
        Box(new Rect(r.x, r.y + 6, r.width, r.height), new Color(0, 0, 0, down ? 0.25f : 0.45f), radius);
        if (primary && enabled)
            Box(new Rect(dr.x, dr.y + 4, dr.width, dr.height), new Color(0.62f, 0.42f, 0.02f), radius);   // 3D pastki qirra
        Box(dr, bg, radius);
        Box(new Rect(dr.x + 3, dr.y + 3, dr.width - 6, dr.height * 0.42f), new Color(1f, 1f, 1f, primary && enabled ? 0.22f : 0.06f), radius - 3f);
        Outline(dr, new Color(1f, 1f, 1f, hover ? 0.4f : 0.12f), 1.5f, radius);
        if (!string.IsNullOrEmpty(label))
        {
            Color fg = !enabled ? new Color(0.58f, 0.6f, 0.65f) : primary ? new Color(0.16f, 0.11f, 0.02f) : Color.white;
            Text(dr, label, size, fg, true, TextAnchor.MiddleCenter, !primary && enabled);
        }
        if (enabled && GUI.Button(r, GUIContent.none, GUIStyle.none))
        {
            Play(clickClip);
            return true;
        }
        return false;
    }

    bool Toggle(Rect r, string label, bool on)
    {
        bool compact = r.width < 200f;
        bool clicked = Button(r, "", true, false, 22, 14f);
        Text(new Rect(r.x + (compact ? 14 : 20), r.y, r.width - 70, r.height), label, compact ? 17 : 21, Color.white, true, TextAnchor.MiddleLeft);
        float pw = compact ? 44f : 52f, ph = compact ? 24f : 28f;
        var pill = new Rect(r.xMax - pw - (compact ? 12 : 20), r.center.y - ph / 2f, pw, ph);
        Box(pill, on ? GreenC : new Color(0.36f, 0.38f, 0.46f), ph / 2f);
        Icon(new Rect(on ? pill.xMax - ph + 2 : pill.x + 2, pill.y + 2, ph - 4, ph - 4), circleTex, Color.white);
        return clicked;
    }

    /// <summary>Segmentli tanlov (masalan qiyinlik). Tanlangan indeksni qaytaradi.</summary>
    int Segmented(Rect r, string[] labels, int value, bool enabled = true, int size = 20)
    {
        float gap = 6f, w = (r.width - gap * (labels.Length - 1)) / labels.Length;
        for (int i = 0; i < labels.Length; i++)
            if (Button(new Rect(r.x + i * (w + gap), r.y, w, r.height), labels[i], enabled, enabled && i == value, size, 14f)) value = i;
        return value;
    }

    static readonly string[] ModeNames = { "Poyga", "Turnir", "Vaqt sinovi", "Karyera" };

    void DrawCarSprite(Rect r, Sprite sp, float alpha = 1f)
    {
        if (sp == null) return;
        var tex = sp.texture;
        var tr = sp.textureRect;
        var uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
        // nisbatni saqlab joylash (rasm chetlarida bo'sh joy bor — biroz kattalashtiramiz)
        float asp = tr.width / Mathf.Max(1f, tr.height);
        float fw = r.width, fh = r.height;
        if (fw / fh > asp) fw = fh * asp; else fh = fw / asp;
        fw *= 1.12f; fh *= 1.12f;
        r = new Rect(r.center.x - fw / 2f, r.center.y - fh / 2f, fw, fh);
        var old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.35f * alpha);
        GUI.DrawTextureWithTexCoords(new Rect(r.x - 4, r.y + 6, r.width, r.height), tex, uv);
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTextureWithTexCoords(r, tex, uv);
        GUI.color = old;
    }

    void Stars(Rect r, int count, int total, float size)
    {
        float w = total * size + (total - 1) * 6f;
        float x = r.center.x - w / 2f;
        for (int i = 0; i < total; i++)
        {
            var sr = new Rect(x + i * (size + 6f), r.center.y - size / 2f, size, size);
            Icon(new Rect(sr.x + 1, sr.y + 2, sr.width, sr.height), starTex, new Color(0, 0, 0, 0.5f));
            Icon(sr, starTex, i < count ? Gold : new Color(1f, 1f, 1f, 0.16f));
        }
    }

    static string Fmt(float t)
    {
        if (t <= 0f) return "--:--.--";
        int cs = Mathf.FloorToInt(t * 100f);
        return $"{cs / 6000:00}:{cs / 100 % 60:00}.{cs % 100:00}";
    }

    static Color PlaceColor(int place) =>
        place == 1 ? Gold : place == 2 ? Silver : place == 3 ? Bronze : Color.white;

    void OnGUI()
    {
        if (save == null) return;
        GUI.matrix = Matrix4x4.TRS(new Vector3(Offset.x, Offset.y, 0), Quaternion.identity, new Vector3(Scale, Scale, 1));
        if (weather != null && state != State.Garage)
            weather.DrawPrecipitation(VW, VH, Time.unscaledDeltaTime, state == State.Paused);
        if (state == State.Menu) DrawMenu();
        else if (state == State.Garage) DrawGarage();
        else if (state == State.Settings) DrawSettings();
        else if (state == State.Achievements) DrawAchievements();
        else if (state == State.Career) DrawCareer();
        else if (state == State.Editor) DrawEditor();
        else if (state == State.Replay) { if (cinema) DrawCinemaHud(); else DrawReplayHud(); }
        else if (state == State.Photo) DrawPhotoHud();
        else
        {
            if (Celebrating) { DrawCelebration(); DrawToasts(); return; }
            if (twoPlayerRace) DrawHud2P(); else DrawHud();
            if (state == State.Countdown) DrawCountdown();
            else if (state == State.Race)
            {
                if (goFlash > 0f) Pop("START!", goFlash / 0.8f, 120, GreenC);
                if (lapFlash > 0f && goFlash <= 0f)
                {
                    float la = Mathf.Clamp01(lapFlash / 0.5f);
                    if (!string.IsNullOrEmpty(lapFlashText))
                        Text(new Rect(0, 178, VW, 70), lapFlashText, 54,
                             new Color(lapFlashText.StartsWith("OXIRGI") ? RedC.r : 1f, lapFlashText.StartsWith("OXIRGI") ? RedC.g : 0.86f,
                                       lapFlashText.StartsWith("OXIRGI") ? RedC.b : 0.3f, la), true);
                    if (!string.IsNullOrEmpty(lapFlashSub))
                    {
                        var sr2 = new Rect(VW / 2 - 230, 246, 460, 36);
                        Box(sr2, new Color(0.05f, 0.06f, 0.09f, 0.75f * la), 18);
                        Text(sr2, lapFlashSub, 20, A(lapFlashSubCol, la), true);
                    }
                }
                if (msgTime > 0f)
                {
                    float ma = Mathf.Clamp01(msgTime / 0.4f);
                    var mr = new Rect(VW / 2 - 210, 296, 420, 40);
                    Box(mr, new Color(0.05f, 0.06f, 0.09f, 0.8f * ma), 20);
                    Outline(mr, A(msgCol, 0.8f * ma), 2f, 20);
                    Text(mr, msgText, 20, A(msgCol, ma), true);
                }
            }
            if (camFlash > 0f && state != State.Paused && state != State.Result)
            {
                var cr = new Rect(VW / 2 - 140, 236, 280, 40);
                float a = Mathf.Clamp01(camFlash / 0.4f);
                Box(cr, new Color(0.05f, 0.06f, 0.09f, 0.8f * a), 20);
                Text(cr, camFlashText, 20, new Color(1f, 1f, 1f, a), true);
            }
            if (!twoPlayerRace) DrawTutorial();
            if (state == State.Paused) DrawPause();
            else if (state == State.Result) { DrawResult(); DrawMissionRaceBanner(); }
        }
        DrawToasts();
        if (showFps)
            Text(new Rect(Safe, VH - Safe - 30, 600, 26),
                 $"FPS {fps:0.0} | kadr {1000f / Mathf.Max(fps, 1f):0.00} ms / byudjet 16.7 ms", 18,
                 new Color(1f, 1f, 0.5f), false, TextAnchor.MiddleLeft);
    }

    /// <summary>Kattalashib-kichrayib chiquvchi markaziy yozuv. k: 1 → 0.</summary>
    void Pop(string s, float k, int size, Color c)
    {
        // katta shriftlar IMGUI'da xira chiqadi — 90 px da chizib, matritsa bilan kattalashtiramiz
        float sc = size / 90f * (1f + 0.35f * Mathf.Pow(Mathf.Clamp01(k), 3f));
        c.a = Mathf.Clamp01(k * 3f);
        var pivot = new Vector3(VW / 2f, VH / 2f, 0f);
        var old = GUI.matrix;
        GUI.matrix = old * Matrix4x4.TRS(pivot, Quaternion.identity, new Vector3(sc, sc, 1f)) * Matrix4x4.Translate(-pivot);
        Text(new Rect(0, 0, VW, VH), s, 90, c, true);
        GUI.matrix = old;
    }

    void Overlay(float a) => GUI.DrawTexture(new Rect(-2000, -2000, VW + 4000, VH + 4000), Texture2D.whiteTexture,
        ScaleMode.StretchToFill, true, 0, new Color(0.03f, 0.04f, 0.07f, a), 0, 0);

    // ------------------------------------------------------------------ bosh menyu
    void StatBar(Rect r, string label, float val)
    {
        Text(new Rect(r.x, r.y, 84, r.height), label, 14, new Color(0.85f, 0.87f, 0.92f), false, TextAnchor.MiddleLeft, false);
        var bar = new Rect(r.x + 86, r.center.y - 5, r.width - 86, 10);
        Box(bar, new Color(1f, 1f, 1f, 0.1f), 5);
        float k = Mathf.Clamp01((val - 0.84f) / 0.46f);
        Box(new Rect(bar.x, bar.y, Mathf.Max(10f, bar.width * k), bar.height), Gold, 5);
    }

    Color CarColorOf(int model) => Models[model].color;

    static bool testAllCars;   // faqat muharrirda (F10): hamma mashinalarni sinab ko'rish, saqlanmaydi
    bool Owned(int model) => testAllCars || model < FreeModels || (model >= 0 && model < Models.Length && Models[model].price == 0) || (save.owned != null && model < save.owned.Length && save.owned[model] != 0);

    void BuyCar()
    {
        int m = save.car;
        if (Owned(m)) return;
        int price = Models[m].price;
        if (save.coins < price) { Message("Tanga yetarli emas", RedC); return; }
        save.coins -= price;
        save.owned[m] = 1;
        WriteSave();
        Message(Til.F("{0} — sizniki!", Til.T(Models[m].name)), GreenC);
        Play(pickupClip);
    }

    bool RoundArrow(Rect r, bool left)
    {
        bool clicked = Button(r, "", true, false, 26, r.width / 2f);
        var ir = new Rect(r.center.x - 18 + (left ? -2 : 2), r.center.y - 18, 36, 36);
        Icon(ir, triTex, Color.white, left);
        return clicked;
    }


    // ------------------------------------------------------------------ garaj
    static readonly string[] StatNames = { "Tezlik", "Tezlanish", "Boshqaruv" };
    static readonly string[] UpgNames = { "Dvigatel", "Tezlanish", "Boshqaruv" };
    static readonly string[] UpgDesc = { "maks. tezlik", "tezlanish", "burilish" };
    static readonly float[] UpgStep = { 0.025f, 0.06f, 0.04f };
    static readonly int[] PlaceCoins = { 100, 60, 35, 20 };
    static readonly float[] DiffCoins = { 0.7f, 1f, 1.4f };
    const int UpgMax = 5, PaintCost = 60;
    static int UpgCost(int level) => 100 + 75 * level;

    int Upg(int model, int stat) => save.upg != null && model * 3 + stat < save.upg.Length ? save.upg[model * 3 + stat] : 0;

    float StatValue(int model, int stat)
    {
        var md = Models[model];
        float b = stat == 0 ? md.top : stat == 1 ? md.accel : md.turn;
        return b * (1f + UpgStep[stat] * Upg(model, stat)) * KitBonus(model, stat) * EngineMul(model, stat);
    }

    int PaintOf(int model) => save.paint != null && model < save.paint.Length ? save.paint[model] : -1;

    Sprite PlayerSprite(int model)
    {
        if (modelSprites == null) return null;
        return CarSprite.Get(StyleOf(model), PaintColorOf(model), AccentOf(model), (save.number > 0 ? save.number : model + 1) + 100 * Mathf.Clamp(save.numFont, 0, 2), spritePpu,
                             RoofColorOf(model), HoodColorOf(model), StickerOf(model), StickerColorOf(model));
    }

    Color PaintColorOf(int model) => PaintOf(model) >= 0 ? CarPaint.Palette[PaintOf(model)] : CarColorOf(model);

    void OpenGarage()
    {
        state = State.Garage;
        msgTime = 0f;
    }

    void CloseGarage()
    {
        WriteSave();
        state = State.Menu;
    }

    void BuyUpgrade(int stat)
    {
        int m = save.car, lvl = Upg(m, stat);
        if (!Owned(m)) { Message("Avval mashinani sotib oling", RedC); return; }
        if (lvl >= UpgMax) return;
        int cost = UpgCost(lvl);
        if (save.coins < cost) { Message("Tanga yetarli emas", RedC); return; }
        save.coins -= cost;
        save.upg[m * 3 + stat] = lvl + 1;
        ApplyModels();
        WriteSave();
        Message(Til.F("{0}: {1}-daraja", Til.T(UpgNames[stat]), lvl + 1), GreenC);
        CheckAchievements();
        Play(pickupClip);
    }

    void SetPaint(int paint)
    {
        int m = save.car;
        if (PaintOf(m) == paint) return;
        if (!Owned(m)) { Message("Avval mashinani sotib oling", RedC); return; }
        if (paint == GoldPaint && !GoldUnlocked) { Message("Kolleksiyani to'plang: hamma mashinalar kerak", Gold); return; }
        if (paint >= 0)
        {
            if (save.coins < PaintCost) { Message("Tanga yetarli emas", RedC); return; }
            save.coins -= PaintCost;
        }
        save.paint[m] = paint;
        if (paint >= 0) { save.painted = true; CheckAchievements(); }
        ApplyModels();
        WriteSave();
        Play(pickupClip);
    }

    void SetNumber(int n)
    {
        n = Mathf.Clamp(n, 0, 99);
        if (n == save.number) return;
        save.number = n;
        ApplyModels();
        WriteSave();
    }

    /// <summary>Tanga belgisi.</summary>
    void DrawCoin(Rect r)
    {
        Icon(new Rect(r.x, r.y + 2, r.width, r.height), circleTex, new Color(0f, 0f, 0f, 0.35f));
        Icon(r, circleTex, new Color(0.8f, 0.55f, 0.08f));
        Icon(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), circleTex, Gold);
        float k = r.width * 0.26f;
        Icon(new Rect(r.x + k, r.y + k, r.width - 2 * k, r.height - 2 * k), circleTex, new Color(0.93f, 0.68f, 0.12f));
    }

    void DrawCoinPill(Rect r, int amount, string prefix = "")
    {
        PanelBox(r, r.height / 2f);
        DrawCoin(new Rect(r.x + 12, r.center.y - 13, 26, 26));
        Text(new Rect(r.x + 46, r.y, r.width - 56, r.height), prefix + amount, 21, Gold, true, TextAnchor.MiddleLeft);
    }

    void DrawCoinGain(Rect panel)
    {
        if (result == null || result.coins <= 0) return;
        DrawCoinPill(new Rect(panel.xMax - 160, panel.y - 22, 140, 38), result.coins, "+");
        DrawReplayBadge(panel);   // panel chetidagi nishon (sarlavhaga tegmaydi)
    }

    void DrawGarage()
    {
        Overlay(0.74f);
ScreenTitle("GARAJ", 58);
        if (Button(new Rect(Safe, Safe, 150, 52), "Orqaga", true, false, 22)) { CloseGarage(); return; }
        DrawCoinPill(new Rect(VW - Safe - 190, Safe, 190, 52), save.coins);

        int m = save.car;
        var md = Models[m];
        Color pc = PaintColorOf(m);

        // ---- chap: mashina
        var L = new Rect(50, 118, 560, 534);
        PanelBox(L, 22);
        Outline(L, A(pc, 0.85f), 2.5f, 22);
        Text(new Rect(L.x, L.y + 14, L.width, 22), Til.F("MASHINA  {0} / {1}", m + 1, Models.Length), 16, Muted, true);
        Text(new Rect(L.x, L.y + 38, L.width, 40), md.name, 30, Color.white, true);
        Text(new Rect(L.x, L.y + 76, L.width, 22), md.note, 16, Muted, false, TextAnchor.MiddleCenter, false);
        float bob = Mathf.Sin(Time.unscaledTime * 2.2f) * 2f;
        if (!DrawShowcaseRT(new Rect(L.center.x - 220, L.y + 96, 440, 216)))   // aylanuvchi 3D model (bo'lmasa — 2D rasm)
        {
            Icon(new Rect(L.center.x - 190, L.y + 270, 380, 40), circleTex, new Color(0f, 0f, 0f, 0.25f));   // yer soyasi
            DrawCarSprite(new Rect(L.center.x - 160, L.y + 104 + bob, 320, 192), PlayerSprite(m));
        }
        if (RoundArrow(new Rect(L.x + 14, L.y + 172, 56, 56), true)) SelectCar(-1);
        if (RoundArrow(new Rect(L.xMax - 70, L.y + 172, 56, 56), false)) SelectCar(1);
        for (int i = 0; i < 3; i++)
            StatBar(new Rect(L.x + 90, L.y + 318 + i * 28, 380, 22), StatNames[i], StatValue(m, i));

        if (!Owned(m))
        {
            // sotib olish
            var lr = new Rect(L.center.x - 90, L.y + 232, 180, 34);
            Box(lr, new Color(0.05f, 0.06f, 0.09f, 0.85f), 17);
            Text(lr, "QULFLANGAN", 18, new Color(1f, 0.7f, 0.4f), true);
            var buy = new Rect(L.x + 34, L.y + 412, 300, 56);
            bool can = save.coins >= md.price;
            if (Button(buy, "", true, can, 22, 18f)) BuyCar();
            if (Button(new Rect(buy.xMax + 12, buy.y, L.xMax - 34 - buy.xMax - 12, 56), Til.T("SINAB KO'RISH"), true, false, 17, 18f)) StartTestDrive();
            DrawCoin(new Rect(buy.x + 20, buy.center.y - 12, 24, 24));
            Text(new Rect(buy.x + 48, buy.y, buy.width - 56, buy.height), Til.F("SOTIB OLISH — {0}", md.price), 19,
                 can ? new Color(0.16f, 0.11f, 0.02f) : new Color(1f, 0.62f, 0.58f), true, TextAnchor.MiddleCenter, false);
        }
        else
        {
        // raqam
        var nr = new Rect(L.x + 40, L.y + 410, L.width - 80, 50);
        Text(new Rect(nr.x, nr.y, 120, nr.height), "Raqam", 20, Color.white, true, TextAnchor.MiddleLeft);
        float bx = nr.x + 130;
        if (Button(new Rect(bx, nr.y + 2, 64, 46), "-10", true, false, 18, 14f)) SetNumber(save.number <= 0 ? 90 : save.number - 10 < 1 ? 0 : save.number - 10);
        if (Button(new Rect(bx + 70, nr.y + 2, 50, 46), "-", true, false, 24, 14f)) SetNumber(save.number <= 0 ? 99 : save.number - 1);
        var nv = new Rect(bx + 126, nr.y + 2, 86, 46);
        Box(nv, new Color(1f, 1f, 1f, 0.08f), 14);
        Text(nv, save.number <= 0 ? "Asl" : save.number.ToString(), 22, Gold, true);
        if (Button(new Rect(bx + 218, nr.y + 2, 50, 46), "+", true, false, 24, 14f)) SetNumber(save.number >= 99 ? 0 : save.number + 1);
        if (Button(new Rect(bx + 274, nr.y + 2, 64, 46), "+10", true, false, 18, 14f)) SetNumber(save.number + 10 > 99 ? 0 : save.number + 10);
        }

        // shikastlanish
        if (Toggle(new Rect(L.x + 40, L.y + 470, L.width - 80, 48), "Shikastlanish", save.damageOn))
        {
            save.damageOn = !save.damageOn;
            WriteSave();
        }

        // ---- o'ng: ikki bo'lim — YAXSHILASH va BEZAK (bo'yoq, neon, nitro olovi)
        var R = new Rect(670, 118, 560, 534);
        PanelBox(R, 22);
        bool tuning = CarModels3D.Available;
        int engineTab = tuning ? 3 : 2, styleTab = engineTab + 1;
        if (garageTab > styleTab) garageTab = 0;
        int gt = Segmented(new Rect(R.x + 16, R.y + 16, R.width - 32, 46), tuning ? new[] { "YAXSHILASH", "BEZAK", "TYUNING", "DVIGATEL", "USLUB" } : new[] { "YAXSHILASH", "BEZAK", "DVIGATEL", "USLUB" }, garageTab, true, 13);
        if (gt != garageTab) { garageTab = gt; Play(clickClip); }
        if (garageTab == styleTab) DrawStyleTab(R);
        else if (garageTab == engineTab) DrawEngineTab(R);
        else if (garageTab == 2) DrawTuning(R);
        else if (garageTab == 0)
        {
            for (int i = 0; i < 3; i++)
            {
                int lvl = Upg(m, i);
                var row = new Rect(R.x + 24, R.y + 82 + i * 96, R.width - 48, 84);
                Box(row, new Color(1f, 1f, 1f, 0.05f), 14);
                Text(new Rect(row.x + 16, row.y + 10, 200, 28), UpgNames[i], 21, Color.white, true, TextAnchor.MiddleLeft);
                string eff = lvl > 0 ? "+" + (UpgStep[i] * 100f * lvl).ToString("0.#") + "% " + Til.T(UpgDesc[i]) : UpgDesc[i];
                Text(new Rect(row.x + 16, row.y + 44, 200, 24), eff, 15, lvl > 0 ? GreenC : Muted, false, TextAnchor.MiddleLeft, false);
                for (int k = 0; k < UpgMax; k++)
                    Box(new Rect(row.x + 196 + k * 30, row.center.y - 7, 24, 14), k < lvl ? Gold : new Color(1f, 1f, 1f, 0.12f), 5);
                var btn = new Rect(row.xMax - 150, row.y + 18, 136, 48);
                if (lvl >= UpgMax) Button(btn, "MAKS", false, false, 18, 14f);
                else
                {
                    int cost = UpgCost(lvl);
                    bool can = save.coins >= cost;
                    if (Button(btn, "", true, can, 18, 14f)) BuyUpgrade(i);
                    DrawCoin(new Rect(btn.x + 16, btn.center.y - 10, 20, 20));
                    Text(new Rect(btn.x + 40, btn.y, btn.width - 48, btn.height), cost.ToString(), 20,
                         can ? new Color(0.16f, 0.11f, 0.02f) : new Color(1f, 0.62f, 0.58f), true, TextAnchor.MiddleCenter, false);
                }
            }
            Text(new Rect(R.x + 30, R.y + 392, R.width - 60, 60), "Har bir yaxshilash faqat shu mashinaga ta'sir qiladi.\nBezaklar (neon, nitro olovi) — BEZAK bo'limida.", 15, Muted, false, TextAnchor.MiddleCenter, false);
            Text(new Rect(R.x, R.y + 470, R.width, 26), Til.F("Eng yaxshi drift: {0} ochko", save.bestDrift), 17, new Color(1f, 0.6f, 0.9f), true);
        }
        else
        {
            // bo'yoq: kuzov, kapot yoki tom (ikki rangli bo'yoq)
            int pz = Segmented(new Rect(R.x + 60, R.y + 70, R.width - 120, 32), new[] { "Kuzov", "Kapot", "Tom" }, paintZone, true, 15);
            if (pz != paintZone) { paintZone = pz; Play(clickClip); }
            const int perRow = 7;
            float sw = 46f, sg = 14f;
            float sx0 = R.center.x - (perRow * sw + (perRow - 1) * sg) / 2f;
            int cur = paintZone == 0 ? PaintOf(m) : ZonePaint(m, paintZone);
            for (int i = -1; i < CarPaint.Palette.Length; i++)
            {
                int idx = i + 1;
                var sr = new Rect(sx0 + (idx % perRow) * (sw + sg), R.y + 110 + (idx / perRow) * (sw + 8), sw, sw);
                if (Button(sr, "", true, false, 16, sw / 2f)) { if (paintZone == 0) SetPaint(i); else SetZonePaint(paintZone, i); }
                var inner = new Rect(sr.x + 6, sr.y + 6, sw - 12, sw - 12);
                if (i < 0)
                {
                    Icon(inner, circleTex, paintZone == 0 ? CarColorOf(m) : PaintColorOf(m));
                    Text(inner, paintZone == 0 ? "Asl" : "=", 13, Color.white, true);
                }
                else
                {
                    if (i == GoldPaint) Icon(new Rect(sr.x - 8, sr.y - 8, sw + 16, sw + 16), glowTex, A(CarPaint.Palette[i], 0.35f + 0.25f * Mathf.Sin(Time.unscaledTime * 3f)));
                    Icon(inner, circleTex, CarPaint.Palette[i]);
                    if (i == GoldPaint && !GoldUnlocked) { EnsureGiftIcons(); Icon(new Rect(inner.center.x - 10, inner.center.y - 10, 20, 20), lockTex, new Color(0.2f, 0.12f, 0f, 0.9f)); }
                }
                if (i == cur) Outline(new Rect(sr.x - 4, sr.y - 4, sw + 8, sw + 8), Gold, 3f, (sw + 8) / 2f);
            }
            string curName = cur < 0 ? (paintZone == 0 ? "asl" : "kuzov rangida") : CarPaint.PaletteNames[cur];
            Text(new Rect(R.x, R.y + 218, R.width, 22), Til.F("{0}: {1}   •   bo'yash: {2} tanga", Til.T(paintZone == 0 ? "Kuzov" : paintZone == 1 ? "Kapot" : "Tom"), Til.T(curName), PaintCost), 14, Color.white, true);

            // neon (mashina tagidagi yorug'lik)
            Text(new Rect(R.x, R.y + 250, R.width, 22), Til.F("NEON   •   {0} tanga", NeonCost), 15, Muted, true);
            SwatchRow(R, R.y + 276, NeonColors, save.neonSel, SetNeon);
            // nitro olovi
            Text(new Rect(R.x, R.y + 350, R.width, 22), Til.F("NITRO OLOVI   •   {0} tanga", NitroColCost), 15, Muted, true);
            SwatchRow(R, R.y + 376, NitroColors, save.nitroSel, SetNitroColor);
            Text(new Rect(R.x + 30, R.y + 440, R.width - 60, 50), "Neon va nitro rangi barcha mashinalaringizda ishlaydi.", 15, Muted, false, TextAnchor.MiddleCenter, false);
        }

        if (msgTime > 0f)
        {
            float ma = Mathf.Clamp01(msgTime / 0.4f);
            var mr = new Rect(VW / 2 - 300, VH - Safe - 34, 600, 38);
            Box(mr, new Color(0.05f, 0.06f, 0.09f, 0.9f * ma), 19);
            Outline(mr, A(msgCol, 0.8f * ma), 2f, 19);
            Text(mr, msgText, 20, A(msgCol, ma), true);
        }
        else
        {
            Box(new Rect(VW / 2 - 330, VH - Safe - 30, 660, 32), new Color(0.03f, 0.04f, 0.07f, 0.75f), 16);
            Text(new Rect(0, VH - Safe - 30, VW, 32), "W / S — mashina   •   Esc — orqaga   •   Tangalar poyga, turnir va vaqt sinovida beriladi", 15, Muted);
        }
    }

    // ------------------------------------------------------------------ poyga HUD
    void StatPanel(Rect r, string title, string value, Color valueCol)
    {
        PanelBox(r, 14);
        Text(new Rect(r.x, r.y + 7, r.width, 16), title, 14, Muted, true, TextAnchor.MiddleCenter, false);
        Text(new Rect(r.x, r.y + 24, r.width, r.height - 28), value, 30, valueCol, true);
    }

    void DrawHud()
    {
        DrawSandstorm();
        DrawSeasonFx();
        DrawSpeedLines();
        DrawNameTags();
        var hc = Camera.main;
        if (hc != null && !hc.orthographic && save.camMode == 5 && player != null) DrawCockpit();
        var rank = Ranking();
        int place = rank.IndexOf(player) + 1;

        var tbl = new Rect(VW - Safe - 170, Safe + 76, 170, 0);
        if (freeRoam) DrawRoamHud();
        else if (missionActive) DrawMissionHud();
        else
        {
        StatPanel(new Rect(Safe, Safe, 140, 66), "AYLANA", $"{player.Lap(Laps)}/{Laps}", Color.white);
        if (mode == Mode.TimeTrial)
            StatPanel(new Rect(Safe + 150, Safe, 140, 66), "BU AYLANA", Fmt(Mathf.Max(0.0001f, state == State.Countdown ? 0f : raceTime - lapStart)), Color.white);
        else if (PoliceOn)
            StatPanel(new Rect(Safe + 150, Safe, 140, 66), "XAVF", Mathf.RoundToInt(heat * 100f) + "%", heat > 0.6f ? RedC : Color.white);
        else
            StatPanel(new Rect(Safe + 150, Safe, 140, 66), DriftOn ? "DRIFT O'RNI" : "O'RIN", $"{place}/{racers.Length}", PlaceColor(place));
        if (mode == Mode.Tournament && tourActive)
        {
            var tp = new Rect(Safe, Safe + 76, 290, 28);
            Box(tp, new Color(0.05f, 0.06f, 0.09f, 0.75f), 14);
            int myPts = tourPoints.TryGetValue(player, out var mp) ? mp : 0;
            Text(tp, Til.F("{0}-KUBOK  {1}/{2}   •   {3} ochko", save.cup + 1, tourRace + 1, tourTracks.Length, myPts), 15, Gold, true, TextAnchor.MiddleCenter, false);
        }
        var tRect = new Rect(VW / 2 - 130, Safe, 260, 66);
        StatPanel(tRect, "VAQT", Fmt(raceTime > 0 ? raceTime : 0.0001f), Color.white);
        var rec = new Rect(VW / 2 - 160, tRect.yMax + 8, 320, 26);
        Box(rec, new Color(0.05f, 0.06f, 0.09f, 0.7f), 13);
        Text(rec, Til.F("Rekord  {0}     Eng yaxshi aylana  {1}", Fmt(save.best[trackIndex]), Fmt(save.bestLap[trackIndex])), 14,
             new Color(0.7f, 0.92f, 0.72f), true, TextAnchor.MiddleCenter, false);

        // reyting jadvali (vaqt sinovida — aylanalar ro'yxati)
        tbl = new Rect(VW - Safe - 170, Safe + 76, 170, rank.Count * 27 + 10);
        if (mode == Mode.TimeTrial)
        {
            tbl = new Rect(VW - Safe - 170, Safe + 76, 170, Laps * 27 + 10);
            PanelBox(tbl, 12, 0.85f);
            float bestRun = lapTimes.Count > 0 ? lapTimes.Min() : 0f;
            for (int i = 0; i < Laps; i++)
            {
                var row = new Rect(tbl.x + 5, tbl.y + 5 + i * 27, tbl.width - 10, 26);
                bool done = i < lapTimes.Count, cur = i == lapTimes.Count;
                if (cur) Box(row, new Color(1f, 1f, 1f, 0.07f), 9);
                Text(new Rect(row.x + 8, row.y, 60, row.height), Til.F("{0}-aylana", i + 1), 14, Muted, false, TextAnchor.MiddleLeft, false);
                string tx = done ? Fmt(lapTimes[i]) : cur && state == State.Race ? Fmt(Mathf.Max(0.0001f, raceTime - lapStart)) : "—";
                Text(new Rect(row.x + 70, row.y, row.width - 78, row.height), tx, 15,
                     done && lapTimes[i] <= bestRun ? GreenC : Color.white, done, TextAnchor.MiddleRight, false);
            }
        }
        else if (PoliceOn)
        {
            DrawPoliceHud(tbl);
            tbl = new Rect(VW - Safe - 230, Safe + 76, 230, 104);
        }
        else
        {
        if (DriftOn) tbl.width = 230;
        if (DriftOn) tbl.x = VW - Safe - 230;
        float fa = CarsBehind(tbl) ? 0.3f : 0.85f;   // mashina panel ostida bo'lsa shaffof bo'ladi
        PanelBox(tbl, 12, fa);
        for (int i = 0; i < rank.Count; i++)
        {
            var c = rank[i];
            var row = new Rect(tbl.x + 5, tbl.y + 5 + i * 27, tbl.width - 10, 26);
            if (c == player) Box(row, new Color(Gold.r, Gold.g, Gold.b, 0.2f * fa), 9);
            Text(new Rect(row.x + 4, row.y, 20, row.height), (i + 1).ToString(), 15, A(PlaceColor(i + 1), fa), true);
            Icon(new Rect(row.x + 28, row.center.y - 5, 10, 10), circleTex, A(CarColor(c), fa));
            Text(new Rect(row.x + 46, row.y, 100, row.height), c.carName, 15, A(c == player ? Gold : Color.white, fa),
                 c == player, TextAnchor.MiddleLeft);
            if (DriftOn) Text(new Rect(row.xMax - 80, row.y, 76, row.height), DriftScore(c).ToString(), 15, A(new Color(1f, 0.6f, 0.9f), fa), true, TextAnchor.MiddleRight, false);
            else if (c.finished) Icon(new Rect(row.xMax - 20, row.center.y - 8, 16, 16), starTex, A(Gold, fa));
        }
        }

        }
        DrawEnduranceHud();
        DrawSpeedCamPopup();
        DrawSlowMoHud();

        if (state == State.Race || state == State.Countdown)
        {
            if (Button(PauseBtn, "", true, false, 22, 16f))
                Pause();
            Box(new Rect(PauseBtn.center.x - 9, PauseBtn.center.y - 11, 6, 22), Color.white, 2);
            Box(new Rect(PauseBtn.center.x + 3, PauseBtn.center.y - 11, 6, 22), Color.white, 2);
            if (Button(CamBtn, "", true, false, 22, 16f)) CycleCamera();
            var cb = CamBtn.center;
            Box(new Rect(cb.x - 7, cb.y - 14, 14, 6), Color.white, 2);
            Box(new Rect(cb.x - 16, cb.y - 10, 32, 22), Color.white, 5);
            Icon(new Rect(cb.x - 8, cb.y - 7, 16, 16), circleTex, new Color(0.17f, 0.2f, 0.29f));
            Icon(new Rect(cb.x - 4, cb.y - 3, 8, 8), circleTex, Color.white);
        }
        if (save.camMode != 0 && save.minimapOn) DrawMinimap(new Rect(VW - Safe - 210, tbl.yMax + 10, 210, 124));

        DrawSpeed();
        DrawPlayerMarker();

        if (save.touch && (state == State.Race || state == State.Countdown))
        {
            if (!save.tilt)
            {
                DrawRoundTouch(TLeft, "left", true);
                DrawRoundTouch(TRight, "right", false);
            }
            DrawPedal(TBrake, "brake", "TORMOZ", RedC);
            DrawPedal(TGas, "gas", "GAZ", GreenC);
            DrawNitroTouch(TNitro);
        }
        DrawDriftHud();
    }

    void DrawNitroTouch(Rect r)
    {
        bool on = held.Contains("nitro") || player.nitroOn;
        var c = on ? r : new Rect(r.x + 4, r.y + 4, r.width - 8, r.height - 8);
        var nc = new Color(0.25f, 0.75f, 1f);
        Icon(new Rect(c.x, c.y + 4, c.width, c.height), circleTex, new Color(0, 0, 0, 0.25f));
        Icon(c, circleTex, new Color(nc.r, nc.g, nc.b, on ? 0.7f : 0.3f));
        GUI.DrawTexture(c, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1f, 1f, 1f, 0.55f), 2f, c.width / 2f);
        Text(new Rect(c.x, c.y + c.height * 0.3f, c.width, 26), "NITRO", 19, Color.white, true);
        var b = new Rect(c.x + 22, c.y + c.height * 0.62f, c.width - 44, 8);
        Box(b, new Color(0f, 0f, 0f, 0.35f), 4);
        Box(new Rect(b.x, b.y, Mathf.Max(6f, b.width * player.nitro), b.height), Color.white, 4);
    }

    /// <summary>Mini-xarita: trassa chizig'i va mashinalar (shimol tepada).</summary>
    void DrawMinimap(Rect r)
    {
        PanelBox(r, 14, 0.85f);
        var inner = new Rect(r.x + 8, r.y + 8, r.width - 16, r.height - 16);
        float sc = Mathf.Min(inner.width / 12.8f, inner.height / 7.2f);
        Vector2 Map(Vector2 w) => new Vector2(inner.center.x + w.x * sc, inner.center.y - w.y * sc);
        var pts = track.points;
        for (int i = 0; i < pts.Count; i += 2)
        {
            var m = Map(pts[i]);
            Icon(new Rect(m.x - 3.5f, m.y - 3.5f, 7f, 7f), circleTex, new Color(0.75f, 0.78f, 0.85f, 0.9f));
        }
        var st = Map(pts[0]);
        Box(new Rect(st.x - 2, st.y - 6, 4, 12), Color.white, 1);
        foreach (var c in racers)
        {
            if (c == player) continue;
            var m = Map(c.transform.position);
            Icon(new Rect(m.x - 5, m.y - 5, 10, 10), circleTex, CarColor(c));
        }
        if (ghostGo != null && ghostGo.activeSelf)
        {
            var gm = Map(ghostGo.transform.position);
            Icon(new Rect(gm.x - 5, gm.y - 5, 10, 10), circleTex, new Color(0.85f, 0.9f, 1f, 0.7f));
        }
        if (MissionMapTarget(out var mtp, out var mtc))
        {
            var mm = Map(mtp);
            float ps = 14f + 4f * Mathf.Sin(Time.unscaledTime * 6f);
            Icon(new Rect(mm.x - ps / 2f, mm.y - ps / 2f, ps, ps), circleTex, A(mtc, 0.5f));
            Icon(new Rect(mm.x - 5, mm.y - 5, 10, 10), circleTex, mtc);
        }
        var pm = Map(player.transform.position);
        Icon(new Rect(pm.x - 8, pm.y - 8, 16, 16), circleTex, Gold);
        Icon(new Rect(pm.x - 5, pm.y - 5, 10, 10), circleTex, CarColor(player));
    }

    static Color A(Color c, float a) { c.a *= a; return c; }

    /// <summary>Kabina ko'rinishi: old ustunlar, asboblar paneli va buriladigan rul.</summary>
    void DrawCockpit()
    {
        var old = GUI.matrix;
        var pillar = new Color(0.05f, 0.05f, 0.06f, 0.98f);
        // chap va o'ng old ustunlar (oyna romi)
        GUI.matrix = old * Matrix4x4.TRS(new Vector3(0f, VH, 0f), Quaternion.Euler(0f, 0f, 13f), Vector3.one);
        Box(new Rect(-60f, -VH - 200f, 95f, VH + 260f), pillar, 0f);
        GUI.matrix = old * Matrix4x4.TRS(new Vector3(VW, VH, 0f), Quaternion.Euler(0f, 0f, -13f), Vector3.one);
        Box(new Rect(-35f, -VH - 200f, 95f, VH + 260f), pillar, 0f);
        GUI.matrix = old;

        // asboblar paneli
        Box(new Rect(-80f, VH - 128f, VW + 160f, 260f), new Color(0.07f, 0.07f, 0.085f, 0.98f), 70f);
        Box(new Rect(-80f, VH - 128f, VW + 160f, 6f), new Color(1f, 1f, 1f, 0.06f), 3f);
        // tezlik va aylanish o'lchagichlari (rul yonida)
        float k = Mathf.Clamp01(Mathf.Abs(player.speed) / (CarController.MaxSpeed * CarController.NitroBoost));
        DrawGauge(new Vector2(VW / 2f - 330f, VH - 62f), 52f, k, "km/soat");
        float rpmK = Mathf.Clamp01(Mathf.Abs(player.speed) / (CarController.MaxSpeed * player.topMul));
        float rpm = (rpmK * 5f) % 1f;
        DrawGauge(new Vector2(VW / 2f + 330f, VH - 62f), 52f, player.throttling ? Mathf.Max(0.15f, rpm) : rpm * 0.6f, "x1000");

        // rul (o'yinchi burgan tomonga buriladi)
        float ang = wheelVis * 110f;
        var c = new Vector2(VW / 2f, VH + 40f);
        GUI.matrix = old * Matrix4x4.TRS(new Vector3(c.x, c.y, 0f), Quaternion.Euler(0f, 0f, ang), Vector3.one);
        var wr = new Rect(-240f, -240f, 480f, 480f);
        Icon(new Rect(wr.x, wr.y + 8f, wr.width, wr.height), wheelTex, new Color(0f, 0f, 0f, 0.45f));
        Icon(wr, wheelTex, new Color(0.14f, 0.14f, 0.16f));
        Box(new Rect(-7f, -240f, 14f, 30f), new Color(0.9f, 0.2f, 0.18f), 3f);           // tepa belgisi
        Icon(new Rect(-24f, -24f, 48f, 48f), circleTex, new Color(0.3f, 0.3f, 0.34f));   // markaz
        Icon(new Rect(-10f, -10f, 20f, 20f), circleTex, Gold);
        GUI.matrix = old;
        DrawCockpitExtras();
    }

    void DrawGauge(Vector2 c, float r, float k, string label)
    {
        Icon(new Rect(c.x - r, c.y - r, 2 * r, 2 * r), circleTex, new Color(0.13f, 0.13f, 0.15f));
        Icon(new Rect(c.x - r + 4, c.y - r + 4, 2 * r - 8, 2 * r - 8), circleTex, new Color(0.03f, 0.03f, 0.04f));
        for (int i = 0; i <= 10; i++)
        {
            float a = Mathf.Lerp(-225f, 45f, i / 10f) * Mathf.Deg2Rad;
            var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (r - 11f);
            Box(new Rect(p.x - 2f, p.y - 2f, 4f, 4f), i >= 8 ? RedC : new Color(0.85f, 0.85f, 0.9f), 2f);
        }
        float na = Mathf.Lerp(-225f, 45f, Mathf.Clamp01(k));
        var old = GUI.matrix;
        GUI.matrix = old * Matrix4x4.TRS(new Vector3(c.x, c.y, 0f), Quaternion.Euler(0f, 0f, na), Vector3.one);
        Box(new Rect(0f, -2f, r - 14f, 4f), new Color(1f, 0.45f, 0.2f), 2f);
        GUI.matrix = old;
        Icon(new Rect(c.x - 6, c.y - 6, 12, 12), circleTex, new Color(0.7f, 0.7f, 0.75f));
        Text(new Rect(c.x - r, c.y + 14, 2 * r, 18), label, 12, Muted, false, TextAnchor.MiddleCenter, false);
    }

    /// <summary>Biror mashina shu ekran hududi ostida turibdimi.</summary>
    bool CarsBehind(Rect r)
    {
        var cam = Camera.main;
        if (cam == null) return false;
        var big = new Rect(r.x - 20, r.y - 20, r.width + 40, r.height + 40);
        foreach (var c in racers)
            if (big.Contains(ScreenToVirtual(cam.WorldToScreenPoint(c.transform.position)))) return true;
        return false;
    }

    void DrawSpeed()
    {
        float k = Mathf.Clamp01(Mathf.Abs(player.speed) / CarController.MaxSpeed);
        int kmh = (int)(Mathf.Abs(player.speed) * 60f * (save.mph ? 0.621f : 1f));
        var r = new Rect(VW / 2 - 120, VH - Safe - 122, 240, 122);
        PanelBox(r, 18, 0.9f);
        Text(new Rect(r.x, r.y + 4, r.width, 50), kmh.ToString(), 46, player.nitroOn ? new Color(0.55f, 0.88f, 1f) : Color.white, true);
        Text(new Rect(r.x, r.y + 50, r.width, 18), save.mph ? "mph" : "km/soat", 14, Muted, true, TextAnchor.MiddleCenter, false);

        // nitro baki
        var nb = new Rect(r.x + 70, r.y + 98, r.width - 88, 12);
        Text(new Rect(r.x + 18, nb.y - 5, 50, 22), "NITRO", 13, player.nitroOn ? new Color(0.55f, 0.88f, 1f) : Muted, true, TextAnchor.MiddleLeft, false);
        Box(nb, new Color(1f, 1f, 1f, 0.1f), 6);
        var nc = player.nitroOn ? Color.Lerp(new Color(0.4f, 0.85f, 1f), Color.white, Mathf.PingPong(Time.unscaledTime * 6f, 1f) * 0.5f)
                                : new Color(0.25f, 0.7f, 1f, player.nitro > 0.55f ? 1f : 0.7f);
        Box(new Rect(nb.x, nb.y, Mathf.Max(8f, nb.width * player.nitro), nb.height), nc, 6);
        const int seg = 16;
        float gap = 3f, bw = (r.width - 36 - gap * (seg - 1)) / seg;
        for (int i = 0; i < seg; i++)
        {
            float t = i / (float)(seg - 1);
            Color c = t < 0.5f ? Color.Lerp(GreenC, Gold, t * 2f) : Color.Lerp(Gold, RedC, (t - 0.5f) * 2f);
            bool lit = (i + 0.5f) / seg <= k;
            if (!lit) c = new Color(1f, 1f, 1f, 0.1f);
            Box(new Rect(r.x + 18 + i * (bw + gap), r.y + 74, bw, 10), c, 3);
        }

        // shikastlanish
        if (save.damageOn && player.damage > 0.02f)
        {
            var dr = new Rect(r.xMax + 10, r.yMax - 46, 126, 42);
            PanelBox(dr, 14, 0.9f);
            Color dc = Color.Lerp(Gold, RedC, player.damage);
            Text(new Rect(dr.x, dr.y + 4, dr.width, 14), "SHIKAST", 12, Muted, true, TextAnchor.MiddleCenter, false);
            var db = new Rect(dr.x + 14, dr.y + 24, dr.width - 28, 8);
            Box(db, new Color(1f, 1f, 1f, 0.1f), 4);
            Box(new Rect(db.x, db.y, Mathf.Max(6f, db.width * player.damage), db.height), dc, 4);
        }
    }

    void DrawPlayerMarker()
    {
        bool show = state == State.Countdown || (state == State.Race && raceTime < 3f);
        var cam = Camera.main;
        if (!show || cam == null || player == null || !cam.orthographic) return;   // 3D'da mashina o'zi ko'rinib turadi
        Vector3 sp = cam.WorldToScreenPoint(player.transform.position);
        Vector2 v = ScreenToVirtual(sp);
        float bob = Mathf.Sin(Time.unscaledTime * 6f) * 3f;
        var tag = new Rect(v.x - 26, v.y - 62 + bob, 52, 24);
        if (tag.y < Safe + 72 || v.x < 0 || v.x > VW || v.y > VH) return;
        Box(tag, Gold, 12);
        Text(tag, "SIZ", 15, new Color(0.16f, 0.11f, 0.02f), true, TextAnchor.MiddleCenter, false);
        var tri = new Rect(v.x - 8, tag.yMax - 2, 16, 14);
        Icon(tri, triDownTex, Gold);
    }

    void DrawRoundTouch(Rect r, string key, bool left)
    {
        bool on = held.Contains(key);
        var c = on ? r : new Rect(r.x + 4, r.y + 4, r.width - 8, r.height - 8);
        Icon(new Rect(c.x, c.y + 4, c.width, c.height), circleTex, new Color(0, 0, 0, 0.25f));
        Icon(c, circleTex, new Color(1f, 1f, 1f, on ? 0.5f : 0.2f));
        GUI.DrawTexture(c, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1f, 1f, 1f, 0.5f), 2f, c.width / 2f);
        Icon(new Rect(c.center.x - 26 + (left ? -3 : 3), c.center.y - 26, 52, 52), triTex, new Color(1f, 1f, 1f, on ? 1f : 0.85f), left);
    }

    void DrawPedal(Rect r, string key, string label, Color col)
    {
        bool on = held.Contains(key);
        var c = on ? r : new Rect(r.x + 4, r.y + 4, r.width - 8, r.height - 8);
        Box(new Rect(c.x, c.y + 5, c.width, c.height), new Color(0, 0, 0, 0.25f), 24);
        Box(c, new Color(col.r, col.g, col.b, on ? 0.75f : 0.35f), 24);
        for (int i = 0; i < 3; i++)   // pedal rifleri
            Box(new Rect(c.x + 22, c.y + 22 + i * 14, c.width - 44, 6), new Color(1f, 1f, 1f, on ? 0.35f : 0.2f), 3);
        Outline(c, new Color(1f, 1f, 1f, on ? 0.8f : 0.45f), 2f, 24);
        Text(new Rect(c.x, c.yMax - 46, c.width, 34), label, 22, Color.white, true);
    }

    void DrawCountdown()
    {
        int n = Mathf.Clamp((int)countdown + 1, 1, 3);
        var panel = new Rect(VW / 2 - 120, 140, 240, 84);
        PanelBox(panel, 42);
        for (int i = 0; i < 3; i++)
        {
            bool lit = i < 4 - n;
            var l = new Rect(panel.x + 24 + i * 68, panel.y + 14, 56, 56);
            Icon(l, circleTex, new Color(0.15f, 0.15f, 0.18f));
            if (lit)
            {
                Icon(new Rect(l.x - 6, l.y - 6, l.width + 12, l.height + 12), circleTex, new Color(RedC.r, RedC.g, RedC.b, 0.25f));
                Icon(new Rect(l.x + 4, l.y + 4, l.width - 8, l.height - 8), circleTex, RedC);
            }
        }
        Pop(n.ToString(), countdown - Mathf.Floor(countdown), 150, Gold);
    }

    // ------------------------------------------------------------------ pauza va natija
    void DrawPause()
    {
        Overlay(0.62f);
        var p = new Rect(VW / 2 - 240, 120, 480, 520);
        PanelBox(p, 24);
        Text(new Rect(p.x, p.y + 22, p.width, 70), "PAUZA", 60, Color.white, true);
        Box(new Rect(p.center.x - 50, p.y + 94, 100, 4), Gold, 2);
        if (Button(new Rect(p.x + 40, p.y + 124, p.width - 80, 70), "Davom etish", true, true, 28)) state = pausedFrom;
        if (Button(new Rect(p.x + 40, p.y + 210, p.width - 80, 58), "Qayta boshlash", true, false, 24)) StartRace(trackIndex);
        if (Button(new Rect(p.x + 40, p.y + 282, p.width - 80, 58), "Foto rejimi", true, false, 24)) { EnterPhoto(); return; }
        if (Button(new Rect(p.x + 40, p.y + 354, p.width - 80, 58), "Bosh menyu", true, false, 24)) GoMenu();
        float tw = (p.width - 80 - 8) / 3f;
        if (Toggle(new Rect(p.x + 40, p.y + 434, tw, 52), "Ovoz", save.sound)) { save.sound = !save.sound; WriteSave(); }
        if (Toggle(new Rect(p.x + 40 + tw + 4, p.y + 434, tw, 52), "Musiqa", save.music)) { save.music = !save.music; WriteSave(); }
        if (Button(new Rect(p.x + 40 + 2 * (tw + 4), p.y + 434, tw, 52), CamNames[save.camMode], true, false, 14, 14f)) CycleCamera();
    }

    void DrawResult()
    {
        if (twoPlayerRace) { DrawResult2P(); return; }
        if (weeklyActive) { DrawResultWeekly(); return; }
        if (bossActive) { DrawResultBoss(); return; }
        if (missionActive) { DrawResultMission(); return; }
        if (mode == Mode.TimeTrial) { DrawResultTT(); return; }
        if (CareerActive) { DrawResultCareer(); return; }
        if (PoliceOn) { DrawResultPolice(); return; }
        if (DriftOn) { DrawResultDrift(); return; }
        if (mode == Mode.Tournament && tourActive) { DrawResultTour(); return; }
        Overlay(0.66f);
        var r = result;
        var p = new Rect(VW / 2 - 320, 56, 640, 612);
        PanelBox(p, 26);
        Outline(p, new Color(r.win ? Gold.r : RedC.r, r.win ? Gold.g : RedC.g, r.win ? Gold.b : RedC.b, 0.7f), 2.5f, 26);
        DrawCoinGain(p);

        if (r.win)
        {
            Stars(new Rect(p.x, p.y + 20, p.width, 34), 3, 3, 30);
            Text(new Rect(p.x, p.y + 52, p.width, 84), "G'ALABA!", 72, Gold, true);
        }
        else Text(new Rect(p.x, p.y + 30, p.width, 100), "MAG'LUBIYAT", 64, RedC, true);
        Text(new Rect(p.x, p.y + 136, p.width, 34), Til.F("Siz {0}-o'rinni egalladingiz", r.place), 26, Color.white, true);

        float by = p.y + 178;
        if (r.record || !string.IsNullOrEmpty(r.unlocked))
        {
            string badge = r.record ? Til.T("Yangi rekord!") : "";
            if (!string.IsNullOrEmpty(r.unlocked)) badge += (badge.Length > 0 ? "   •   " : "") + Til.F("Ochildi: {0}", Til.T(r.unlocked));
            var b = new Rect(p.x + 70, by, p.width - 140, 32);
            Box(b, new Color(GreenC.r, GreenC.g, GreenC.b, 0.2f), 16);
            Text(b, badge, 19, new Color(0.6f, 1f, 0.68f), true);
            by += 42;
        }

        // natijalar jadvali
        var rank = Ranking();
        for (int i = 0; i < rank.Count; i++)
        {
            var c = rank[i];
            var row = new Rect(p.x + 50, by + i * 44, p.width - 100, 40);
            Box(row, c == player ? new Color(Gold.r, Gold.g, Gold.b, 0.2f) : new Color(1f, 1f, 1f, 0.05f), 12);
            var badgeR = new Rect(row.x + 10, row.center.y - 14, 28, 28);
            Icon(badgeR, circleTex, PlaceColor(i + 1));
            Text(badgeR, (i + 1).ToString(), 16, new Color(0.1f, 0.1f, 0.12f), true, TextAnchor.MiddleCenter, false);
            Icon(new Rect(row.x + 52, row.center.y - 7, 14, 14), circleTex, CarColor(c));
            Text(new Rect(row.x + 76, row.y, 200, row.height), c.carName, 20, c == player ? Gold : Color.white, true, TextAnchor.MiddleLeft);
            string time = c.finished ? Fmt(c.finishTime) : eliminated.Contains(c) ? Til.T("Chiqib ketdi") : Til.F("{0}/{1} aylana", c.Lap(Laps), Laps);
            Text(new Rect(row.xMax - 180, row.y, 166, row.height), time, 19, c.finished ? Color.white : Muted, c.finished, TextAnchor.MiddleRight);
        }
        Text(new Rect(p.x, by + rank.Count * 44 + 2, p.width, 26),
             Til.F("Rekord: {0}     Eng yaxshi aylana: {1}", Fmt(save.best[trackIndex]), Fmt(save.bestLap[trackIndex])), 17, Muted, true, TextAnchor.MiddleCenter, false);
        if (r.drift > 0)
            Text(new Rect(p.x, by + rank.Count * 44 + 30, p.width, 26),
                 Til.F("Drift: {0} ochko (+{1} tanga)", r.drift, r.driftCoins) + (r.driftRecord ? "   •   " + Til.T("Yangi drift rekordi!") : ""), 17,
                 new Color(1f, 0.6f, 0.9f), true, TextAnchor.MiddleCenter, false);

        float y1 = p.yMax - 138, y2 = p.yMax - 66;
        if (r.win && !missionRace && trackIndex + 1 < BuiltinTracks)
        {
            if (Button(new Rect(p.x + 50, y1, p.width - 100, 62), "Keyingi trassa", true, true, 28))
            {
                selected = trackIndex + 1;
                StartRace(selected);
                return;
            }
            if (Button(new Rect(p.x + 50, y2, (p.width - 112) / 2f, 52), "Qayta poyga", true, false, 22)) StartRace(trackIndex);
            else if (Button(new Rect(p.center.x + 6, y2, (p.width - 112) / 2f, 52), "Bosh menyu", true, false, 22)) GoMenu();
        }
        else
        {
            if (Button(new Rect(p.x + 50, y1, p.width - 100, 62), "Qayta poyga", true, true, 28)) StartRace(trackIndex);
            else if (Button(new Rect(p.x + 50, y2, p.width - 100, 52), "Bosh menyu", true, false, 22)) GoMenu();
        }
    }

    /// <summary>Vaqt sinovi natijasi: aylanalar, eng yaxshisi, rekord.</summary>
    void DrawResultTT()
    {
        Overlay(0.66f);
        var r = result;
        var p = new Rect(VW / 2 - 300, 70, 600, 580);
        PanelBox(p, 26);
        Outline(p, new Color(0.4f, 0.8f, 1f, 0.7f), 2.5f, 26);
        DrawCoinGain(p);
        Text(new Rect(p.x, p.y + 22, p.width, 60), "VAQT SINOVI", 50, new Color(0.55f, 0.88f, 1f), true);
        Text(new Rect(p.x, p.y + 82, p.width, 30), tracks[trackIndex].trackName, 22, Muted, true);
        Text(new Rect(p.x, p.y + 116, p.width, 60), Fmt(r.time), 52, Color.white, true);
        float by = p.y + 186;
        if (r.record)
        {
            var b = new Rect(p.x + 120, by, p.width - 240, 32);
            Box(b, new Color(GreenC.r, GreenC.g, GreenC.b, 0.2f), 16);
            Text(b, "Yangi rekord!", 19, new Color(0.6f, 1f, 0.68f), true);
            by += 42;
        }
        float bestRun = lapTimes.Count > 0 ? lapTimes.Min() : 0f;
        for (int i = 0; i < lapTimes.Count; i++)
        {
            var row = new Rect(p.x + 70, by + i * 44, p.width - 140, 40);
            bool best = lapTimes[i] <= bestRun;
            Box(row, best ? new Color(GreenC.r, GreenC.g, GreenC.b, 0.16f) : new Color(1f, 1f, 1f, 0.05f), 12);
            Text(new Rect(row.x + 20, row.y, 200, row.height), Til.F("{0}-aylana", i + 1), 20, Color.white, true, TextAnchor.MiddleLeft);
            Text(new Rect(row.xMax - 220, row.y, 200, row.height), Fmt(lapTimes[i]) + (best ? "   " + Til.T("eng yaxshi") : ""), 20, best ? GreenC : Color.white, true, TextAnchor.MiddleRight);
        }
        Text(new Rect(p.x, by + lapTimes.Count * 44 + 6, p.width, 26),
             Til.F("Rekord: {0}     Eng yaxshi aylana: {1}", Fmt(save.best[trackIndex]), Fmt(save.bestLap[trackIndex])), 17, Muted, true, TextAnchor.MiddleCenter, false);
        if (Button(new Rect(p.x + 50, p.yMax - 138, p.width - 100, 62), "Yana urinish", true, true, 28)) { StartRace(trackIndex); return; }
        if (Button(new Rect(p.x + 50, p.yMax - 66, p.width - 100, 52), "Bosh menyu", true, false, 22)) GoMenu();
    }

    /// <summary>Turnir: shu poyga natijasi + umumiy ochkolar; oxirida — kubok.</summary>
    void DrawResultTour()
    {
        Overlay(0.66f);
        var r = result;
        var p = new Rect(VW / 2 - 330, 50, 660, 628);
        PanelBox(p, 26);
        Outline(p, new Color(Gold.r, Gold.g, Gold.b, 0.75f), 2.5f, 26);
        DrawCoinGain(p);
        var standing = TourStanding();
        int myPlace = standing.IndexOf(player) + 1;
        float by;
        if (tourFinal)
        {
            // kubok
            var cupCol = PlaceColor(myPlace);
            var c = new Vector2(p.center.x, p.y + 70);
            Box(new Rect(c.x - 34, c.y - 40, 68, 52), cupCol, 26);
            Box(new Rect(c.x - 34, c.y - 40, 68, 18), cupCol, 6);
            Icon(new Rect(c.x - 52, c.y - 34, 30, 30), circleTex, cupCol);
            Icon(new Rect(c.x + 22, c.y - 34, 30, 30), circleTex, cupCol);
            Icon(new Rect(c.x - 44, c.y - 26, 14, 14), circleTex, new Color(0.07f, 0.08f, 0.12f));
            Icon(new Rect(c.x + 30, c.y - 26, 14, 14), circleTex, new Color(0.07f, 0.08f, 0.12f));
            Box(new Rect(c.x - 8, c.y + 10, 16, 18), cupCol, 3);
            Box(new Rect(c.x - 26, c.y + 26, 52, 12), cupCol, 4);
            Text(new Rect(c.x - 30, c.y - 34, 60, 34), myPlace.ToString(), 24, new Color(0.1f, 0.08f, 0.02f), true, TextAnchor.MiddleCenter, false);
            Text(new Rect(p.x, p.y + 116, p.width, 60), myPlace == 1 ? "TURNIR G'OLIBI!" : "TURNIR YAKUNI", 46, myPlace == 1 ? Gold : Color.white, true);
            Text(new Rect(p.x, p.y + 170, p.width, 30), Til.F("Siz umumiy hisobda {0}-o'rindasiz", myPlace), 22, Muted, true);
            by = p.y + 212;
        }
        else
        {
            Text(new Rect(p.x, p.y + 20, p.width, 56), Til.F("{0}-POYGA NATIJASI", tourRace + 1), 44, Gold, true);
            Text(new Rect(p.x, p.y + 76, p.width, 30), Til.F("{0}   •   Siz {1}-o'rin", Til.T(tracks[trackIndex].trackName), r.place), 22, Color.white, true);
            by = p.y + 120;
        }
        // jadval: o'rin, nom, shu poyga ochkosi, jami
        Text(new Rect(p.x + 330, by, 120, 22), "Poyga", 14, Muted, true, TextAnchor.MiddleCenter, false);
        Text(new Rect(p.x + 460, by, 140, 22), "Jami ochko", 14, Muted, true, TextAnchor.MiddleCenter, false);
        by += 26;
        for (int i = 0; i < standing.Count; i++)
        {
            var c = standing[i];
            var row = new Rect(p.x + 40, by + i * 46, p.width - 80, 42);
            Box(row, c == player ? new Color(Gold.r, Gold.g, Gold.b, 0.2f) : new Color(1f, 1f, 1f, 0.05f), 12);
            var badgeR = new Rect(row.x + 10, row.center.y - 14, 28, 28);
            Icon(badgeR, circleTex, PlaceColor(i + 1));
            Text(badgeR, (i + 1).ToString(), 16, new Color(0.1f, 0.1f, 0.12f), true, TextAnchor.MiddleCenter, false);
            Icon(new Rect(row.x + 52, row.center.y - 7, 14, 14), circleTex, CarColor(c));
            Text(new Rect(row.x + 76, row.y, 200, row.height), c.carName, 20, c == player ? Gold : Color.white, true, TextAnchor.MiddleLeft);
            int rp = racePoints.TryGetValue(c, out var v1) ? v1 : 0;
            int tp = tourPoints.TryGetValue(c, out var v2) ? v2 : 0;
            Text(new Rect(p.x + 330, row.y, 120, row.height), "+" + rp, 19, GreenC, true);
            Text(new Rect(p.x + 460, row.y, 140, row.height), tp.ToString(), 22, Color.white, true);
        }
        if (tourFinal && myPlace == 1)
        {
            var bb = new Rect(p.x + 50, p.yMax - 210, p.width - 100, 62);
            Icon(new Rect(bb.x - 30, bb.y - 20, bb.width + 60, bb.height + 40), glowTex, A(RedC, 0.3f + 0.15f * Mathf.Sin(Time.unscaledTime * 4f)));
            if (Button(bb, Til.F("BOSS POYGASI: {0}", BossOf(save.cup).name), true, true, 24)) { StartBoss(save.cup); return; }
        }
        string main = tourFinal ? "Yangi turnir" : Til.F("{0}-poyga: {1}", tourRace + 2, Til.T(tracks[tourTracks[Mathf.Min(tourRace + 1, tourTracks.Length - 1)]].trackName));
        if (Button(new Rect(p.x + 50, p.yMax - 138, p.width - 100, 62), main, true, true, 26)) { ResultPrimary(); return; }
        if (Button(new Rect(p.x + 50, p.yMax - 66, p.width - 100, 52), "Bosh menyu", true, false, 22)) GoMenu();
    }
}
