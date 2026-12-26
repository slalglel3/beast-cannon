using BeastCannon.Core.Match;

namespace BeastCannon.Core.World.Interfaces
{
    public interface IOutgoingDamageModifier
    {
        void ModifyOutgoingDamage(DamageContext dmg, WorldContext ctx);
    }
}
