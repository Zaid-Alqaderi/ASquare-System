import { httpServerHandler } from 'cloudflare:node';
import { createHttpApp } from './app/app';
import { applyLocalEnv } from './infrastructure/config/local-env';

applyLocalEnv();

const app = createHttpApp();
app.listen(3000);

export default httpServerHandler({ port: 3000 });
