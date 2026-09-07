import { httpServerHandler } from 'cloudflare:node';
import { createHttpApp } from './app/app';

const app = createHttpApp();
app.listen(3000);

export default httpServerHandler({ port: 3000 });
