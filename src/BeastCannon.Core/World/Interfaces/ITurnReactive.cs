namespace BeastCannon.Core.World.Interfaces
{
    public interface ITurnReactive
    {
        void OnTurnStarted(TurnEvent ev, WorldContext ctx);
        void OnTurnEnded(TurnEvent ev, WorldContext ctx);
    }
}
