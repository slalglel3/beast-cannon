using BeastCannon.Core.Match;

namespace BeastCannon.Core.World.Interfaces
{
    public interface IIncomingDamageModifier
    {
        void ModifyIncomingDamage(DamageContext dmg, WorldContext ctx);
    }
}
