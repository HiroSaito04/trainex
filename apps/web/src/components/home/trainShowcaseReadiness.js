// Shared status for the currently mounted homepage showcase. Reset on unmount
// so a return to Home cannot inherit a completed frame from a disposed renderer.
let readiness = "loading";
const listeners = new Set();
export function getShowcaseReadiness() { return readiness; }
export function subscribeShowcaseReadiness(listener) {
  listeners.add(listener);
  return () => listeners.delete(listener);
}
export function publishShowcaseReadiness(next) {
  if (readiness === next) return;
  readiness = next;
  for (const listener of listeners) listener();
}
