package com.noddsay.backend.game;
import com.noddsay.backend.auth.AuthDtos.Principal;
import org.springframework.security.core.annotation.AuthenticationPrincipal;
import org.springframework.web.bind.annotation.*;
import org.springframework.http.*;
import tools.jackson.databind.JsonNode;
import static com.noddsay.backend.game.GameSupport.uuid;
@RestController @RequestMapping("/api/v1/races/{id}/result")
public class ResultController {
    private final ResultService results;
    public ResultController(ResultService results) { this.results=results; }
    @PostMapping Object submit(@AuthenticationPrincipal Principal p,@PathVariable String id,@RequestHeader("X-Race-Token") String token,@RequestHeader("Idempotency-Key") String key,@RequestBody JsonNode body) {
        return ResponseEntity.accepted().header("Retry-After","2").body(results.submit(p,uuid(id),token,key,body));
    }
    @GetMapping Object get(@AuthenticationPrincipal Principal p,@PathVariable String id) {
        var result=results.get(p,uuid(id));var response=ResponseEntity.ok();if("PENDING".equals(result.get("status"))) response.header("Retry-After","2");return response.body(result);
    }
}
