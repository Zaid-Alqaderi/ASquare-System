import { httpServerHandler } from "cloudflare:node";
import { createHttpApp } from "./presentation/http/app";

const app = createHttpApp();
app.listen(3000);

export default httpServerHandler({ port: 3000 });
