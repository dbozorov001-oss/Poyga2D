using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 2-bosqich (2C): takroriy ko'rish (replay) va foto rejimi.
/// Poyga davomida har 1/30 soniyada barcha mashinalarning holati yoziladi; natija oynasidan "Takror" bilan
/// qayta ko'rish mumkin (tezlik, orqaga/oldinga, boshqa mashinani kuzatish, kamera turlari).
/// Foto rejimi pauzadan ochiladi: kamera mashina atrofida aylanadi, rasm PNG fayl bo'lib saqlanadi.
/// </summary>
public partial class RaceManager
{
    const float ReplayStep = 1f / 30f;
    const int ReplayStride = 5;                       // x, y, burchak, nitro, faol
    readonly List<float> replayData = new List<float>();
    int replayFrames;
    float replayAcc, replayTime, replaySpeed = 1f;
    bool replayPaused;
    int replayTargetIdx;
    State replayReturn = State.Result;

    // foto rejimi
    float photoYaw, photoPitch = 28f, photoDist = 1.4f;
    bool photoHideUI, photoBusy;
    string lastPhoto = "";

    CarController CamTarget => state == State.Replay && replayTargetIdx >= 0 && replayTargetIdx < cars.Length ? cars[replayTargetIdx] : player;
    bool HasReplay => replayFrames > 10;

    void ReplayReset()
    {
        replayData.Clear();
        replayFrames = 0;
        replayAcc = 0f;
    }

    /// <summary>UpdateRace ichidan: belgilangan qadam bilan barcha mashinalar holatini yozadi.</summary>
    void ReplayRecord(float dt)
    {
        replayAcc += dt;
        if (replayFrames > 0 && replayAcc < ReplayStep) return;
        replayAcc = replayFrames == 0 ? 0f : replayAcc - ReplayStep;
        if (replayFrames > 30 * 60 * 6) return;   // 6 daqiqadan uzun bo'lsa yozilmaydi
        foreach (var c in cars)
        {
            Vector2 p = c.transform.position;
            replayData.Add(p.x);
            replayData.Add(p.y);
            replayData.Add(c.angle);
            replayData.Add(c.nitroOn ? 1f : 0f);
            replayData.Add(c.gameObject.activeSelf ? 1f : 0f);
        }
        replayFrames++;
    }

    float ReplayLength => (replayFrames - 1) * ReplayStep;

    void StartReplay()
    {
        if (!HasReplay) return;
        replayReturn = state;
        state = State.Replay;
        replayTime = 0f;
        replaySpeed = 1f;
        replayPaused = false;
        replayTargetIdx = System.Array.IndexOf(cars, player);
        if (fx != null) fx.Clear();
        camSnap = true;
        ApplyReplayFrame(0f, 0f);
    }

    void StopReplay()
    {
        ApplyReplayFrame(ReplayLength, 0f);
        state = replayReturn == State.Replay ? State.Result : replayReturn;
        camSnap = true;
    }

    void UpdateReplay(float dt)
    {
        if (cinema) CinemaTick(dt);
        if (state != State.Replay) { replayStepNow = 0f; return; }
        float step = replayPaused ? 0f : dt * replaySpeed;
        replayStepNow = step;
        replayTime = Mathf.Clamp(replayTime + step, 0f, ReplayLength);
        ApplyReplayFrame(replayTime, step);
        if (replayTime >= ReplayLength) replayPaused = true;
        if (fx != null && step > 0f)
        {
            var act = new List<CarController>();
            foreach (var c in cars) if (c.gameObject.activeSelf) act.Add(c);
            fx.Tick(act, step);
        }
    }

