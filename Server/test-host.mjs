import { createLobby } from './server.mjs';
const app = createLobby();
app.server.listen(8787, '127.0.0.1', () => console.log('STORM_LOCAL_TEST_READY'));
process.on('SIGTERM', async () => { await app.close(); process.exit(0); });
