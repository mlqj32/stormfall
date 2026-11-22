import test from 'node:test';
import assert from 'node:assert/strict';
import { once } from 'node:events';
import { WebSocket } from 'ws';
import { createLobby } from './server.mjs';

test('real sockets: identity, friends, capacity, ready, authority, ordering and disconnect', async () => {
  const app = createLobby(); app.server.listen(0, '127.0.0.1'); await once(app.server, 'listening');
  const peers = [];
  const connect = async credentials => {
    const ws = new WebSocket(`ws://127.0.0.1:${app.server.address().port}/ws`), packets = [], pending = new Map(); let q = 0;
    ws.on('message', raw => { const packet = JSON.parse(raw); packets.push(packet); if (packet.q && pending.has(packet.q)) { pending.get(packet.q)(packet); pending.delete(packet.q); } });
    await once(ws, 'open');
    const request = data => new Promise((resolve, reject) => {
      const key = String(++q), timeout = setTimeout(() => { pending.delete(key); reject(Error('response timeout')); }, 2000);
      pending.set(key, packet => { clearTimeout(timeout); resolve(packet); }); ws.send(JSON.stringify({ ...data, q: key }));
    });
    const wait = async predicate => { const until = Date.now() + 2000; while (!packets.some(predicate) && Date.now() < until) await new Promise(resolve => setTimeout(resolve, 5)); const packet = packets.findLast(predicate); assert.ok(packet, 'expected broadcast received'); return packet; };
    const p = { ws, packets, request, wait }; peers.push(p);
    const ack = await request({ type: 'hello', ...credentials }); assert.equal(ack.ok, true); p.id = ack.id;
    p.identity = packets.find(packet => packet.type === 'identity'); return p;
  };
  try {
    const a = await connect(), b = await connect(), c = await connect(), d = await connect(), e = await connect();
    assert.equal((await a.request({ type: 'friend', target: b.id })).ok, true);
    await b.wait(packet => packet.type === 'lobby' && packet.requests?.some(x => x.id === a.id));
    assert.equal((await b.request({ type: 'accept', target: a.id })).ok, true);
    await a.wait(packet => packet.type === 'lobby' && packet.friends?.some(x => x.id === b.id));
    assert.equal((await a.request({ type: 'create', rule: 'doubles', map: 3 })).ok, true);
    const room = await a.wait(packet => packet.type === 'room');
    assert.equal((await a.request({ type: 'invite', target: b.id })).ok, true);
    await b.wait(packet => packet.type === 'invite' && packet.code === room.code);
    for (const p of [b, c, d]) assert.equal((await p.request({ type: 'join', code: room.code })).ok, true);
    assert.equal((await e.request({ type: 'join', code: room.code })).ok, false);
    assert.equal((await a.request({ type: 'start' })).ok, false, 'all players must ready');
    for (const p of [a, b, c, d]) assert.equal((await p.request({ type: 'ready', ready: true })).ok, true);
    assert.equal((await b.request({ type: 'start' })).ok, false, 'only host may start');
    assert.equal((await a.request({ type: 'start' })).ok, true);
    const start = await b.wait(packet => packet.type === 'start');
    assert.equal(start.map, 3); assert.equal(start.members.length, 4); assert.deepEqual(start.members.map(x => x.team), [0, 0, 1, 1]);
    assert.equal((await a.request({ type: 'world', seq: 1, data: '{}' })).ok, false, 'world waits for all maps');
    assert.equal((await b.request({ type: 'input', data: '{}' })).ok, false, 'input waits for all maps');
    for (const p of [a, b, c]) assert.equal((await p.request({ type: 'loaded' })).ok, true);
    assert.equal(a.packets.some(p => p.type === 'begin'), false, 'three of four is insufficient');
    assert.equal((await d.request({ type: 'loaded' })).ok, true);
    for (const p of [a, b, c, d]) await p.wait(packet => packet.type === 'begin');
    b.ws.send(JSON.stringify({ type: 'action', data: 'drop', model: 0 }));
    await a.wait(packet => packet.type === 'action' && packet.id === b.id && packet.data === 'drop');
    assert.equal((await b.request({ type: 'action', data: 'drop', model: 1000 })).ok, false);
    assert.equal((await b.request({ type: 'world', seq: 1, data: '{}' })).ok, false, 'clients cannot forge world');
    b.ws.send(JSON.stringify({ type: 'input', data: '{"forward":1}' }));
    await a.wait(packet => packet.type === 'input' && packet.id === b.id);
    a.ws.send(JSON.stringify({ type: 'world', seq: 1, data: '{"tick":1}' }));
    await d.wait(packet => packet.type === 'world' && packet.seq === 1);
    assert.equal((await a.request({ type: 'world', seq: 1, data: '{}' })).ok, false, 'reject replay');
    a.ws.close(); await d.wait(packet => packet.type === 'ended');
    for (const p of [b, c, d]) { await p.request({ type: 'list' }); assert.equal(p.packets.findLast(x => x.type === 'lobby').rooms.length, 0); }
    const resumed = await connect({ id: a.identity.id, token: a.identity.token }); assert.equal(resumed.id, a.id);
    await resumed.request({ type: 'list' }); assert.equal(resumed.packets.findLast(x => x.type === 'lobby').friends[0].id, b.id);
    for (const rule of ['duel', 'duo', 'squad']) {
      assert.equal((await resumed.request({ type: 'create', rule })).ok, true);
      const current = resumed.packets.findLast(x => x.type === 'room');
      assert.equal((await e.request({ type: 'join', code: current.code })).ok, true);
      for (const p of [resumed, e]) await p.request({ type: 'ready', ready: true });
      assert.equal((await resumed.request({ type: 'start' })).ok, true);
      assert.equal((await resumed.request({ type: 'leave' })).ok, true);
    }
    console.log('STORM_LOBBY_SOCKET_PASS peers=5 rules=4 auth=true friends=true capacity=true authority=true');
  } finally { for (const p of peers) p.ws.terminate(); await app.close(); }
});
