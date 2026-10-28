namespace Noddsay.Networking.Dtos
{
    public sealed class MapRules { public long raceTimeoutMs, submissionGraceMs, syncWindowMs; }
    public sealed class Checkpoint { public string checkpointId; public int order; }
    public sealed class GameMap
    {
        public string mapId, mapVersion, rulesVersion, name, sceneKey, minClientVersion;
        public bool isActive;
        public Checkpoint[] checkpoints;
        public MapRules rules;
    }
    public sealed class MapList { public GameMap[] maps; }
}
