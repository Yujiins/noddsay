package com.noddsay.backend.game;
import com.noddsay.backend.auth.AuthDtos.Principal;
import org.springframework.security.core.annotation.AuthenticationPrincipal;
import org.springframework.web.bind.annotation.*;
import org.springframework.http.HttpStatus;
import tools.jackson.databind.JsonNode;
import static com.noddsay.backend.game.GameSupport.uuid;
@RestController @RequestMapping("/api/v1")
public class RaceController {
    private final RaceService races;
    public RaceController(RaceService races) { this.races=races; }
    @PostMapping("/rooms/{id}/races") @ResponseStatus(HttpStatus.CREATED)
    Object create(@AuthenticationPrincipal Principal p,@PathVariable String id,@RequestHeader("Idempotency-Key") String key,@RequestBody JsonNode body) { return races.create(p,uuid(id),key,body); }
    @GetMapping("/races/{id}") Object get(@AuthenticationPrincipal Principal p,@PathVariable String id) { return races.get(p,uuid(id)); }
    @PostMapping("/races/{id}/start") Object start(@AuthenticationPrincipal Principal p,@PathVariable String id,@RequestHeader("Idempotency-Key") String key) { return races.start(p,uuid(id),key); }
    @PostMapping("/races/{id}/abort") Object abort(@AuthenticationPrincipal Principal p,@PathVariable String id,@RequestBody JsonNode body) { return races.abort(p,uuid(id),body); }
}
