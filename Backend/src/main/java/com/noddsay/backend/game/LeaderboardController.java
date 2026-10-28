package com.noddsay.backend.game;
import com.noddsay.backend.auth.AuthDtos.Principal;
import org.springframework.security.core.annotation.AuthenticationPrincipal;
import org.springframework.web.bind.annotation.*;
@RestController @RequestMapping("/api/v1/leaderboards")
public class LeaderboardController {
    private final LeaderboardService boards;
    public LeaderboardController(LeaderboardService boards) { this.boards=boards; }
    @GetMapping Object get(@AuthenticationPrincipal Principal p,@RequestParam String mapId,@RequestParam String mapVersion,@RequestParam String rulesVersion,@RequestParam String period,@RequestParam(required=false) String date,@RequestParam(defaultValue="3") int limit) { return boards.get(p,mapId,mapVersion,rulesVersion,period,date,limit); }
}
