using TaleWorlds.CampaignSystem.AgentOrigins;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace RoTCampPilot
{
    // Reuse the real character for identity and appearance, without a battle roster.
    // In 1.5.7 SimpleAgentOrigin.SetKilled can call KillCharacterAction.ApplyByBattle.
    // Never delegate casualty, retreat, XP or battle-finalization callbacks.
    internal sealed class CampOrigin : IAgentOriginBase
    {
        private readonly IAgentOriginBase view;
        private Banner banner;
        private readonly CampOrigin colors;
        internal CampOrigin(CharacterObject troop, int rank = 0, CampOrigin colors = null)
        {
            view = new SimpleAgentOrigin(troop, rank: rank);
            this.colors = colors;
            banner = colors?.Banner ?? view.Banner;
        }
        public BasicCharacterObject Troop => view.Troop;
        public bool IsUnderPlayersCommand => false;
        public bool IsInSameArmyAsPlayer => true;
        public IBattleCombatant BattleCombatant => null;
        public int UniqueSeed => view.UniqueSeed;
        public int Seed => view.Seed;
        public uint FactionColor => colors?.FactionColor ?? view.FactionColor;
        public uint FactionColor2 => colors?.FactionColor2 ?? view.FactionColor2;
        public Banner Banner => banner;
        public void SetBanner(Banner value) { banner = value; }
        public bool HasThrownWeapon => false;
        public bool HasSpear => false;
        public bool HasShield => false;
        public bool HasHeavyArmor => view.HasHeavyArmor;
        public TroopTraitsMask GetTraitsMask() => view.GetTraitsMask();
        public void SetWounded() { }
        public void SetKilled() { }
        public void SetRouted(bool isOrderRetreat) { }
        public void OnAgentRemoved(float health) { }
        public void OnScoreHit(BasicCharacterObject victim, BasicCharacterObject formationCaptain,
            int damage, bool isFatal, bool isTeamKill, WeaponComponentData attackerWeapon) { }
    }
}
