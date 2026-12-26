using System;
using System.Linq;
using System.Reflection;
using RoTCampPilot;
using TaleWorlds.MountAndBlade;
using TaleWorlds.Core;
using TaleWorlds.InputSystem;
using Api = AIInfluence.Modding.AIInfluenceApi;

partial class Run
{
    // A real battle and a subsequent friendly scene may share exactly the same terrain.
    static void ScenarioReplay()
    {
        const string terrain = "battle_terrain_biome_088";
        Start("Battle", false, () => {
            m.Mode = MissionMode.Deployment;
            m.SceneName = terrain;
            m.IsFieldBattle = true;
            m.IsFriendlyMission = false;
        });
        Tick(40);
        Check(m.Spawns == 0, "aucun ajout en déploiement");
        Key(InputKey.F8);
        Check(m.Spawns == 0, "confirmation refusée en bataille");

        Talk(true, () => {
            typeof(SubModule).GetField("campKey", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(sub, unchecked(Environment.TickCount - 7965));
        });
        Check(m.SceneName == terrain && m.IsFriendlyMission, "même terrain pour le camp");
        Tick(330);
        Check(m.Spawns == 0, "MapTalk sans table, arrivée simulée après huit secondes");
        Key(InputKey.F8);
        Check(m.Spawns == 1 && m.Agents.Last().Character == s.EnlistedHero.CharacterObject,
            "confirmation après un chargement long");
        Check(Api.Scene.Calls == 0, "aucune requête IA automatique dans MapTalk");
        Tick(2);
        Key(InputKey.F8);
        Check(m.Spawns == 1, "confirmation répétée sans doublon");
        Api.Events.Send("lord_1_47");
        Tick();
        Check(TaleWorlds.Library.InformationManager.Messages.Last().Contains("a reconnu"),
            "réponse simulée du héros détectée dans MapTalk");
        End();
    }
}
