package com.noddsay.backend.game;

import java.nio.charset.StandardCharsets;
import java.security.SecureRandom;
import java.util.*;
import java.util.function.Supplier;
import javax.crypto.Cipher;
import javax.crypto.spec.GCMParameterSpec;
import javax.crypto.spec.SecretKeySpec;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.stereotype.Component;
import tools.jackson.databind.JsonNode;
import static com.noddsay.backend.game.GameSupport.*;

@Component
public class Idempotency {
    private final GameSupport g;
    private final String encryptionKey;
    public Idempotency(GameSupport g,@Value("${app.game.response-key:}") String key) { this.g=g; encryptionKey=key; }
    public <T> T guarded(com.noddsay.backend.auth.AuthDtos.Principal p,String operation,String key,Supplier<T> action) {
        UUID id=uuid(key);
        return g.transaction(()->{
            long lock=Long.parseUnsignedLong(sha(p.userId()+" "+operation+" "+id).substring(0,16),16);
            if(!Boolean.TRUE.equals(g.db.queryForObject("select pg_try_advisory_xact_lock(?)",Boolean.class,lock))) throw error(409,"REQUEST_IN_PROGRESS");
            return g.write(p,action);
        });
    }
    // Caller holds a transaction and the user's account lock. Every successful mutation and its receipt commit together.
    public JsonNode run(UUID user,String operation,String key,JsonNode body,boolean secret,Supplier<?> action) {
        UUID id=uuid(key); String hash=g.hash(body);
        var rows=g.db.queryForList("select body_hash,response,encrypted from noddsay.idempotency where user_id=? and operation=? and request_key=?",user,operation,id);
        if(!rows.isEmpty()) {
            var row=rows.getFirst(); if(!hash.equals(row.get("body_hash"))) throw error(409,"IDEMPOTENCY_CONFLICT");
            String payload=(String)row.get("response"); return g.parse((Boolean)row.get("encrypted")?decrypt(payload):payload);
        }
        if(secret) keyBytes(); // Fail before creating a race if no encryption key is configured.
        JsonNode result=g.node(action.get()); String payload=g.encode(result);
        g.db.update("insert into noddsay.idempotency values (?,?,?,?,?,?,?)",user,operation,id,hash,secret?encrypt(payload):payload,secret,java.sql.Timestamp.from(g.now()));
        return result;
    }
    private byte[] keyBytes() {
        try { byte[] k=Base64.getDecoder().decode(encryptionKey); if(k.length!=32) throw new IllegalArgumentException(); return k; }
        catch(IllegalArgumentException e) { throw error(503,"GAME_KEY_NOT_CONFIGURED"); }
    }
    private String encrypt(String value) {
        try {
            byte[] iv=new byte[12]; new SecureRandom().nextBytes(iv);
            var c=Cipher.getInstance("AES/GCM/NoPadding"); c.init(Cipher.ENCRYPT_MODE,new SecretKeySpec(keyBytes(),"AES"),new GCMParameterSpec(128,iv));
            byte[] encrypted=c.doFinal(value.getBytes(StandardCharsets.UTF_8)), result=Arrays.copyOf(iv,iv.length+encrypted.length);
            System.arraycopy(encrypted,0,result,iv.length,encrypted.length); return Base64.getEncoder().encodeToString(result);
        } catch(com.noddsay.backend.common.ApiException e) { throw e; } catch(Exception e) { throw error(503,"GAME_KEY_UNAVAILABLE"); }
    }
    private String decrypt(String value) {
        try {
            byte[] data=Base64.getDecoder().decode(value); var c=Cipher.getInstance("AES/GCM/NoPadding");
            c.init(Cipher.DECRYPT_MODE,new SecretKeySpec(keyBytes(),"AES"),new GCMParameterSpec(128,Arrays.copyOf(data,12)));
            return new String(c.doFinal(data,12,data.length-12),StandardCharsets.UTF_8);
        } catch(Exception e) { throw error(503,"GAME_KEY_UNAVAILABLE"); }
    }
}
