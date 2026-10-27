package com.noddsay.backend.game;
import java.util.*;
import org.junit.jupiter.api.Test;
import tools.jackson.databind.json.JsonMapper;
import tools.jackson.databind.JsonNode;
import static org.assertj.core.api.Assertions.*;
class ResultValidatorTest {
    private final JsonMapper json=new JsonMapper();
    private JsonNode map() { return json.readTree("{\"checkpoints\":[{\"checkpointId\":\"CP1\"},{\"checkpointId\":\"FINISH\"}],\"rules\":{\"raceTimeoutMs\":300000,\"syncWindowMs\":250}}"); }
    private List<JsonNode> events(String source) { var list=new ArrayList<JsonNode>();json.readTree(source).forEach(list::add);return list; }
    @Test void invalidSequenceAndSkippedCheckpointAreRejected() {
        var verdict=ResultValidator.validate(map(),events("[{\"type\":\"CHECKPOINT\",\"sequence\":1,\"elapsedMs\":100,\"checkpointId\":\"FINISH\"}]"),100,100,.5,8);
        assertThat(verdict.status()).isEqualTo("REJECTED");assertThat(verdict.reasons()).contains("SEQUENCE_GAP","CHECKPOINT_ORDER_INVALID","FINISH_MISSING");
    }
    @Test void resetCanRevisitButCannotSkipToUnvisitedCheckpoint() {
        var valid=events("[{\"type\":\"CHECKPOINT\",\"sequence\":0,\"elapsedMs\":10,\"checkpointId\":\"CP1\"},{\"type\":\"RESET\",\"sequence\":1,\"elapsedMs\":20,\"targetCheckpointId\":\"START\"},{\"type\":\"CHECKPOINT\",\"sequence\":2,\"elapsedMs\":30,\"checkpointId\":\"CP1\"},{\"type\":\"CHECKPOINT\",\"sequence\":3,\"elapsedMs\":40,\"checkpointId\":\"FINISH\"}]");
        assertThat(ResultValidator.validate(map(),valid,40,40,.5,8).status()).isEqualTo("HELD");
        ((tools.jackson.databind.node.ObjectNode)valid.get(1)).put("targetCheckpointId","FINISH");
        assertThat(ResultValidator.validate(map(),valid,40,40,.5,8).reasons()).contains("RESET_TARGET_INVALID");
    }
}
