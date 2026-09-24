export function readProofParam(value: string | null) {
  const proof = value?.trim();
  return proof ? proof : null;
}
