namespace Noddsay.Networking.Dtos
{
    public sealed class CreateRaceRequest { public string mapId, mapVersion, rulesVersion, clientVersion, platform; }
    public sealed class AbortRaceRequest { public string reason; }
    public sealed class Race
    {
        public string raceId, roomId, teamId, mapId, mapVersion, rulesVersion, clientVersion, platform, status;
        public string createdAt, readyExpiresAt, startedAt, submissionDeadline;
        public MapRules rules;
    }
    public sealed class CreatedRace
    {
        public Race race; public string submissionToken;
        public override string ToString() => "CreatedRace[redacted]";
    }
}
