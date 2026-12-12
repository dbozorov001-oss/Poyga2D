using System;
using System.Collections.Generic;
using System.Linq;

namespace ScenarioTools
{
    public enum Severity { Info, Warning, Error }

    public class Issue
    {
        public Severity severity;
        public string id;       // tegishli asset ID (Console'da asset topish uchun)
        public string message;
    }

    public class ValidationResult
    {
        public readonly List<Issue> issues = new List<Issue>();
        public int states, transitions, priorityOverlaps, exitEndingMismatch;
        public readonly HashSet<string> visitedScenes = new HashSet<string>();
        public readonly Dictionary<string, int> endingsReached = new Dictionary<string, int>();

        public void Add(Severity s, string id, string msg) { issues.Add(new Issue { severity = s, id = id, message = msg }); }
        public int Count(Severity s) { return issues.Count(i => i.severity == s); }
    }

    /// <summary>
    /// Ssenariy tekshiruvi (Unity'ga bog'liq emas, faqat RootDto bilan ishlaydi).
    /// Tekshiradi: ID noyobligi, havolalar, o'tishlar, yakunlarga erishish, zaxira yakun,
    /// shartlar hamma variantni to'smasligi (holatlar fazosi bo'yicha to'liq qidiruv), minimal hajmlar.
    /// </summary>
    public static class ScenarioValidatorCore
    {
        /// <summary>Poyga sahnasida mexanika o'rnatadigan o'zgaruvchi (0..max har bir qiymat sinab ko'riladi).</summary>
        public const string RaceResultVar = "race_result";
        const string DialogChoicePrefix = "DC";
        const int StateLimit = 2000000;

        sealed class Transition
        {
            public string next;
            public int[] state;
            public List<string> optionKeys = new List<string>();   // "CH01#0" yoki "DC01#SC02-05a"
        }

        // ------------------------------------------------------------------ model
        sealed class Model
        {
            public RootDto d;
            public Dictionary<string, int> idx = new Dictionary<string, int>();
            public int[] lo, hi, init;
            public Dictionary<string, SceneDto> scenes = new Dictionary<string, SceneDto>();
            public Dictionary<string, ChoiceDto> choices = new Dictionary<string, ChoiceDto>();
            public List<EndingDto> endingsByPriority;
            public int[] logicIdx;
            public int[] capAt;   // -1 = kesilmaydi; aks holda shu qiymatdan yuqori qiymatlar ekvivalent
            public int raceIdx = -1;

            public bool Cmp(int a, string op, int b)
            {
                switch (op)
                {
                    case "==": return a == b;
                    case "!=": return a != b;
                    case ">=": return a >= b;
                    case "<=": return a <= b;
                    case ">": return a > b;
                    case "<": return a < b;
                }
                return false;
            }

            public bool Holds(List<CondDto> cs, int[] st)
            {
                if (cs == null) return true;
                foreach (CondDto c in cs)
                {
                    int i;
                    if (!idx.TryGetValue(c.variable ?? "", out i)) return false;
                    if (!Cmp(st[i], c.op, c.value)) return false;
                }
                return true;
            }

            public int[] Apply(List<EffDto> effs, int[] st)
            {
                int[] s = (int[])st.Clone();
                if (effs == null) return s;
                foreach (EffDto e in effs)
                {
                    int i;
                    if (!idx.TryGetValue(e.variable ?? "", out i)) continue;
                    if (e.onlyIf != null && e.onlyIf.Count > 0 && !Holds(e.onlyIf, s)) continue;
                    int v = e.op == "add" ? s[i] + e.value : e.value;
                    s[i] = Math.Max(lo[i], Math.Min(hi[i], v));
                }
                return s;
            }

            public string RouteExit(SceneDto sc, int[] st)
            {
                foreach (ExitDto e in sc.exits)
                    if (Holds(e.conditions, st)) return e.next;
                return null;
            }

