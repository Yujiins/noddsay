namespace Noddsay.Networking.Dtos
{
    public sealed class MapRules { public long raceTimeoutMs, submissionGraceMs, syncWindowMs; }
    public sealed class Checkpoint { public string checkpointId, checkpointCode, type; public int order, sequence; public string[] nextCheckpointCodes; }
    public sealed class GameMap
    {
        public string mapId, mapVersion, rulesVersion, name, sceneKey, minClientVersion, updatedAt;
        public bool isActive, active;
        public Checkpoint[] checkpoints;
        public MapRules rules;
    }
    public sealed class MapList { public GameMap[] maps; }
}
