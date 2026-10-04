import { existsSync } from "node:fs";
import { extname, join } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

const KNOWN_EXTENSIONS = new Set([".ts", ".js", ".mjs", ".cjs", ".json"]);

function resolveRelativePath(specifier, parentURL) {
  if (!parentURL || KNOWN_EXTENSIONS.has(extname(specifier))) {
    return null;
  }

  const candidate = fileURLToPath(new URL(specifier, parentURL));
  if (existsSync(`${candidate}.ts`)) return `${candidate}.ts`;
  if (existsSync(join(candidate, "index.ts"))) {
    return join(candidate, "index.ts");
  }
  return null;
}

export async function resolve(specifier, context, nextResolve) {
  const relative = specifier.startsWith(".")
    ? resolveRelativePath(specifier, context.parentURL)
    : null;
  if (relative) {
    return nextResolve(pathToFileURL(relative).href, context);
  }

  return nextResolve(specifier, context);
}
