using System;
using System.Collections.Generic;

namespace ScenarioTools
{
    // ----------------------------- JSON uchun DTO klasslar -----------------------------
    [Serializable] public class CondDto { public string variable; public string op; public int value; }
    [Serializable] public class EffDto { public string variable; public string op; public int value; public List<CondDto> onlyIf = new List<CondDto>(); }
    [Serializable] public class ExitDto { public List<CondDto> conditions = new List<CondDto>(); public string next; public string note; }
    [Serializable] public class OptDto { public string label; public string playerLine; public List<CondDto> conditions = new List<CondDto>(); public List<EffDto> effects = new List<EffDto>(); public string nextSceneId; }
    [Serializable] public class RelDto { public string targetId; public string kind; public string note; }
    [Serializable] public class LineDto { public string id; public string speaker; public string choice; public string text; public List<CondDto> showIf = new List<CondDto>(); public List<EffDto> effects = new List<EffDto>(); public string next; }
    [Serializable] public class VarDto { public string id; public string displayName; public string type; public int initial; public int min; public int max; public string description; public string rules; }
    [Serializable] public class CharDto
    {
        public string id; public string displayName; public int age; public string role; public string externalGoal; public string innerNeed;
        public string motivation; public string fear; public string conflict; public string speechStyle; public string finalChange;
        public List<RelDto> relations = new List<RelDto>();
    }
    [Serializable] public class MissionDto
    {
        public string id; public string title; public string plotRole; public List<string> sceneIds = new List<string>(); public string entryScene;
        public List<string> exitScenes = new List<string>(); public string unlockCondition; public string goal; public string situationChange;
        public List<string> choiceIds = new List<string>(); public int durationMin; public string passport;
    }
    [Serializable] public class ChoiceDto
    {
        public string id; public string sceneId; public string prompt; public bool changesMissionMethod; public string delayedNote;
        public List<OptDto> options = new List<OptDto>();
    }
    [Serializable] public class SceneDto
    {
        public string id; public string title; public string missionId; public string type; public List<CondDto> entry = new List<CondDto>();
        public string location; public List<string> participants = new List<string>(); public string purpose; public string events;
        public List<string> choiceIds = new List<string>(); public List<EffDto> effects = new List<EffDto>(); public List<ExitDto> exits = new List<ExitDto>();
        public List<LineDto> lines = new List<LineDto>();
    }
    [Serializable] public class EndingDto
    {
        public string id; public string title; public int priority; public bool isFallback; public List<CondDto> conditions = new List<CondDto>();
        public string finalSceneId; public string summary; public string fates;
    }
    [Serializable] public class MetaDto { public string title; public string subject; public string author; public string group; public string date; public string version; }
    [Serializable]
    public class RootDto
    {
        public MetaDto meta = new MetaDto();
        public List<VarDto> variables = new List<VarDto>();
        public List<CharDto> characters = new List<CharDto>();
        public List<MissionDto> missions = new List<MissionDto>();
        public List<ChoiceDto> choices = new List<ChoiceDto>();
        public List<SceneDto> scenes = new List<SceneDto>();
        public List<EndingDto> endings = new List<EndingDto>();
    }
}
