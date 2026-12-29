// Camera-only analog joystick. LookCamera accepts CSS-like pixel deltas.
export function lookVector(x, y, cx, cy, radius, deadZone = 0.15) {
  if (![x, y, cx, cy, radius].every(Number.isFinite) || radius <= 0)
    return { x: 0, y: 0, dx: 0, dy: 0 };
  const u = (x - cx) / radius,
    v = (y - cy) / radius;
  const length = Math.hypot(u, v);
  if (length === 0) return { x: 0, y: 0, dx: 0, dy: 0 };
  const visual = Math.min(1, length);
  const dz = Number.isFinite(deadZone) ? Math.min(0.95, Math.max(0, deadZone)) : 0.15;
  const gain = Math.pow(Math.max(0, (visual - dz) / (1 - dz)), 1.6);
  return {
    x: (u / length) * gain,
    y: (v / length) * gain,
    dx: (u / length) * visual,
    dy: (v / length) * visual,
  };
}
export function createLookPad({
  send,
  onVector = () => {},
  requestFrame,
  cancelFrame,
  rate = 180,
}) {
  let pointer = null,
    vector = lookVector(0, 0, 0, 0, 1),
    frame = null,
    last = null;
  function tick(time) {
    frame = null;
    if (pointer === null) return;
    const dt =
      last === null ? 0 : Math.max(0, Math.min(0.05, (time - last) / 1000));
    last = time;
    if (dt && (vector.x || vector.y))
      send({ x: vector.x * rate * dt, y: vector.y * rate * dt });
    if (pointer !== null) frame = requestFrame(tick);
  }
  function move(id, x, y, rect) {
    if (pointer !== id) return false;
    vector = lookVector(
      x,
      y,
      rect.left + rect.width / 2,
      rect.top + rect.height / 2,
      Math.min(rect.width, rect.height) * 0.33,
    );
    onVector(vector, true);
    return true;
  }
  function start(id, x, y, rect) {
    if (pointer !== null) return false;
    pointer = id;
    last = null;
    move(id, x, y, rect);
    frame = requestFrame(tick);
    return true;
  }
  function cancel() {
    pointer = null;
    last = null;
    if (frame !== null) cancelFrame(frame);
    frame = null;
    vector = lookVector(0, 0, 0, 0, 1);
    onVector(vector, false);
  }
  function end(id) {
    if (pointer !== id) return false;
    cancel();
    return true;
  }
  return {
    start,
    move,
    end,
    cancel,
    get pointer() {
      return pointer;
    },
  };
}
