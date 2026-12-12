using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Vizual effektlar: shina izlari (LineRenderer), tutun, uchqun va nitro olovi (ParticleSystem).
/// Hammasi kodda yaratiladi — qo'shimcha asset kerak emas. RaceManager boshqaradi.
/// </summary>
public class RaceEffects : MonoBehaviour
{
    const int MaxMarks = 64;            // bir vaqtda ko'rinadigan iz chiziqlari
    const int MaxPointsPerMark = 80;
    const float MarkWidth = 0.042f;
    const float MarkFade = 9f;          // izning yo'qolish vaqti (s)
    static readonly Color MarkColor = new Color(0.06f, 0.06f, 0.07f, 0.42f);

    // orqa g'ildiraklar mashina lokal koordinatasida (x — oldinga, y — chapga)
    static readonly Vector2[] RearWheels = { new Vector2(-0.105f, 0.085f), new Vector2(-0.105f, -0.085f) };

    class Mark
    {
        public LineRenderer lr;
        public readonly List<Vector3> pts = new List<Vector3>();
        public bool open;
        public float closedAt;
    }

    class Trail
    {
        public float scrapeAcc;
        public Mark[] marks = new Mark[2];
        public float smokeAcc, flameAcc, damageAcc;
        public bool prevThrottle;
        public float popCd, popLeft, popAcc;
    }

    Material lineMat, particleMat;
    Texture2D softTex;
    readonly List<Mark> marks = new List<Mark>();
    readonly Dictionary<CarController, Trail> trails = new Dictionary<CarController, Trail>();
    ParticleSystem smoke, sparks, flames;
    int sortingLayer;
    float time;

    /// <summary>Grafika sifati: zarrachalar soni koeffitsienti (0.4 — past, 1 — yuqori).</summary>
    public static float Density = 1f;
    /// <summary>Sport chiqindi quvuridan olov otilganda (ovoz uchun).</summary>
    public System.Action<CarController> OnBackfire;