            public EndingDto EndingFor(int[] st)
            {
                foreach (EndingDto e in endingsByPriority)
                    if (e.isFallback || Holds(e.conditions, st)) return e;
                return null;
            }

            public int SatisfiedEndings(int[] st)
            {
                return endingsByPriority.Count(e => !e.isFallback && Holds(e.conditions, st));
            }

            public string Key(string sid, int[] st)
            {
                var sb = new System.Text.StringBuilder(sid);
                SceneDto sc = scenes[sid];
                foreach (int i in logicIdx)
                {
                    int v = st[i];
                    if (capAt[i] >= 0 && v > capAt[i]) v = capAt[i];
                    if (i == raceIdx && sc.type != "Race") v = 0;
                    sb.Append(',').Append(v);
                }
                return sb.ToString();
            }

            public Dictionary<string, List<LineDto>> DialogGroups(SceneDto sc)
            {
                var g = new Dictionary<string, List<LineDto>>();
                var order = new List<string>();
                foreach (LineDto ln in sc.lines)
                {
                    if (string.IsNullOrEmpty(ln.choice) || !ln.choice.StartsWith(DialogChoicePrefix)) continue;
                    if (!g.ContainsKey(ln.choice)) { g[ln.choice] = new List<LineDto>(); order.Add(ln.choice); }
                    g[ln.choice].Add(ln);
                }
                return g;
            }

