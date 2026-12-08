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
    "description": "An emergency-brake input identified in the component table. Its mapping requires confirmation; no new brake command is introduced.",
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
    "title": "Left Door Close Button (covered/white)",
    "description": "Requests closure of the left passenger doors. The all-doors-closed indication follows the resulting door state, not just the button press.",
    "status": "FUNCTIONAL INPUT",
    "kind": "Button",
    "reference": "4"
  },
  {
    "id": "leftDoorEnable",
    "title": "Left Door Enable Button (yellow)",
    "description": "Enables left-side door opening while stopped and in neutral. Enabling does not itself open the doors.",
    "status": "FUNCTIONAL INPUT",
    "kind": "Button",
    "reference": "5"
  },
  {
    "id": "rightDoorOpen",
    "title": "Right Door Open Button (blue)",
    "description": "Requests opening of the right passenger doors after right-side enable, with the train stopped and the handle at N.",
    "status": "FUNCTIONAL INPUT",
    "kind": "Button",
    "reference": "6"
  },
  {
    "id": "rightDoorClose",
    "title": "Right Door Close Button (covered/lidded)",
    "description": "Requests closure of the right passenger doors. Both door banks must be secured before traction is permitted.",
    "status": "FUNCTIONAL INPUT",
    "kind": "Button",
    "reference": "7"
  },
  {
    "id": "rightDoorEnable",
    "title": "Right Door Enable Button (yellow)",
    "description": "Enables right-side door opening while stopped and in neutral. Enabling does not itself open the doors.",
    "status": "FUNCTIONAL INPUT",
    "kind": "Button",
    "reference": "8"
  },
  {
    "id": "vigilanceButton",
    "title": "Vigilance Acknowledgement / Reset Button (VRB1/VRB2)",
    "description": "Acknowledges the vigilance warning or penalty where permitted, or acknowledges the driver’s presence in the cabin.",
    "status": "FUNCTIONAL INPUT",
    "kind": "Button",
    "reference": "9"
  },
  {
    "id": "horn",
    "title": "Horn Button (white)",
    "description": "Provides an audible warning to demonstrate the horn’s safety-related purpose.",
    "status": "FUNCTIONAL INPUT",
    "kind": "Button",
    "reference": "10"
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
    "description": "Train-car blocks display the corresponding simulated passenger door status.",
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
    "description": "Applies braking force to secure the train against unintended movement.",
    "status": "DISPLAY ONLY",
    "kind": "Button",
    "reference": "14"
  },
  {
    "id": "reverser",
    "title": "Reversing Handle (F/N/R)",
    "description": "Selects the train’s direction of travel: Forward, Neutral, or Reverse.",
    "status": "DISPLAY ONLY",
    "kind": "Lever",
    "reference": "15"
  },
  {
    "id": "batteryOn",
    "title": "Battery ON Button (Bypass)",
    "description": "Activates the train’s battery power supply through the bypass control circuit.",
    "status": "DISPLAY ONLY",
    "kind": "Button",
    "reference": "16"
  },
  {
    "id": "batteryOff",
    "title": "Battery OFF Button (Bypass)",
    "description": "Deactivates the train’s battery power supply through the bypass control circuit.",
    "status": "DISPLAY ONLY",
    "kind": "Button",
    "reference": "17"
  },
  {
    "id": "psdBypass",
    "title": "PSD Interlock Bypass Switch",
    "description": "Overrides the platform screen door interlock under authorized operating conditions.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "18"
  },
  {
    "id": "tailLight",
    "title": "Tail Light Switch",
    "description": "Controls the rear marker lights that indicate the end of the train.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "19"
  },
  {
    "id": "highAcceleration",
    "title": "High Acceleration (HI ACCEL) Switch",
    "description": "Selects a higher acceleration mode for train operation.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "20"
  },
  {
    "id": "electricBrake",
    "title": "Electric Brake (ELEC BRK) Switch",
    "description": "Controls the availability of electrical braking through the traction motors.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "21"
  },
  {
    "id": "doorsBypass",
    "title": "Doors Interlock Bypass Switch",
    "description": "Overrides the train door safety interlock under authorized operating conditions.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "22"
  },
  {
    "id": "departureInspection",
    "title": "Departure Inspection (DEP INSP) Switch",
    "description": "Activates the inspection function used to check train readiness before departure.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "23"
  },
  {
    "id": "panUp",
    "title": "PAN UP Button",
    "description": "Raises the pantograph to establish contact with the overhead power supply.",
    "status": "DISPLAY ONLY",
    "kind": "Button",
    "reference": "24"
  },
  {
    "id": "panDown",
    "title": "PAN DOWN Button",
    "description": "Lowers the pantograph to disconnect from the overhead power supply.",
    "status": "DISPLAY ONLY",
    "kind": "Button",
    "reference": "25"
  },
  {
    "id": "spotLight",
    "title": "Spot Light Switch",
    "description": "Controls the spotlight for focused illumination ahead of the train.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "26"
  },
  {
    "id": "headLight",
    "title": "Head Light Switch",
    "description": "Controls the train’s headlights for forward visibility.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "27"
  },
  {
    "id": "cabLight",
    "title": "Cab Light Switch",
    "description": "Controls the interior lighting of the driver’s cabin.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "28"
  },
  {
    "id": "defog",
    "title": "Defog Switch",
    "description": "Activates the defogging system to clear condensation from the windshield.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "29"
  },
  {
    "id": "wiper",
    "title": "Wiper Control",
    "description": "Controls the windshield wipers to maintain clear visibility during rain.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "30"
  },
  {
    "id": "ato",
    "title": "ATO Button",
    "description": "Activates Automatic Train Operation when the required operating conditions are satisfied.",
    "status": "DISPLAY ONLY",
    "kind": "Button",
    "reference": "31"
  },
  {
    "id": "pa",
    "title": "PA Microphone (MIC)",
    "description": "Allows the driver to make announcements to passengers through the train’s public address (PA) system.",
    "status": "DISPLAY ONLY",
    "kind": "Mic",
    "reference": "32"
  },
  {
    "id": "driverIntercom",
    "title": "Driver Intercom",
    "description": "Enables voice communication between drivers in different cabs of the train.",
    "status": "DISPLAY ONLY",
    "kind": "Telecom",
    "reference": "33"
  },
  {
    "id": "passengerCall",
    "title": "Passenger Emergency Intercom",
    "description": "Enables communication between the driver and passengers who activate the emergency intercom.",
    "status": "DISPLAY ONLY",
    "kind": "Telecom",
    "reference": "34"
  },
  {
    "id": "etcsCut",
    "title": "ETCS CUT Switch Panel",
    "description": "Used to isolate the European Train Control System (ETCS) when required.",
    "status": "DISPLAY ONLY",
    "kind": "Switch",
    "reference": "35"
  },
  {
    "id": "voiceLevel",
    "title": "Voice Level Indicator (label prefix unclear)",
    "description": "Indicates the voice signal level of the communication system.",
    "status": "DISPLAY ONLY",
    "kind": "Non-specified (Indicator only)",
    "reference": "36"
  },
  {
    "id": "rigidHandle",
    "title": "Rigid black handle",
    "description": "Provides a fixed handhold for support and stability.",
    "status": "DISPLAY ONLY",
    "kind": "BLACK HANDLE (RIGID)",
    "reference": "37"
  },
  {
    "id": "driverKey",
    "title": "Driver Key Hole",
    "description": "Receives the driver’s key to authorize and activate cab controls.",
    "status": "DISPLAY ONLY",
    "kind": "Hole",
    "reference": "38"
  },
  {
    "id": "gradStart",
    "title": "Gradient Start Button",
    "description": "Assists the train when starting on an inclined railway track, particularly an uphill gradient.",
    "status": "DISPLAY ONLY",
    "kind": "Button",
    "reference": "39"
  },
  {
    "id": "mcrb",
    "title": "Main Circuit Breaker Reset Button",
    "description": "The main circuit breaker protects the high-voltage electrical and traction systems and may trip to disconnect power during an electrical fault.",
    "status": "DISPLAY ONLY",
    "kind": "Button",
    "reference": "40"
  }
].map(Object.freeze));
export const CAB_COMPONENT_BY_ID=Object.freeze(Object.fromEntries(CAB_COMPONENT_CATALOG.map(item=>[item.id,item])));
