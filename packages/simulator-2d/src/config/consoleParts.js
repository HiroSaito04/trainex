// Measured from the organized 10160 × 5757 cabin; overlay coordinates are normalized to 1600.
export const CAB_VIEWBOX=Object.freeze({x:0,y:0,width:1600,height:906.6141732283464});
export const MASTER_POSITIONS=Object.freeze(['EB','B7','B6','B5','B4','B3','B2','B1','N','P1','P2','P3','P4']);
export const DISPLAY_DETENTS=Object.freeze([...MASTER_POSITIONS].reverse());
export const DETENT_Y=Object.freeze(DISPLAY_DETENTS.map((_,i)=>280+i*9.1));
export const DETENT_LABEL_X=642;
export const DETENT_ROW_HEIGHT=9.1;
export const circle=(cx,cy,r)=>({kind:'circle',cx,cy,r});
export const rect=(x,y,w,h,rx=3)=>({kind:'rect',x,y,w,h,rx});
export const polygon=points=>({kind:'polygon',points});
export const CAB_PARTS=Object.freeze([
  {
    "id": "allDoorsClosedLamp",
    "label": "All Doors Closed Indicating Lamp (green)",
    "description": "Indicates that all modeled passenger doors have reached their closed condition. The traction interlock uses the same authoritative state.",
    "group": "Displays and indicators",
    "shape": {
      "kind": "rect",
      "x": 743.66,
      "y": 117.659,
      "w": 79.328,
      "h": 59.996,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "indicator-all-doors-closed"
  },
  {
    "id": "component-ato",
    "label": "ATO Button",
    "description": "Activates Automatic Train Operation when the required operating conditions are satisfied.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 750.992,
      "y": 426.975,
      "w": 39.998,
      "h": 28.664,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "component-ato"
  },
  {
    "id": "component-rigid-handle",
    "label": "Rigid black handle",
    "description": "Provides a fixed handhold for support and stability.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 878.986,
      "y": 284.317,
      "w": 145.324,
      "h": 65.33,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "component-rigid-handle"
  },
  {
    "id": "driverKey",
    "label": "Driver Key Hole",
    "description": "Receives the driver’s key to authorize and activate cab controls.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 694.995,
      "y": 406.309,
      "w": 41.999,
      "h": 27.331,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "component-driver-key"
  },
  {
    "id": "control-emergency-brake-button",
    "label": "Emergency Brake Pushbutton (EBB2)",
    "description": "An emergency-brake input identified in the component table. Its mapping requires confirmation; no new brake command is introduced.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 424.348,
      "y": 334.978,
      "w": 25.999,
      "h": 35.331,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "control-emergency-brake-button"
  },
  {
    "id": "horn",
    "label": "Horn Button (white)",
    "description": "Provides an audible warning to demonstrate the horn’s safety-related purpose.",
    "group": "Driver controls",
    "shape": {
      "kind": "rect",
      "x": 800.324,
      "y": 426.307,
      "w": 39.994,
      "h": 28.664,
      "rx": 2
    },
    "command": "HORN_SET",
    "value": null,
    "layerId": "control-horn"
  },
  {
    "id": "leftDoorClose",
    "label": "Left Door Close Button (covered/white)",
    "description": "Requests closure of the left passenger doors. The all-doors-closed indication follows the resulting door state, not just the button press.",
    "group": "Driver controls",
    "shape": {
      "kind": "rect",
      "x": 483.676,
      "y": 400.309,
      "w": 39.998,
      "h": 66.662,
      "rx": 2
    },
    "command": "DOOR_CLOSE_REQUEST",
    "value": "LEFT",
    "layerId": "control-left-door-close"
  },
  {
    "id": "leftDoorEnable",
    "label": "Left Door Enable Button (yellow)",
    "description": "Enables left-side door opening while stopped and in neutral. Enabling does not itself open the doors.",
    "group": "Driver controls",
    "shape": {
      "kind": "rect",
      "x": 441.679,
      "y": 438.307,
      "w": 31.999,
      "h": 27.331,
      "rx": 2
    },
    "command": "DOOR_ENABLE_SET",
    "value": "LEFT",
    "layerId": "control-left-door-enable"
  },
  {
    "id": "leftDoorOpen",
    "label": "Left Door Open Button (green)",
    "description": "Requests opening of the left passenger doors after left-side enable, with the train stopped and the handle at N.",
    "group": "Driver controls",
    "shape": {
      "kind": "rect",
      "x": 403.682,
      "y": 437.639,
      "w": 31.998,
      "h": 26.667,
      "rx": 2
    },
    "command": "DOOR_OPEN_REQUEST",
    "value": "LEFT",
    "layerId": "control-left-door-open"
  },
  {
    "id": "masterHandle",
    "label": "Master Control Handle (MCH)",
    "description": "Selects four propulsion notches (P1–P4), neutral (N), seven service-brake notches (B1–B7) and emergency braking (EB). Neutral commands no traction or service braking.",
    "group": "Driver controls",
    "shape": {
      "kind": "rect",
      "x": 541,
      "y": 265,
      "w": 133,
      "h": 155,
      "rx": 2
    },
    "command": "MASTER_HANDLE_SET",
    "value": null,
    "layerId": "control-master-handle"
  },
  {
    "id": "component-mcrb",
    "label": "Main Circuit Breaker Reset Button",
    "description": "The main circuit breaker protects the high-voltage electrical and traction systems and may trip to disconnect power during an electrical fault.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 843.654,
      "y": 404.976,
      "w": 40.665,
      "h": 64.661,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "component-mcrb"
  },
  {
    "id": "component-pan-down",
    "label": "PAN DOWN Button",
    "description": "Lowers the pantograph to disconnect from the overhead power supply.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 820.323,
      "y": 500.302,
      "w": 37.331,
      "h": 39.998,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "component-pan-down"
  },
  {
    "id": "reverser",
    "label": "Reversing Handle (F/N/R)",
    "description": "Selects the train’s direction of travel: Forward, Neutral, or Reverse.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 695,
      "y": 266,
      "w": 91,
      "h": 117,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "component-reverser"
  },
  {
    "id": "rightDoorClose",
    "label": "Right Door Close Button (covered/lidded)",
    "description": "Requests closure of the right passenger doors. Both door banks must be secured before traction is permitted.",
    "group": "Driver controls",
    "shape": {
      "kind": "rect",
      "x": 938.983,
      "y": 403.641,
      "w": 41.994,
      "h": 64.664,
      "rx": 2
    },
    "command": "DOOR_CLOSE_REQUEST",
    "value": "RIGHT",
    "layerId": "control-right-door-close"
  },
  {
    "id": "rightDoorEnable",
    "label": "Right Door Enable Button (yellow)",
    "description": "Enables right-side door opening while stopped and in neutral. Enabling does not itself open the doors.",
    "group": "Driver controls",
    "shape": {
      "kind": "rect",
      "x": 988.312,
      "y": 440.307,
      "w": 31.998,
      "h": 26.664,
      "rx": 2
    },
    "command": "DOOR_ENABLE_SET",
    "value": "RIGHT",
    "layerId": "control-right-door-enable"
  },
  {
    "id": "rightDoorOpen",
    "label": "Right Door Open Button (blue)",
    "description": "Requests opening of the right passenger doors after right-side enable, with the train stopped and the handle at N.",
    "group": "Driver controls",
    "shape": {
      "kind": "rect",
      "x": 1026.309,
      "y": 438.307,
      "w": 31.999,
      "h": 26.664,
      "rx": 2
    },
    "command": "DOOR_OPEN_REQUEST",
    "value": "RIGHT",
    "layerId": "control-right-door-open"
  },
  {
    "id": "securityBrake",
    "label": "Security Brake",
    "description": "Applies braking force to secure the train against unintended movement.",
    "group": "Driver controls",
    "shape": {
      "kind": "rect",
      "x": 808.989,
      "y": 186.321,
      "w": 42.665,
      "h": 41.998,
      "rx": 2
    },
    "command": "EMERGENCY_BRAKE_ACTIVATE",
    "value": null,
    "layerId": "component-security-brake"
  },
  {
    "id": "tms",
    "label": "Train Management System 01",
    "description": "Shows speed, operating mode, acceleration demand and actual acceleration.",
    "group": "Displays and indicators",
    "shape": {
      "kind": "rect",
      "x": 431.014,
      "y": 114.993,
      "w": 249.317,
      "h": 128.658,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "display-tms-01"
  },
  {
    "id": "tms2",
    "label": "Train Management System 02",
    "description": "Shows left and right passenger door banks, velocity, emergency brake and reset status.",
    "group": "Displays and indicators",
    "shape": {
      "kind": "rect",
      "x": 870.987,
      "y": 117.659,
      "w": 253.984,
      "h": 129.991,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "display-tms-02"
  },
  {
    "id": "component-unverified-green",
    "label": "Gradient Start Button",
    "description": "Assists the train when starting on an inclined railway track, particularly an uphill gradient.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 889.65,
      "y": 500.302,
      "w": 37.998,
      "h": 39.998,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "component-unverified-green"
  },
  {
    "id": "vigilanceButton",
    "label": "Vigilance Acknowledgement / Reset Button (VRB1/VRB2)",
    "description": "Acknowledges the vigilance warning or penalty where permitted, or acknowledges the driver’s presence in the cabin.",
    "group": "Driver controls",
    "shape": {
      "kind": "rect",
      "x": 901.649,
      "y": 440.307,
      "w": 28.667,
      "h": 22.664,
      "rx": 2
    },
    "command": "VIGILANCE_ACKNOWLEDGE",
    "value": null,
    "layerId": "control-vigilance"
  },
  {
    "id": "component-voice-level",
    "label": "Voice Level Indicator (label prefix unclear)",
    "description": "Indicates the voice signal level of the communication system.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 688.329,
      "y": 166.323,
      "w": 46.665,
      "h": 83.994,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "component-voice-level"
  },
  {
    "id": "batteryOff",
    "label": "Battery OFF Button (Bypass)",
    "description": "Deactivates the train’s battery power supply through the bypass control circuit.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 113.033,
      "y": 440.307,
      "w": 29.331,
      "h": 19.999,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "component-battery-off"
  },
  {
    "id": "batteryOn",
    "label": "Battery ON Button (Bypass)",
    "description": "Activates the train’s battery power supply through the bypass control circuit.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 80.368,
      "y": 442.306,
      "w": 29.331,
      "h": 18.665,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "component-battery-on"
  },
  {
    "id": "pantograph",
    "label": "PAN UP Button",
    "description": "Raises the pantograph to establish contact with the overhead power supply.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 307.688,
      "y": 440.975,
      "w": 28.664,
      "h": 21.996,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "component-pan-up"
  },
  {
    "id": "headLight",
    "label": "Head Light Switch",
    "description": "Controls the train’s headlights for forward visibility.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 1093.639,
      "y": 413.641,
      "w": 27.331,
      "h": 32.665,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "component-head-light"
  },
  {
    "id": "component-spot-light",
    "label": "Spot Light Switch",
    "description": "Controls the spotlight for focused illumination ahead of the train.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 1118.306,
      "y": 413.641,
      "w": 27.331,
      "h": 32.665,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "component-spot-light"
  },
  {
    "id": "component-cab-light",
    "label": "Cab Light Switch",
    "description": "Controls the interior lighting of the driver’s cabin.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 1142.304,
      "y": 413.641,
      "w": 27.331,
      "h": 33.33,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "component-cab-light"
  },
  {
    "id": "component-defog",
    "label": "Defog Switch",
    "description": "Activates the defogging system to clear condensation from the windshield.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 1166.302,
      "y": 412.309,
      "w": 31.994,
      "h": 37.998,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "component-defog"
  },
  {
    "id": "driverIntercom",
    "label": "Driver Intercom",
    "description": "Enables voice communication between drivers in different cabs of the train.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 1154.967,
      "y": 546.299,
      "w": 65.328,
      "h": 183.324,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "component-driver-intercom"
  },
  {
    "id": "passengerCall",
    "label": "Passenger Emergency Intercom",
    "description": "Enables communication between the driver and passengers who activate the emergency intercom.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 1089.639,
      "y": 546.967,
      "w": 64.661,
      "h": 183.989,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "component-passenger-intercom"
  },
  {
    "id": "pa",
    "label": "PA Microphone (MIC)",
    "description": "Allows the driver to make announcements to passengers through the train’s public address (PA) system.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 995.622,
      "y": 543.635,
      "w": 70.016,
      "h": 113.99,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "component-pa-microphone"
  },
  {
    "id": "vigilanceLamp",
    "label": "Vigilance indicator (source label)",
    "description": "Illuminates when the vigilance safety system issues a warning or penalty.",
    "group": "Displays and indicators",
    "shape": {
      "kind": "rect",
      "x": 1206.964,
      "y": 392.978,
      "w": 29.331,
      "h": 17.996,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "indicator-vigilance"
  },
  {
    "id": "component-wiper",
    "label": "Wiper Control",
    "description": "Controls the windshield wipers to maintain clear visibility during rain.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 1175.633,
      "y": 334.313,
      "w": 54.662,
      "h": 44.662,
      "rx": 2
    },
    "command": null,
    "value": null,
    "layerId": "component-wiper"
  },
  {
    "id": "psdBypass",
    "label": "PSD Interlock Bypass Switch",
    "description": "Overrides the platform screen door interlock under authorized operating conditions.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 154,
      "y": 441,
      "w": 26,
      "h": 51.5,
      "rx": 1
    },
    "command": null,
    "value": null,
    "layerId": "component-aux-psdBypass"
  },
  {
    "id": "tailLight",
    "label": "Tail Light Switch",
    "description": "Controls the rear marker lights that indicate the end of the train.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 181,
      "y": 441,
      "w": 19,
      "h": 51.5,
      "rx": 1
    },
    "command": null,
    "value": null,
    "layerId": "component-aux-tailLight"
  },
  {
    "id": "highAcceleration",
    "label": "High Acceleration (HI ACCEL) Switch",
    "description": "Selects a higher acceleration mode for train operation.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 201,
      "y": 441,
      "w": 19,
      "h": 51.5,
      "rx": 1
    },
    "command": null,
    "value": null,
    "layerId": "component-aux-highAcceleration"
  },
  {
    "id": "electricBrake",
    "label": "Electric Brake (ELEC BRK) Switch",
    "description": "Controls the availability of electrical braking through the traction motors.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 221,
      "y": 441,
      "w": 19,
      "h": 51.5,
      "rx": 1
    },
    "command": null,
    "value": null,
    "layerId": "component-aux-electricBrake"
  },
  {
    "id": "doorsBypass",
    "label": "Doors Interlock Bypass Switch",
    "description": "Overrides the train door safety interlock under authorized operating conditions.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 241,
      "y": 441,
      "w": 26,
      "h": 51.5,
      "rx": 1
    },
    "command": null,
    "value": null,
    "layerId": "component-aux-doorsBypass"
  },
  {
    "id": "departureInspection",
    "label": "Departure Inspection (DEP INSP) Switch",
    "description": "Activates the inspection function used to check train readiness before departure.",
    "group": "Cab equipment",
    "shape": {
      "kind": "rect",
      "x": 268,
      "y": 441,
      "w": 19,
      "h": 51.5,
      "rx": 1
    },
    "command": null,
    "value": null,
    "layerId": "component-aux-departureInspection"
  }
]);
export const PART_BY_ID=Object.freeze(Object.fromEntries(CAB_PARTS.map(p=>[p.id,p])));
export const CAB_GROUPS=Object.freeze([...new Set(CAB_PARTS.map(p=>p.group))]);
