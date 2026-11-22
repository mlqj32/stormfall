import http from 'node:http';
import crypto from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { WebSocketServer, WebSocket } from 'ws';

const rules = { duel: { capacity: 2, teamSize: 1, minimum: 2 }, doubles: { capacity: 4, teamSize: 2, minimum: 4 }, duo: { capacity: 4, teamSize: 2, minimum: 2 }, squad: { capacity: 4, teamSize: 4, minimum: 2 } };
const hash = value => crypto.createHash('sha256').update(value).digest('hex');
const id = () => crypto.randomBytes(12).toString('hex');

export function createLobby({ dataFile = '', origins = [], maxClients = 256 } = {}) {
  const accounts = new Map(), online = new Map(), rooms = new Map(), invites = new Map();
  if (dataFile && fs.existsSync(dataFile)) for (const user of JSON.parse(fs.readFileSync(dataFile, 'utf8'))) accounts.set(user.id, user);
  const save = () => {
    if (!dataFile) return;
    fs.mkdirSync(path.dirname(dataFile), { recursive: true });
    fs.writeFileSync(dataFile + '.tmp', JSON.stringify([...accounts.values()]), { mode: 0o600 });
    fs.renameSync(dataFile + '.tmp', dataFile);
  };
  const server = http.createServer((request, response) => {
    if (request.url === '/health') { response.writeHead(200, { 'Content-Type': 'application/json', 'Cache-Control': 'no-store' }); response.end(JSON.stringify({ ok: true, protocol: 1 })); }
    else { response.writeHead(404); response.end(); }
  });
  const wss = new WebSocketServer({ noServer: true, maxPayload: 256 * 1024, perMessageDeflate: { threshold: 1024, serverNoContextTakeover: true, clientNoContextTakeover: true, concurrencyLimit: 2, zlibDeflateOptions: { level: 3 } } });
  server.on('upgrade', (request, socket, head) => {
    let allowed = true;
    if (origins.length) allowed = !request.headers.origin || origins.includes(request.headers.origin);
    if (request.url !== '/ws' || !allowed || wss.clients.size >= maxClients) { socket.write('HTTP/1.1 403 Forbidden\r\n\r\n'); socket.destroy(); return; }
    wss.handleUpgrade(request, socket, head, ws => wss.emit('connection', ws));
  });
  const send = (ws, packet) => {
    if (ws?.readyState !== WebSocket.OPEN) return;
    if (ws.bufferedAmount >= 512 * 1024) { console.warn('LOBBY_SLOW_CONNECTION bytes=' + ws.bufferedAmount); ws.close(1013, 'Connection too slow'); return; }
    ws.send(JSON.stringify(packet));
  };
  const accountFor = ws => accounts.get(ws.user);
  const member = user => ({ id: user.id, name: user.name, online: online.has(user.id), model: online.get(user.id)?.model ?? 0 });
  const roomInfo = room => ({ code: room.code, host: room.host, rule: room.rule, capacity: room.capacity, teamSize: room.teamSize, map: room.map, mode: room.mode, playing: room.playing, members: room.members.map((key, slot) => ({ ...member(accounts.get(key)), slot, team: Math.floor(slot / room.teamSize), ready: room.ready.has(key) })) });
  const broadcastRoom = room => { for (const key of room.members) send(online.get(key), { type: 'room', ...roomInfo(room) }); };
  const lobby = ws => {
    const user = accountFor(ws);
    send(ws, { type: 'lobby', users: [...online.keys()].map(key => member(accounts.get(key))), rooms: [...rooms.values()].filter(room => !room.playing).map(roomInfo), friends: user.friends.map(key => member(accounts.get(key))).filter(Boolean), requests: user.requests.map(key => member(accounts.get(key))).filter(Boolean) });
  };
  const notify = () => { for (const ws of online.values()) lobby(ws); };
  function leave(ws, reason = 'left') {
    const room = rooms.get(ws.room); ws.room = '';
    if (!room) return;
    if (room.host === ws.user || room.playing) {
      for (const key of room.members) { const peer = online.get(key); if (peer) peer.room = ''; send(peer, { type: 'ended', note: reason === 'offline' ? '玩家断线，对局已结束' : '玩家离开，对局已结束' }); }
      rooms.delete(room.code);
    } else { room.members = room.members.filter(key => key !== ws.user); room.ready.delete(ws.user); broadcastRoom(room); }
    notify();
  }
  wss.on('connection', ws => {
    ws.alive = true; ws.user = ''; ws.room = ''; ws.tick = Date.now(); ws.count = 0;
    const authTimer = setTimeout(() => { if (!ws.user) ws.close(1008, 'Authentication timeout'); }, 10000);
    authTimer.unref();
    ws.on('pong', () => { ws.alive = true; });
    ws.on('message', raw => {
      let packet;
      try {
        if (Date.now() - ws.tick >= 1000) { ws.tick = Date.now(); ws.count = 0; }
        if (++ws.count > 120) throw Error('请求过于频繁');
        packet = JSON.parse(raw.toString());
        if (!packet || typeof packet.type !== 'string') throw Error('无效消息');
        const ack = extra => send(ws, { type: 'ack', q: packet.q || '', ok: true, ...extra });
        if (packet.type === 'hello') {
          if (ws.user) throw Error('已登录');
          let user;
          if (packet.id && packet.token) {
            user = accounts.get(packet.id);
            if (!user || user.secret !== hash(packet.token)) throw Error('会话已失效，请重新连接');
          } else {
            const token = crypto.randomBytes(32).toString('hex');
            user = { id: id(), secret: hash(token), name: '旅人' + crypto.randomInt(1000, 9999), friends: [], requests: [] };
            accounts.set(user.id, user); send(ws, { type: 'identity', id: user.id, token });
          }
          if (online.has(user.id)) throw Error('该游戏身份已在其他窗口在线');
          if (typeof packet.name === 'string' && packet.name.length >= 1 && packet.name.length <= 40 && !/[\x00-\x1f<>]/.test(packet.name)) user.name = packet.name;
          ws.user = user.id; ws.model = Math.max(0, Math.min(14, packet.model | 0)); online.set(user.id, ws); clearTimeout(authTimer); save(); ack({ id: user.id }); notify(); return;
        }
        if (!ws.user) throw Error('请先连接');
        const user = accountFor(ws), room = rooms.get(ws.room);
        switch (packet.type) {
          case 'list': lobby(ws); ack(); break;
          case 'profile':
            // Display metadata only. Bilibili toyOpenId is explicitly not an auth token.
            if (typeof packet.name !== 'string' || packet.name.length < 1 || packet.name.length > 40 || /[\x00-\x1f<>]/.test(packet.name)) throw Error('无效昵称');
            user.name = packet.name; save(); notify(); if (room) broadcastRoom(room); ack(); break;
          case 'create': {
            if (room) throw Error('请先离开当前房间');
            const config = rules[packet.rule]; if (!config) throw Error('无效模式');
            let code; do { code = crypto.randomBytes(4).toString('hex').toUpperCase(); } while (rooms.has(code));
            const value = { code, host: ws.user, rule: packet.rule, ...config, map: Math.max(0, Math.min(3, packet.map | 0)), mode: 0, members: [ws.user], ready: new Set(), playing: false, seq: 0 };
            rooms.set(code, value); ws.room = code; broadcastRoom(value); notify(); ack({ code }); break;
          }
          case 'join': {
            if (room) throw Error('请先离开当前房间');
            const target = rooms.get(String(packet.code || '').toUpperCase());
            if (!target || target.playing || target.members.length >= target.capacity) throw Error('房间不存在、已满或已开局');
            target.members.push(ws.user); ws.room = target.code; broadcastRoom(target); notify(); ack(); break;
          }
          case 'leave': leave(ws); ack(); break;
          case 'ready': if (!room || room.playing) throw Error('当前无法准备'); packet.ready ? room.ready.add(ws.user) : room.ready.delete(ws.user); broadcastRoom(room); ack(); break;
          case 'start': {
            if (!room || room.host !== ws.user || room.playing) throw Error('只有房主可以开局');
            if (room.members.length < room.minimum || room.members.some(key => !room.ready.has(key))) throw Error('人数不足或有人尚未准备');
            room.playing = true; room.seed = crypto.randomInt(1, 0x7fffffff); room.seq = 0; room.loaded = new Set(); room.running = false;
            for (const key of room.members) send(online.get(key), { type: 'start', ...roomInfo(room), seed: room.seed });
            notify(); ack(); break;
          }
          case 'loaded': {
            if (!room?.playing) throw Error('对局尚未创建');
            room.loaded.add(ws.user);
            if (!room.running && room.members.every(key => room.loaded.has(key))) {
              room.running = true;
              for (const key of room.members) send(online.get(key), { type: 'begin' });
            }
            ack(); break;
          }
          case 'input': {
            if (!room?.running || room.host === ws.user || typeof packet.data !== 'string' || packet.data.length > 2048) throw Error('无效操作');
            send(online.get(room.host), { type: 'input', id: ws.user, data: packet.data }); break;
          }
          case 'action': {
            if (!room?.running || room.host === ws.user || !['slot', 'drop', 'optic', 'treat'].includes(packet.data) || !Number.isInteger(packet.model) || packet.model < 0 || packet.model > 7) throw Error('无效背包操作');
            send(online.get(room.host), { type: 'action', id: ws.user, data: packet.data, model: packet.model }); break;
          }
          case 'world': {
            if (!room?.running || room.host !== ws.user || typeof packet.data !== 'string' || packet.data.length > 240000 || !Number.isSafeInteger(packet.seq) || packet.seq <= room.seq) throw Error('无效世界快照');
            room.seq = packet.seq;
            for (const key of room.members) if (key !== ws.user) send(online.get(key), { type: 'world', seq: packet.seq, data: packet.data }); break;
          }
          case 'friend': {
            const target = accounts.get(packet.target);
            if (!target || target.id === user.id || user.friends.includes(target.id)) throw Error('无法添加该玩家');
            if (target.requests.length >= 64) throw Error('对方好友申请已满');
            if (!target.requests.includes(user.id)) target.requests.push(user.id); save(); notify(); ack(); break;
          }
          case 'accept': {
            if (!user.requests.includes(packet.target)) throw Error('没有该好友申请');
            const target = accounts.get(packet.target); if (!target) throw Error('玩家不存在');
            if (user.friends.length >= 100 || target.friends.length >= 100) throw Error('好友数量已达上限');
            if (!user.friends.includes(target.id)) user.friends.push(target.id);
            if (!target.friends.includes(user.id)) target.friends.push(user.id);
            user.requests = user.requests.filter(key => key !== target.id); save(); notify(); ack(); break;
          }
          case 'reject': user.requests = user.requests.filter(key => key !== packet.target); save(); lobby(ws); ack(); break;
          case 'removeFriend': {
            user.friends = user.friends.filter(key => key !== packet.target);
            const target = accounts.get(packet.target); if (target) target.friends = target.friends.filter(key => key !== user.id);
            save(); notify(); ack(); break;
          }
          case 'invite': {
            if (!room || room.playing || !user.friends.includes(packet.target)) throw Error('只能邀请好友加入未开局房间');
            const peer = online.get(packet.target); if (!peer) throw Error('好友不在线');
            const key = user.id + ':' + peer.user; if (Date.now() - (invites.get(key) || 0) < 10000) throw Error('邀请已发送，请稍候');
            invites.set(key, Date.now()); send(peer, { type: 'invite', id: user.id, name: user.name, code: room.code }); ack(); break;
          }
          default: throw Error('不支持的消息');
        }
      } catch (error) { send(ws, { type: 'ack', q: packet?.q || '', ok: false, note: error.message }); }
    });
    ws.on('close', () => { clearTimeout(authTimer); if (online.get(ws.user) === ws) { leave(ws, 'offline'); online.delete(ws.user); notify(); } });
    ws.on('error', () => {});
  });
  const heartbeat = setInterval(() => { for (const ws of wss.clients) { if (!ws.alive) ws.terminate(); else { ws.alive = false; ws.ping(); } } }, 15000); heartbeat.unref();
  return { server, close: async () => { clearInterval(heartbeat); for (const ws of wss.clients) ws.terminate(); await new Promise(resolve => wss.close(resolve)); await new Promise(resolve => server.close(resolve)); } };
}
if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const app = createLobby({ dataFile: process.env.STORM_DATA || path.join(path.dirname(fileURLToPath(import.meta.url)), 'data/accounts.json'), origins: (process.env.STORM_ORIGINS || '').split(',').filter(Boolean) });
  app.server.listen(Number(process.env.PORT || 8787), process.env.HOST || '127.0.0.1', () => console.log('STORM_LOBBY_READY port=' + app.server.address().port));
}
