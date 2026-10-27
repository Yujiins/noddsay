package com.noddsay.backend.game;

import com.noddsay.backend.auth.AuthDtos.Principal;
import org.springframework.security.core.annotation.AuthenticationPrincipal;
import org.springframework.web.bind.annotation.*;
import org.springframework.http.HttpStatus;
import static com.noddsay.backend.game.GameSupport.uuid;

@RestController
@RequestMapping("/api/v1/rooms")
public class RoomController {
    private final RoomService rooms;
    public RoomController(RoomService rooms) { this.rooms=rooms; }
    @PostMapping @ResponseStatus(HttpStatus.CREATED)
    Object create(@AuthenticationPrincipal Principal p,@RequestHeader("Idempotency-Key") String key) { return rooms.create(p,key); }
    @GetMapping("/current") Object current(@AuthenticationPrincipal Principal p) { return rooms.current(p); }
    @GetMapping("/{id}") Object get(@AuthenticationPrincipal Principal p,@PathVariable String id) { return rooms.get(p,uuid(id)); }
    @DeleteMapping("/{id}") @ResponseStatus(HttpStatus.NO_CONTENT)
    void close(@AuthenticationPrincipal Principal p,@PathVariable String id) { rooms.close(p,uuid(id)); }
}
