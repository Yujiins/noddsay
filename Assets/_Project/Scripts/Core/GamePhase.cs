namespace Nodyssey.Core
{
    // PC screen flow. Each phase's completion conditions are implemented later.
    public enum GamePhase
    {
        Title,
        CreateRoom,
        Lobby,
        TrackingCheck,
        Calibration,
        Tutorial,
        Ready,
        Countdown,
        Race,
        Results,
        Rankings
    }
}
