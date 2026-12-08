// Both simulator views share one route and the existing simulation runtime.
export const DEFAULT_SIMULATOR_VIEW = "3d";
export function simulatorView(search = "") {
  return new URLSearchParams(search).get("view") === "2d"
    ? "2d"
    : DEFAULT_SIMULATOR_VIEW;
}
export function simulatorLocation(view, search = "", hash = "") {
  const params = new URLSearchParams(search);
  params.set("view", view === "2d" ? "2d" : "3d");
  return { pathname: "/simulators", search: "?" + params.toString(), hash };
}
export async function pauseForViewChange(getSnapshot, pauseSession) {
  if (getSnapshot().sessionStatus !== "RUNNING") return;
  const result = await pauseSession();
  if (result?.accepted === false || getSnapshot().sessionStatus === "RUNNING") {
    throw new Error(
      result?.reason || "Pause the simulation before switching views.",
    );
  }
}
