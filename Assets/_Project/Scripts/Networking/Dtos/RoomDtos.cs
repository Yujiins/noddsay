namespace Noddsay.Networking.Dtos
{
    public sealed class Room { public string roomId, teamId, status, currentRaceId, createdAt, expiresAt; }
    public sealed class CurrentRoom { public Room room; }
}