            public void Successors(SceneDto sc, int[] st, List<Transition> outList, List<string> errs)
            {
                var bases = new List<int[]>();
                if (sc.type == "Race" && raceIdx >= 0)
                {
                    for (int r = lo[raceIdx]; r <= hi[raceIdx]; r++)
                    {
                        int[] s1 = (int[])st.Clone(); s1[raceIdx] = r; bases.Add(s1);
                    }
                }
                else bases.Add(st);

                foreach (int[] s0 in bases)
                {
                    int[] s1 = Apply(sc.effects, s0);
                    var combos = new List<KeyValuePair<List<string>, int[]>> { new KeyValuePair<List<string>, int[]>(new List<string>(), s1) };
                    foreach (var grp in DialogGroups(sc))
                    {
                        var next = new List<KeyValuePair<List<string>, int[]>>();
                        foreach (var combo in combos)
                        {
                            List<LineDto> avail = grp.Value.Where(o => Holds(o.showIf, combo.Value)).ToList();
                            if (avail.Count == 0) errs.Add(sc.id + "/" + grp.Key + ": dialog tanlovida hamma variant to'silgan");
                            foreach (LineDto o in avail)
                            {
                                var path = new List<string>(combo.Key) { grp.Key + "#" + o.id };
                                next.Add(new KeyValuePair<List<string>, int[]>(path, Apply(o.effects, combo.Value)));
                            }
                        }
                        combos = next;
                    }
                    foreach (var combo in combos)
                    {
                        int[] s2 = combo.Value;
                        if (sc.choiceIds.Count > 0)
                        {
                            foreach (string cid in sc.choiceIds)
                            {
                                ChoiceDto ch;
                                if (!choices.TryGetValue(cid, out ch)) continue;
                                bool any = false;
                                for (int i = 0; i < ch.options.Count; i++)
                                {
                                    OptDto o = ch.options[i];
                                    if (!Holds(o.conditions, s2)) continue;
                                    any = true;
                                    int[] s3 = Apply(o.effects, s2);
                                    string nxt = string.IsNullOrEmpty(o.nextSceneId) ? RouteExit(sc, s3) : o.nextSceneId;
                                    if (!string.IsNullOrEmpty(o.nextSceneId) && sc.exits.Count > 0)
                                    {
                                        string ex = RouteExit(sc, s3);
                                        if (ex != o.nextSceneId)
                                            errs.Add(sc.id + "/" + cid + "(" + (char)('a' + i) + "): variant -> " + o.nextSceneId + ", sahna exit -> " + (ex ?? "yo'q"));
                                    }
                                    var t = new Transition { next = nxt, state = s3 };
                                    t.optionKeys.AddRange(combo.Key);
                                    t.optionKeys.Add(cid + "#" + i);
                                    outList.Add(t);
                                }
                                if (!any) errs.Add(sc.id + "/" + cid + ": hamma variant to'silgan (soft-lock)");
                            }
                        }
                        else
                        {
                            var t = new Transition { next = RouteExit(sc, s2), state = s2 };
                            t.optionKeys.AddRange(combo.Key);
                            outList.Add(t);
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------ kirish nuqtasi
        public static ValidationResult Run(RootDto root)
        {
            var r = new ValidationResult();
            CheckIds(root, r);
            CheckReferences(root, r);
            CheckStatic(root, r);
            // holatlar fazosi faqat havolalar to'g'ri bo'lsa ma'noli
            if (r.Count(Severity.Error) == 0) Explore(root, r);
            else r.Add(Severity.Warning, "", "Havola/ID xatolari bor, shu sababli holatlar fazosi bo'yicha qidiruv o'tkazib yuborildi.");
            CheckMinimums(root, r);
            return r;
        }

        // ------------------------------------------------------------------ ID noyobligi
        static void CheckIds(RootDto d, ValidationResult r)
        {
            var seen = new Dictionary<string, string>();
            Action<string, string> reg = (kind, id) =>
            {
                if (string.IsNullOrEmpty(id)) { r.Add(Severity.Error, "", kind + ": bo'sh ID"); return; }
                string prev;
                if (seen.TryGetValue(id, out prev)) r.Add(Severity.Error, id, "Takroriy ID: " + id + " (" + prev + " va " + kind + ")");
                else seen[id] = kind;
            };
            foreach (var x in d.variables) reg("o'zgaruvchi", x.id);
            foreach (var x in d.characters) reg("personaj", x.id);
            foreach (var x in d.missions) reg("missiya", x.id);
            foreach (var x in d.scenes) reg("sahna", x.id);
            foreach (var x in d.choices) reg("tanlov", x.id);
            foreach (var x in d.endings) reg("yakun", x.id);
            var lineIds = new HashSet<string>();
            foreach (var s in d.scenes)
                foreach (var l in s.lines)
                    if (!lineIds.Add(l.id)) r.Add(Severity.Error, s.id, "Takroriy replika ID: " + l.id);
        }

        // ------------------------------------------------------------------ havolalar
        static void CheckReferences(RootDto d, ValidationResult r)
        {
            var vars = new HashSet<string>(d.variables.Select(v => v.id));
            var scenes = new HashSet<string>(d.scenes.Select(s => s.id));
            var chars = new HashSet<string>(d.characters.Select(c => c.id));
            var choices = new HashSet<string>(d.choices.Select(c => c.id));
            var missions = new HashSet<string>(d.missions.Select(m => m.id));
            var lines = new HashSet<string>(d.scenes.SelectMany(s => s.lines.Select(l => l.id)));

            Action<string, List<CondDto>> conds = (owner, cs) =>
            {
                foreach (CondDto c in cs ?? new List<CondDto>())
                {
                    if (!vars.Contains(c.variable)) r.Add(Severity.Error, owner, owner + ": shartda noma'lum o'zgaruvchi '" + c.variable + "'");
                    string[] ok = { "==", "!=", ">=", "<=", ">", "<" };
                    if (!ok.Contains(c.op)) r.Add(Severity.Error, owner, owner + ": noma'lum operator '" + c.op + "'");
                }
            };
            Action<string, List<EffDto>> effs = (owner, es) =>
            {
                foreach (EffDto e in es ?? new List<EffDto>())
                {
                    if (!vars.Contains(e.variable)) r.Add(Severity.Error, owner, owner + ": ta'sirda noma'lum o'zgaruvchi '" + e.variable + "'");
                    if (e.op != "add" && e.op != "set") r.Add(Severity.Error, owner, owner + ": noma'lum ta'sir turi '" + e.op + "'");
                    conds(owner, e.onlyIf);
                }
            };

            foreach (var s in d.scenes)
            {
                if (!string.IsNullOrEmpty(s.missionId) && !missions.Contains(s.missionId)) r.Add(Severity.Error, s.id, s.id + ": noma'lum missiya " + s.missionId);
                foreach (string p in s.participants) if (!chars.Contains(p)) r.Add(Severity.Error, s.id, s.id + ": noma'lum personaj " + p);
                foreach (string c in s.choiceIds) if (!choices.Contains(c)) r.Add(Severity.Error, s.id, s.id + ": noma'lum tanlov " + c);
                conds(s.id, s.entry); effs(s.id, s.effects);
                foreach (ExitDto e in s.exits)
                {
                    if (!scenes.Contains(e.next ?? "")) r.Add(Severity.Error, s.id, s.id + ": o'tish mavjud bo'lmagan sahnaga -> '" + e.next + "'");
                    conds(s.id, e.conditions);
                }
                if (s.type != "Ending" && s.exits.Count == 0 && s.choiceIds.Count == 0)
                    r.Add(Severity.Error, s.id, s.id + ": chiqishi yo'q va yakun emas");
                if (s.type != "Ending" && s.exits.Count > 0 && s.exits.Last().conditions.Count > 0 && s.choiceIds.Count == 0)
                    r.Add(Severity.Warning, s.id, s.id + ": oxirgi chiqish shartli (zaxira chiqish yo'q), baʼzi holatlarda o'tish topilmasligi mumkin");
                foreach (LineDto l in s.lines)
                {
                    string[] special = { "PLAYER", "NARR" };
                    if (!special.Contains(l.speaker) && !chars.Contains(l.speaker)) r.Add(Severity.Error, s.id, l.id + ": noma'lum gapiruvchi '" + l.speaker + "'");
                    if (!string.IsNullOrEmpty(l.next) && !lines.Contains(l.next) && !scenes.Contains(l.next)) r.Add(Severity.Error, s.id, l.id + ": next mavjud emas '" + l.next + "'");
                    conds(l.id, l.showIf); effs(l.id, l.effects);
                    if (!string.IsNullOrEmpty(l.choice) && l.choice.StartsWith("CH") && !choices.Contains(l.choice))
                        r.Add(Severity.Error, s.id, l.id + ": noma'lum tanlov " + l.choice);
                }
            }
            foreach (var c in d.choices)
            {
                if (!scenes.Contains(c.sceneId ?? "")) r.Add(Severity.Error, c.id, c.id + ": sahna mavjud emas " + c.sceneId);
                else if (!d.scenes.First(x => x.id == c.sceneId).choiceIds.Contains(c.id)) r.Add(Severity.Warning, c.id, c.id + ": sahna " + c.sceneId + " o'z choiceIds ro'yxatida bu tanlovni ko'rsatmagan");
                foreach (var o in c.options)
                {
                    if (!string.IsNullOrEmpty(o.nextSceneId) && !scenes.Contains(o.nextSceneId)) r.Add(Severity.Error, c.id, c.id + ": variant mavjud bo'lmagan sahnaga o'tadi " + o.nextSceneId);
                    conds(c.id, o.conditions); effs(c.id, o.effects);
                }
                if (c.options.Count < 2 || c.options.Count > 3) r.Add(Severity.Warning, c.id, c.id + ": variantlar soni " + c.options.Count + " (talab: 2-3)");
                if (c.options.Count > 0 && c.options.All(o => o.conditions.Count > 0))
                    r.Add(Severity.Warning, c.id, c.id + ": hamma variantda shart bor (to'siq xavfi); holatlar fazosi tekshiruvi buni tasdiqlaydi yoki rad etadi");
            }
            foreach (var m in d.missions)
            {
                foreach (string s in m.sceneIds) if (!scenes.Contains(s)) r.Add(Severity.Error, m.id, m.id + ": sahna mavjud emas " + s);
                if (!scenes.Contains(m.entryScene ?? "")) r.Add(Severity.Error, m.id, m.id + ": kirish sahnasi mavjud emas " + m.entryScene);
                foreach (string s in m.exitScenes) if (!scenes.Contains(s)) r.Add(Severity.Error, m.id, m.id + ": chiqish sahnasi mavjud emas " + s);
                foreach (string c in m.choiceIds) if (!choices.Contains(c)) r.Add(Severity.Error, m.id, m.id + ": tanlov mavjud emas " + c);
                if (m.durationMin < 3 || m.durationMin > 7) r.Add(Severity.Warning, m.id, m.id + ": davomiylik " + m.durationMin + " daqiqa (talab: 3-7)");
            }
            foreach (var c in d.characters)
                foreach (var rel in c.relations)
                    if (!chars.Contains(rel.targetId)) r.Add(Severity.Error, c.id, c.id + ": munosabat nishoni mavjud emas " + rel.targetId);
            foreach (var e in d.endings)
            {
                if (!scenes.Contains(e.finalSceneId ?? "")) r.Add(Severity.Error, e.id, e.id + ": yakuniy sahna mavjud emas " + e.finalSceneId);
                else if (d.scenes.First(x => x.id == e.finalSceneId).type != "Ending") r.Add(Severity.Warning, e.id, e.id + ": yakuniy sahna turi Ending emas");
                conds(e.id, e.conditions);
            }
        }

        // ------------------------------------------------------------------ statik qoidalar
        static void CheckStatic(RootDto d, ValidationResult r)
        {
            foreach (var v in d.variables)
            {
                if (v.min > v.max) r.Add(Severity.Error, v.id, v.id + ": min > max");
                if (v.initial < v.min || v.initial > v.max) r.Add(Severity.Error, v.id, v.id + ": boshlang'ich qiymat diapazondan tashqarida");
                if (v.type == "Bool" && (v.min != 0 || v.max != 1)) r.Add(Severity.Warning, v.id, v.id + ": Bool o'zgaruvchi diapazoni 0..1 bo'lishi kerak");
                if (string.IsNullOrWhiteSpace(v.rules)) r.Add(Severity.Warning, v.id, v.id + ": o'zgarish qoidasi yozilmagan");
            }
            var range = d.variables.ToDictionary(v => v.id, v => v);
            Action<string, List<CondDto>> rangeCheck = (owner, cs) =>
            {
                foreach (CondDto c in cs ?? new List<CondDto>())
                {
                    VarDto v;
                    if (!range.TryGetValue(c.variable ?? "", out v)) continue;
                    bool never = (c.op == ">=" && c.value > v.max) || (c.op == ">" && c.value >= v.max) || (c.op == "==" && (c.value < v.min || c.value > v.max))
                                 || (c.op == "<=" && c.value < v.min) || (c.op == "<" && c.value <= v.min);
                    if (never) r.Add(Severity.Warning, owner, owner + ": shart hech qachon bajarilmaydi: " + c.variable + " " + c.op + " " + c.value + " (diapazon " + v.min + ".." + v.max + ")");
                }
            };
            foreach (var s in d.scenes) { rangeCheck(s.id, s.entry); foreach (var e in s.exits) rangeCheck(s.id, e.conditions); }
            foreach (var c in d.choices) foreach (var o in c.options) rangeCheck(c.id, o.conditions);
            foreach (var e in d.endings) rangeCheck(e.id, e.conditions);

            // yakunlar
            var fallbacks = d.endings.Where(e => e.isFallback).ToList();
            if (fallbacks.Count == 0) r.Add(Severity.Error, "", "Zaxira (fallback) yakun yo'q: hech bir shart bajarilmasa o'yin finalsiz qoladi.");
            else if (fallbacks.Count > 1) r.Add(Severity.Warning, "", "Bir nechta zaxira yakun: " + string.Join(", ", fallbacks.Select(f => f.id)));
            foreach (var f in fallbacks)
            {
                if (f.conditions.Count > 0) r.Add(Severity.Warning, f.id, f.id + ": zaxira yakunda shartlar bo'lmasligi kerak");
                int maxPrio = d.endings.Max(e => e.priority);
                if (f.priority != maxPrio) r.Add(Severity.Warning, f.id, f.id + ": zaxira yakun eng past ustuvorlikda bo'lishi kerak (eng katta raqam)");
            }
            var dupPrio = d.endings.GroupBy(e => e.priority).Where(g => g.Count() > 1).ToList();
            foreach (var g in dupPrio) r.Add(Severity.Warning, "", "Bir xil ustuvorlik " + g.Key + ": " + string.Join(", ", g.Select(e => e.id)));
        }

        // ------------------------------------------------------------------ holatlar fazosi
        static void Explore(RootDto d, ValidationResult r)
        {
            var m = new Model { d = d };
            for (int i = 0; i < d.variables.Count; i++) m.idx[d.variables[i].id] = i;
            m.lo = d.variables.Select(v => v.min).ToArray();
            m.hi = d.variables.Select(v => v.max).ToArray();
            m.init = d.variables.Select(v => v.initial).ToArray();
            foreach (var s in d.scenes) m.scenes[s.id] = s;
            foreach (var c in d.choices) m.choices[c.id] = c;
            m.endingsByPriority = d.endings.OrderBy(e => e.priority).ToList();
            int rr;
            m.raceIdx = m.idx.TryGetValue(RaceResultVar, out rr) ? rr : -1;
            ComputeLogicVars(m);

            string startId = d.missions.Count > 0 ? d.missions[0].entryScene : d.scenes[0].id;
            var seen = new HashSet<string>();
            var queue = new Queue<KeyValuePair<string, int[]>>();
            seen.Add(m.Key(startId, m.init));
            queue.Enqueue(new KeyValuePair<string, int[]>(startId, m.init));
            var reps = new List<KeyValuePair<string, int[]>> { queue.Peek() };
            var optHit = new HashSet<string>();
            var errSeen = new HashSet<string>();
            Action<string, string, string> err = (owner, msg, state) =>
            {
                if (errSeen.Add(msg)) r.Add(Severity.Error, owner, msg + (string.IsNullOrEmpty(state) ? "" : "  [holat: " + state + "]"));
            };

            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                SceneDto sc = m.scenes[cur.Key];
                r.visitedScenes.Add(sc.id);
                if (!m.Holds(sc.entry, cur.Value)) err(sc.id, sc.id + ": kirish sharti bajarilmagan holatda kirildi", Fmt(m, cur.Value));
                if (sc.type == "Ending")
                {
                    int n; r.endingsReached.TryGetValue(sc.id, out n); r.endingsReached[sc.id] = n + 1;
                    continue;
                }
                // yakun ustuvorligi: bir nechta yakun sharti bajarilgan holatlar
                if (sc.exits.Any(e => d.endings.Any(en => en.finalSceneId == e.next)))
                {
                    if (m.SatisfiedEndings(cur.Value) > 1) r.priorityOverlaps++;
                    EndingDto ef = m.EndingFor(cur.Value);
                    if (ef == null) err(sc.id, sc.id + ": hech bir yakun tanlanmadi", Fmt(m, cur.Value));
                    else if (m.RouteExit(sc, cur.Value) != ef.finalSceneId) r.exitEndingMismatch++;
                }
                var trans = new List<Transition>();
                var errs = new List<string>();
                m.Successors(sc, cur.Value, trans, errs);
                foreach (string e in errs) err(sc.id, e, Fmt(m, cur.Value));
                if (trans.Count == 0) err(sc.id, sc.id + ": chiqish yo'q (soft-lock)", Fmt(m, cur.Value));
                foreach (Transition t in trans)
                {
                    r.transitions++;
                    if (t.next == null) { err(sc.id, sc.id + ": hech bir chiqish sharti bajarilmadi", Fmt(m, t.state)); continue; }
                    if (!m.scenes.ContainsKey(t.next)) { err(sc.id, sc.id + ": mavjud bo'lmagan sahnaga o'tish " + t.next, ""); continue; }
                    foreach (string k in t.optionKeys) optHit.Add(k);
                    string key = m.Key(t.next, t.state);
                    if (seen.Add(key))
                    {
                        if (seen.Count > StateLimit) { err(sc.id, "Holatlar chegarasi oshdi (" + StateLimit + ")", ""); queue.Clear(); break; }
                        var kv = new KeyValuePair<string, int[]>(t.next, t.state);
                        queue.Enqueue(kv);
                    }
                }
            }
            r.states = seen.Count;

            // erishilmaganlar
            foreach (var s in d.scenes.Where(s => !r.visitedScenes.Contains(s.id)))
                r.Add(Severity.Error, s.id, s.id + ": hech bir marshrutda erishilmaydi");
            foreach (var e in d.endings)
                if (!r.endingsReached.ContainsKey(e.finalSceneId ?? ""))
                    r.Add(Severity.Error, e.id, e.id + ": yakunga hech bir marshrutda erishilmaydi (sahna " + e.finalSceneId + ")");
            foreach (var c in d.choices)
                for (int i = 0; i < c.options.Count; i++)
                    if (!optHit.Contains(c.id + "#" + i)) r.Add(Severity.Error, c.id, c.id + "(" + (char)('a' + i) + "): variantga hech bir holatda erishilmaydi");
            foreach (var s in d.scenes)
                foreach (var g in m.DialogGroups(s))
                    foreach (var o in g.Value)
                        if (!optHit.Contains(g.Key + "#" + o.id)) r.Add(Severity.Error, s.id, o.id + ": dialog varianti (" + g.Key + ") hech bir holatda erishilmaydi");
            if (r.exitEndingMismatch > 0) r.Add(Severity.Error, "", "Yakun tanlovi ustuvorlikka mos kelmaydi: " + r.exitEndingMismatch + " holat (sahna chiqishlari va EndingData.priority nomuvofiq)");
        }

        static string Fmt(Model m, int[] st)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var kv in m.idx.OrderBy(k => k.Value))
            {
                if (kv.Key.StartsWith("f_")) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(kv.Key).Append('=').Append(st[kv.Value]);
            }
            return sb.ToString();
        }

        /// <summary>Mantiqiy shartlarda qatnashadigan o'zgaruvchilar (holat kaliti shulardan tuziladi) va monoton chegara bo'yicha kesish.</summary>
        static void ComputeLogicVars(Model m)
        {
            var d = m.d;
            var used = new HashSet<int>();
            var cmp = new Dictionary<int, List<CondDto>>();
            Action<List<CondDto>> add = cs =>
            {
                foreach (CondDto c in cs ?? new List<CondDto>())
                {
                    int i;
                    if (!m.idx.TryGetValue(c.variable ?? "", out i)) continue;
                    used.Add(i);
                    if (!cmp.ContainsKey(i)) cmp[i] = new List<CondDto>();
                    cmp[i].Add(c);
                }
            };
            Action<List<EffDto>> addE = es => { foreach (EffDto e in es ?? new List<EffDto>()) add(e.onlyIf); };
            foreach (var s in d.scenes)
            {
                add(s.entry); addE(s.effects);
                foreach (var e in s.exits) add(e.conditions);
                foreach (var l in s.lines) if (!string.IsNullOrEmpty(l.choice) && l.choice.StartsWith(DialogChoicePrefix)) { addE(l.effects); }
            }
            foreach (var c in d.choices) foreach (var o in c.options) { add(o.conditions); addE(o.effects); }
            foreach (var e in d.endings) add(e.conditions);
            // dialog variantlari ko'rsatish shartlari (DC) mantiqqa ta'sir qiladi
            foreach (var s in d.scenes) foreach (var l in s.lines) if (!string.IsNullOrEmpty(l.choice) && l.choice.StartsWith(DialogChoicePrefix)) add(l.showIf);
            // har doim kerak bo'ladigan o'zgaruvchilar
            if (m.raceIdx >= 0) used.Add(m.raceIdx);
            m.logicIdx = used.OrderBy(i => i).ToArray();

            m.capAt = Enumerable.Repeat(-1, d.variables.Count).ToArray();
            foreach (int i in m.logicIdx)
            {
                if (i == m.raceIdx || !cmp.ContainsKey(i)) continue;
                bool monotone = cmp[i].All(c => c.op == ">=" || c.op == ">");
                if (!monotone) continue;
                // ta'sirlar faqat kamaymaydigan "add" bo'lsa, kesish xavfsiz
                bool safeEffects = true;
                Action<List<EffDto>> chk = es =>
                {
                    foreach (EffDto e in es ?? new List<EffDto>())
                        if (m.idx.ContainsKey(e.variable ?? "") && m.idx[e.variable] == i && (e.op != "add" || e.value < 0)) safeEffects = false;
                };
                foreach (var s in d.scenes) { chk(s.effects); foreach (var l in s.lines) chk(l.effects); }
                foreach (var c in d.choices) foreach (var o in c.options) chk(o.effects);
                if (!safeEffects) continue;
                m.capAt[i] = cmp[i].Max(c => c.op == ">" ? c.value + 1 : c.value);
            }
        }

        // ------------------------------------------------------------------ minimal hajmlar
        static void CheckMinimums(RootDto d, ValidationResult r)
        {
            Action<string, int, int> need = (name, have, min) =>
            {
                if (have < min) r.Add(Severity.Error, "", name + ": " + have + " ta (kamida " + min + " kerak)");
                else r.Add(Severity.Info, "", name + ": " + have + " (talab: " + min + "+) ✓");
            };
            need("Personajlar", d.characters.Count, 5);
            need("Missiyalar", d.missions.Count, 5);
            need("Noyob sahnalar", d.scenes.Count, 15);
            need("Muhim tanlovlar (CH)", d.choices.Count, 6);
            need("Holat o'zgaruvchilari", d.variables.Count, 3);
            need("Yakunlar", d.endings.Count, 3);
            int spoken = d.scenes.SelectMany(s => s.lines).Count(l => l.speaker != "NARR");
            need("Aytiladigan replikalar", spoken, 60);
            int branchScenes = d.scenes.Count(s => s.entry.Count > 0);
            need("Faqat ma'lum tarmoq/holatda ochiladigan sahnalar", branchScenes, 3);
            int delayed = d.choices.Count(c => !string.IsNullOrWhiteSpace(c.delayedNote));
            need("Kechiktirilgan oqibatli tanlovlar", delayed, 2);
            need("Missiya usulini o'zgartiradigan tanlovlar", d.choices.Count(c => c.changesMissionMethod), 1);
            int dialogs = d.scenes.Count(s => s.lines.Where(l => !string.IsNullOrEmpty(l.choice)).Select(l => l.choice).Distinct().Count() >= 2);
            need("Kamida 2 tanlov nuqtali dialoglar", dialogs, 3);
            int relChange = d.variables.Count(v => v.id.StartsWith("f_"));
            if (relChange == 0) r.Add(Severity.Warning, "", "Munosabatni o'zgartiruvchi bayroqlar topilmadi");
            foreach (var c in d.choices)
                if (c.options.Count < 2 || c.options.Count > 3) r.Add(Severity.Warning, c.id, c.id + ": variantlar soni talabga mos emas");
        }
    }
}
