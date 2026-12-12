using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Scenario
{
    /// <summary>
    /// «Pit-Lane Mavsumi» o'ynaladigan prototipi: ssenariy assetlarini (ScenarioDatabase) o'qib, dialoglar, tanlovlar,
    /// o'zgaruvchilar paneli, poyga mini-o'yini, yakunlar, saqlash va maqsadlar jurnalini ko'rsatadi.
    /// Interfeys kod orqali quriladi: sahnaga faqat shu komponentni qo'shish kifoya (Scenario → Create Play Scene buni o'zi qiladi).
    /// </summary>
    public class ScenarioGame : MonoBehaviour
    {
        public ScenarioDatabase database;
        [Tooltip("Poyga paneli ostida natijani tanlash tugmalari (ssenariy yo'llarini tez tekshirish uchun)")]
        public bool showDebug = true;

        const string SaveKey = "pitlane.save.v1";

        ScenarioEngine engine;
        RectTransform uiRoot;
        RaceMiniGame race;

        // HUD
        Text sceneTitle, missionText;
        readonly Text[] chips = new Text[4];
        Button skipBtn;
        Text skipLabel;
        bool skipRead;

        // asosiy ko'rinish
        Image bgImage, portrait;
        Text locationText, initials, speakerText, bodyText, hintText, toastText;
        GameObject dialogueBox, portraitGroup;
        Button tapCatcher;
        GameObject choicePanel;
        Text questionText;
        RectTransform choiceList;
        float toastTimer;

        // qo'shimcha panellar
        GameObject journalPanel, menuPanel, endPanel;
        Text journalText, endTitle, endBody;
        Button continueBtn;

        readonly List<string> log = new List<string>();

        static readonly Dictionary<string, Color> SpeakerColors = new Dictionary<string, Color>
        {
            { "P01", new Color32(0x4C, 0xAF, 0x50, 0xFF) }, { "P02", new Color32(0xE5, 0x73, 0x73, 0xFF) },
            { "P03", new Color32(0xFF, 0xD5, 0x4F, 0xFF) }, { "P04", new Color32(0x64, 0xB5, 0xF6, 0xFF) },
            { "P05", new Color32(0xBA, 0x68, 0xC8, 0xFF) }, { "PLAYER", new Color32(0x4C, 0xAF, 0x50, 0xFF) }
        };

        // ------------------------------------------------------------------ boshlanish
        void Start()
        {
            if (database == null)
            {
                Debug.LogError("[ScenarioGame] database biriktirilmagan. Scenario → Create Play Scene menyusini bajaring.");
                return;
            }
            EnsureEventSystem();
            BuildUi();
            engine = database.CreateEngine();
            ShowMenu();
        }

        static void EnsureEventSystem()
        {
            EventSystem es = FindAnyObjectByType<EventSystem>();
            Type isType = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (es == null)
            {
                var go = new GameObject("EventSystem", typeof(EventSystem));
                if (isType != null) go.AddComponent(isType); else go.AddComponent<StandaloneInputModule>();
                return;
            }
            // loyihada faqat yangi Input System bo'lsa, eski modul xato beradi: almashtiramiz
            var old = es.GetComponent<StandaloneInputModule>();
            if (old != null && isType != null)
            {
                Destroy(old);
                if (es.GetComponent(isType) == null) es.gameObject.AddComponent(isType);
            }
            else if (isType != null && es.GetComponent<BaseInputModule>() == null) es.gameObject.AddComponent(isType);
        }

        // ------------------------------------------------------------------ interfeysni qurish
        void BuildUi()
        {
            var canvasGo = new GameObject("PitLaneCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            uiRoot = (RectTransform)canvasGo.transform;

            bgImage = UiKit.Box(uiRoot, "Background", UiKit.Bg, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // --- HUD (tepada)
            Image hud = UiKit.Box(uiRoot, "Hud", new Color(0, 0, 0, 0.35f), new Vector2(0, 0.86f), Vector2.one, Vector2.zero, Vector2.zero);
            sceneTitle = UiKit.Label(hud.transform, "SceneTitle", "", 36, UiKit.Text, TextAnchor.MiddleLeft, new Vector2(0, 0.66f), new Vector2(0.62f, 1f), new Vector2(24, 0), new Vector2(0, -8), FontStyle.Bold);
            missionText = UiKit.Label(hud.transform, "MissionText", "", 26, UiKit.Dim, TextAnchor.MiddleLeft, new Vector2(0, 0.42f), new Vector2(0.62f, 0.68f), new Vector2(24, 0), Vector2.zero);
            Button journalBtn = UiKit.Btn(hud.transform, "JournalBtn", "Jurnal", 28, UiKit.PanelLight, UiKit.Text, new Vector2(0.64f, 0.58f), new Vector2(0.80f, 0.96f), Vector2.zero, Vector2.zero);
            journalBtn.onClick.AddListener(ToggleJournal);
            skipBtn = UiKit.Btn(hud.transform, "SkipBtn", "O'tkazish: yo'q", 24, UiKit.PanelLight, UiKit.Text, new Vector2(0.81f, 0.58f), new Vector2(0.985f, 0.96f), Vector2.zero, Vector2.zero);
            skipLabel = skipBtn.GetComponentInChildren<Text>();
            skipBtn.onClick.AddListener(() => { skipRead = !skipRead; skipLabel.text = "O'tkazish: " + (skipRead ? "ha" : "yo'q"); if (engine != null && engine.Current != null && engine.Current.kind == PromptKind.Line && menuPanel != null && !menuPanel.activeSelf) Refresh(); });
            string[] names = { "Byudjet", "Ishonch", "Dalil", "Ochko" };
            for (int i = 0; i < 4; i++)
            {
                float x0 = 0.01f + i * 0.2475f;
                Image chip = UiKit.Box(hud.transform, "Chip" + i, UiKit.PanelLight, new Vector2(x0, 0.04f), new Vector2(x0 + 0.235f, 0.40f), Vector2.zero, Vector2.zero);
                chips[i] = UiKit.Label(chip.transform, "Value", names[i], 26, UiKit.Text, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(4, 0), new Vector2(-4, 0), FontStyle.Bold);
            }

            // --- markaz: joy va personaj
            locationText = UiKit.Label(uiRoot, "Location", "", 30, UiKit.Dim, TextAnchor.MiddleCenter, new Vector2(0, 0.76f), new Vector2(1, 0.85f), new Vector2(30, 0), new Vector2(-30, 0), FontStyle.Italic);
            portraitGroup = UiKit.Rect(uiRoot, "PortraitGroup", new Vector2(0.3f, 0.52f), new Vector2(0.7f, 0.76f), Vector2.zero, Vector2.zero).gameObject;
            portrait = UiKit.Box(portraitGroup.transform, "Portrait", UiKit.PanelLight, new Vector2(0.15f, 0.0f), new Vector2(0.85f, 1f), Vector2.zero, Vector2.zero);
            initials = UiKit.Label(portrait.transform, "Initials", "", 120, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold);

            // --- toast
            toastText = UiKit.Label(uiRoot, "Toast", "", 38, UiKit.Accent, TextAnchor.MiddleCenter, new Vector2(0, 0.45f), new Vector2(1, 0.52f), new Vector2(30, 0), new Vector2(-30, 0), FontStyle.Bold);

            // --- tegib davom etish maydoni (dialog ostida)
            tapCatcher = UiKit.Btn(uiRoot, "TapCatcher", "", 20, new Color(1, 1, 1, 0.001f), UiKit.Text, new Vector2(0, 0), new Vector2(1, 0.86f), Vector2.zero, Vector2.zero);
            tapCatcher.onClick.AddListener(OnTap);

            // --- dialog oynasi
            Image box = UiKit.Box(uiRoot, "DialogueBox", UiKit.Panel, new Vector2(0.03f, 0.03f), new Vector2(0.97f, 0.43f), Vector2.zero, Vector2.zero);
            box.raycastTarget = false;   // tegish tapCatcher'ga o'tsin
            dialogueBox = box.gameObject;
            speakerText = UiKit.Label(box.transform, "Speaker", "", 40, UiKit.Accent, TextAnchor.UpperLeft, new Vector2(0, 0.82f), new Vector2(1, 1), new Vector2(36, 0), new Vector2(-36, -14), FontStyle.Bold);
            bodyText = UiKit.Label(box.transform, "Body", "", 44, UiKit.Text, TextAnchor.UpperLeft, new Vector2(0, 0.14f), new Vector2(1, 0.82f), new Vector2(36, 0), new Vector2(-36, 0));
            hintText = UiKit.Label(box.transform, "Hint", "bosing  ►", 28, UiKit.Dim, TextAnchor.LowerRight, new Vector2(0, 0), new Vector2(1, 0.14f), new Vector2(36, 8), new Vector2(-36, 0));

            // --- tanlov paneli
            Image cp = UiKit.Box(uiRoot, "ChoicePanel", UiKit.Panel, new Vector2(0.03f, 0.03f), new Vector2(0.97f, 0.47f), Vector2.zero, Vector2.zero);
            choicePanel = cp.gameObject;
            questionText = UiKit.Label(cp.transform, "Question", "", 38, UiKit.Accent, TextAnchor.MiddleLeft, new Vector2(0, 0.84f), new Vector2(1, 1), new Vector2(30, 0), new Vector2(-30, -6), FontStyle.Bold);
            choiceList = UiKit.Rect(cp.transform, "ChoiceList", new Vector2(0, 0), new Vector2(1, 0.84f), new Vector2(24, 20), new Vector2(-24, -4));
            var vlg = choiceList.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 16; vlg.childAlignment = TextAnchor.LowerCenter;
            vlg.childControlWidth = true; vlg.childControlHeight = true; vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;

            // --- poyga
            race = new GameObject("RaceMiniGame").AddComponent<RaceMiniGame>();
            race.transform.SetParent(transform, false);
            race.Build(uiRoot);

            BuildJournal(); BuildMenu(); BuildEnd();
            dialogueBox.SetActive(false); choicePanel.SetActive(false); tapCatcher.gameObject.SetActive(false);
        }

        void BuildJournal()
        {
            Image p = UiKit.Box(uiRoot, "JournalPanel", new Color(0.05f, 0.06f, 0.09f, 0.97f), new Vector2(0.04f, 0.1f), new Vector2(0.96f, 0.84f), Vector2.zero, Vector2.zero);
            journalPanel = p.gameObject;
            UiKit.Label(p.transform, "Title", "MAQSADLAR JURNALI", 44, UiKit.Accent, TextAnchor.UpperCenter, new Vector2(0, 0.92f), new Vector2(1, 1), new Vector2(20, 0), new Vector2(-20, -14), FontStyle.Bold);
            journalText = UiKit.Label(p.transform, "Text", "", 32, UiKit.Text, TextAnchor.UpperLeft, new Vector2(0, 0.1f), new Vector2(1, 0.92f), new Vector2(40, 0), new Vector2(-40, 0));
            Button close = UiKit.Btn(p.transform, "Close", "Yopish", 40, UiKit.Accent, Color.black, new Vector2(0.25f, 0.02f), new Vector2(0.75f, 0.09f), Vector2.zero, Vector2.zero);
            close.onClick.AddListener(() => journalPanel.SetActive(false));
            Button toMenu = UiKit.Btn(p.transform, "ToMenu", "Menyu", 36, UiKit.PanelLight, UiKit.Text, new Vector2(0.77f, 0.02f), new Vector2(0.97f, 0.09f), Vector2.zero, Vector2.zero);
            toMenu.onClick.AddListener(() => { journalPanel.SetActive(false); ShowMenu(); });
            journalPanel.SetActive(false);
        }

        void BuildMenu()
        {
            Image p = UiKit.Box(uiRoot, "MenuPanel", new Color(0.05f, 0.06f, 0.09f, 0.98f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            menuPanel = p.gameObject;
            UiKit.Label(p.transform, "Title", "PIT-LANE MAVSUMI", 80, UiKit.Accent, TextAnchor.MiddleCenter, new Vector2(0, 0.66f), new Vector2(1, 0.8f), new Vector2(30, 0), new Vector2(-30, 0), FontStyle.Bold);
            UiKit.Label(p.transform, "Sub", "Poyga menejmenti va hikoyaviy tanlovlar\nO'ynaladigan prototip", 34, UiKit.Dim, TextAnchor.MiddleCenter, new Vector2(0, 0.56f), new Vector2(1, 0.66f), new Vector2(30, 0), new Vector2(-30, 0));
            continueBtn = UiKit.Btn(p.transform, "Continue", "Davom etish", 52, UiKit.Good, Color.white, new Vector2(0.15f, 0.42f), new Vector2(0.85f, 0.5f), Vector2.zero, Vector2.zero);
            continueBtn.onClick.AddListener(ContinueGame);
            Button nb = UiKit.Btn(p.transform, "New", "Yangi o'yin", 52, UiKit.Accent, Color.black, new Vector2(0.15f, 0.31f), new Vector2(0.85f, 0.39f), Vector2.zero, Vector2.zero);
            nb.onClick.AddListener(NewGame);
            UiKit.Label(p.transform, "Credit", "Bozorov Dilshod · 240-23 · Mobile Game Development", 26, UiKit.Dim, TextAnchor.MiddleCenter, new Vector2(0, 0.05f), new Vector2(1, 0.12f), new Vector2(30, 0), new Vector2(-30, 0));
        }

        void BuildEnd()
        {
            Image p = UiKit.Box(uiRoot, "EndPanel", new Color(0.05f, 0.06f, 0.09f, 0.98f), new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.84f), Vector2.zero, Vector2.zero);
            endPanel = p.gameObject;
            endTitle = UiKit.Label(p.transform, "Title", "", 54, UiKit.Accent, TextAnchor.UpperCenter, new Vector2(0, 0.84f), new Vector2(1, 1), new Vector2(30, 0), new Vector2(-30, -20), FontStyle.Bold);
            endBody = UiKit.Label(p.transform, "Body", "", 34, UiKit.Text, TextAnchor.UpperLeft, new Vector2(0, 0.2f), new Vector2(1, 0.84f), new Vector2(40, 0), new Vector2(-40, 0));
            Button again = UiKit.Btn(p.transform, "Again", "Qayta boshlash", 46, UiKit.Accent, Color.black, new Vector2(0.1f, 0.08f), new Vector2(0.9f, 0.16f), Vector2.zero, Vector2.zero);
            again.onClick.AddListener(NewGame);
            endPanel.SetActive(false);
        }

        // ------------------------------------------------------------------ menyu va saqlash
        void ShowMenu()
        {
            bool has = PlayerPrefs.HasKey(SaveKey);
            continueBtn.interactable = has;
            UiKit.SetText(continueBtn, has ? "Davom etish" : "Davom etish (saqlash yo'q)");
            menuPanel.SetActive(true);
        }

        void NewGame()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            log.Clear();
            engine.StartNew();
            menuPanel.SetActive(false); endPanel.SetActive(false); journalPanel.SetActive(false);
            Refresh();
        }

        void ContinueGame()
        {
            SaveData sd = null;
            try { sd = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey)); } catch (Exception) { }
            if (sd == null || !engine.Load(sd)) { NewGame(); return; }
            menuPanel.SetActive(false); endPanel.SetActive(false);
            Toast("Davom etamiz: " + engine.Scene.id + "  " + engine.Scene.title);
            Refresh();
        }

        void Save()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(engine.Save()));
            PlayerPrefs.Save();
        }

        // ------------------------------------------------------------------ harakatlar
        void OnTap()
        {
            if (engine.Current == null || engine.Current.kind != PromptKind.Line) return;
            DoAction(() => engine.Advance());
        }

        void DoAction(Action a)
        {
            int[] before = (int[])engine.State.Clone();
            a();
            ShowDeltas(before);
            Refresh();
        }

        void Refresh()
        {
            int guard = 0;
            while (skipRead && engine.Current != null && engine.Current.kind == PromptKind.Line && engine.ReadLines.Contains(engine.Current.line.id) && guard++ < 1000)
                engine.Advance();
            Save();
            UpdateHud();
            Render(engine.Current);
        }

        // ------------------------------------------------------------------ ko'rsatish
        void Render(Prompt p)
        {
            dialogueBox.SetActive(false); choicePanel.SetActive(false); endPanel.SetActive(false);
            tapCatcher.gameObject.SetActive(false);
            if (p == null) return;
            if (p.kind != PromptKind.Race) race.Hide();
            SceneData sc = p.scene;
            bgImage.color = SceneTint(sc);
            locationText.text = sc != null ? sc.location : "";

            switch (p.kind)
            {
                case PromptKind.Line: RenderLine(p.line); break;
                case PromptKind.Choice: RenderChoice(p); break;
                case PromptKind.Race: RenderRace(sc); break;
                case PromptKind.Ending: RenderEnding(p); break;
                default:
                    portraitGroup.SetActive(false);
                    dialogueBox.SetActive(true);
                    speakerText.text = "Xato";
                    bodyText.text = engine.LastError ?? "Keyingi sahna topilmadi.";
                    hintText.text = "";
                    break;
            }
        }

        static Color SceneTint(SceneData sc)
        {
            if (sc == null) return UiKit.Bg;
            switch (sc.type)
            {
                case SceneType.Race: return new Color32(0x14, 0x2A, 0x1C, 0xFF);
                case SceneType.Branch: return new Color32(0x12, 0x22, 0x33, 0xFF);
                case SceneType.Ending: return new Color32(0x2A, 0x20, 0x10, 0xFF);
                case SceneType.Cutscene: return new Color32(0x22, 0x16, 0x2E, 0xFF);
                case SceneType.Result: return new Color32(0x2E, 0x22, 0x12, 0xFF);
                default: return UiKit.Bg;
            }
        }

        string SpeakerName(string id)
        {
            if (id == "PLAYER") return "Siz (Sardor)";
            CharacterData c = database.FindCharacter(id);
            return c != null ? c.displayName : id;
        }

        void RenderLine(DialogueLine ln)
        {
            dialogueBox.SetActive(true);
            tapCatcher.gameObject.SetActive(true);
            hintText.text = "bosing  ►";
            bodyText.text = ln.text;
            if (ln.speaker == "NARR")
            {
                portraitGroup.SetActive(false);
                speakerText.text = "";
                bodyText.fontStyle = FontStyle.Italic;
                bodyText.color = new Color32(0xD8, 0xDE, 0xEA, 0xFF);
            }
            else
            {
                bodyText.fontStyle = FontStyle.Normal;
                bodyText.color = UiKit.Text;
                portraitGroup.SetActive(true);
                Color col;
                if (!SpeakerColors.TryGetValue(ln.speaker, out col)) col = UiKit.PanelLight;
                portrait.color = col;
                string nm = SpeakerName(ln.speaker);
                initials.text = ln.speaker == "PLAYER" ? "S" : (nm.Length > 0 ? nm.Substring(0, 1) : "?");
                speakerText.text = nm;
                speakerText.color = col;
            }
        }

        void RenderChoice(Prompt p)
        {
            choicePanel.SetActive(true);
            portraitGroup.SetActive(false);
            questionText.text = string.IsNullOrEmpty(p.question) ? "Javobingizni tanlang:" : p.question;
            UiKit.Clear(choiceList);
            foreach (ChoiceOptionView o in p.options)
            {
                ChoiceOptionView opt = o;
                string text = opt.available ? opt.label : opt.label + "\n(yopiq: " + opt.requirement + ")";
                Button b = UiKit.Btn(choiceList, "Opt_" + opt.line.id, text, 40, opt.available ? UiKit.Accent : new Color32(0x3A, 0x40, 0x4E, 0xFF),
                                     opt.available ? Color.black : UiKit.Dim, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var le = b.gameObject.AddComponent<LayoutElement>();
                le.minHeight = opt.available ? 130 : 150; le.preferredHeight = le.minHeight;
                b.interactable = opt.available;
                string gid = p.choiceId;
                b.onClick.AddListener(() =>
                {
                    AddLog(gid + ": " + opt.label);
                    DoAction(() => engine.Choose(opt.line.id));
                });
            }
        }

        void RenderRace(SceneData sc)
        {
            portraitGroup.SetActive(false);
            var cfg = new RaceMiniGame.Config { title = sc.id + "   " + sc.title };
            switch (sc.id)
            {
                case "SC03": cfg.practice = true; cfg.corners = 4; cfg.secondsPerCorner = 3.2f; cfg.modeNote = "Mashq: ochko yo'q, muvaffaqiyatsizlikda xarajatsiz takrorlanadi."; break;
                case "SC08": cfg.corners = 6; cfg.secondsPerCorner = 2.4f; cfg.modeNote = "Shahar ko'chasi: devorlar yaqin."; break;
                case "SC11":
                    bool wet = engine.Get("f_wet_tyres") == 1;
                    cfg.corners = 6; cfg.secondsPerCorner = wet ? 2.4f : 1.7f;
                    cfg.modeNote = wet ? "Yomg'ir shinalari: yopishqoq (grip) rejimi." : "Quruq shina: sirpanish rejimi, burilish vaqti qisqa!";
                    break;
                case "SC16":
                    cfg.corners = 7; cfg.secondsPerCorner = 2.2f; cfg.engineWeak = engine.Get("f_engine") == 0;
                    cfg.modeNote = cfg.engineWeak ? "Chidamlilik: dvigatel ta'mirlanmagan, nitro tez qizadi." : "Chidamlilik: dvigatel yaxshi holatda.";
                    break;
                case "SC18":
                    cfg.corners = 7; cfg.secondsPerCorner = 2.1f; cfg.risk = engine.Get("f_risk_plan") == 1; cfg.crashAfter = cfg.risk ? 2 : 3;
                    cfg.modeNote = cfg.risk ? "Hujum rejimi: nitro zonasi kengroq, lekin 2 ta ketma-ket xato yo'ldan chiqaradi." : "Ehtiyotkor rejim.";
                    break;
                default: cfg.corners = 5; cfg.secondsPerCorner = 2.4f; break;
            }
            race.Begin(cfg, result =>
            {
                AddLog(sc.id + ": poyga natijasi " + result + " (" + RaceMiniGame.ResultName(result) + ")");
                DoAction(() => engine.SetRaceResult(result));
            }, showDebug);
        }

        void RenderEnding(Prompt p)
        {
            endPanel.SetActive(true);
            portraitGroup.SetActive(false);
            EndingData e = p.ending;
            endTitle.text = e != null ? "YAKUN: " + e.title : "YAKUN";
            var sb = new StringBuilder();
            if (e != null)
            {
                sb.AppendLine(e.summary).AppendLine();
                sb.AppendLine("Personajlar taqdiri:").AppendLine(e.fates).AppendLine();
            }
            sb.AppendLine("Yakuniy ko'rsatkichlar:");
            sb.AppendLine("Ochko: " + engine.Get("points") + "   Ishonch: " + engine.Get("trust") + "/5   Byudjet: " + engine.Get("budget") + "/10   Dalil: " + engine.Get("evidence") + "/3");
            sb.AppendLine().AppendLine("Boshqa yakunlarni ko'rish uchun qayta boshlang va tanlovlarni o'zgartiring.");
            endBody.text = sb.ToString();
            AddLog("YAKUN: " + (e != null ? e.id + " " + e.title : "?"));
        }

        // ------------------------------------------------------------------ HUD, toast, jurnal
        void UpdateHud()
        {
            if (engine.Scene == null) return;
            SceneData sc = engine.Scene;
            sceneTitle.text = sc.id + "  " + sc.title;
            MissionData m = engine.MissionOf(sc);
            missionText.text = m != null ? m.id + " · " + m.title : "";
            chips[0].text = "Byudjet\n" + engine.Get("budget") + "/10";
            chips[1].text = "Ishonch\n" + engine.Get("trust") + "/5";
            chips[2].text = "Dalil\n" + engine.Get("evidence") + "/3";
            chips[3].text = "Ochko\n" + engine.Get("points");
        }

        void AddLog(string s)
        {
            log.Add(s);
            if (log.Count > 40) log.RemoveAt(0);
        }

        void ShowDeltas(int[] before)
        {
            var parts = new List<string>();
            string[] ids = { "budget", "trust", "evidence", "points" };
            string[] names = { "Byudjet", "Ishonch", "Dalil", "Ochko" };
            IReadOnlyList<VariableData> vars = engine.Variables;
            for (int k = 0; k < ids.Length; k++)
            {
                for (int i = 0; i < vars.Count; i++)
                {
                    if (vars[i].id != ids[k]) continue;
                    int d = engine.State[i] - before[i];
                    if (d != 0) parts.Add(names[k] + " " + (d > 0 ? "+" : "") + d);
                }
            }
            if (parts.Count > 0)
            {
                string t = string.Join("   ", parts);
                Toast(t);
                AddLog(t);
            }
        }

        void Toast(string text)
        {
            toastText.text = text;
            toastTimer = 2.4f;
            Color c = toastText.color; c.a = 1f; toastText.color = c;
        }

        void Update()
        {
            if (toastTimer > 0f)
            {
                toastTimer -= Time.deltaTime;
                Color c = toastText.color; c.a = Mathf.Clamp01(toastTimer / 0.6f); toastText.color = c;
                if (toastTimer <= 0f) toastText.text = "";
            }
        }

        void ToggleJournal()
        {
            if (engine == null || engine.Scene == null) return;
            if (journalPanel.activeSelf) { journalPanel.SetActive(false); return; }
            var sb = new StringBuilder();
            MissionData m = engine.MissionOf(engine.Scene);
            if (m != null) sb.AppendLine("Missiya: " + m.id + " · " + m.title).AppendLine("Maqsad: " + m.goal).AppendLine();
            sb.AppendLine("Dalillar: " + engine.Get("evidence") + "/3");
            sb.AppendLine("Ishonch: " + engine.Get("trust") + "/5   Byudjet: " + engine.Get("budget") + "/10   Ochko: " + engine.Get("points"));
            sb.AppendLine().AppendLine("Muhim belgilar (qarorlar oqibati):");
            int flags = 0;
            foreach (VariableData v in engine.Variables)
            {
                if (v.type == VariableType.Bool && engine.Get(v.id) == 1) { sb.AppendLine("  + " + v.displayName); flags++; }
            }
            if (flags == 0) sb.AppendLine("  (hozircha yo'q)");
            sb.AppendLine().AppendLine("Oxirgi voqealar:");
            foreach (string s in log.Skip(Math.Max(0, log.Count - 10))) sb.AppendLine("  · " + s);
            journalText.text = sb.ToString();
            journalPanel.SetActive(true);
        }
    }
}
