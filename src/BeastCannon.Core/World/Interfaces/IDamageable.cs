using BeastCannon.Core.Match;

namespace BeastCannon.Core.World.Interfaces
{
    public interface IDamageable
    {
        float Hp { get; }
        float MaxHp { get; }
        void ReceiveDamage(DamageContext dmg, WorldContext ctx);
    }
}
