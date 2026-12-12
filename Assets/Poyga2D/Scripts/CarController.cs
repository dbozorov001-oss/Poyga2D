using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mashina fizikasi (soddalashtirilgan arkada modeli) va AI haydovchi.
/// O'yinchi mashinasi buyruqlarni RaceManager orqali oladi.
/// </summary>
public class CarController : MonoBehaviour
{
    public const float MaxSpeed = 3.6f;   // birlik/s (trassada)
    public const float OffSpeed = 1.4f;   // o'tloqda
    public const float Accel = 2.5f;
    public const float Brake = 5.2f;
    public const float Reverse = 1.1f;
    public const float Coast = 1.1f;
    public const float Turn = 3.3f;       // rad/s
    public const float Radius = 0.14f;    // to'qnashuv radiusi
    public const float BodyHalfWidth = 0.115f;   // to'siq bilan to'qnashuv: mashina yarim eni
    public const float BodyHalfLength = 0.09f;   // old/orqa tekshiruv nuqtalari (markazdan)
    public const float WallBounce = 0.25f;       // to'siqdan qaytish koeffitsienti
    public const float WallFriction = 0.86f;     // to'siq bo'ylab sirpanishda tezlik saqlanishi
    public const float NitroBoost = 1.3f;        // nitro paytida maksimal tezlik koeffitsienti
    public const float NitroAccel = 1.8f;        // nitro paytida tezlanish koeffitsienti
    public const float NitroDrain = 0.33f;       // sekundiga sarf (to'la bak ~3 s)
    public const float NitroRefill = 0.055f;     // sekundiga to'lish (~18 s)

    /// <summary>Mashina to'siqqa urilganda (mashina, urilish kuchi birlik/s).</summary>
    public static event System.Action<CarController, float> WallHit;

    [Header("Mashina")]
    public string carName = "Mashina";
    public bool isPlayer;
    [Range(0.5f, 1.2f)] public float skill = 1f;
    [Tooltip("AI: burilishda fizik chegaraning qancha qismidan foydalanadi (1 = chegarada)")]
    [Range(0.7f, 1f)] public float cornerMargin = 0.88f;

    [Header("Mashina modeli (menyuda tanlanadi)")]
    public float topMul = 1f;     // maksimal tezlik
    public float accelMul = 1f;   // tezlanish
    public float turnMul = 1f;    // boshqaruv (burilish)
    [System.NonSerialized] public bool useNitro = true;   // AI nitrodan foydalanadimi

    [Header("Holat (o'yin vaqtida)")]
    public float speed;
    public float total;
    public bool finished;
    public float finishTime;
    public bool onTrack = true;

    [System.NonSerialized] public float angle;
    [System.NonSerialized] public float nitro = 0.5f;     // 0..1
    [System.NonSerialized] public bool nitroOn;
    [System.NonSerialized] public bool sportExhaust;   // tyuning: sport chiqindi quvuri (gazni qo'yib yuborganda quvurdan olov otiladi)
    [System.NonSerialized] public bool aiWantNitro;
    /// <summary>Politsiya rejimi: AI shu mashinani quvadi (yonidan o'tib ketmaydi, unga qarab yo'l chizig'ini tanlaydi).</summary>
    [System.NonSerialized] public CarController chaseTarget;
    /// <summary>Raqib xarakteri: 0 — tajovuzkor (o'yinchini aylanib o'tmaydi, yopishib quvadi), 1 — ehtiyotkor, 2 — yo'l to'suvchi, -1 — oddiy.</summary>
    [System.NonSerialized] public int persona = -1;
    [System.NonSerialized] public CarController rival;   // o'yinchi (xarakterlar unga nisbatan ishlaydi)
    [System.NonSerialized] public bool throttling;
    [System.NonSerialized] public bool braking;
    [System.NonSerialized] public Vector2 lastWallPoint, lastWallNormal;   // oxirgi to'siqqa tegish nuqtasi va yo'nalishi (uchqunlar uchun)
    [System.NonSerialized] public Color smokeColor;
    /// <summary>Ko'lmakda (soniya): rul yomon tutadi, mashina biroz yon tomonga suzadi, tezlik kamayadi.</summary>
    [System.NonSerialized] public float puddle;
    [System.NonSerialized] public float puddleSkew;   // shina tutuni rangi (alfa 0 — odatiy kulrang)
    [System.NonSerialized] public Color nitroColor;                        // nitro olovi rangi (alfa 0 — odatiy)           // tormoz bosilgan (stop-chiroqlar yonadi)
    [System.NonSerialized] public float slip;             // 0..1: shina sirpanishi (izlar, tutun, ovoz uchun)
    [System.NonSerialized] public float wallScrape;       // >0: to'siqqa tegib ketyapti
    [System.NonSerialized] public float shieldTime;       // bonus: qalqon (urilishda tezlik yo'qotmaydi, sekinlatishdan himoya)
    [System.NonSerialized] public float slowTime;         // bonus: raqib sekinlatgan
    public const float SlowFactor = 0.6f;
    [System.NonSerialized] public float steerVis;         // -1..1: old g'ildiraklar burilishi (3D ko'rinish uchun, silliqlangan)
    [System.NonSerialized] public float damage;           // 0..1: shikastlanish (har poygada nolga tushadi)
    public static bool DamageEnabled = true;
    public const float DamageSpeedLoss = 0.14f;           // to'liq shikastda maksimal tezlik shuncha kamayadi
    public const float DamageTurnLoss = 0.08f;

