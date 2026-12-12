using UnityEngine;

/// <summary>
/// Mashinaning ikki ko'rinishi: tepadan (ortografik) kameralarda — sprite rasm,
/// 3D (perspektiv) kameralarda — kod bilan qurilgan past poligonli 3D model (MeshBuilder.Car).
/// 3D yoritish (chuqurlik buferi) yoqilganda kuzov va to'rtta g'ildirak alohida modellar bo'ladi:
/// g'ildiraklar tezlikka qarab aylanadi, old g'ildiraklar rulga qarab buriladi, kuzov burilish va
/// tormozlashda biroz qiyshayadi. Eski (saralanadigan) usulda g'ildiraklar kuzov ichida — bitta model.
/// </summary>
public class CarVisual : MonoBehaviour
{
    SpriteRenderer top, shadow;
    SortedMesh model;           // to'liq model (g'ildiraklar bilan) — eski usul va saralash ro'yxati uchun
    SortedMesh body;            // g'ildiraksiz kuzov — 3D yoritishda
    readonly SortedMesh[] wheels = new SortedMesh[4];
    readonly Transform[] steerPivots = new Transform[2];
    Transform bodyPivot;
    CarController car;
    Material meshMat;
    int meshLayer, style;
    bool persp;
    float spin, roll, pitch, lastSpeed, wheelR = MeshBuilder.WheelR;
    Color baseColor = Color.white, accentColor = Color.white;
    float shownDamage = -1f;
    int brakeShown = -1;
    static readonly Color TailOff = new Color(0.62f, 0.06f, 0.05f), TailOn = new Color(1f, 0.16f, 0.1f);

    public SortedMesh Model => model;

    // ---- politsiya chiroqlari (tomdagi qizil-ko'k "migalka", yorug'lik va 2D porlash)
    SortedMesh siren3D;
    Light sirenLight;
    SpriteRenderer sirenL2D, sirenR2D;
    bool sirenOn;
    float sirenPhase, sirenRoof, sirenX;
    const int SirenRed = 8, SirenBlue = 9;
    static readonly Color SirenRedC = new Color(1f, 0.12f, 0.1f), SirenBlueC = new Color(0.15f, 0.35f, 1f);

    public bool SirenOn => sirenOn;
    public Transform Root3D => root3D != null ? root3D : transform;

    // ---- stiker va disk rangi (garajdagi "USLUB")
    SortedMesh sticker3D;
    int stickerKind;
    Color stickerCol = Color.white;
    Color? wheelTint;

    public void SetSticker(int kind, Color col)
    {
        if (kind == stickerKind && col == stickerCol && (kind == 0 || sticker3D != null)) return;
        stickerKind = kind;
        stickerCol = col;
        if (sticker3D != null) { Destroy(sticker3D.gameObject); sticker3D = null; }
        if (kind <= 0 || meshMat == null || body == null) return;
        var b = Stikerlar.Build(MeshBuilder.Car(style, false), kind, col);
        if (b.verts.Count == 0) return;
        sticker3D = SortedMesh.Create("Stiker_3D", body.transform, b, meshMat, meshLayer);
        sticker3D.SetVisible(persp);
    }

    public void SetWheelColor(Color? c)
    {
        wheelTint = c;
        foreach (var w in wheels) if (w != null) w.SetBrightTint(c);
    }

    // ---- shikast ko'rinishi: ezilgan kuzov, singan faralar
    /// <summary>Singan faralar soni (0..2) — faralar yorug'ligi kamayadi, bittasi qolsa lipillaydi.</summary>
    public int HeadBroken { get; private set; }

    /// <summary>Zarba: dunyodagi nuqta (2D) va kuch — kuzov shu joyda ichkariga eziladi, oldi kuchli urilsa fara sinadi.</summary>
    public void Dent(Vector2 worldPoint, float impact)
    {
        if (model == null || impact < 0.5f || !CarController.DamageEnabled) return;
        Vector3 wp = new Vector3(worldPoint.x, worldPoint.y, root3D != null ? root3D.position.z - 0.045f : -0.045f);
        Vector3 lp = model.transform.InverseTransformPoint(wp);
        Vector3 dir = new Vector3(-lp.x, -lp.y, 0f);
        if (dir.sqrMagnitude < 1e-6f) return;
        dir.Normalize();
        lp.z = -0.045f;
        // ichkariga va biroz pastga (ezilgan metall cho'kadi)
        dir = (dir + new Vector3(0f, 0f, 0.35f)).normalized;
        float depth = Mathf.Clamp(impact * 0.012f, 0.006f, 0.032f);
        model.Dent(lp, 0.095f, depth, dir);
        if (body != null) body.Dent(lp, 0.095f, depth, dir);
        if (lp.x > 0.1f && impact > 1.4f && HeadBroken < 2 && Random.value < 0.55f) HeadBroken++;   // old tomon — fara
    }

