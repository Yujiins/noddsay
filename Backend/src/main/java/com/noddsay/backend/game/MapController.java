package com.noddsay.backend.game;
import org.springframework.web.bind.annotation.*;
@RestController
@RequestMapping("/api/v1/maps")
public class MapController {
    private final MapService maps;
    private final LocalMapCatalog catalog;
    public MapController(MapService maps, LocalMapCatalog catalog) { this.maps=maps; this.catalog=catalog; }
    @GetMapping Object list() { return catalog.list(); }
    @GetMapping("/{id}") Object current(@PathVariable String id) { return catalog.get(id); }
    @GetMapping("/{id}/versions/{version}") Object get(@PathVariable String id,@PathVariable String version) { return maps.get(id,version); }
}
