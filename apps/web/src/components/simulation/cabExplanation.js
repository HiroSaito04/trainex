// Resolve only actual Unity control commands, never infer a component from train state.
export function componentForCabCommand(type, value) {
  switch (type) {
    case "MASTER_HANDLE_SET":
      return "masterHandle";
    case "HORN_SET":
      return value === true ? "horn" : null;
    case "VIGILANCE_ACKNOWLEDGE":
      return "vigilanceButton";
    case "DOOR_ENABLE_SET":
    case "DOOR_OPEN_REQUEST":
    case "DOOR_CLOSE_REQUEST": {
      const side = String(value).toUpperCase();
      if (side !== "LEFT" && side !== "RIGHT") return null;
      const suffix = {
        DOOR_ENABLE_SET: "Enable",
        DOOR_OPEN_REQUEST: "Open",
        DOOR_CLOSE_REQUEST: "Close",
      }[type];
      return side.toLowerCase() + "Door" + suffix;
    }
    default:
      return null;
  }
}