    public void ResetDamage()
    {
        HeadBroken = 0;
        if (model != null) model.ResetDents();
        if (body != null) body.ResetDents();
    }

    public void SetSiren(bool on)
    {
        sirenOn = on;
        sirenPhase = Random.value;
        if (on && siren3D == null && meshMat != null && root3D != null)
        {
            // tom: kuzov modelining o'rta qismidagi (oldi/orqa qanotlarsiz) eng baland yuzasi
            var mb = MeshBuilder.Car(style, false);
            float minX = float.MaxValue, maxX = float.MinValue;
            foreach (var v in mb.verts) { minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x); }
            float L = Mathf.Max(0.01f, maxX - minX), x0 = minX + 0.28f * L, x1 = maxX - 0.3f * L;
            float top = 0.07f;
            foreach (var v in mb.verts) if (v.x > x0 && v.x < x1 && Mathf.Abs(v.y) < 0.09f) top = Mathf.Max(top, -v.z);
            // tom chegarasi: eng yuqori qatlam (tom tekisligi) x bo'yicha qayerdan qayergacha — migalka uning o'rtasida
            float rx0 = float.MaxValue, rx1 = float.MinValue;
            foreach (var v in mb.verts)
                if (v.x > x0 - 0.1f * L && v.x < x1 + 0.1f * L && Mathf.Abs(v.y) < 0.09f && -v.z > top - 0.022f) { rx0 = Mathf.Min(rx0, v.x); rx1 = Mathf.Max(rx1, v.x); }
            float cx = rx1 > rx0 ? (rx0 + rx1) * 0.5f : 0f;
            // aniq tom balandligi: migalka asosining burchaklari ostidagi yuzaga vertikal "nur" (uchburchaklar bo'yicha).
            // Eng past nuqta olinadi — migalka hech bir burchagida havoda qolmaydi, ozgina tomga botib turadi.
            float roof = float.MaxValue;
            foreach (var sp in new[] { new Vector2(cx - 0.015f, -0.04f), new Vector2(cx + 0.015f, -0.04f), new Vector2(cx - 0.015f, 0.04f), new Vector2(cx + 0.015f, 0.04f), new Vector2(cx, 0f) })
            {
                float h = SurfaceTop(mb, sp);
                if (h > 0f) roof = Mathf.Min(roof, h);
            }
            if (roof == float.MaxValue) roof = top;
            roof -= 0.002f;
            var b = new MeshBuilder();
            b.Box(cx - 0.017f, cx + 0.017f, -0.046f, 0.046f, roof, roof + 0.007f, new Color(0.12f, 0.12f, 0.14f));   // asos (tomga yopishgan)
            b.curEmis = 0.95f;
            b.curGroup = SirenRed;
            b.Box(cx - 0.013f, cx + 0.013f, 0.003f, 0.042f, roof + 0.007f, roof + 0.019f, SirenRedC);
            b.curGroup = SirenBlue;
            b.Box(cx - 0.013f, cx + 0.013f, -0.042f, -0.003f, roof + 0.007f, roof + 0.019f, SirenBlueC);
            b.curGroup = 0;
            b.curEmis = 0f;
            sirenRoof = roof;
            sirenX = cx;
            // kuzovga biriktiriladi — burilishda kuzov bilan birga qiyshayadi
            siren3D = SortedMesh.Create("Migalka_3D", body != null ? body.transform : root3D, b, meshMat, meshLayer);
            var lg = new GameObject("Migalka_yorugi");
            lg.transform.SetParent(root3D, false);
            lg.transform.localPosition = new Vector3(cx, 0f, -(roof + 0.06f));
            sirenLight = lg.AddComponent<Light>();
            sirenLight.type = LightType.Point;
            sirenLight.range = 0.5f;
            sirenLight.intensity = 0.6f;
            sirenLight.shadows = LightShadows.None;
        }
        if (on && sirenL2D == null && top != null)
        {
            SpriteRenderer Mk(string n, float y)
            {
                var g = new GameObject(n);
                g.transform.SetParent(transform, false);
                g.transform.localPosition = new Vector3(0f, y, -0.01f);
                g.transform.localScale = new Vector3(0.16f, 0.16f, 1f);
                var sr = g.AddComponent<SpriteRenderer>();
                sr.sprite = GlowSprite();
                sr.sharedMaterial = top.sharedMaterial;
                sr.sortingLayerID = top.sortingLayerID;
                sr.sortingOrder = 12;
                return sr;
            }
            sirenL2D = Mk("Migalka_chap", 0.035f);
            sirenR2D = Mk("Migalka_ong", -0.035f);
        }
        if (siren3D != null) siren3D.gameObject.SetActive(on);
        if (sirenLight != null) sirenLight.enabled = on;
        if (sirenL2D != null) sirenL2D.enabled = on;
        if (sirenR2D != null) sirenR2D.enabled = on;
    }

    /// <summary>Model yuzasining p (x, y) nuqtadagi eng yuqori balandligi (vertikal nur — uchburchaklar bilan kesishish).</summary>
    static float SurfaceTop(MeshBuilder mb, Vector2 p)
    {
        float best = -1f;
        var vs = mb.verts;
        for (int i = 0; i + 2 < vs.Count; i += 3)
        {
            Vector3 a = vs[i], b = vs[i + 1], c = vs[i + 2];
            float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
            if (Mathf.Abs(d) < 1e-9f) continue;
            float w0 = ((b.y - c.y) * (p.x - c.x) + (c.x - b.x) * (p.y - c.y)) / d;
            float w1 = ((c.y - a.y) * (p.x - c.x) + (a.x - c.x) * (p.y - c.y)) / d;
            float w2 = 1f - w0 - w1;
            if (w0 < -1e-4f || w1 < -1e-4f || w2 < -1e-4f) continue;
            float h = -(w0 * a.z + w1 * b.z + w2 * c.z);
            if (h > best) best = h;
        }
        return best;
    }

    void UpdateSiren(bool lit)
    {
        if (!sirenOn) return;
        // ikki marta tez "lip-lip", keyin ikkinchi rang — haqiqiy migalka ritmi
        float t = Mathf.Repeat(Time.time * 1.6f + sirenPhase, 1f);
        bool redSide = t < 0.5f;
        float u = Mathf.Repeat(t * 2f, 1f);
        bool flash = u < 0.18f || (u > 0.3f && u < 0.48f);
        Color rc = redSide && flash ? SirenRedC : SirenRedC * 0.25f;
        Color bc = !redSide && flash ? SirenBlueC : SirenBlueC * 0.25f;
        if (siren3D != null)
        {
            siren3D.SetVisible(persp);
            if (persp) siren3D.ApplyLit(lit);
            siren3D.SetGroup(SirenRed, rc, redSide && flash ? 0.95f : 0.15f);
            siren3D.SetGroup(SirenBlue, bc, !redSide && flash ? 0.95f : 0.15f);
        }
        if (sirenLight != null)
        {
            sirenLight.enabled = persp && lit;
            sirenLight.color = redSide ? SirenRedC : SirenBlueC;
            sirenLight.intensity = flash ? 0.7f : 0.08f;
        }
        if (sirenL2D != null)
        {
            sirenL2D.enabled = !persp;
            sirenR2D.enabled = !persp;
            sirenL2D.color = new Color(SirenRedC.r, SirenRedC.g, SirenRedC.b, redSide && flash ? 0.95f : 0.15f);
            sirenR2D.color = new Color(SirenBlueC.r, SirenBlueC.g, SirenBlueC.b, !redSide && flash ? 0.95f : 0.15f);
        }
    }

    // ---- relyef: balandlik, havoda uchish va qiyalik
    Transform root3D;
    float hNow, vh, lastGv, hPrevGround, tiltP, tiltR;
    Vector2 hPrevPos;
    bool air;
    const float Gravity = 4.2f;   // o'yin birligida (mashina uzunligi ~0.42): havoda ~0.5 s
    /// <summary>Mashinaning 3D balandligi (kamera uchun).</summary>
    public float VisualHeight => hNow;
    public bool Airborne => air;
    /// <summary>Tramplindan keyin yerga tushganda: (mashina, tushish tezligi).</summary>
    public static System.Action<CarVisual, float> OnLand;

    void UpdateHeight(float dt)
    {
        if (root3D == null) return;
        if (Relyef.Current == null)
        {
            if (hNow != 0f || air || tiltP != 0f || tiltR != 0f)
            {
                hNow = 0f; air = false; vh = 0f; tiltP = tiltR = 0f; lastGv = 0f;
                root3D.localPosition = Vector3.zero;
                root3D.localRotation = Quaternion.identity;
            }
            return;
        }
        Vector2 p = transform.position;
        float g = Relyef.At(p);
        // teleport (qayta joylash, takrorda oldinga/orqaga o'tish) yoki uzun kadr — sakrash hisoblanmaydi
        if (dt <= 0f)   // pauza/natija/menyu: havodagi mashina qotib turadi, yerdagisi yerga o'tiradi
        {
            if (!air) { hNow = g; root3D.localPosition = new Vector3(0f, 0f, -hNow); }
            hPrevPos = p;
            hPrevGround = g;
            return;
        }
        bool jumpCut = dt > 0.1f || (p - hPrevPos).sqrMagnitude > 0.25f * 0.25f;
        hPrevPos = p;
        if (jumpCut) { hNow = g; air = false; vh = 0f; lastGv = 0f; }
        else if (air)
        {
            vh -= Gravity * dt;
            hNow += vh * dt;
            if (hNow <= g)
            {
                float impact = -vh;
                hNow = g; air = false; vh = 0f; lastGv = 0f;
                OnLand?.Invoke(this, impact);
            }
        }
        else
        {
            float gv = (g - hPrevGround) / dt;
            float predicted = hNow + lastGv * dt - 0.5f * Gravity * dt * dt;
            if (lastGv > 0.25f && g < predicted - 0.004f)
            {
                air = true;               // yer mashinadan tezroq pastga ketdi — havoga ko'tarildi
                vh = lastGv - Gravity * dt;
                hNow = predicted;
            }
            else hNow = g;
            lastGv = Mathf.Clamp(Mathf.Lerp(lastGv, gv, 0.6f), -3f, 2.2f);
        }
        hPrevGround = g;
        float ang = car != null ? car.angle : transform.eulerAngles.z * Mathf.Deg2Rad;
        var f = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
        var sd = new Vector2(-f.y, f.x);
        float slopeF = (Relyef.At(p + f * 0.16f) - Relyef.At(p - f * 0.16f)) / 0.32f;
        float slopeS = (Relyef.At(p + sd * 0.1f) - Relyef.At(p - sd * 0.1f)) / 0.2f;
        float k = dt > 0f ? 1f - Mathf.Exp(-12f * dt) : 1f;
        if (air) tiltP = Mathf.MoveTowards(tiltP, -8f, 18f * dt);   // havoda burun sekin pastga egiladi
        else tiltP = Mathf.Lerp(tiltP, Mathf.Atan(slopeF) * Mathf.Rad2Deg, k);
        tiltR = Mathf.Lerp(tiltR, air ? tiltR : Mathf.Atan(slopeS) * Mathf.Rad2Deg, k);
        root3D.localPosition = new Vector3(0f, 0f, -hNow);
        root3D.localRotation = Quaternion.Euler(-tiltR, tiltP, 0f);
    }

    // neon: 2D — yumshoq dog' (sprite), 3D — o'zi yonadigan plastina + yerga tushadigan yorug'lik
    public static bool NeonLights = true;
    static Sprite glowSprite;
    SpriteRenderer neon2D;
    SortedMesh neon3D;
    Light neonLight;
    bool neonOn;
    Color neonCol;

    static Sprite GlowSprite()
    {
        if (glowSprite != null) return glowSprite;
        const int S = 64;
        var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
        for (int x = 0; x < S; x++)
        {
            float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Clamp01(1f - d);
            px[y * S + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
        }
        t.SetPixels32(px);
        t.Apply(false, true);
        glowSprite = Sprite.Create(t, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), S);
        return glowSprite;
    }

    /// <summary>Neonni yoqadi/o'chiradi (faqat o'yinchi mashinasida ishlatiladi).</summary>
    public void SetNeon(Color c, bool on)
    {
        neonOn = on;
        neonCol = c;
        if (on && neon2D == null && top != null)
        {
            var g = new GameObject("Neon_2D");
            g.transform.SetParent(transform, false);
            g.transform.localScale = new Vector3(0.62f, 0.42f, 1f);
            neon2D = g.AddComponent<SpriteRenderer>();
            neon2D.sprite = GlowSprite();
            neon2D.sharedMaterial = top.sharedMaterial;
            neon2D.sortingLayerID = top.sortingLayerID;
            neon2D.sortingOrder = 8;   // soya (9) va mashina (10) ostida
        }
        if (on && neon3D == null && meshMat != null)
        {
            neon3D = SortedMesh.Create("Neon_3D", root3D != null ? root3D : transform, MeshBuilder.NeonPlate(), meshMat, meshLayer);
            var lg = new GameObject("Neon_yorugi");
            lg.transform.SetParent(root3D != null ? root3D : transform, false);
            lg.transform.localPosition = new Vector3(0f, 0f, -0.03f);
            neonLight = lg.AddComponent<Light>();
            neonLight.type = LightType.Point;
            neonLight.range = 0.42f;
            neonLight.intensity = 0.85f;
            neonLight.shadows = LightShadows.None;
        }
        if (neon2D != null) neon2D.color = new Color(c.r, c.g, c.b, 0.85f);
        if (neon3D != null) neon3D.SetGroup(MeshBuilder.NeonGroup, c, 0.95f);
        if (neonLight != null) neonLight.color = c;
        ApplyNeonVisibility(false);
    }

    void ApplyNeonVisibility(bool lit)
    {
        if (neon2D != null) neon2D.enabled = neonOn && !persp;
        if (neon3D != null)
        {
            neon3D.SetVisible(neonOn && persp);
            if (persp) neon3D.ApplyLit(lit);
        }
        if (neonLight != null) neonLight.enabled = neonOn && persp && lit && NeonLights;
    }

    public void Build(Material meshMaterial)
    {
        top = GetComponent<SpriteRenderer>();
        car = GetComponent<CarController>();
        var sh = transform.Find("Soya");
        if (sh != null) shadow = sh.GetComponent<SpriteRenderer>();
        int layer = top != null ? top.sortingLayerID : 0;
        meshMat = meshMaterial;
        meshLayer = layer;
        // barcha 3D qismlar bitta ildizda — relyefda (tepalik, trampline) shu ildiz ko'tariladi va qiyalanadi
        root3D = new GameObject("3D_ildiz").transform;
        root3D.SetParent(transform, false);
        model = SortedMesh.Create("3D_model", root3D, MeshBuilder.Car(0, true), meshMaterial, layer);

        // 3D yoritish uchun: kuzov (qiyshayishi uchun alohida tayanch) va aylanadigan g'ildiraklar
        bodyPivot = new GameObject("3D_kuzov_tayanchi").transform;
        bodyPivot.SetParent(root3D, false);
        body = SortedMesh.Create("3D_kuzov", bodyPivot, MeshBuilder.Car(0, false), meshMaterial, layer);
        BuildWheels();
        SetSplit(false);

        var p = transform.position;
        transform.position = new Vector3(p.x, p.y, 0f);
        persp = true;
        SetPersp(false);
    }

    /// <summary>Kuzov uslubi (har bir mashina modeli o'z shaklida): 0 GT, 1 prototip, 2 xetchbek, 3 rodster.</summary>
    public void SetStyle(int s)
    {
        if (!KenneyCars.IsMuscle(s) && !CarModels3D.IsReady(s)) s = Mathf.Clamp(s, 0, MeshBuilder.StyleCount - 1);
        if (s == style || model == null) return;
        style = s;
        bool vis = model.Renderer != null && model.Renderer.enabled;
        Destroy(model.gameObject);
        Destroy(body.gameObject);
        model = SortedMesh.Create("3D_model", root3D, MeshBuilder.Car(s, true), meshMat, meshLayer);
        body = SortedMesh.Create("3D_kuzov", bodyPivot, MeshBuilder.Car(s, false), meshMat, meshLayer);
        BuildWheels();
        model.SetVisible(vis);
        body.SetVisible(false);
        foreach (var wm in wheels) if (wm != null) wm.SetVisible(false);
        brakeShown = -1;
        ApplyPaint(Mathf.Max(0f, shownDamage));
        SetAccent(accentColor);
        if (stickerKind > 0) { int sk = stickerKind; stickerKind = -1; sticker3D = null; SetSticker(sk, stickerCol); }   // yangi kuzovga qayta yopishtiriladi
        if (wheelTint.HasValue) SetWheelColor(wheelTint);
        if (siren3D != null)   // migalka yangi kuzov tomiga qayta o'rnatiladi
        {
            Destroy(siren3D.gameObject);
            siren3D = null;
            if (sirenLight != null) { Destroy(sirenLight.gameObject); sirenLight = null; }
            if (sirenOn) SetSiren(true);
        }
    }

    /// <summary>Chiziqlar (ikkinchi) rangi.</summary>
    public void SetAccent(Color c)
    {
        accentColor = c;
        if (model != null) model.SetGroup(MeshBuilder.AccentGroup, c, 0f);
        if (body != null) body.SetGroup(MeshBuilder.AccentGroup, c, 0f);
    }

    Color? roofColor, hoodColor;

    /// <summary>Ikki rangli bo'yoq: tom va kapot alohida rangda (null — kuzov rangida).</summary>
    public void SetZones(Color? roof, Color? hood)
    {
        roofColor = roof;
        hoodColor = hood;
        ApplyPaint(Mathf.Max(0f, shownDamage));
    }

    public void SetColor(Color body)
    {
        baseColor = body;
        shownDamage = -1f;
        ApplyPaint(0f);
    }

    /// <summary>Kuzov rangi: shikast oshgani sari xiralashadi va qorayadi (chang, tirnalishlar).</summary>
    void ApplyPaint(float dmg)
    {
        shownDamage = dmg;
        var dull = new Color(0.3f, 0.29f, 0.28f);
        var c = Color.Lerp(baseColor, dull, dmg * 0.7f);   // kuchli shikastda bo'yoq xiralashadi, kuyadi
        if (model != null) model.Tint(c);
        if (body != null) body.Tint(c);
        foreach (var sm in new[] { model, body })
        {
            if (sm == null) continue;
            if (roofColor.HasValue) sm.SetGroup(MeshBuilder.RoofGroup, Color.Lerp(roofColor.Value, dull, dmg * 0.5f), 0f); else sm.ClearGroup(MeshBuilder.RoofGroup);
            if (hoodColor.HasValue) sm.SetGroup(MeshBuilder.HoodGroup, Color.Lerp(hoodColor.Value, dull, dmg * 0.5f), 0f); else sm.ClearGroup(MeshBuilder.HoodGroup);
        }
    }

    void UpdateLightsAndDamage()
    {
        if (car == null) return;
        if (Mathf.Abs(car.damage - shownDamage) > 0.04f) ApplyPaint(car.damage);
        int br = car.braking ? 1 : 0;
        if (br == brakeShown) return;
        brakeShown = br;
        var col = br == 1 ? TailOn : TailOff;
        float em = br == 1 ? 0.95f : 0.15f;
        if (model != null) model.SetGroup(MeshBuilder.TailGroup, col, em);
        if (body != null) body.SetGroup(MeshBuilder.TailGroup, col, em);
    }

    /// <summary>
    /// G'ildiraklar: tayyor modelda har bir model o'z g'ildiraklari (o'lchami va joyi) bilan, aks holda eski g'ildiraklar.
    /// Har biri alohida tayanchda — old g'ildiraklar rulga qarab buriladi, hammasi tezlikka qarab aylanadi.
    /// </summary>
    void BuildWheels()
    {
        for (int i = 0; i < 4; i++)
        {
            if (wheels[i] != null) Destroy(wheels[i].transform.parent.gameObject);
            wheels[i] = null;
        }
        steerPivots[0] = steerPivots[1] = null;
        bool garage = CarModels3D.IsReady(style);
        var info = garage ? CarModels3D.Wheels(style) : MeshBuilder.UseReadyModels || KenneyCars.IsMuscle(style) ? KenneyCars.Wheels(style) : null;
        if (info != null && info.Length == 4)
        {
            wheelR = info[0].radius;
            for (int i = 0; i < 4; i++)
            {
                var wi = info[i];
                var pivot = new GameObject("G'ildirak_tayanchi").transform;
                pivot.SetParent(root3D, false);
                pivot.localPosition = new Vector3(wi.center.x, wi.center.y, -wi.center.z);
                if (wi.front) steerPivots[wi.left ? 0 : 1] = pivot;
                wheels[i] = SortedMesh.Create("3D_g'ildirak", pivot, garage ? CarModels3D.WheelMesh(style, wi) : KenneyCars.WheelMesh(style, wi), meshMat, meshLayer);
            }
        }
        else
        {
            wheelR = MeshBuilder.WheelR;
            int w = 0;
            foreach (float x in new[] { MeshBuilder.WheelX, -MeshBuilder.WheelX })
            foreach (float y in new[] { MeshBuilder.WheelY0, -MeshBuilder.WheelY0 })
            {
                var pivot = new GameObject("G'ildirak_tayanchi").transform;
                pivot.SetParent(root3D, false);
                pivot.localPosition = new Vector3(x, y, -MeshBuilder.WheelR);
                if (x > 0f) steerPivots[y > 0f ? 0 : 1] = pivot;
                wheels[w] = SortedMesh.Create("3D_g'ildirak", pivot, MeshBuilder.Wheel(y > 0f), meshMat, meshLayer);
                w++;
            }
        }
        // kuzov g'ildirak o'qi balandligida qiyshayadi
        bodyPivot.localPosition = new Vector3(0f, 0f, -wheelR);
        body.transform.localPosition = new Vector3(0f, 0f, wheelR);
    }

    public void SetPersp(bool on)
    {
        if (on == persp) return;
        persp = on;
        if (model != null) model.SetVisible(on);
        if (!on) SetSplit(false);
        if (top != null) top.enabled = !on;
        if (top != null) top.sortingOrder = 10;
        if (shadow != null) shadow.sortingOrder = 9;
        ApplyNeonVisibility(false);
    }

    void SetSplit(bool on)
    {
        if (body != null) body.SetVisible(on);
        foreach (var wm in wheels) if (wm != null) wm.SetVisible(on);
    }

    /// <summary>
    /// Update3D'dan, saralash/yoritish qo'llangandan keyin chaqiriladi. To'liq model yoritilgan va ko'rinib turgan bo'lsa,
    /// uning o'rniga kuzov + aylanadigan g'ildiraklar ko'rsatiladi.
    /// </summary>
    public void Sync(bool lit, float dt)
    {
        UpdateHeight(dt);
        UpdateSiren(lit);
        if (sticker3D != null) { sticker3D.SetVisible(persp); if (persp) sticker3D.ApplyLit(lit); }
        UpdateLightsAndDamage();
        if (neonOn) ApplyNeonVisibility(lit && model != null && (model.IsLit || (body != null && body.IsLit)));
        bool split = lit && model != null && model.IsLit && model.Renderer != null && model.Renderer.enabled;
        if (!split) { SetSplit(false); return; }
        model.SetVisible(false);
        body.ApplyLit(true);
        foreach (var wm in wheels) wm.ApplyLit(true);
        SetSplit(true);
        if (dt <= 0f || car == null) return;

        float v = car.speed;
        spin = Mathf.Repeat(spin - v * dt / wheelR * Mathf.Rad2Deg, 360f);
        float steerDeg = -car.steerVis * 24f;
        for (int i = 0; i < 4; i++)
        {
            var wt = wheels[i].transform;
            wt.localRotation = Quaternion.Euler(0f, spin, 0f);
        }
        foreach (var sp in steerPivots) if (sp != null) sp.localRotation = Quaternion.Euler(0f, 0f, steerDeg);

        // kuzov qiyshayishi: burilishda tashqi tomonga, tezlanishda orqaga, tormozda oldinga
        float acc = (v - lastSpeed) / dt;
        lastSpeed = v;
        float targetRoll = Mathf.Clamp(car.steerVis * Mathf.Abs(v) * 0.9f, -3.5f, 3.5f);
        float targetPitch = Mathf.Clamp(acc * 0.35f, -2.5f, 2.5f);
        roll = Mathf.Lerp(roll, targetRoll, 1f - Mathf.Exp(-dt * 6f));
        pitch = Mathf.Lerp(pitch, targetPitch, 1f - Mathf.Exp(-dt * 5f));
        bodyPivot.localRotation = Quaternion.Euler(roll, pitch, 0f);
    }
}
