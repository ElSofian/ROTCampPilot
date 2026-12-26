using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.MountAndBlade;

namespace RoTCampPilot
{
    // A snapshot of places to fill, not a second roster. Recheck the live
    // stack and the scene again immediately before each engine call.
    internal static class CampRoster
    {
        internal const int SoldierLimit = 8, HeroLimit = 2, SceneLimit = 16;

        private static bool Same(CharacterObject a, CharacterObject b)
        {
            if (a == null || b == null) return false;
            if (a == b) return true;
            if (a.IsHero && b.IsHero) return a.HeroObject != null && b.HeroObject != null &&
                a.HeroObject.StringId != null && a.HeroObject.StringId == b.HeroObject.StringId;
            return !a.IsHero && !b.IsHero && !string.IsNullOrEmpty(a.StringId) && a.StringId == b.StringId;
        }

        private static bool Eligible(CharacterObject troop, MobileParty host)
        {
            if (troop == null || Same(troop, Hero.MainHero?.CharacterObject) ||
                Same(troop, host.LeaderHero?.CharacterObject) || troop.IsPlayerCharacter) return false;
            Hero h = troop.HeroObject;
            if (troop.IsHero || h != null)
                return h != null && troop.IsHero && h.CharacterObject == troop &&
                    h.PartyBelongedTo == host && h.IsActive && h.IsAlive && !h.IsChild &&
                    !h.IsWounded && !h.IsPrisoner && h.CurrentSettlement == null;

            // Some regular templates use 0 for the age chosen at spawn.
            if (troop.Age > 0 && troop.Age < 18) return false;
            return troop.IsSoldier || troop.Occupation == Occupation.Soldier ||
                troop.Occupation == Occupation.Mercenary || troop.Occupation == Occupation.Guard ||
                troop.Occupation == Occupation.Bandit;
        }

        internal static int CountInScene(Mission mission, CharacterObject troop)
        {
            int found = 0;
            foreach (var a in mission.AllAgents)
                if (a != null && a != mission.MainAgent && a.IsHuman &&
                    Same(a.Character as CharacterObject, troop)) found++;
            return found;
        }

        internal static bool Room(Mission mission)
        {
            int n = 0;
            foreach (var a in mission.AllAgents)
                if (a != null && a.IsActive() && a.IsHuman && ++n >= SceneLimit) return false;
            return true;
        }

        internal static bool Available(Mission mission, MobileParty host, CharacterObject troop)
        {
            if (!Eligible(troop, host) || !Room(mission)) return false;
            int present = CountInScene(mission, troop);
            if (troop.IsHero && present > 0) return false;
            var roster = host.MemberRoster;
            for (int i = 0; i < roster.Count; ++i)
            {
                var slot = roster.GetElementCopyAtIndex(i);
                if (slot.Character == troop)
                    return slot.WoundedNumber >= 0 && slot.Number - slot.WoundedNumber > present;
            }
            return false;
        }

        internal static List<CharacterObject> Select(Mission mission, MobileParty host, int day)
        {
            var chosen = new List<CharacterObject>(HeroLimit + SoldierLimit);
            var stacks = new List<CharacterObject>();
            var remaining = new List<int>();
            var heroes = new List<CharacterObject>();
            var roster = host.MemberRoster;
            int heroesLeft = HeroLimit, troopsLeft = SoldierLimit;
            // Do not iterate over hundreds of individuals in a large army.
            for (int i = 0; i < roster.Count; i++)
            {
                var slot = roster.GetElementCopyAtIndex(i);
                var troop = slot.Character;
                if (!Eligible(troop, host) || slot.WoundedNumber < 0) continue;
                int present = CountInScene(mission, troop);
                int free = slot.Number - slot.WoundedNumber - present;
                if (troop.IsHero)
                {
                    if (present > 0) heroesLeft--;
                    else if (free > 0) heroes.Add(troop);
                }
                else
                {
                    troopsLeft -= present;
                    if (free <= 0) continue;
                    stacks.Add(troop);
                    remaining.Add(free);
                }
            }

            // Rotate the first stack by campaign day. Fill one place per type
            // before cycling through the same units again.
            for (int i = 0; i < heroes.Count && i < heroesLeft; ++i)
                chosen.Add(heroes[(day + i) % heroes.Count]);
            while (troopsLeft > 0 && stacks.Count > 0)
            {
                bool progress = false;
                for (int i = 0; i < stacks.Count && troopsLeft > 0; ++i)
                {
                    int n = (day + i) % stacks.Count;
                    if (remaining[n] <= 0) continue;
                    chosen.Add(stacks[n]);
                    remaining[n]--;
                    troopsLeft--;
                    progress = true;
                }
                if (!progress) break;
            }
            return chosen;
        }
    }
}
