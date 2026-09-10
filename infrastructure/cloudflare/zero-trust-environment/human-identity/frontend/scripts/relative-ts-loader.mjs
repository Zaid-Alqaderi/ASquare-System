import { existsSync } from "node:fs";
import { extname, join } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

const KNOWN_EXTENSIONS = new Set([".ts", ".js", ".mjs", ".cjs", ".json"]);
const SRC_ROOT = join(fileURLToPath(new URL(".", import.meta.url)), "..", "src");

function resolveFile(candidate) {
  if (existsSync(`${candidate}.ts`)) return `${candidate}.ts`;
  if (existsSync(join(candidate, "index.ts"))) {
    return join(candidate, "index.ts");
  }
  return null;
}

function resolveRelativePath(specifier, parentURL) {
  if (!parentURL || KNOWN_EXTENSIONS.has(extname(specifier))) {
    return null;
  }

  return resolveFile(fileURLToPath(new URL(specifier, parentURL)));
}

function resolveAliasPath(specifier) {
  if (!specifier.startsWith("@/")) {
    return null;
  }

  return resolveFile(join(SRC_ROOT, specifier.slice(2)));
}

export async function resolve(specifier, context, nextResolve) {
  const resolved =
    (specifier.startsWith(".")
      ? resolveRelativePath(specifier, context.parentURL)
      : null) ?? resolveAliasPath(specifier);

  if (resolved) {
    return nextResolve(pathToFileURL(resolved).href, context);
  }

  return nextResolve(specifier, context);
}
