using System;
using System.Collections.Generic;
using System.Linq;

namespace Scenario
{
    public enum PromptKind { None, Line, Choice, Race, Ending }

    /// <summary>Tanlov tugmasi: variant, mavjudligi va (yopiq bo'lsa) sababi.</summary>
    public sealed class ChoiceOptionView
    {
        public DialogueLine line;      // variantga mos replika (o'yinchi gapi)
        public string label;           // tugma matni
        public bool available;
        public string requirement;     // mavjud bo'lmasa: qaysi shart bajarilmagan
    }

    /// <summary>Dvigatel foydalanuvchi interfeysiga beradigan joriy holat.</summary>
    public sealed class Prompt
    {
        public PromptKind kind;
        public SceneData scene;
        public DialogueLine line;                 // Line
        public string choiceId;                   // Choice: CHxx yoki DCxx
        public string question;                   // Choice: CH uchun savol matni
        public List<ChoiceOptionView> options;    // Choice
        public EndingData ending;                 // Ending
    }

    /// <summary>Saqlash ma'lumoti (JsonUtility bilan serializatsiya qilinadi).</summary>
    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public string sceneId;
        public string lineId;
        public int[] state;
        public List<string> applied = new List<string>();
        public List<string> raceDone = new List<string>();
        public List<string> committedKeys = new List<string>();
        public List<string> committedLines = new List<string>();
        public List<string> read = new List<string>();
    }

    /// <summary>
    /// Ssenariy dvigateli (UI'dan mustaqil): sahnalar, replikalar, tanlovlar, shartlar va effektlar.
    /// Qoidalar simulate.py / ScenarioValidatorCore bilan bir xil:
    ///  - sahna effektlari sahnaga kirganda bir marta qo'llanadi (poyga sahnasida natijadan keyin);
    ///  - tanlov variantining effektlari ChoiceData dan, dialog (DC) variantlariniki replikadan olinadi;
    ///  - tasdiqlangan tanlov (committed) va qo'llangan sahna effektlari (applied) saqlanadi, shu sababli
    ///    ilova qayta ochilganda mukofot ikki marta berilmaydi.
    /// </summary>
    public sealed class ScenarioEngine
    {
        public const string RaceVar = "race_result";

        readonly Dictionary<string, int> varIdx = new Dictionary<string, int>();
        readonly VariableData[] vars;
        readonly Dictionary<string, SceneData> scenes = new Dictionary<string, SceneData>();
        readonly Dictionary<string, ChoiceData> choices = new Dictionary<string, ChoiceData>();
        readonly List<EndingData> endingsByPriority;
        readonly List<MissionData> missions;
        readonly int raceIdx = -1;

        readonly HashSet<string> applied = new HashSet<string>();
        readonly HashSet<string> raceDone = new HashSet<string>();
        readonly HashSet<string> read = new HashSet<string>();
        readonly Dictionary<string, string> committed = new Dictionary<string, string>();
        Dictionary<string, int> lineIndex = new Dictionary<string, int>();
        int idx;
        int preRaceIdx;          // poyga sahnasida: shu indeksgacha qatorlar poygadan OLDIN ko'rsatiladi
        bool viaJump, forceShow;

        public int[] State { get; private set; }
        public SceneData Scene { get; private set; }
        public Prompt Current { get; private set; }
        public string LastError { get; private set; }
        /// <summary>Sahnaga yangi kirishlar soni (takrorlangan sahnani ham hisoblaydi; test va jurnal uchun).</summary>
        public int Visits { get; private set; }
        public IReadOnlyCollection<string> ReadLines { get { return read; } }

        public ScenarioEngine(IEnumerable<VariableData> variables, IEnumerable<SceneData> sceneList, IEnumerable<ChoiceData> choiceList,
                              IEnumerable<EndingData> endingList, IEnumerable<MissionData> missionList)
        {
            vars = variables.OrderBy(v => v.id, StringComparer.Ordinal).ToArray();
            for (int i = 0; i < vars.Length; i++) varIdx[vars[i].id] = i;
            foreach (SceneData s in sceneList) scenes[s.id] = s;
            foreach (ChoiceData c in choiceList) choices[c.id] = c;
            endingsByPriority = endingList.OrderBy(e => e.priority).ToList();
            missions = missionList.OrderBy(m => m.id, StringComparer.Ordinal).ToList();
            int r;
            if (varIdx.TryGetValue(RaceVar, out r)) raceIdx = r;
            State = InitialState();
        }

        // ------------------------------------------------------------------ o'zgaruvchilar
        public IReadOnlyList<VariableData> Variables { get { return vars; } }

        int[] InitialState() { return vars.Select(v => v.initial).ToArray(); }

        public int Get(string name)
        {
            int i;
            return varIdx.TryGetValue(name, out i) ? State[i] : 0;
        }

        public bool Holds(List<Condition> cs)
        {
            if (cs == null) return true;
            foreach (Condition c in cs)
            {
                int i;
                if (!varIdx.TryGetValue(c.variable ?? "", out i)) return false;
                if (!ScenarioOps.Evaluate(c, State[i])) return false;
            }
            return true;
        }

        public string Describe(List<Condition> cs)
        {
            if (cs == null || cs.Count == 0) return "";
            return string.Join(" va ", cs.Select(c => c.ToString()));
        }

        void ApplyEffects(List<Effect> effs)
        {
            if (effs == null) return;
            foreach (Effect e in effs)
            {
                int i;
                if (!varIdx.TryGetValue(e.variable ?? "", out i)) continue;
                if (e.onlyIf != null && e.onlyIf.Count > 0 && !Holds(e.onlyIf)) continue;
                int v = e.op == EffectOp.Add ? State[i] + e.value : e.value;
                State[i] = Math.Max(vars[i].min, Math.Min(vars[i].max, v));
            }
        }

        public MissionData MissionOf(SceneData s)
        {
            return s == null ? null : missions.FirstOrDefault(m => m.id == s.missionId);
        }

        // ------------------------------------------------------------------ boshlash / saqlash
        public void StartNew()
        {
            State = InitialState();
            applied.Clear(); raceDone.Clear(); committed.Clear();
            LastError = null;
            string start = missions.Count > 0 && scenes.ContainsKey(missions[0].entryScene) ? missions[0].entryScene : scenes.Keys.OrderBy(k => k, StringComparer.Ordinal).First();
            EnterScene(start, false, null);
        }

        public bool Load(SaveData sd)
        {
            if (sd == null || sd.state == null || sd.state.Length != vars.Length || !scenes.ContainsKey(sd.sceneId ?? "")) return false;
            State = (int[])sd.state.Clone();
            applied.Clear(); raceDone.Clear(); committed.Clear(); read.Clear();
            foreach (string a in sd.applied) applied.Add(a);
            foreach (string r in sd.raceDone) raceDone.Add(r);
            foreach (string r in sd.read) read.Add(r);
            for (int i = 0; i < sd.committedKeys.Count && i < sd.committedLines.Count; i++) committed[sd.committedKeys[i]] = sd.committedLines[i];
            LastError = null;
            EnterScene(sd.sceneId, true, sd.lineId);
            return true;
        }

        public SaveData Save()
        {
            var sd = new SaveData { sceneId = Scene != null ? Scene.id : "", state = (int[])State.Clone() };
            sd.applied.AddRange(applied); sd.raceDone.AddRange(raceDone); sd.read.AddRange(read);
            foreach (var kv in committed) { sd.committedKeys.Add(kv.Key); sd.committedLines.Add(kv.Value); }
            sd.lineId = "";
            if (Current != null)
            {
                if (Current.kind == PromptKind.Line && Current.line != null) sd.lineId = Current.line.id;
                else if (Current.kind == PromptKind.Choice && Current.options != null && Current.options.Count > 0) sd.lineId = Current.options[0].line.id;
                else if (Current.kind == PromptKind.Race && Scene != null && preRaceIdx < Scene.lines.Count) sd.lineId = Scene.lines[preRaceIdx].id;
            }
            return sd;
        }

        // ------------------------------------------------------------------ sahnaga kirish
        void EnterScene(string sid, bool resume, string startLineId)
        {
            Scene = scenes[sid];
            lineIndex = new Dictionary<string, int>();
            for (int i = 0; i < Scene.lines.Count; i++) lineIndex[Scene.lines[i].id] = i;
            idx = 0; viaJump = false; forceShow = false;
            Visits++;
            if (!resume)
            {
                // yangi tashrif: sahnaning oldingi tashrifdagi belgilari o'chiriladi (masalan SC03 ni takrorlash)
                applied.Remove(sid); raceDone.Remove(sid);
                foreach (string k in committed.Keys.Where(k => k.StartsWith(sid + "|")).ToList()) committed.Remove(k);
            }
            else if (!string.IsNullOrEmpty(startLineId) && lineIndex.ContainsKey(startLineId))
            {
                idx = lineIndex[startLineId]; viaJump = true;
            }

            preRaceIdx = ComputePreRaceIdx();
            if (RaceGate)
            {
                // sahna effektlari poyga natijasi ma'lum bo'lgandan keyin qo'llanadi; poygadan oldingi qatorlar avval ko'rsatiladi
                Pump();
                return;
            }
            ApplySceneEffectsOnce();
            Pump();
        }

        bool RaceGate { get { return Scene.type == SceneType.Race && !raceDone.Contains(Scene.id); } }

        /// <summary>Poygadan oldingi qatorlar soni: birinchi natijaga (race_result) bog'liq yoki tanlovli qatorgacha.</summary>
        int ComputePreRaceIdx()
        {
            if (Scene.type != SceneType.Race) return 0;
            for (int i = 0; i < Scene.lines.Count; i++)
            {
                DialogueLine ln = Scene.lines[i];
                if (!string.IsNullOrEmpty(ln.choice)) return i;
                if (ln.showIf != null && ln.showIf.Any(c => c.variable == RaceVar)) return i;
            }
            return Scene.lines.Count;
        }

        void ApplySceneEffectsOnce()
        {
            if (applied.Add(Scene.id)) ApplyEffects(Scene.effects);
        }

        /// <summary>Poyga mini-o'yini natijasi (0..3). Sahna effektlari shundan keyin qo'llanadi.</summary>
        public void SetRaceResult(int result)
        {
            if (Current == null || Current.kind != PromptKind.Race) return;
            if (raceIdx >= 0) State[raceIdx] = Math.Max(vars[raceIdx].min, Math.Min(vars[raceIdx].max, result));
            raceDone.Add(Scene.id);
            ApplySceneEffectsOnce();
            Pump();
        }

        // ------------------------------------------------------------------ replikalar bo'ylab yurish
        static bool IsAlt(DialogueLine ln)
        {
            string id = ln.id ?? "";
            return id.Length >= 2 && char.IsLetter(id[id.Length - 1]) && char.IsDigit(id[id.Length - 2]);
        }

        void ShowLine(DialogueLine ln)
        {
            Current = new Prompt { kind = PromptKind.Line, scene = Scene, line = ln };
        }

        void Pump()
        {
            List<DialogueLine> lines = Scene.lines;
            int guard = 0;
            while (guard++ < 10000)
            {
                if (RaceGate && idx >= preRaceIdx)
                {
                    Current = new Prompt { kind = PromptKind.Race, scene = Scene };
                    return;
                }
                if (idx >= lines.Count) { FinishScene(); return; }
                DialogueLine ln = lines[idx];

                if (!string.IsNullOrEmpty(ln.choice))
                {
                    if (forceShow) { forceShow = false; viaJump = false; ShowLine(ln); return; }
                    string key = Scene.id + "|" + ln.choice;
                    string done;
                    if (committed.TryGetValue(key, out done) && lineIndex.ContainsKey(done))
                    {
                        // tanlov avval tasdiqlangan (ilova qayta ochilgan): qayta so'ramaymiz va effektlarni qo'llamaymiz
                        idx = lineIndex[done]; forceShow = true; viaJump = true;
                        continue;
                    }
                    List<ChoiceOptionView> opts = BuildOptions(ln.choice);
                    if (!opts.Any(o => o.available))
                    {
                        // guruhning barcha variantlari yopiq: guruhni o'tkazib yuboramiz
                        int last = idx;
                        for (int i = idx; i < lines.Count; i++) if (lines[i].choice == ln.choice) last = i;
                        idx = last + 1;
                        LastError = Scene.id + "/" + ln.choice + ": hamma variant yopiq";
                        continue;
                    }
                    ChoiceData cd;
                    Current = new Prompt
                    {
                        kind = PromptKind.Choice, scene = Scene, choiceId = ln.choice, options = opts,
                        question = ln.choice.StartsWith("CH") && choices.TryGetValue(ln.choice, out cd) ? cd.prompt : ""
                    };
                    return;
                }

                if (IsAlt(ln) && !viaJump) { idx++; continue; }
                viaJump = false;
                if (!Holds(ln.showIf)) { idx++; continue; }
                ShowLine(ln);
                return;
            }
            LastError = Scene.id + ": replika aylanishi to'xtatildi (cheksiz sikl)";
            Current = new Prompt { kind = PromptKind.None, scene = Scene };
        }

        List<ChoiceOptionView> BuildOptions(string groupId)
        {
            var res = new List<ChoiceOptionView>();
            ChoiceData cd = null;
            bool isCh = groupId.StartsWith("CH") && choices.TryGetValue(groupId, out cd);
            foreach (DialogueLine ln in Scene.lines)
            {
                if (ln.choice != groupId) continue;
                var v = new ChoiceOptionView { line = ln, label = ln.text };
                if (isCh)
                {
                    int oi = ln.id[ln.id.Length - 1] - 'a';
                    if (oi >= 0 && oi < cd.options.Count)
                    {
                        ChoiceOption o = cd.options[oi];
                        v.label = string.IsNullOrEmpty(o.label) ? ln.text : o.label;
                        v.available = Holds(o.conditions);
                        if (!v.available) v.requirement = Describe(o.conditions);
                    }
                    else v.available = false;
                }
                else
                {
                    v.available = Holds(ln.showIf);
                    if (!v.available) v.requirement = Describe(ln.showIf);
                }
                res.Add(v);
            }
            return res;
        }

        /// <summary>Joriy qator (Line) o'qildi: keyingisiga o'tadi.</summary>
        public void Advance()
        {
            if (Current == null || Current.kind != PromptKind.Line) return;
            read.Add(Current.line.id);
            Follow(Current.line.next);
        }

        void Follow(string next)
        {
            if (!string.IsNullOrEmpty(next))
            {
                int li;
                if (lineIndex.TryGetValue(next, out li)) { idx = li; viaJump = true; forceShow = false; Pump(); return; }
                if (scenes.ContainsKey(next)) { EnterScene(next, false, null); return; }
                LastError = Scene.id + ": next mavjud emas '" + next + "'";
            }
            idx++; viaJump = false; forceShow = false;
            Pump();
        }

        /// <summary>O'yinchi tanlov variantini tanladi (variant replikasining ID'si).</summary>
        public bool Choose(string lineId)
        {
            if (Current == null || Current.kind != PromptKind.Choice) return false;
            ChoiceOptionView v = Current.options.FirstOrDefault(o => o.line.id == lineId);
            if (v == null || !v.available) return false;
            string gid = Current.choiceId;
            ChoiceData cd;
            if (gid.StartsWith("CH") && choices.TryGetValue(gid, out cd))
            {
                int oi = lineId[lineId.Length - 1] - 'a';
                ApplyEffects(cd.options[oi].effects);
            }
            else ApplyEffects(v.line.effects);
            committed[Scene.id + "|" + gid] = lineId;
            idx = lineIndex[lineId]; forceShow = true; viaJump = true;
            Pump();
            return true;
        }

        // ------------------------------------------------------------------ sahna tugashi
        void FinishScene()
        {
            if (Scene.type == SceneType.Ending)
            {
                EndingData e = endingsByPriority.FirstOrDefault(x => x.finalSceneId == Scene.id);
                Current = new Prompt { kind = PromptKind.Ending, scene = Scene, ending = e };
                return;
            }
            string nxt = null;
            foreach (SceneExit ex in Scene.exits)
            {
                if (Holds(ex.conditions)) { nxt = ex.nextSceneId; break; }
            }
            if (nxt == null || !scenes.ContainsKey(nxt))
            {
                LastError = Scene.id + ": keyingi sahna topilmadi";
                Current = new Prompt { kind = PromptKind.None, scene = Scene };
                return;
            }
            EnterScene(nxt, false, null);
        }

        /// <summary>Yakun ustuvorligi bo'yicha hozirgi holatga mos yakun (tekshirish va ko'rsatish uchun).</summary>
        public EndingData ResolveEnding()
        {
            foreach (EndingData e in endingsByPriority)
                if (e.isFallback || Holds(e.conditions)) return e;
            return null;
        }
    }
}