    public void Init(Material spriteMaterial, int sortingLayerId)
    {
        sortingLayer = sortingLayerId;
        softTex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[64 * 64];
        for (int y = 0; y < 64; y++)
        for (int x = 0; x < 64; x++)
        {
            float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f;
            float a = Mathf.Clamp01(1f - d);
            px[y * 64 + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
        }
        softTex.SetPixels32(px);
        softTex.Apply(false, true);

        lineMat = new Material(spriteMaterial) { name = "Iz_material", mainTexture = Texture2D.whiteTexture };
        particleMat = new Material(spriteMaterial) { name = "Zarra_material", mainTexture = softTex };

        smoke = MakeSystem("Tutun", 450, ParticleSystemRenderMode.Billboard, 0.5f, 2.2f);
        sparks = MakeSystem("Uchqun", 400, ParticleSystemRenderMode.Stretch, 1f, 0.3f);
        flames = MakeSystem("Nitro_olovi", 460, ParticleSystemRenderMode.Billboard, 1f, 0.35f);
        fireworks = MakeSystem("Salyut", 470, ParticleSystemRenderMode.Billboard, 1f, 0.2f);
        confetti = MakeSystem("Konfetti", 469, ParticleSystemRenderMode.Billboard, 1f, 1f);
        // uchqun va salyut: 3D ko'rinishda yuqoriga sachrab, pastga (+z) tushadi; tepadan ko'rinishda z farq qilmaydi
        foreach (var (ps, gz) in new[] { (sparks, 7f), (fireworks, 1.4f), (confetti, 0.35f) })
        {
            var f = ps.forceOverLifetime;
            f.enabled = true;
            f.space = ParticleSystemSimulationSpace.World;
            f.x = new ParticleSystem.MinMaxCurve(0f);
            f.y = new ParticleSystem.MinMaxCurve(0f);
            f.z = new ParticleSystem.MinMaxCurve(gz);
        }
        var fm = fireworks.main; fm.maxParticles = 1500;
        var cm = confetti.main; cm.maxParticles = 800;
    }

    ParticleSystem fireworks, confetti;

    ParticleSystem MakeSystem(string name, int order, ParticleSystemRenderMode mode, float sizeStart, float sizeEnd)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 600;
        main.startSpeed = 0f;
        var em = ps.emission;
        em.enabled = false;
        var sh = ps.shape;
        sh.enabled = false;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, sizeStart, 1f, sizeEnd));
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = mode;
        if (mode == ParticleSystemRenderMode.Stretch) { r.velocityScale = 0.05f; r.lengthScale = 1.2f; }
        r.sharedMaterial = particleMat;
        r.sortingLayerID = sortingLayer;
        r.sortingOrder = order;
        ps.Play();
        return ps;
    }

    void OnDestroy()
    {
        if (softTex != null) Destroy(softTex);
        if (lineMat != null) Destroy(lineMat);
        if (particleMat != null) Destroy(particleMat);
    }

    public void SetPaused(bool paused)
    {
        foreach (var ps in new[] { smoke, sparks, flames })
        {
            if (ps == null) continue;
            if (paused && ps.isPlaying) ps.Pause();
            else if (!paused && ps.isPaused) ps.Play();
        }
    }

    /// <summary>Yangi poyga: barcha izlar va zarralar tozalanadi.</summary>
    public void Clear()
    {
        foreach (var m in marks) { m.pts.Clear(); m.lr.positionCount = 0; m.open = false; m.closedAt = -999f; }
        foreach (var t in trails.Values) { t.marks[0] = t.marks[1] = null; }
        foreach (var ps in new[] { smoke, sparks, flames, fireworks, confetti }) if (ps != null) ps.Clear();
    }

    Mark GetMark()
    {
        Mark best = null;
        foreach (var m in marks)
            if (!m.open && (best == null || m.closedAt < best.closedAt)) best = m;
        if (best == null || (marks.Count < MaxMarks && time - best.closedAt < MarkFade))
        {
            if (marks.Count < MaxMarks)
            {
                var go = new GameObject("Iz");
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = lineMat;
                lr.useWorldSpace = true;
                lr.widthMultiplier = MarkWidth;
                lr.numCapVertices = 2;
                lr.numCornerVertices = 2;
                lr.alignment = LineAlignment.TransformZ;
                lr.textureMode = LineTextureMode.Stretch;
                lr.sortingLayerID = sortingLayer;
                lr.sortingOrder = 1;   // trassa ustida, to'siq va mashinalar ostida
                lr.positionCount = 0;
                best = new Mark { lr = lr, closedAt = -999f };
                marks.Add(best);
            }
        }
        best.pts.Clear();
        best.lr.positionCount = 0;
        best.open = true;
        best.lr.startColor = best.lr.endColor = MarkColor;
        return best;
    }

    /// <summary>Har kadrda chaqiriladi (o'yin vaqti bilan).</summary>
    public void Tick(IList<CarController> cars, float dt)
    {
        time += dt;
        foreach (var c in cars)
        {
            if (!trails.TryGetValue(c, out var tr)) trails[c] = tr = new Trail();
            bool skid = c.slip > 0.35f && Mathf.Abs(c.speed) > 0.6f;
            for (int w = 0; w < 2; w++)
            {
                Vector3 p = c.LocalToWorld(RearWheels[w].x, RearWheels[w].y);
                p.z = -Relyef.At(p.x, p.y) - 0.002f;
                var m = tr.marks[w];
                if (skid)
                {
                    if (m == null || !m.open || m.pts.Count >= MaxPointsPerMark)
                    {
                        if (m != null && m.open) { m.open = false; m.closedAt = time; }
                        var nm = GetMark();
                        if (m != null && m.pts.Count > 0) nm.pts.Add(m.pts[m.pts.Count - 1]);   // uzluksiz davom
                        tr.marks[w] = m = nm;
                    }
                    if (m.pts.Count == 0 || (m.pts[m.pts.Count - 1] - p).sqrMagnitude > 0.03f * 0.03f)
                    {
                        m.pts.Add(p);
                        m.lr.positionCount = m.pts.Count;
                        m.lr.SetPosition(m.pts.Count - 1, p);
                        if (m.pts.Count == 1) m.lr.SetPosition(0, p);
                    }
                }
                else if (m != null && m.open)
                {
                    m.open = false;
                    m.closedAt = time;
                    tr.marks[w] = null;
                }
            }

            // tutun
            if (skid)
            {
                tr.smokeAcc += dt * 26f * c.slip * Density;
                while (tr.smokeAcc >= 1f)
                {
                    tr.smokeAcc -= 1f;
                    var wpos = c.LocalToWorld(RearWheels[Random.Range(0, 2)].x - 0.02f, RearWheels[0].y * Random.Range(-1f, 1f));
                    if (c.smokeColor.a > 0f) EmitSmoke(wpos, 0.55f, Color.Lerp(c.smokeColor, Color.white, Random.value * 0.25f));   // garajda tanlangan rang
                    else EmitSmoke(wpos, 0.55f);
                }
            }

            // shikastlangan dvigateldan qora tutun
            if (c.damage > 0.35f)
            {
                tr.damageAcc += dt * (c.damage - 0.25f) * 22f * Density;
                while (tr.damageAcc >= 1f)
                {
                    tr.damageAcc -= 1f;
                    Vector2 pos = c.LocalToWorld(Random.Range(0.06f, 0.14f), Random.Range(-0.04f, 0.04f));
                    float g = Mathf.Lerp(0.55f, 0.22f, c.damage);
                    EmitSmoke(pos, 0.5f + 0.6f * c.damage, new Color(g, g, g));
                }
            }

            // to'siqqa ishqalanib borganda — to'xtovsiz uchqun
            if (c.wallScrape > 0f && Mathf.Abs(c.speed) > 1f)
            {
                tr.scrapeAcc += dt * 55f * Mathf.Clamp01(Mathf.Abs(c.speed) / 4f) * Mathf.Max(0.5f, Density);
                while (tr.scrapeAcc >= 1f)
                {
                    tr.scrapeAcc -= 1f;
                    Vector2 fwd = new Vector2(Mathf.Cos(c.angle), Mathf.Sin(c.angle)) * Mathf.Sign(c.speed);
                    SparkOne(c.lastWallPoint + Random.insideUnitCircle * 0.02f, -fwd * Random.Range(0.8f, 2.2f) - c.lastWallNormal * Random.Range(0f, 0.8f));
                }
            }

            // sport chiqindi quvuri: gaz qo'yib yuborilganda (yuqori tezlikda) quvurdan "otilib" chiqadigan olov
            if (c.sportExhaust)
            {
                tr.popCd -= dt;
                float spd = Mathf.Abs(c.speed);
                if (tr.prevThrottle && !c.throttling && spd > CarController.MaxSpeed * 0.35f && tr.popCd <= 0f)
                {
                    tr.popLeft = Random.Range(0.18f, 0.32f);
                    tr.popCd = 0.6f;
                    OnBackfire?.Invoke(c);
                }
                else if (!c.throttling && spd > CarController.MaxSpeed * 0.5f && tr.popCd <= 0f && Random.value < dt * 1.2f)
                {
                    tr.popLeft = Random.Range(0.08f, 0.14f);   // gazsiz yurishda vaqti-vaqti bilan "taq-tuq"
                    tr.popCd = 0.35f;
                    OnBackfire?.Invoke(c);
                }
                if (tr.popLeft > 0f && flames != null)
                {
                    tr.popLeft -= dt;
                    tr.popAcc += dt * 90f;
                    Vector2 back = -new Vector2(Mathf.Cos(c.angle), Mathf.Sin(c.angle));
                    while (tr.popAcc >= 1f)
                    {
                        tr.popAcc -= 1f;
                        float side = Random.value < 0.5f ? -0.035f : 0.035f;
                        Vector2 pos = c.LocalToWorld(-0.212f, side);
                        var ep = new ParticleSystem.EmitParams
                        {
                            position = new Vector3(pos.x, pos.y, -0.02f - Relyef.At(pos)),
                            velocity = (Vector3)(back * Random.Range(0.4f, 1.0f) + Random.insideUnitCircle * 0.2f),
                            startSize = Random.Range(0.08f, 0.15f),
                            startLifetime = Random.Range(0.09f, 0.18f),
                            startColor = Color.Lerp(new Color(1f, 0.45f, 0.08f), new Color(1f, 0.9f, 0.45f), Random.value)
                        };
                        flames.Emit(ep, 1);
                    }
                }
                tr.prevThrottle = c.throttling;
            }

            // nitro olovi
            if (c.nitroOn)
            {
                tr.flameAcc += dt * 60f * Mathf.Max(0.5f, Density);
                Vector2 back = -new Vector2(Mathf.Cos(c.angle), Mathf.Sin(c.angle));
                while (tr.flameAcc >= 1f)
                {
                    tr.flameAcc -= 1f;
                    Vector2 pos = c.LocalToWorld(-0.215f, Random.Range(-0.03f, 0.03f));
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = new Vector3(pos.x, pos.y, 0f),
                        velocity = (Vector3)(back * Random.Range(0.6f, 1.2f) + Random.insideUnitCircle * 0.15f),
                        startSize = Random.Range(0.07f, 0.12f),
                        startLifetime = Random.Range(0.12f, 0.22f),
                        startColor = c.nitroColor.a > 0f
                            ? Color.Lerp(c.nitroColor, Color.white, Random.value * 0.35f)   // garajda tanlangan rang
                            : Color.Lerp(new Color(1f, 0.85f, 0.3f), new Color(0.35f, 0.7f, 1f), Random.value * 0.6f)
                    };
                    flames.Emit(ep, 1);
                }
            }
        }

        // eski izlarni so'ndirish
        foreach (var m in marks)
        {
            if (m.open || m.pts.Count == 0) continue;
            float k = 1f - (time - m.closedAt) / MarkFade;
            if (k <= 0f) { m.pts.Clear(); m.lr.positionCount = 0; continue; }
            var col = MarkColor;
            col.a *= Mathf.Min(1f, k * 1.5f);
            m.lr.startColor = m.lr.endColor = col;
        }
    }

    public void EmitSmoke(Vector2 pos, float strength) => EmitSmoke(pos, strength, new Color(0.85f, 0.85f, 0.85f));

    public void EmitSmoke(Vector2 pos, float strength, Color col)
    {
        if (smoke == null) return;
        var ep = new ParticleSystem.EmitParams
        {
            position = new Vector3(pos.x, pos.y, -Relyef.At(pos)),
            velocity = (Vector3)(Random.insideUnitCircle * 0.12f),
            startSize = Random.Range(0.14f, 0.22f),
            startLifetime = Random.Range(0.6f, 1.1f),
            startColor = new Color(col.r, col.g, col.b, 0.35f * strength)
        };
        smoke.Emit(ep, 1);
    }

    /// <summary>Urilishda uchqunlar. dir — urilish yo'nalishi (uchqunlar qarama-qarshi tomonga sochiladi).</summary>
    public void Sparks(Vector2 pos, Vector2 dir, float strength)
    {
        if (sparks == null) return;
        int n = Mathf.Clamp(Mathf.RoundToInt((10 + strength * 16f) * Density), 5, 40);
        for (int i = 0; i < n; i++)
        {
            Vector2 v = (-dir * Random.Range(0.4f, 1f) + Random.insideUnitCircle * 0.9f).normalized * Random.Range(1.2f, 3.4f);
            SparkOne(pos, v);
        }
        for (int i = 0; i < 3; i++) EmitSmoke(pos, 0.8f);
    }

    /// <summary>Bitta uchqun: yerdan yuqoriga (−z) sachrab chiqadi, so'ng tushadi.</summary>
    void SparkOne(Vector2 pos, Vector2 v)
    {
        if (sparks == null) return;
        var ep = new ParticleSystem.EmitParams
        {
            position = new Vector3(pos.x, pos.y, -0.03f - Relyef.At(pos)),
            velocity = new Vector3(v.x, v.y, -Random.Range(0.4f, 1.6f)),
            startSize = Random.Range(0.025f, 0.05f),
            startLifetime = Random.Range(0.18f, 0.45f),
            startColor = Color.Lerp(new Color(1f, 0.97f, 0.7f), new Color(1f, 0.55f, 0.15f), Random.value)
        };
        sparks.Emit(ep, 1);
    }

    /// <summary>Salyut: havoda (h balandlikda) rangli sharsimon portlash.</summary>
    public void Firework(Vector2 pos, float h, Color col)
    {
        if (fireworks == null) return;
        int n = Mathf.RoundToInt(70 * Mathf.Max(0.5f, Density));
        for (int i = 0; i < n; i++)
        {
            Vector3 v = Random.onUnitSphere * Random.Range(0.45f, 0.75f);
            var ep = new ParticleSystem.EmitParams
            {
                position = new Vector3(pos.x, pos.y, -h),
                velocity = v,
                startSize = Random.Range(0.03f, 0.05f),
                startLifetime = Random.Range(0.8f, 1.2f),
                startColor = Color.Lerp(col, Color.white, Random.value * 0.3f)
            };
            fireworks.Emit(ep, 1);
        }
    }

    /// <summary>Konfetti: mashina ustidan sekin tushadigan rangli parchalar.</summary>
    public void Confetti(Vector2 pos, float radius, int n)
    {
        if (confetti == null) return;
        for (int i = 0; i < n; i++)
        {
            var o = Random.insideUnitCircle * radius;
            var ep = new ParticleSystem.EmitParams
            {
                position = new Vector3(pos.x + o.x, pos.y + o.y, -Random.Range(0.6f, 1.1f)),
                velocity = new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(-0.15f, 0.15f), 0f),
                startSize = Random.Range(0.015f, 0.03f),
                startLifetime = Random.Range(2f, 3f),
                startColor = Color.HSVToRGB(Random.value, 0.75f, 1f)
            };
            confetti.Emit(ep, 1);
        }
    }
}