    /// <summary>Yozuvdagi t vaqtga mos holatni mashinalarga qo'yadi (ikki kadr orasida silliq).</summary>
    void ApplyReplayFrame(float t, float step)
    {
        if (replayFrames == 0) return;
        float f = Mathf.Clamp(t / ReplayStep, 0f, replayFrames - 1);
        int a = Mathf.FloorToInt(f), b = Mathf.Min(a + 1, replayFrames - 1);
        float k = f - a;
        for (int i = 0; i < cars.Length; i++)
        {
            int ia = (a * cars.Length + i) * ReplayStride, ib = (b * cars.Length + i) * ReplayStride;
            if (ib + 4 >= replayData.Count) continue;
            var c = cars[i];
            bool active = replayData[ia + 4] > 0.5f;
            if (c.gameObject.activeSelf != active) c.gameObject.SetActive(active);
            Vector2 pa = new Vector2(replayData[ia], replayData[ia + 1]), pb = new Vector2(replayData[ib], replayData[ib + 1]);
            Vector2 p = Vector2.Lerp(pa, pb, k);
            float ang = replayData[ia + 2] + CarController.WrapAngle(replayData[ib + 2] - replayData[ia + 2]) * k;
            Vector2 old = c.transform.position;
            c.transform.position = new Vector3(p.x, p.y, c.transform.position.z);
            c.angle = ang;
            c.transform.rotation = Quaternion.Euler(0f, 0f, ang * Mathf.Rad2Deg);
            c.nitroOn = replayData[ia + 3] > 0.5f;
            c.speed = step > 0f ? (p - old).magnitude / step : (pb - pa).magnitude / ReplayStep;
            c.slip = 0f;
            c.throttling = true;
            if (track != null) c.idx = track.Nearest(p, c.idx, out _);
        }
    }

    void ReplaySeek(float delta)
    {
        replayTime = Mathf.Clamp(replayTime + delta, 0f, ReplayLength);
        if (fx != null) fx.Clear();
        ApplyReplayFrame(replayTime, 0f);
        camSnap = true;
        if (replayTime < ReplayLength) replayPaused = false;
    }

    void ReplayNextCar()
    {
        for (int n = 1; n <= cars.Length; n++)
        {
            int i = (replayTargetIdx + n) % cars.Length;
            if (cars[i].gameObject.activeSelf) { replayTargetIdx = i; break; }
        }
        camSnap = true;
    }

    void HandleReplayKeys(Keyboard k)
    {
        if (k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame) { StopReplay(); return; }
        if (k.spaceKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame)
        {
            if (replayTime >= ReplayLength) { replayTime = 0f; if (fx != null) fx.Clear(); }
            replayPaused = !replayPaused;
        }
        if (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) ReplaySeek(-5f);
        if (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) ReplaySeek(5f);
        if (k.digit1Key.wasPressedThisFrame) replaySpeed = 0.5f;
        if (k.digit2Key.wasPressedThisFrame) replaySpeed = 1f;
        if (k.digit3Key.wasPressedThisFrame) replaySpeed = 2f;
        if (k.tabKey.wasPressedThisFrame) ReplayNextCar();
    }

