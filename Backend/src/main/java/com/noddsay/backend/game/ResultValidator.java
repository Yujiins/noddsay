package com.noddsay.backend.game;

import java.util.*;
import tools.jackson.databind.JsonNode;

/** Checks log consistency and basic quality; does not establish physical authenticity. */
public final class ResultValidator {
    private ResultValidator() {}
    public record Verdict(String status,double syncRate,int player1,int player2,List<String> reasons) {}
    public static Verdict validate(JsonNode map,List<JsonNode> events,long duration,long serverElapsed,double minConfidence,int maxStrokesPerSecond) {
        var rejected=new LinkedHashSet<String>();var held=new LinkedHashSet<String>();
        long expected=0,last=-1;int progress=-1;boolean repeatAfterReset=false;var visited=new HashSet<Integer>();
        var checkpoints=new ArrayList<String>();map.get("checkpoints").forEach(c->checkpoints.add(c.get("checkpointId").asText()));
        if(duration>map.get("rules").get("raceTimeoutMs").asLong()) rejected.add("DURATION_EXCEEDED");
        if(duration>serverElapsed+2000) held.add("DURATION_CLOCK_MISMATCH");
        int[] count=new int[2];boolean[] lost=new boolean[2];double confidence=0;
        var directions=new HashMap<String,List<Long>>();var buckets=new HashMap<String,Integer>();
        for(var e:events) {
            long sequence=e.get("sequence").asLong(),time=e.get("elapsedMs").asLong();
            if(sequence!=expected++) rejected.add("SEQUENCE_GAP");
            if(time<last || time>duration) rejected.add("INVALID_EVENT_TIME");last=time;
            switch(e.get("type").asText()) {
                case "STROKE" -> {
                    int slot=e.get("playerSlot").asInt()-1;count[slot]++;confidence+=e.get("confidence01").asDouble();
                    if(lost[slot]) held.add("STROKE_WHILE_TRACKING_LOST");
                    directions.computeIfAbsent(slot+":"+e.get("direction").asText(),k->new ArrayList<>()).add(time);
                    if(buckets.merge(slot+":"+(time/1000),1,Integer::sum)>maxStrokesPerSecond) held.add("STROKE_RATE_HIGH");
                }
                case "TRACKING" -> { int slot=e.get("playerSlot").asInt()-1;boolean next=e.get("state").asText().equals("LOST");if(lost[slot]==next) rejected.add("INVALID_TRACKING_TRANSITION");lost[slot]=next; }
                case "CHECKPOINT" -> {
                    int next=checkpoints.indexOf(e.get("checkpointId").asText());
                    if(next<0 || !(next==progress+1 || (repeatAfterReset && next==progress))) rejected.add("CHECKPOINT_ORDER_INVALID");
                    else { progress=next;visited.add(next); } repeatAfterReset=false;
                }
                case "RESET" -> {
                    String target=e.get("targetCheckpointId").asText();int next=checkpoints.indexOf(target);
                    if(!target.equals("START") && (next<0 || !visited.contains(next))) rejected.add("RESET_TARGET_INVALID");
                    else { progress=target.equals("START")?-1:next;repeatAfterReset=true; }
                }
                default -> rejected.add("UNKNOWN_EVENT");
            }
        }
        if(progress!=checkpoints.size()-1) rejected.add("FINISH_MISSING");
        int total=count[0]+count[1],pairs=0;long window=map.get("rules").get("syncWindowMs").asLong();
        for(String direction:List.of("FORWARD","BACKWARD")) {
            var a=directions.getOrDefault("0:"+direction,List.of());var b=directions.getOrDefault("1:"+direction,List.of());int i=0,j=0;
            while(i<a.size() && j<b.size()) { long delta=a.get(i)-b.get(j);if(Math.abs(delta)<=window) { pairs++;i++;j++; } else if(delta<0)i++;else j++; }
        }
        if(count[0]==0 || count[1]==0) held.add("PLAYER_STROKES_MISSING");
        if(total>0 && confidence/total<minConfidence) held.add("LOW_TRACKING_CONFIDENCE");
        return new Verdict(!rejected.isEmpty()?"REJECTED":!held.isEmpty()?"HELD":"ACCEPTED",total==0?0:2.0*pairs/total,count[0],count[1],List.copyOf(!rejected.isEmpty()?rejected:held));
    }
}
