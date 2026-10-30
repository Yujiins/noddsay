package com.noddsay.backend.game;

import java.math.BigInteger;
import java.util.*;
import org.springframework.stereotype.Service;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.node.ObjectNode;
import static com.noddsay.backend.game.GameSupport.*;

@Service
public class MapService {
    private final GameSupport g;
    public MapService(GameSupport g) { this.g=g; }
    public Map<String,Object> list() {
        return object("maps",g.db.query("select definition,active from noddsay.legacy_maps where active order by map_id,map_version",(rs,i)->definition(rs.getString(1),rs.getBoolean(2))));
    }
    public JsonNode get(String id,String version) {
        if(id==null || !id.matches("[a-z0-9][a-z0-9-]{0,63}")) throw error(422,"VALIDATION_FAILED");
        version(version);
        var rows=g.db.query("select definition,active from noddsay.legacy_maps where map_id=? and map_version=?",(rs,i)->definition(rs.getString(1),rs.getBoolean(2)),id,version);
        if(rows.isEmpty()) throw error(404,"RESOURCE_NOT_FOUND"); return rows.getFirst();
    }
    private JsonNode definition(String json,boolean active) { var n=(ObjectNode)g.parse(json); n.put("isActive",active); return n; }
    public static void version(String s) { if(s==null || s.length()>64 || !s.matches("(0|[1-9][0-9]*)\\.(0|[1-9][0-9]*)\\.(0|[1-9][0-9]*)")) throw error(422,"VALIDATION_FAILED"); }
    public static int compareVersions(String a,String b) {
        version(a);version(b);var left=a.split("\\.");var right=b.split("\\.");
        for(int i=0;i<3;i++) { int cmp=new BigInteger(left[i]).compareTo(new BigInteger(right[i])); if(cmp!=0) return cmp; } return 0;
    }
}