    /// <summary>Urilishdan shikast. Qalqon himoya qiladi; marradan o'tgach hisoblanmaydi.</summary>
    public void AddDamage(float amount)
    {
        if (!DamageEnabled || shieldTime > 0f || finished || amount <= 0f) return;
        damage = Mathf.Min(1f, damage + amount);
    }
    [System.NonSerialized] public int idx;
    float s;
    float lane;
    TrackData track;

    public int Lap(int laps) => Mathf.Clamp(Mathf.FloorToInt(total / track.Length) + 1, 1, laps);

    public static float WrapAngle(float a)
    {
        a = (a + Mathf.PI) % (2f * Mathf.PI);
        if (a < 0) a += 2f * Mathf.PI;
        return a - Mathf.PI;
    }

    public void ResetOn(TrackData t, Vector2 pos, float ang)
    {
        track = t;
        transform.position = new Vector3(pos.x, pos.y, transform.position.z);   // z — CarVisual balandligi
        angle = ang;
        speed = 0f;
        nitro = 0.5f;
        nitroOn = false;
        shieldTime = 0f;
        slowTime = 0f;
        damage = 0f;
        slip = 0f;
        wallScrape = 0f;
        finished = false;
        finishTime = 0f;
        onTrack = true;
        lane = Random.Range(-0.25f, 0.25f) * t.width;
        idx = t.Nearest(pos, -1, out _);
        s = idx * t.step;
        total = s > t.Length / 2f ? s - t.Length : s;
        ApplyRotation();
    }

