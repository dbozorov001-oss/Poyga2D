using System;
using System.Collections.Generic;
using UnityEngine;

namespace Scenario
{
    /// <summary>Shart operatori (masalan trust >= 2).</summary>
    public enum CompareOp { Equal, NotEqual, GreaterOrEqual, LessOrEqual, Greater, Less }

    /// <summary>Ta'sir turi: qiymatni qo'shish yoki o'rnatish.</summary>
    public enum EffectOp { Add, Set }

    public enum SceneType { Cutscene, Dialogue, Race, Branch, Result, Ending }

    public enum VariableType { Int, Bool }

    /// <summary>Tekshirib bo'ladigan shart: variable op value.</summary>
    [Serializable]
    public class Condition
    {
        [Tooltip("O'zgaruvchi ID (VariableData.id), masalan: trust")]
        public string variable;
        public CompareOp op = CompareOp.GreaterOrEqual;
        public int value;

        public override string ToString() => variable + " " + ScenarioOps.Symbol(op) + " " + value;
    }

    /// <summary>Holat o'zgarishi. onlyIf bo'sh bo'lmasa, faqat shartlar bajarilganda qo'llanadi.</summary>
    [Serializable]
    public class Effect
    {
        public string variable;
        public EffectOp op = EffectOp.Add;
        public int value;
        [Tooltip("Ixtiyoriy: faqat shu shartlar (AND) bajarilganda qo'llanadi.")]
        public List<Condition> onlyIf = new List<Condition>();

        public override string ToString() => variable + (op == EffectOp.Add ? " += " : " = ") + value;
    }

    /// <summary>Sahnadan chiqish: shartlar bajarilsa nextSceneId ga o'tiladi. Tartib = ustuvorlik.</summary>
    [Serializable]
    public class SceneExit
    {
        public List<Condition> conditions = new List<Condition>();
        public string nextSceneId;
        [TextArea(1, 3)] public string note;
    }

    /// <summary>Tanlov varianti.</summary>
    [Serializable]
    public class ChoiceOption
    {
        [Tooltip("Tugma nomi (qisqa)")] public string label;
        [TextArea(1, 3)] [Tooltip("O'yinchi aytadigan replika")] public string playerLine;
        [Tooltip("Variant mavjud bo'lishi uchun barcha shartlar (AND) bajarilishi kerak. Bo'sh = doim mavjud.")]
        public List<Condition> conditions = new List<Condition>();
        [Tooltip("Variant tanlanganda darhol qo'llanadigan o'zgarishlar")]
        public List<Effect> effects = new List<Effect>();
        [Tooltip("Keyingi sahna ID. Bo'sh qoldirilsa, sahnaning exit shartlari ishlatiladi.")]
        public string nextSceneId;
    }

    [Serializable]
    public class Relation
    {
        [Tooltip("Boshqa personaj ID")] public string targetId;
        public string kind;
        [TextArea(1, 3)] public string note;
    }

    /// <summary>Dialog replikasi: replika ID | gapiruvchi | matn | ko'rsatish sharti | ta'sir | o'tish.</summary>
    [Serializable]
    public class DialogueLine
    {
        public string id;
        [Tooltip("Gapiruvchi: personaj ID (P01..P05), PLAYER (o'yinchi varianti) yoki NARR (muallif matni, replika hisobiga kirmaydi)")]
        public string speaker;
        [Tooltip("Agar bu o'yinchi varianti bo'lsa: tanlov nuqtasi ID (CH01 yoki DC01). Bo'sh = oddiy qator.")]
        public string choice;
        [TextArea(1, 4)] public string text;
        public List<Condition> showIf = new List<Condition>();
        public List<Effect> effects = new List<Effect>();
        public string next;
    }

    public static class ScenarioOps
    {
        public static string Symbol(CompareOp op)
        {
            switch (op)
            {
                case CompareOp.Equal: return "==";
                case CompareOp.NotEqual: return "!=";
                case CompareOp.GreaterOrEqual: return ">=";
                case CompareOp.LessOrEqual: return "<=";
                case CompareOp.Greater: return ">";
                default: return "<";
            }
        }

        public static bool TryParse(string s, out CompareOp op)
        {
            switch (s)
            {
                case "==": op = CompareOp.Equal; return true;
                case "!=": op = CompareOp.NotEqual; return true;
                case ">=": op = CompareOp.GreaterOrEqual; return true;
                case "<=": op = CompareOp.LessOrEqual; return true;
                case ">": op = CompareOp.Greater; return true;
                case "<": op = CompareOp.Less; return true;
            }
            op = CompareOp.Equal;
            return false;
        }

        public static bool Evaluate(Condition c, int current)
        {
            switch (c.op)
            {
                case CompareOp.Equal: return current == c.value;
                case CompareOp.NotEqual: return current != c.value;
                case CompareOp.GreaterOrEqual: return current >= c.value;
                case CompareOp.LessOrEqual: return current <= c.value;
                case CompareOp.Greater: return current > c.value;
                default: return current < c.value;
            }
        }
    }
}
