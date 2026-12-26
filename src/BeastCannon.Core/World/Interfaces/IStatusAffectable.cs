using BeastCannon.Core.Status;

namespace BeastCannon.Core.World.Interfaces
{
    public interface IStatusAffectable
    {
        void AddStatus(StatusEffect effect);
        void RemoveStatus<T>() where T : StatusEffect;
        bool HasStatus<T>() where T : StatusEffect;
        T? GetStatus<T>() where T : StatusEffect;
        void TickStatusesOnTurnStart(WorldContext ctx);
        void TickStatusesOnTurnEnd(WorldContext ctx);
    }
}