    void ApplyRotation() => transform.rotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg);

    /// <summary>steer: -1 = chapga, +1 = o'ngga.</summary>
    /// <summary>Chidamlilik poygasi: benzin (0..1), shinalar (1 — yangi), tezlik ko'paytuvchisi (benzin tugasa — sekin).</summary>
    [System.NonSerialized] public float fuel = 1f, tire = 1f, enduranceMul = 1f, tireGrip = 1f;
    public float TopSpeed => MaxSpeed * skill * topMul * enduranceMul * (nitroOn ? NitroBoost : 1f) * (slowTime > 0f ? SlowFactor : 1f)
                            * (1f - DamageSpeedLoss * damage);

    /// <summary>Nitroni yoqish/o'chirish va bakni to'ldirish. Drive'dan oldin chaqiriladi.</summary>
    public void UpdateNitro(float dt, bool want)
    {
        shieldTime = Mathf.Max(0f, shieldTime - dt);
        slowTime = Mathf.Max(0f, slowTime - dt);
        nitroOn = want && nitro > 0.02f && speed > 0.5f && !finished;
        nitro = nitroOn ? Mathf.Max(0f, nitro - NitroDrain * dt) : Mathf.Min(1f, nitro + NitroRefill * NitroRefillMul * dt);
    }

    public void Drive(float dt, bool throttle, bool brake, float steer)
    {
        if (nitroOn) { throttle = true; brake = false; }
        throttling = throttle;
        braking = brake && speed > 0.3f;
        float maxs = onTrack ? TopSpeed : OffSpeed;
        if (throttle) speed += Accel * accelMul * (nitroOn ? NitroAccel : 1f) * dt;
        if (brake) speed -= (speed > 0f ? Brake : Accel * 0.6f) * dt;
        if (!throttle && !brake)
            speed = speed > 0f ? Mathf.Max(0f, speed - Coast * dt) : Mathf.Min(0f, speed + Coast * dt);
        if (speed > maxs) speed = Mathf.Max(maxs, speed - (onTrack ? 3f : 6.5f) * dt);
        speed = Mathf.Max(speed, -Reverse);

        steerVis = Mathf.MoveTowards(steerVis, Mathf.Clamp(steer, -1f, 1f), dt * 7f);
        float grip = Grip(speed);
        float yaw = steer * Turn * turnMul * (1f - DamageTurnLoss * damage) * grip * tireGrip;
        if (puddle > 0f)
        {
            puddle -= dt;
            yaw *= 0.45f;                                             // suv ustida g'ildiraklar tutmaydi
            angle = WrapAngle(angle + puddleSkew * Mathf.Clamp01(Mathf.Abs(speed) / 3f) * dt);
            speed -= Mathf.Sign(speed) * 0.7f * dt;
        }
        angle = WrapAngle(angle - yaw * dt * (speed >= 0f ? 1f : -1f));

        // sirpanish: yon tezlanish katta bo'lsa yoki keskin tormozda shinalar iz qoldiradi
        float lat = Mathf.Abs(speed * yaw);
        float sl = Mathf.Clamp01((lat - 5.2f * SurfaceGrip) / 3f);   // ho'l yo'lda tezroq sirpanadi
        if (brake && speed > 2.2f) sl = Mathf.Max(sl, 0.65f);
        if (nitroOn && speed < 1.6f) sl = Mathf.Max(sl, 0.5f);   // nitro bilan joyidan qo'zg'alish
        if (puddle > 0f && Mathf.Abs(speed) > 1.2f) sl = Mathf.Max(sl, 0.55f);
        wallScrape = Mathf.Max(0f, wallScrape - dt * 4f);
        slip = Mathf.MoveTowards(slip, Mathf.Max(sl, wallScrape > 0f ? 0.8f : 0f), dt * 6f);

        Vector3 p = transform.position + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * speed * dt;
        if (Mathf.Abs(p.x) > 6.32f || Mathf.Abs(p.y) > 3.52f)
        {
            p.x = Mathf.Clamp(p.x, -6.32f, 6.32f);
            p.y = Mathf.Clamp(p.y, -3.52f, 3.52f);
            speed *= 0.5f;
        }
        transform.position = p;
        ApplyRotation();
        ResolveWalls();
        UpdateProgress();
    }

    static readonly float[] WallProbes = { 0f, BodyHalfLength, -BodyHalfLength };

    /// <summary>
    /// Mashinani trassa to'siqlari ichida ushlab turadi: chegaradan chiqqan qismini orqaga suradi,
    /// to'siqqa qarab yo'nalgan tezlikni yo'qotadi va mashinani to'siq bo'ylab buradi.
    /// </summary>
    public bool ResolveWalls()
    {
        if (track == null || track.Count < 3) return false;
        float limit = track.BarrierInner - BodyHalfWidth;
        bool hit = false;
        float impact = 0f;
        for (int pass = 0; pass < 2; pass++)
        {
            bool any = false;
            foreach (float off in WallProbes)
            {
                Vector2 fwd = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 probe = (Vector2)transform.position + fwd * off;
                float d = track.DistanceToCenter(probe, idx, out Vector2 q);
                if (d <= limit || d < 1e-5f) continue;
                any = hit = true;
                Vector2 nrm = (probe - q) / d;                   // to'siqqa qarab yo'nalish
                transform.position -= (Vector3)(nrm * (d - limit));
                lastWallNormal = nrm;
                lastWallPoint = probe - nrm * (d - limit) + nrm * BodyHalfWidth;

                Vector2 v = fwd * speed;
                float vn = Vector2.Dot(v, nrm);
                if (vn <= 0f) continue;
                impact = Mathf.Max(impact, vn);
                float fr = shieldTime > 0f ? 0.99f : WallFriction;
                Vector2 nv = (v - nrm * vn) * fr - nrm * vn * (shieldTime > 0f ? 0f : WallBounce);
                float mag = nv.magnitude;
                if (mag < 0.02f) { speed = 0f; continue; }
                Vector2 dir = speed >= 0f ? nv / mag : -nv / mag;   // mashina burni yo'nalishi
                float target = Mathf.Atan2(dir.y, dir.x);
                angle = WrapAngle(angle + WrapAngle(target - angle) * 0.55f);
                speed = (speed >= 0f ? 1f : -1f) * mag;
            }
            if (!any) break;
        }
        if (hit)
        {
            if (Mathf.Abs(speed) > 0.8f) wallScrape = 0.25f;
            ApplyRotation();
            if (impact > 0.35f)
            {
                if (impact > 0.7f) AddDamage((impact - 0.5f) * 0.065f);   // to'liq tezlikda ~0.2 — 5-6 kuchli zarbada mashina jiddiy shikastlanadi
                WallHit?.Invoke(this, impact);
            }
        }
        return hit;
    }

    void UpdateProgress()
    {
        idx = track.Nearest(transform.position, idx, out float dist);
        onTrack = dist < track.HalfWidth + 0.04f;
        float ns = idx * track.step;
        float delta = ns - s;
        float L = track.Length;
        if (delta < -L / 2f) delta += L;
        else if (delta > L / 2f) delta -= L;
        if (Mathf.Abs(delta) < 0.6f) total += delta;   // o'tloq orqali qisqartirish hisoblanmaydi
        s = ns;
    }

    /// <summary>Burilish qobiliyati: tezlikka bog'liq (o'yinchi va AI uchun bir xil).</summary>
    /// <summary>Yo'l qoplamasi: 1 — quruq, yomg'ir/qorda kamroq (burilish sustlashadi, AI ham hisobga oladi).</summary>
    public static float SurfaceGrip = 1f;
    /// <summary>"Turbo" poygada nitro tezroq to'ladi.</summary>
    public static float NitroRefillMul = 1f;

    public static float Grip(float v) => Mathf.Min(1f, Mathf.Abs(v) / 1.1f) * (1f - 0.15f * Mathf.Abs(v) / MaxSpeed) * SurfaceGrip;

    /// <summary>Egrilik (1/radius) bo'yicha burilishni ushlab qoladigan eng katta tezlik.</summary>
    float CornerSpeed(float kappa, float top)
    {
        if (kappa < 1e-3f) return top;
        for (float v = top; v > 0.7f; v -= 0.05f)
            if (v * kappa <= Turn * turnMul * Grip(v) * cornerMargin) return v;
        return 0.7f;
    }

    public void AiControls(IList<CarController> others, out bool throttle, out bool brake, out float steer)
    {
        Vector2 pos = transform.position;
        Vector2 fwd = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        Vector2 right = new Vector2(fwd.y, -fwd.x);
        foreach (var o in others)
        {
            if (o == this || o == chaseTarget || (persona == 0 && o == rival)) continue;   // quvilayotgan mashinani aylanib o'tmaydi — unga yopishadi
            Vector2 d = (Vector2)o.transform.position - pos;
            float f = Vector2.Dot(d, fwd), lat = Vector2.Dot(d, right);
            if (f > 0f && f < 0.7f && Mathf.Abs(lat) < 0.26f && o.speed < speed + 0.2f)
            {
                lane = Mathf.Clamp(lane + (lat > 0f ? 1f : -1f) * track.width * 0.5f,
                                   -track.HalfWidth * 0.6f, track.HalfWidth * 0.6f);
                break;
            }
        }

        int n = track.Count;
        if (chaseTarget != null && chaseTarget.gameObject.activeSelf)
        {
            // quvish: nishon yaqin bo'lsa (oldinda 1.6 birlikgacha) yo'l chizig'i uning yon holatiga moslanadi
            Vector2 tp = chaseTarget.transform.position;
            Vector2 d = tp - pos;
            if (d.sqrMagnitude < 1.6f * 1.6f && Vector2.Dot(d, fwd) > -0.1f)
            {
                int ti = chaseTarget.idx;
                float ta = track.dirs[ti];
                Vector2 nrm = new Vector2(-Mathf.Sin(ta), Mathf.Cos(ta));
                float tl = Vector2.Dot(tp - track.points[ti], nrm);
                lane = Mathf.Lerp(lane, Mathf.Clamp(tl, -track.HalfWidth * 0.75f, track.HalfWidth * 0.75f), 0.15f);
            }
        }
        if (rival != null && rival.gameObject.activeSelf && (persona == 0 || persona == 2) && chaseTarget == null)
        {
            // tajovuzkor — oldidagi o'yinchiga yo'l chizig'ini moslab, uni itarib o'tadi;
            // to'suvchi — orqasidagi o'yinchining yo'lini to'sadi
            Vector2 rp = rival.transform.position;
            Vector2 rd = rp - pos;
            float along = Vector2.Dot(rd, fwd);
            bool act = persona == 0 ? along > 0f && along < 1.1f : along < 0f && along > -1.2f;
            if (act && Mathf.Abs(Vector2.Dot(rd, right)) < 0.6f)
            {
                int ti = rival.idx;
                float ta = track.dirs[ti];
                Vector2 nrm = new Vector2(-Mathf.Sin(ta), Mathf.Cos(ta));
                float tl = Vector2.Dot(rp - track.points[ti], nrm);
                lane = Mathf.Lerp(lane, Mathf.Clamp(tl, -track.HalfWidth * 0.7f, track.HalfWidth * 0.7f), persona == 2 ? 0.08f : 0.12f);
            }
        }
        int look = 9 + (int)(Mathf.Abs(speed) / 0.4f);
        int i = (idx + look) % n;
        float a = track.dirs[i];
        Vector2 target = track.points[i] + new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * lane;
        float diff = WrapAngle(Mathf.Atan2(target.y - pos.y, target.x - pos.x) - angle);
        steer = Mathf.Clamp(-diff * 3f, -1f, 1f);

        // Tezlik rejasi: oldindagi har bir nuqta uchun burilishdan xavfsiz o'tish tezligi,
        // so'ng shu nuqtagacha tormoz bilan yetib olish mumkin bo'lgan eng katta joriy tezlik.
        if (track.curv == null || track.curv.Length != n) track.Prepare();
        float top = TopSpeed;
        float targetSpeed = top;
        float brakeA = Brake * 0.75f;
        for (int k = 0; k <= 72; k += 2)
        {
            float vc = CornerSpeed(track.curv[(idx + k) % n], top);
            float d = k * track.step;
            targetSpeed = Mathf.Min(targetSpeed, Mathf.Sqrt(vc * vc + 2f * brakeA * d));
        }
        throttle = speed < targetSpeed;
        brake = speed > targetSpeed + 0.15f;

        // Nitro: faqat oldinda tormoz kerak bo'lmagan uzun to'g'ri yo'lda
        float baseTop = MaxSpeed * skill * topMul;
        aiWantNitro = useNitro && !finished && (nitroOn
            ? targetSpeed >= top * 0.98f
            : nitro > 0.55f && targetSpeed >= top * 0.999f && speed > baseTop * 0.85f);
    }

    /// <summary>Mashinaning lokal nuqtasi (x — oldinga, y — chapga) dunyo koordinatasida.</summary>
    public Vector2 LocalToWorld(float x, float y)
    {
        float c = Mathf.Cos(angle), sn = Mathf.Sin(angle);
        Vector2 p = transform.position;
        return p + new Vector2(c * x - sn * y, sn * x + c * y);
    }
}
