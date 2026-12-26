namespace BeastCannon.Core.World.Interfaces
{
    public enum VisibilityState
    {
        Visible = 0,
        SemiHidden = 1,
        Hidden = 2
    }

    public interface IVisibilityProvider
    {
        VisibilityState GetVisibilityFor(int viewerTeamId);
    }
}
