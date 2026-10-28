package com.noddsay.backend.game;
import com.noddsay.backend.auth.AuthDtos.Principal;
import org.springframework.security.core.annotation.AuthenticationPrincipal;
import org.springframework.web.bind.annotation.*;
import tools.jackson.databind.JsonNode;
import static com.noddsay.backend.game.GameSupport.uuid;
@RestController @RequestMapping("/api/v1/races/{id}/log-batches")
public class LogController {
    private final LogService logs;
    public LogController(LogService logs) { this.logs=logs; }
    @PutMapping("/{index}") Object put(@AuthenticationPrincipal Principal p,@PathVariable String id,@PathVariable int index,@RequestBody JsonNode body) { return logs.put(p,uuid(id),index,body); }
    @GetMapping Object list(@AuthenticationPrincipal Principal p,@PathVariable String id) { return logs.list(p,uuid(id)); }
}
