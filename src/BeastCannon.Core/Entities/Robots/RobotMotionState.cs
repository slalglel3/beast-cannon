namespace BeastCannon.Core.Entities.Robots
{
    public enum LocomotionMode
    {
        Idle = 0,
        Walk = 1,
        Swim = 2,
        Fly = 3,
        Burrow = 4,
        Jump = 5,
        ShellRetracted = 6,
        Crash = 7,
        GrabThrash = 8
    }

    public sealed class RobotMotionState
    {
        public LocomotionMode Locomotion { get; set; } = LocomotionMode.Idle;
        public float GaitPhase { get; set; }
        public float BodyPitchDeg { get; set; }
        public float FacingSign { get; set; } = 1f;
        public bool IsRoaring { get; set; }
        public float RoarTimerSec { get; set; }
        public string ActiveRoarName { get; set; } = string.Empty;
        public float TimeSinceLastRoarSec { get; set; }
        public float RecoilAmount { get; set; }
        public bool ShellRetracted { get; set; }
        public bool IsAirborne { get; set; }
        public bool IsBurrowed { get; set; }
        public bool IsCamouflaged { get; set; }
        public bool IsInBush { get; set; }
        public bool HasBleedAlert { get; set; }
        public bool HasSurfaceWarning { get; set; }

        public void TriggerRoar(string roarName, float durationSec)
        {
            IsRoaring = true;
            ActiveRoarName = roarName;
            RoarTimerSec = durationSec;
            TimeSinceLastRoarSec = 0f;
        }

        public void Tick(float dt)
        {
            TimeSinceLastRoarSec += dt;
            if (RoarTimerSec > 0f)
            {
                RoarTimerSec -= dt;
                if (RoarTimerSec <= 0f)
                {
                    RoarTimerSec = 0f;
                    IsRoaring = false;
                }
            }
            if (RecoilAmount > 0f)
            {
                RecoilAmount -= dt * 4.5f;
                if (RecoilAmount < 0f) RecoilAmount = 0f;
            }
        }
    }
}