    void DrawReplayHud()
    {
        var target = CamTarget;
        var top = new Rect(VW / 2 - 170, Safe, 340, 62);
        PanelBox(top, 16, 0.9f);
        Icon(new Rect(top.x + 16, top.y + 19, 24, 24), circleTex, RedC * (Mathf.PingPong(Time.unscaledTime * 2f, 1f) > 0.5f ? 1f : 0.5f));
        Text(new Rect(top.x + 50, top.y + 4, 150, 30), "TAKROR", 24, Color.white, true, TextAnchor.MiddleLeft);
        Text(new Rect(top.x + 50, top.y + 32, 280, 22), Til.F("Kuzatilmoqda: {0}", Til.T(target != null ? target.carName : "")), 14, Muted, true, TextAnchor.MiddleLeft, false);
        Text(new Rect(top.xMax - 130, top.y + 4, 116, 30), Fmt(Mathf.Max(0.0001f, replayTime)), 20, Gold, true, TextAnchor.MiddleRight);
        Text(new Rect(top.xMax - 130, top.y + 32, 116, 22), "x" + replaySpeed.ToString("0.#"), 15, Muted, true, TextAnchor.MiddleRight, false);

        // vaqt chizig'i
        var bar = new Rect(VW / 2 - 400, VH - Safe - 128, 800, 12);
        Box(bar, new Color(0f, 0f, 0f, 0.5f), 6);
        float k = ReplayLength > 0f ? replayTime / ReplayLength : 0f;
        Box(new Rect(bar.x, bar.y, Mathf.Max(12f, bar.width * k), bar.height), Gold, 6);
        // sichqoncha bilan vaqtni tanlash
        var hit = new Rect(bar.x, bar.y - 10, bar.width, bar.height + 20);
        if (Event.current.type == EventType.MouseDown && hit.Contains(Event.current.mousePosition))
        {
            replayTime = Mathf.Clamp01((Event.current.mousePosition.x - bar.x) / bar.width) * ReplayLength;
            ReplaySeek(0f);
            Event.current.Use();
        }

        // tugmalar
        float bw = 118f, gap = 10f, y = VH - Safe - 100;
        float x = VW / 2 - (6 * bw + 5 * gap) / 2f;
        if (Button(new Rect(x, y, bw, 52), "-5 s", true, false, 18, 14f)) ReplaySeek(-5f);
        x += bw + gap;
        if (Button(new Rect(x, y, bw, 52), replayPaused ? "Davom" : "Pauza", true, true, 18, 14f))
        {
            if (replayTime >= ReplayLength) { replayTime = 0f; if (fx != null) fx.Clear(); }
            replayPaused = !replayPaused;
        }
        x += bw + gap;
        if (Button(new Rect(x, y, bw, 52), "+5 s", true, false, 18, 14f)) ReplaySeek(5f);
        x += bw + gap;
        if (Button(new Rect(x, y, bw, 52), "x" + replaySpeed.ToString("0.#"), true, false, 18, 14f))
            replaySpeed = replaySpeed >= 2f ? 0.5f : replaySpeed * 2f;
        x += bw + gap;
        if (Button(new Rect(x, y, bw, 52), "Mashina", true, false, 17, 14f)) ReplayNextCar();
        x += bw + gap;
        if (Button(new Rect(x, y, bw, 52), "Chiqish", true, false, 18, 14f)) { StopReplay(); return; }
        if (Button(CamBtn, "", true, false, 22, 16f)) CycleCamera();
        var cb = CamBtn.center;
        Box(new Rect(cb.x - 7, cb.y - 14, 14, 6), Color.white, 2);
        Box(new Rect(cb.x - 16, cb.y - 10, 32, 22), Color.white, 5);
        Icon(new Rect(cb.x - 8, cb.y - 7, 16, 16), circleTex, new Color(0.17f, 0.2f, 0.29f));
        Text(new Rect(0, VH - Safe - 30, VW, 26), "Probel — pauza  •  ← / → — 5 soniya  •  1 2 3 — tezlik  •  Tab — mashina  •  C — kamera  •  Esc — chiqish", 14, Muted);
    }

    /// <summary>Natija oynalarida: panel chetidagi "Takror" tugmasi.</summary>
    void DrawReplayBadge(Rect panel)
    {
        if (!HasReplay) return;
        if (Button(new Rect(panel.x + 20, panel.y - 22, 140, 38), "Takror", true, false, 17, 19f)) StartReplay();
    }

    // ------------------------------------------------------------------ foto rejimi
    void EnterPhoto()
    {
        if (player == null) return;
        photoYaw = player.angle * Mathf.Rad2Deg + 200f;
        photoPitch = 26f;
        photoDist = 1.3f;
        photoHideUI = false;
        state = State.Photo;
    }

    void HandlePhotoKeys(Keyboard k)
    {
        if (k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame) { state = State.Paused; camSnap = true; return; }
        if (k.enterKey.wasPressedThisFrame || k.f12Key.wasPressedThisFrame) TakePhoto();
        if (k.hKey.wasPressedThisFrame) photoHideUI = !photoHideUI;
    }

