package com.noddsay.backend.game;
import org.springframework.web.bind.annotation.*;
@RestController
@RequestMapping("/api/v1/maps")
public class MapController {
    private final MapService maps;
    public MapController(MapService maps) { this.maps=maps; }
    @GetMapping Object list() { return maps.list(); }
    @GetMapping("/{id}/versions/{version}") Object get(@PathVariable String id,@PathVariable String version) { return maps.get(id,version); }
}
