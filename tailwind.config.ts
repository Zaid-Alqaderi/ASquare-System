import type { Config } from 'tailwindcss';
const config: Config = { content: ['./src/**/*.{ts,tsx}'], theme: { extend: { colors: { ink:'#18232f', brand:{50:'#f2ecff',100:'#d4caff',500:'#5c18ef',600:'#4a10c9',700:'#1e0f72'}, sand:'#f7f8f6' }, boxShadow:{card:'0 1px 2px rgba(12,23,32,.04), 0 8px 24px rgba(12,23,32,.05)'} } }, plugins: [] };
export default config;