    void UpdatePhotoCamera(Camera cam, float dt)
    {
        var k = Keyboard.current;
        if (k != null)
        {
            float rot = (k.rightArrowKey.isPressed || k.dKey.isPressed ? 1f : 0f) - (k.leftArrowKey.isPressed || k.aKey.isPressed ? 1f : 0f);
            float pit = (k.upArrowKey.isPressed || k.wKey.isPressed ? 1f : 0f) - (k.downArrowKey.isPressed || k.sKey.isPressed ? 1f : 0f);
            float zm = (k.eKey.isPressed ? 1f : 0f) - (k.qKey.isPressed ? 1f : 0f);
            photoYaw += rot * 90f * dt;
            photoPitch = Mathf.Clamp(photoPitch + pit * 50f * dt, 4f, 85f);
            photoDist = Mathf.Clamp(photoDist * (1f - zm * 1.2f * dt), 0.35f, 6f);
        }
        var m = Mouse.current;
        if (m != null)
        {
            if (m.leftButton.isPressed && !photoBusy)
            {
                Vector2 d = m.delta.ReadValue();
                photoYaw -= d.x * 0.25f;
                photoPitch = Mathf.Clamp(photoPitch - d.y * 0.2f, 4f, 85f);
            }
            float wheel = m.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) > 0.01f) photoDist = Mathf.Clamp(photoDist * (wheel > 0 ? 0.9f : 1.1f), 0.35f, 6f);
        }
        Vector2 c = player.transform.position;
        float yr = photoYaw * Mathf.Deg2Rad, pr = photoPitch * Mathf.Deg2Rad;
        var eye = new Vector3(c.x + Mathf.Cos(yr) * Mathf.Cos(pr) * photoDist, c.y + Mathf.Sin(yr) * Mathf.Cos(pr) * photoDist, -Mathf.Sin(pr) * photoDist - 0.02f);
        cam.orthographic = false;
        SetCamRenderer(cam, true);
        cam.fieldOfView = 50f;
        cam.nearClipPlane = 0.02f;
        cam.farClipPlane = 100f;
        cam.backgroundColor = weather != null ? weather.Sky : SkyColor;
        cam.transform.position = eye;
        cam.transform.rotation = Quaternion.LookRotation(new Vector3(c.x, c.y, -0.05f) - eye, Vector3.back);
    }

    void TakePhoto()
    {
        if (!photoBusy) StartCoroutine(PhotoRoutine());
    }

    IEnumerator PhotoRoutine()
    {
        photoBusy = true;
        bool hidden = photoHideUI;
        photoHideUI = true;
        yield return null;                       // interfeyssiz bir kadr chizilsin
        yield return new WaitForEndOfFrame();
        var tex = ScreenCapture.CaptureScreenshotAsTexture();
        photoHideUI = hidden;
        try
        {
            string dir = Path.Combine(Application.persistentDataPath, "Rasmlar");
            Directory.CreateDirectory(dir);
            lastPhoto = Path.Combine(dir, "poyga2d_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
            File.WriteAllBytes(lastPhoto, tex.EncodeToPNG());
            Toast(Til.T("Rasm saqlandi"), GreenC);
            Play(pickupClip);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Rasmni saqlab bo'lmadi: " + e.Message);
            Toast(Til.T("Rasmni saqlab bo'lmadi"), RedC);
        }
        Destroy(tex);
        photoBusy = false;
    }

    void DrawPhotoHud()
    {
        if (photoHideUI) return;
        var top = new Rect(VW / 2 - 160, Safe, 320, 50);
        PanelBox(top, 16, 0.85f);
        Text(top, "FOTO REJIMI", 24, Color.white, true);
        float bw = 170f, y = VH - Safe - 70, x = VW / 2 - (3 * bw + 20) / 2f;
        if (Button(new Rect(x, y, bw, 56), "Rasmga olish", true, true, 19, 16f)) TakePhoto();
        if (Button(new Rect(x + bw + 10, y, bw, 56), "Yashirish (H)", true, false, 17, 16f)) photoHideUI = true;
        if (Button(new Rect(x + 2 * (bw + 10), y, bw, 56), "Orqaga", true, false, 19, 16f)) { state = State.Paused; camSnap = true; }
        Text(new Rect(0, y - 34, VW, 24), "Sichqoncha / A D W S — aylantirish  •  Q E yoki g'ildirak — yaqinlashtirish  •  Enter — rasm", 14, Muted);
        if (!string.IsNullOrEmpty(lastPhoto))
            Text(new Rect(0, y - 60, VW, 22), lastPhoto, 12, new Color(0.7f, 0.9f, 0.7f), false, TextAnchor.MiddleCenter, true);
    }
}
