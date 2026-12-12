using System;
using UnityEngine;
using UnityEngine.UI;

namespace Scenario
{
    /// <summary>
    /// Poyga mini-o'yini (prototip): MX2 «burilish chizig'i» (surish) va MX3 «nitro» (bosib turish).
    /// Natija race_result (0..3) sifatida ssenariy dvigateliga qaytariladi.
    /// </summary>
    public class RaceMiniGame : MonoBehaviour
    {
        public sealed class Config
        {
            public string title;
            public int corners = 5;
            public float secondsPerCorner = 2.4f;
            public int crashAfter = 3;     // nechta ketma-ket xatodan keyin yo'ldan chiqadi
            public bool practice;          // mashq: xavfsiz sinov, yo'ldan chiqish yo'q
            public bool engineWeak;        // f_engine == 0: dvigatel tez qiziydi
            public bool risk;              // f_risk_plan == 1: hujum rejimi, nitro zonasi kengroq
            public string modeNote;        // rejim tavsifi (yomg'ir/sirpanish va h.k.)
        }

        enum State { Idle, Intro, Corner, Nitro, Result }

        RectTransform root;
        Text titleText, infoText, arrowText, statusText, hintText, resultText, nitroValue;
        RectTransform timerFill, nitroFill, zoneRect;
        Button startBtn, continueBtn;
        GameObject nitroGroup, debugGroup;
        SwipePad pad;
        HoldButton hold;

        Config cfg; Action<int> done; State state = State.Idle;
        int cornerIdx, hits, consecutiveMisses, finalResult;
        SwipePad.Dir target;
        float timeLeft, charge, nitroScore, nitroTimeout, zoneMin, zoneMax, chargeRate;
        bool crashed, holding;

        public static string ResultName(int r)
        {
            switch (r) { case 3: return "G'alaba"; case 2: return "Podium"; case 1: return "Tugatdi"; default: return "Yo'ldan chiqdi (DNF)"; }
        }

        public void Hide()
        {
            state = State.Idle; holding = false; done = null;
            if (root != null) root.gameObject.SetActive(false);
        }

        public bool IsActive { get { return root != null && root.gameObject.activeSelf; } }

