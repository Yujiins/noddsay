package com.noddsay.backend.game;
import com.noddsay.backend.auth.AuthDtos.Principal;
import java.sql.Timestamp;
import java.time.*;
import java.time.temporal.TemporalAdjusters;
import java.util.*;
import org.springframework.stereotype.Service;
import static com.noddsay.backend.game.GameSupport.*;
@Service
public class LeaderboardService {
    private final GameSupport g;private final MapService maps;
    public LeaderboardService(GameSupport g,MapService maps) { this.g=g;this.maps=maps; }
    public Object get(Principal p,String mapId,String mapVersion,String rulesVersion,String period,String date,int limit) {
        if(!Set.of("DAILY","WEEKLY","ALL_TIME").contains(period) || limit<1 || limit>100) throw error(400,"INVALID_PERIOD_DATE");
        MapService.version(rulesVersion);var map=maps.get(mapId,mapVersion);
        if(!map.get("rulesVersion").asText().equals(rulesVersion)) throw error(409,"RULES_VERSION_MISMATCH");
        var zone=ZoneId.of("Asia/Seoul");Instant asOf=g.now(),start=null,end=null;
        if(period.equals("ALL_TIME")) { if(date!=null) throw error(400,"INVALID_PERIOD_DATE"); }
        else {
            LocalDate day;
            try { if(date!=null && !date.matches("[0-9]{4}-[0-9]{2}-[0-9]{2}")) throw new DateTimeException("format");day=date==null?asOf.atZone(zone).toLocalDate():LocalDate.parse(date); }
            catch(DateTimeException failure) { throw error(400,"INVALID_PERIOD_DATE"); }
            if(period.equals("WEEKLY")) day=day.with(TemporalAdjusters.previousOrSame(DayOfWeek.MONDAY));
            start=day.atStartOfDay(zone).toInstant();end=day.plusDays(period.equals("WEEKLY")?7:1).atStartOfDay(zone).toInstant();
        }
        UUID team=p==null?null:p.teamId();Timestamp from=start==null?null:Timestamp.from(start),until=end==null?null:Timestamp.from(end);
        // One PostgreSQL statement gives top, personal, and neighboring ranks the same MVCC snapshot.
        var rows=g.db.queryForList("""
            with candidates as (
                select r.*,row_number() over(partition by team_id order by duration_ms,sync_rate desc,submitted_at,result_id) best
                from noddsay.race_results r where status='ACCEPTED' and map_id=? and map_version=? and rules_version=?
                and (?::timestamptz is null or submitted_at>=?::timestamptz)
                and (?::timestamptz is null or submitted_at<?::timestamptz) and submitted_at<=?
            ), ranked as (
                select c.*,row_number() over(order by duration_ms,sync_rate desc,submitted_at,result_id) rank from candidates c where best=1
            ), mine as (select rank from ranked where team_id=?::uuid)
            select r.*,t.name team_name from ranked r join noddsay.teams t using(team_id)
            where rank<=? or team_id=?::uuid or rank between (select rank-2 from mine) and (select rank+2 from mine)
            order by rank
            """,mapId,mapVersion,rulesVersion,from,from,until,until,Timestamp.from(asOf),team,limit,team);
        var entries=new ArrayList<Object>();var neighbors=new ArrayList<Object>();Map<String,Object> mine=null;
        for(var row:rows) if(team!=null && team.equals(row.get("team_id"))) mine=entry(row);
        for(var row:rows) {
            long rank=((Number)row.get("rank")).longValue();if(rank<=limit) entries.add(entry(row));
            if(mine!=null && !team.equals(row.get("team_id")) && Math.abs(rank-((Number)mine.get("rank")).longValue())<=2) neighbors.add(entry(row));
        }
        return object("mapId",mapId,"mapVersion",mapVersion,"rulesVersion",rulesVersion,"period",period,"timezone","Asia/Seoul","periodStart",start,"periodEnd",end,"asOf",asOf,"entries",entries,"myEntry",mine,"neighbors",neighbors);
    }
    private Map<String,Object> entry(Map<String,Object> r) { return object("rank",r.get("rank"),"teamId",r.get("team_id"),"teamName",r.get("team_name"),"resultId",r.get("result_id"),"durationMs",r.get("duration_ms"),"syncRate",r.get("sync_rate"),"submittedAt",((Timestamp)r.get("submitted_at")).toInstant()); }
}
