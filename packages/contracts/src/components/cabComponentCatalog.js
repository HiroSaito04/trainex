// Source: Final Components.docx; TRAINEX MANUSCRIPT.docx, scope and definition of terms.
export const CAB_COMPONENT_CATALOG = Object.freeze([
  {
    "id": "masterHandle",
    "title": "Master Control Handle (MCH)",
    "description": "Selects four propulsion notches (P1–P4), neutral (N), seven service-brake notches (B1–B7) and emergency braking (EB). Neutral commands no traction or service braking.",
    "status": "FUNCTIONAL INPUT",
    "kind": "Lever",
    "reference": "1"
  },
  {
    "id": "ebb2",
    "title": "Emergency Brake Pushbutton (EBB2)",
    "description": "Identified in the component table as an emergency-brake input. Its exact relationship to the manuscript’s designated Security Brake Pushbutton requires confirmation; no additional independent emergency-brake command is introduced.",
    "status": "FUNCTIONAL INPUT",
    "kind": "Button",
    "reference": "2"
  },
  {
    "id": "leftDoorOpen",
    "title": "Left Door Open Button (green)",
    "description": "Requests opening of the left passenger doors after left-side enable, with the train stopped and the handle at N.",
    "status": "FUNCTIONAL INPUT",
    "kind": "Button",
    "reference": "3"
  },
  {
    "id": "leftDoorClose",
    "title": "Left Door Close Button (covered/lidded)",
    "description": "Requests closure of the left passenger doors. The all-doors-closed indication follows the resulting door state, not just the button press.",
    "status": "FUNCTIONAL INPUT",
    "kind": "Button",
    "reference": "4"
  },
  {
    "id": "rightDoorOpen",
    "title": "Right Door Open Button (blue)",
    "description": "Requests opening of the right passenger doors after right-side enable, with the train stopped and the handle at N.",
    "status": "FUNCTIONAL INPUT",
    "kind": "Button",
    "reference": "5"
  },
  {
    "id": "rightDoorClose",
    "title": "Right Door Close Button (covered/lidded)",
    "description": "Requests closure of the right passenger doors. Both door banks must be secured before traction is permitted.",
    "status": "FUNCTIONAL INPUT",
    "kind": "Button",
    "reference": "6"
  },
  {
    "id": "vigilanceButton",
    "title": "Vigilance Acknowledgement / Reset Button (VRB1/VRB2)",
    "description": "Acknowledges the vigilance warning or penalty where permitted. This is not a separate emergency-brake release button.",
    "status": "FUNCTIONAL INPUT",
    "kind": "Button",
    "reference": "7"
  },
  {
    "id": "ebb1",
    "title": "Emergency Brake (EBB1)",
    "description": "Secondary brake control identified in the preliminary drawing. The component table marks it functional, but the manuscript specifies one designated security-braking input. Its separate function requires confirmation.",
    "status": "FUNCTIONAL INPUT",
    "kind": "Button",
    "reference": "8"
  },
  {
    "id": "horn",
    "title": "Horn Button",
    "description": "Provides an audible warning to demonstrate the horn’s safety-related purpose.",
    "status": "FUNCTIONAL INPUT",
    "kind": "Button",
    "reference": "9"
  },
  {
    "id": "leftDoorEnable",
    "title": "Door Enable (Left)",
    "description": "Enables left-side door opening while stopped and in neutral. Enabling does not itself open the doors.",
    "status": "FUNCTIONAL INPUT",
    "kind": "Button",
    "reference": "10"
  },
  {
    "id": "rightDoorEnable",
    "title": "Door Enable (Right)",
    "description": "Enables right-side door opening while stopped and in neutral. Enabling does not itself open the doors.",
    "status": "FUNCTIONAL INPUT",
    "kind": "Button",
    "reference": "11"
  },
  {
    "id": "tms",
    "title": "TMS",
    "description": "Displays selected simulated train information including speed, traction/braking status, doors, vigilance and emergency-brake status. It does not reproduce the full operational NSCR TMS.",
    "status": "FUNCTIONAL OUTPUT",
    "kind": "Display panel",
    "reference": "11"
  },
  {
    "id": "speedometer",
    "title": "Speedometer Inside the Display Panel",
    "description": "Displays current simulated train speed in km/h, allowing learners to observe traction, coasting and braking.",
    "status": "FUNCTIONAL OUTPUT",
    "kind": "Display panel",
    "reference": "11.a"
  },
  {
    "id": "trainDoorsIndicator",
    "title": "Train Doors Indicator using the Train Blocks",
    "description": "Train-car blocks display the corresponding simulated passenger door status; the model may represent each side as a shared door bank.",
    "status": "FUNCTIONAL OUTPUT",
    "kind": "Display panel",
    "reference": "11.b"
  },
  {
    "id": "allDoorsClosedLamp",
    "title": "All Doors Closed Indicating Lamp (green)",
    "description": "Indicates that all modeled passenger doors have reached their closed condition. The traction interlock uses the same authoritative state.",
    "status": "FUNCTIONAL OUTPUT",
    "kind": "Lamp",
    "reference": "12"
  },
  {
    "id": "chime",
    "title": "Driver Cab Chime",
    "description": "Provides audible feedback for selected cab indications and events.",
    "status": "FUNCTIONAL OUTPUT",
    "kind": "Chime",
    "reference": "13"
  },
  {
    "id": "securityBrake",
    "title": "Security Brake",
    "description": "The manuscript identifies a designated Security Brake Pushbutton as an emergency-braking input. The component table lists a separate Security Brake representation as display-only. Confirm physical identity before enabling an additional input.",
    "status": "DISPLAY ONLY",
    "kind": "Button",
    "reference": "14"
  },
  {
    "id": "reverser",
    "title": "Reversing Handle (F/N/R)",
    "description": "Selector identified as forward, neutral and reverse (F/N/R). It describes direction selection, not the MCH power/brake detents.",
    "status": "DISPLAY ONLY",
    "kind": "Lever",
    "reference": "15"
  },
  {
    "id": "batteryOn",
    "title": "Battery ON Button (Bypass)",
    "description": "Battery ON control labelled on the preliminary panel; the label identifies a battery-on function. No approved switching sequence is supplied.",
    "status": "DISPLAY ONLY",
    "kind": "Button",
    "reference": "16"
  },
  {
    "id": "batteryOff",
    "title": "Battery OFF Button (Bypass)",
    "description": "Battery OFF control labelled on the preliminary panel; the label identifies a battery-off function. No approved switching sequence is supplied.",
    "status": "DISPLAY ONLY",
    "kind": "Button",
    "reference": "17"
  },
  {
    "id": "psdBypass",
    "title": "PSD Interlock Bypass Switch",
    "description": "Switch identified by its platform screen door (PSD) interlock bypass label. The document does not establish authorized bypass conditions.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "18"
  },
  {
    "id": "tailLight",
    "title": "Tail Light Switch",
    "description": "Control associated with the tail lights of the train.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "19"
  },
  {
    "id": "highAcceleration",
    "title": "High Acceleration (HI ACCEL) Switch",
    "description": "Selector labelled HI ACCEL, representing a high-acceleration mode; exact performance changes are not specified.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "20"
  },
  {
    "id": "electricBrake",
    "title": "Electric Brake (ELEC BRK) Switch",
    "description": "Selector identified with an electrical braking function, distinct from the MCH service-braking positions.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "21"
  },
  {
    "id": "doorsBypass",
    "title": "Doors Interlock Bypass Switch",
    "description": "Switch labelled passenger-door interlock bypass. The reference does not establish conditions for bypass use.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "22"
  },
  {
    "id": "departureInspection",
    "title": "Departure Inspection (DEP INSP) Switch",
    "description": "Switch labelled DEP INSP, associated with departure inspection; the reference does not specify its operating sequence.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "23"
  },
  {
    "id": "panUp",
    "title": "PAN UP Button",
    "description": "Button representing a command to raise the pantograph (the train’s current collector).",
    "status": "DISPLAY ONLY",
    "kind": "Button",
    "reference": "24"
  },
  {
    "id": "panDown",
    "title": "PAN DOWN Button",
    "description": "Button representing a command to lower the pantograph.",
    "status": "DISPLAY ONLY",
    "kind": "Button",
    "reference": "25"
  },
  {
    "id": "spotLight",
    "title": "Spot Light Switch",
    "description": "Control associated with a spotlight.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "26"
  },
  {
    "id": "headLight",
    "title": "Head Light Switch",
    "description": "Control associated with train headlights.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "27"
  },
  {
    "id": "cabLight",
    "title": "Cab Light Switch",
    "description": "Control associated with lighting inside the driver’s cabin.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "28"
  },
  {
    "id": "defog",
    "title": "Defog Switch",
    "description": "Control associated with clearing fog or condensation from cab glazing.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "29"
  },
  {
    "id": "wiper",
    "title": "Wiper Control",
    "description": "Control associated with the windshield wiper.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "30"
  },
  {
    "id": "ato",
    "title": "ATO Button",
    "description": "Button labelled ATO in the preliminary console drawing; the component document does not specify its operating sequence.",
    "status": "DISPLAY ONLY",
    "kind": "Button",
    "reference": "31"
  },
  {
    "id": "pa",
    "title": "PA Microphone (MIC)",
    "description": "Microphone identified on the cab communications panel for public-address communication.",
    "status": "DISPLAY ONLY",
    "kind": "Mic",
    "reference": "33"
  },
  {
    "id": "driverIntercom",
    "title": "Driver Intercom",
    "description": "Handset or control identified in the reference illustration for driver intercom communication.",
    "status": "DISPLAY ONLY",
    "kind": "Telecom",
    "reference": "34"
  },
  {
    "id": "passengerCall",
    "title": "Passenger Emergency Intercom",
    "description": "Handset or control associated with passenger emergency intercom communication.",
    "status": "DISPLAY ONLY",
    "kind": "Telecom",
    "reference": "35"
  },
  {
    "id": "etcsCut",
    "title": "ETCS CUT Switch Panel",
    "description": "Group of switch modules labelled ETCS CUT. The reference does not establish individual module functions or cutout procedures.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "36"
  },
  {
    "id": "voiceLevel",
    "title": "Voice Level Indicator (label prefix unclear)",
    "description": "Vertical indicator identified by a partially readable LEVEL INDICATOR label; its prefix and measurement are unconfirmed.",
    "status": "DISPLAY ONLY",
    "kind": "Non-specified (Indicator only)",
    "reference": "37"
  },
  {
    "id": "rigidHandle",
    "title": "Rigid black handle",
    "description": "Fixed black handle shown in the component table. Its specific purpose is not documented.",
    "status": "DISPLAY ONLY",
    "kind": "BLACK HANDLE (RIGID)",
    "reference": "49"
  },
  {
    "id": "driverKey",
    "title": "Driver Key Hole",
    "description": "Key hole identified in the reference panel. The document does not establish an implemented key-operation sequence.",
    "status": "DISPLAY ONLY",
    "kind": "Hole",
    "reference": "50"
  },
  {
    "id": "gradStart",
    "title": "Grad Start",
    "description": "Green button beside PAN DOWN; the label and exact function require confirmation.",
    "status": "DISPLAY ONLY",
    "kind": "Button",
    "reference": "50"
  },
  {
    "id": "mcrb",
    "title": "MCRB Button (label as shown)",
    "description": "Button marked MCRB; its expansion and exact function have not been established by the component document.",
    "status": "DISPLAY ONLY",
    "kind": "Button",
    "reference": "32"
  }
].map(Object.freeze));
export const CAB_COMPONENT_BY_ID=Object.freeze(Object.fromEntries(CAB_COMPONENT_CATALOG.map(item=>[item.id,item])));