        // ------------------------------------------------------------------ UI qurish
        public void Build(Transform parent)
        {
            root = UiKit.Rect(parent, "RacePanel", new Vector2(0, 0), new Vector2(1, 0.74f), Vector2.zero, Vector2.zero);
            var bg = root.gameObject.AddComponent<Image>();
            bg.color = new Color(0.07f, 0.09f, 0.12f, 0.96f);

            // surish maydoni (butun panel)
            var padImg = UiKit.Box(root, "SwipePad", new Color(1, 1, 1, 0.001f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            pad = padImg.gameObject.AddComponent<SwipePad>();
            pad.Swiped += OnSwiped;

            titleText = UiKit.Label(root, "Title", "", 46, UiKit.Accent, TextAnchor.UpperCenter, new Vector2(0, 0.88f), new Vector2(1, 1), new Vector2(30, 0), new Vector2(-30, -20), FontStyle.Bold);
            infoText = UiKit.Label(root, "Info", "", 34, UiKit.Text, TextAnchor.UpperCenter, new Vector2(0, 0.66f), new Vector2(1, 0.88f), new Vector2(40, 0), new Vector2(-40, 0));
            arrowText = UiKit.Label(root, "Arrow", "", 280, UiKit.Text, TextAnchor.MiddleCenter, new Vector2(0, 0.36f), new Vector2(1, 0.68f), Vector2.zero, Vector2.zero, FontStyle.Bold);

            // burilish taymeri
            UiKit.Box(root, "TimerBg", UiKit.PanelLight, new Vector2(0.1f, 0.31f), new Vector2(0.9f, 0.34f), Vector2.zero, Vector2.zero);
            Image fill = UiKit.Box(root, "TimerFill", UiKit.Accent, new Vector2(0.1f, 0.31f), new Vector2(0.9f, 0.34f), Vector2.zero, Vector2.zero);
            timerFill = fill.rectTransform;
            statusText = UiKit.Label(root, "Status", "", 34, UiKit.Dim, TextAnchor.MiddleCenter, new Vector2(0, 0.24f), new Vector2(1, 0.31f), new Vector2(30, 0), new Vector2(-30, 0));

            // nitro guruhi
            nitroGroup = UiKit.Rect(root, "NitroGroup", new Vector2(0, 0.06f), new Vector2(1, 0.34f), Vector2.zero, Vector2.zero).gameObject;
            UiKit.Box(nitroGroup.transform, "NitroBg", UiKit.PanelLight, new Vector2(0.1f, 0.62f), new Vector2(0.9f, 0.82f), Vector2.zero, Vector2.zero);
            Image zone = UiKit.Box(nitroGroup.transform, "NitroZone", new Color(0.3f, 0.75f, 0.35f, 0.9f), new Vector2(0.55f, 0.62f), new Vector2(0.85f, 0.82f), Vector2.zero, Vector2.zero);
            zoneRect = zone.rectTransform;
            Image nf = UiKit.Box(nitroGroup.transform, "NitroFill", new Color(0.35f, 0.65f, 1f, 0.85f), new Vector2(0.1f, 0.62f), new Vector2(0.1f, 0.82f), Vector2.zero, Vector2.zero);
            nitroFill = nf.rectTransform;
            nitroValue = UiKit.Label(nitroGroup.transform, "NitroValue", "", 30, UiKit.Text, TextAnchor.MiddleCenter, new Vector2(0.1f, 0.84f), new Vector2(0.9f, 1f), Vector2.zero, Vector2.zero);
            Button hb = UiKit.Btn(nitroGroup.transform, "HoldBtn", "NITRO: bosib turing", 44, new Color32(0x1E, 0x88, 0xE5, 0xFF), Color.white,
                                  new Vector2(0.15f, 0.0f), new Vector2(0.85f, 0.56f), Vector2.zero, Vector2.zero);
            hold = hb.gameObject.AddComponent<HoldButton>();
            hold.Pressed += () => { holding = true; };
            hold.Released += OnNitroReleased;
            hb.onClick.RemoveAllListeners();

            hintText = UiKit.Label(root, "Hint", "", 32, UiKit.Dim, TextAnchor.MiddleCenter, new Vector2(0, 0.17f), new Vector2(1, 0.24f), new Vector2(40, 0), new Vector2(-40, 0));
            resultText = UiKit.Label(root, "Result", "", 40, UiKit.Text, TextAnchor.MiddleCenter, new Vector2(0, 0.36f), new Vector2(1, 0.66f), new Vector2(40, 0), new Vector2(-40, 0), FontStyle.Bold);

            startBtn = UiKit.Btn(root, "StartBtn", "BOSHLASH", 54, UiKit.Accent, Color.black, new Vector2(0.2f, 0.07f), new Vector2(0.8f, 0.17f), Vector2.zero, Vector2.zero);
            startBtn.onClick.AddListener(StartRace);
            continueBtn = UiKit.Btn(root, "ContinueBtn", "DAVOM ETISH", 54, UiKit.Good, Color.white, new Vector2(0.2f, 0.07f), new Vector2(0.8f, 0.17f), Vector2.zero, Vector2.zero);
            continueBtn.onClick.AddListener(() => Complete(finalResult));

            // sinov tugmalari (ssenariy yo'llarini tez tekshirish uchun)
            debugGroup = UiKit.Rect(root, "DebugGroup", new Vector2(0, 0), new Vector2(1, 0.07f), Vector2.zero, Vector2.zero).gameObject;
            UiKit.Label(debugGroup.transform, "DbgLabel", "Sinov: natijani tanlash", 26, UiKit.Dim, TextAnchor.MiddleLeft, new Vector2(0.02f, 0), new Vector2(0.34f, 1), Vector2.zero, Vector2.zero);
            for (int i = 0; i < 4; i++)
            {
                int r = i;
                Button b = UiKit.Btn(debugGroup.transform, "Dbg" + r, r + " " + ShortName(r), 26, UiKit.PanelLight, UiKit.Text,
                                     new Vector2(0.35f + 0.16f * i, 0.1f), new Vector2(0.35f + 0.16f * i + 0.15f, 0.9f), Vector2.zero, Vector2.zero);
                b.onClick.AddListener(() => Complete(r));
            }
            root.gameObject.SetActive(false);
        }

        static string ShortName(int r)
        {
            switch (r) { case 3: return "g'alaba"; case 2: return "podium"; case 1: return "tugatdi"; default: return "DNF"; }
        }

        // ------------------------------------------------------------------ boshqaruv
        public void Begin(Config c, Action<int> onDone, bool showDebug)
        {
            cfg = c; done = onDone; state = State.Intro;
            cornerIdx = 0; hits = 0; consecutiveMisses = 0; crashed = false; nitroScore = 0; holding = false; charge = 0;
            root.gameObject.SetActive(true);
            debugGroup.SetActive(showDebug);
            titleText.text = c.title;
            infoText.text = "Burilish (MX2): ko'rsatilgan tomonga ekranni suring.\nNitro (MX3): tugmani bosib turing va yashil zonada qo'yib yuboring.\n" + (string.IsNullOrEmpty(c.modeNote) ? "" : c.modeNote);
            arrowText.text = ""; statusText.text = ""; hintText.text = ""; resultText.text = "";
            timerFill.anchorMax = new Vector2(0.1f, 0.34f);
            nitroGroup.SetActive(false);
            startBtn.gameObject.SetActive(true); continueBtn.gameObject.SetActive(false);
            pad.gameObject.SetActive(true);
        }

        void StartRace()
        {
            startBtn.gameObject.SetActive(false);
            infoText.text = cfg.practice ? "Mashq: xato jazosiz. Ko'rsatilgan tomonga suring!" : "Ko'rsatilgan tomonga tez suring!";
            StartCorner();
        }

        void StartCorner()
        {
            state = State.Corner;
            var dirs = new[] { SwipePad.Dir.Left, SwipePad.Dir.Right, SwipePad.Dir.Up, SwipePad.Dir.Down };
            target = dirs[UnityEngine.Random.Range(0, dirs.Length)];
            timeLeft = cfg.secondsPerCorner;
            arrowText.color = UiKit.Text;
            arrowText.text = Arrow(target);
            UpdateStatus();
        }

        static string Arrow(SwipePad.Dir d)
        {
            switch (d) { case SwipePad.Dir.Left: return "◄"; case SwipePad.Dir.Right: return "►"; case SwipePad.Dir.Up: return "▲"; default: return "▼"; }
        }

        void UpdateStatus()
        {
            statusText.text = "Burilish " + Mathf.Min(cornerIdx + 1, cfg.corners) + "/" + cfg.corners + "   Aniq: " + hits + "   Ketma-ket xato: " + consecutiveMisses;
        }

        void OnSwiped(SwipePad.Dir d)
        {
            if (state != State.Corner) return;
            if (d == target) Hit(); else Miss();
        }

        void Hit()
        {
            hits++; consecutiveMisses = 0;
            arrowText.color = UiKit.Good;
            NextCorner();
        }

        void Miss()
        {
            consecutiveMisses++;
            arrowText.color = UiKit.Bad;
            if (!cfg.practice && consecutiveMisses >= cfg.crashAfter)
            {
                crashed = true;
                Finish();
                return;
            }
            NextCorner();
        }

        void NextCorner()
        {
            cornerIdx++;
            if (cornerIdx >= cfg.corners) StartNitro(); else StartCorner();
        }

        void StartNitro()
        {
            state = State.Nitro;
            arrowText.text = "";
            charge = 0; holding = false; nitroTimeout = 7f;
            chargeRate = 100f / 2.4f * (cfg.engineWeak ? 1.5f : 1f);
            zoneMin = cfg.risk ? 50f : 55f; zoneMax = cfg.risk ? 92f : 85f;
            zoneRect.anchorMin = new Vector2(0.1f + 0.8f * zoneMin / 100f, 0.62f);
            zoneRect.anchorMax = new Vector2(0.1f + 0.8f * zoneMax / 100f, 0.82f);
            nitroGroup.SetActive(true);
            nitroFill.anchorMax = new Vector2(0.1f, 0.82f);
            hintText.text = cfg.engineWeak ? "Dvigatel ta'mirlanmagan: tez qiziydi!" : "Dvigatel harorati yaxshi.";
            statusText.text = "Nitro: bosib turing, yashil zonada qo'yib yuboring";
            infoText.text = "";
        }

        void OnNitroReleased()
        {
            holding = false;
            if (state != State.Nitro) return;
            if (charge >= zoneMin && charge <= zoneMax) nitroScore = 1f;
            else if (charge >= 30f && charge < zoneMin) nitroScore = 0.5f;
            else nitroScore = 0f;
            Finish();
        }

        void Update()
        {
            if (!IsActive) return;
            if (state == State.Corner)
            {
                timeLeft -= Time.deltaTime;
                timerFill.anchorMax = new Vector2(0.1f + 0.8f * Mathf.Clamp01(timeLeft / cfg.secondsPerCorner), 0.34f);
                if (timeLeft <= 0f) Miss();
            }
            else if (state == State.Nitro)
            {
                if (holding)
                {
                    charge += chargeRate * Time.deltaTime;
                    if (charge >= 100f)
                    {
                        charge = 100f; nitroScore = 0f;     // qizib ketdi
                        hintText.text = "Dvigatel qizib ketdi!";
                        Finish();
                    }
                }
                else
                {
                    nitroTimeout -= Time.deltaTime;
                    if (nitroTimeout <= 0f) { nitroScore = 0f; Finish(); }
                }
                nitroFill.anchorMax = new Vector2(0.1f + 0.8f * charge / 100f, 0.82f);
                nitroValue.text = Mathf.RoundToInt(charge) + "%   (zona " + Mathf.RoundToInt(zoneMin) + "-" + Mathf.RoundToInt(zoneMax) + "%)";
            }
        }

        void Finish()
        {
            if (state == State.Result) return;
            state = State.Result;
            holding = false;
            nitroGroup.SetActive(false);
            arrowText.text = "";
            int result;
            if (crashed) result = 0;
            else if (cfg.practice) result = hits >= cfg.corners - 1 ? 2 : (hits >= 2 ? 1 : 0);
            else
            {
                float ratio = (hits + nitroScore) / (cfg.corners + 1f);
                result = ratio >= 0.85f ? 3 : ratio >= 0.6f ? 2 : ratio >= 0.35f ? 1 : 0;
            }
            finalResult = result;
            resultText.text = "Aniq burilishlar: " + hits + "/" + cfg.corners + "\nNitro: " + (nitroScore >= 1f ? "aniq" : nitroScore > 0f ? "o'rtacha" : "xato") +
                              "\n\nNATIJA: " + ResultName(result) + " (race_result = " + result + ")" + (crashed ? "\n" + cfg.crashAfter + " ta ketma-ket xato: yo'ldan chiqdi" : "");
            statusText.text = ""; infoText.text = "";
            continueBtn.gameObject.SetActive(true);
        }

        void Complete(int result)
        {
            state = State.Idle;
            root.gameObject.SetActive(false);
            Action<int> cb = done; done = null;
            if (cb != null) cb(result);
        }
    }
}
