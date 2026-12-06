import {CAB_COMPONENT_BY_ID} from '@trainex/contracts';
/** Hit regions measured on the user-supplied 8784x4215 SVG, normalized to 1800 wide. */
export const CAB_VIEWBOX=Object.freeze({x:0,y:0,width:1800,height:863.7295081967});
export const MASTER_POSITIONS=Object.freeze(['EB','B7','B6','B5','B4','B3','B2','B1','N','P1','P2','P3','P4']);
export const DISPLAY_DETENTS=Object.freeze([...MASTER_POSITIONS].reverse());
export const circle=(cx,cy,r)=>({kind:'circle',cx,cy,r});
export const rect=(x,y,w,h,rx=3)=>({kind:'rect',x,y,w,h,rx});
export const polygon=points=>({kind:'polygon',points});
const part=(id,label,description,group,shape,command=null,value=null)=>({id,label,description,group,shape,command,value});
const LEGACY_PARTS=Object.freeze([
 part('leftConsole','Left Console','Houses train radio, public-address equipment and the left-side driving-desk instruments. This is a cabinet section, not a train command.','Cab Structure',polygon([[5,130],[594,4],[724,296],[150,394]])),
 part('centerConsole','Front Display Panel','Houses speed, braking-pressure and train-status instruments used to monitor the simulated journey.','Cab Structure',polygon([[597,3],[1197,3],[1093,304],[720,303]])),
 part('rightConsole','Right Console','Contains the Train Management System display, electrical control buttons and status equipment.','Cab Structure',polygon([[1200,3],[1793,130],[1645,390],[1091,305]])),
 part('tms','Train Management System (TMS)','Reports the current train condition, emergency-brake state and passenger-door status. In the train graphic, the upper row represents LEFT-side doors and the lower row represents RIGHT-side doors.','Displays',polygon([[1223,58],[1517,102],[1454,335],[1155,290]])),
 part('brakeCylinder','Brake Cylinder Pressure Gauge','Indicates pressure acting in the brake cylinders (kPa). Brake-cylinder pressure generally increases as pneumatic braking force is applied; TRAINEX uses its simulated brake-pressure state.','Instruments',circle(707,68,41)),
 part('brakePipe','Brake Pipe Pressure Gauge','Indicates brake-pipe air pressure (kPa). Changes in brake-pipe pressure are associated with pneumatic brake commands; this gauge follows the simulated pressure state.','Instruments',circle(801,68,41)),
 part('speedometer','Speedometer','Shows the train speed in km/h. Its needle and numeric readout follow the central simulation engine, with a 120 km/h operating limit.','Instruments',circle(930,69,42)),
 part('radio','Train Protection Radio Panel','Groups the POWER, EMERGENCY and TEST radio controls along with the OCC, WAYSIDE and INTERRUPT controls. These are communication functions, not traction or brake commands.','Communications',polygon([[50,128],[250,108],[352,331],[140,369]])),
 part('radioPower','Radio POWER Pushbutton','Power control for the train-protection radio.','Communications',circle(112,189,23)),
 part('radioEmergency','Radio EMERGENCY Pushbutton','Used for emergency communications through the train radio. It is distinct from the master-handle emergency brake and the security-brake pushbutton.','Communications',circle(174,176,23)),
 part('radioTest','Radio TEST Pushbutton','Initiates testing of train-radio functions on equipped rolling stock.','Communications',circle(231,173,23)),
 part('radioOCC','OCC CALL Pushbutton','Communication selection for the Operations Control Centre (OCC).','Communications',circle(160,262,21)),
 part('radioWayside','WAYSIDE Communication Pushbutton','Selects radio communication with authorized wayside personnel.','Communications',circle(216,250,22)),
 part('radioInterrupt','COMMUNICATION INTERRUPT Pushbutton','Radio control identified as INTERRUPT in the reference desk. Its exact priority behavior depends on the fitted radio equipment.','Communications',circle(268,243,23)),
 part('pa','Public Address (PA) Microphone','Hand microphone for driver announcements to passengers through a public-address system.','Communications',rect(322,145,92,110)),
 part('passengerCall','Passenger Emergency Call Handset','Provides an operator communication point for passenger emergency calls on equipped trains.','Communications',rect(409,112,122,190)),
 part('trainRadio','Train Radio Handset','Telephone-style handset for authorized train-radio conversations.','Communications',rect(522,98,122,202)),
 part('voltage','Traction Voltage Meter','Displays traction-system voltage, commonly labeled in kV.','Instruments',rect(754,201,45,57)),
 part('current','Traction Current Meter','Displays electrical traction current, commonly labeled in kA.','Instruments',rect(814,203,46,57)),
 part('allDoorsOpenLamp','All Doors Open Indicator','Illuminates according to the simulator door-open indication when a passenger door bank is open or in transition. It is not a door-command button.','Indicators',circle(1033,52,25)),
 part('allDoorsClosedLamp','All Doors Closed Indicator','Illuminates only when every required passenger door is confirmed closed and secured. The traction interlock uses the same authoritative state.','Indicators',circle(1111,53,26)),
 part('remoteBrake','Remote EB Indicator','Labelled EB in the Remote Departure Station group. Indicates a remote emergency-related state where supported; the exact external signalling interface depends on the installed equipment.','Indicators',rect(900,222,58,54)),
 part('departureAuthorize','Departure Authorized Indicator','Represents departure permission provided through station/dispatch functions.','Indicators',rect(955,222,55,54)),
 part('stationStop','Station Stop Indicator','Indicates a station-stop instruction or status on equipped rolling stock. This is a display indication rather than an emergency-stop pushbutton.','Indicators',rect(1009,222,55,54)),
 part('bypass','Bypass and Rescue Switch Panel','Houses MR, DSD, TCMS, ADC, Zero Speed and ATP bypass controls. These are restricted rescue or maintenance controls, not routine driving controls.','Auxiliary',rect(162,420,140,277)),
 part('auxiliary','Electrical Controls Panel','Groups cab battery, pantograph, headlights, tail lights and parking/electric-brake controls. Individual buttons have separate inspection targets.','Auxiliary',polygon([[1525,109],[1741,136],[1642,361],[1476,335]])),
 part('cabSelector','Cab Selection Knob','Selects which driving cab is active on the train.','Driving Desk',circle(672,337,25)),
 part('horn','Horn Pushbutton','Sounds the train horn to warn people near the track.','Driving Desk',circle(737,383,26)),
 part('masterHandle','Master Control Handle','Thirteen-position traction and brake controller: P1–P4 supply traction, N commands neither traction nor service braking, B1–B7 apply increasing service braking, and EB commands emergency braking. Drag the lever or choose a detent to command the simulation.','Driving Desk',rect(800,318,92,166),'MASTER_HANDLE_SET'),
 part('vigilanceButton','Vigilance Acknowledge Button','Driver acknowledgement input for the vigilance safety function. The simulator records acknowledgement through its shared safety system; this button is separate from the security brake.','Driving Desk',circle(954,436,29),'VIGILANCE_ACKNOWLEDGE'),
 part('reverser','Reversing Handle','Direction controller with forward, neutral and reverse positions on a typical cab.','Driving Desk',rect(998,321,61,166)),
 part('driverKey','Driver Key Switch','Key-operated control associated with enabling or authorizing a driving cab.','Driving Desk',circle(1114,345,25)),
 part('modeSelector','Mode Selector Knob','Selects an operating mode on the equipped train. Exact mode options depend on the train configuration.','Driving Desk',circle(1187,346,26)),
 part('securityBrake','Security Brake Pushbutton','Separate emergency safety control distinct from the master-handle EB detent. NSCR describes the security-braking system as a backup; in TRAINEX this button requests emergency braking without adding a second deceleration.','Driving Desk',circle(1269,366,30),'EMERGENCY_BRAKE_ACTIVATE'),
 part('leftDoors','Left-Side Door Control Panel','Contains LEFT ENABLE, OPEN and CLOSE. Doors above the TMS train drawing represent the left-hand side.','Passenger Doors',polygon([[441,408],[648,409],[615,489],[418,488]])),
 part('rightDoors','Right-Side Door Control Panel','Contains RIGHT ENABLE, OPEN and CLOSE. Doors below the TMS train drawing represent the right-hand side.','Passenger Doors',polygon([[1118,411],[1317,414],[1383,491],[1151,492]])),
 part('leftDoorClose','Left Doors — CLOSE','Requests closure of the left-side doors. The central engine updates their state and the all-doors-closed interlock after doors are secured.','Passenger Doors',circle(480,439,24),'DOOR_CLOSE_REQUEST','LEFT'),
 part('leftDoorOpen','Left Doors — OPEN','Requests opening of left-side passenger doors. The train must be stopped, the handle must be at N, and LEFT ENABLE must be active.','Passenger Doors',circle(537,440,24),'DOOR_OPEN_REQUEST','LEFT'),
 part('leftDoorEnable','Left Doors — ENABLE','Authorizes the LEFT door bank to open while stopped and in neutral. Enabling alone does not open the doors.','Passenger Doors',circle(595,440,25),'DOOR_ENABLE_SET','LEFT'),
 part('rightDoorEnable','Right Doors — ENABLE','Authorizes the RIGHT door bank to open while stopped and in neutral. Enabling alone does not open the doors.','Passenger Doors',circle(1185,442,25),'DOOR_ENABLE_SET','RIGHT'),
 part('rightDoorOpen','Right Doors — OPEN','Requests opening of right-side passenger doors after RIGHT ENABLE has been set. The TMS lower door row follows the same state.','Passenger Doors',circle(1248,440,25),'DOOR_OPEN_REQUEST','RIGHT'),
 part('rightDoorClose','Right Doors — CLOSE','Requests closure of the right-side doors. Traction becomes available only when all required door banks are secured.','Passenger Doors',circle(1309,440,25),'DOOR_CLOSE_REQUEST','RIGHT'),
 part('emergencyRelease','Emergency Brake Release Indicator (TMS)','ON confirms emergency braking is fully released. Return the master handle to N at standstill and allow three seconds for release.','Safety',rect(1390,245,98,32)),
 // Inspectable named layers. These are descriptive only until the simulation engine supports their actions.
 part('bypassMR','Main Reservoir Pressure Bypass Switch','Rescue/maintenance override associated with the main-reservoir pressure system. It is not a normal driving control and does not disable TRAINEX safety interlocks.','Bypass / Rescue',rect(191,450,70,26)),
 part('bypassDSD','Driver Safety Device (DSD) Bypass Switch','Restricted bypass associated with the driver vigilance/safety system. Shown for identification; TRAINEX does not bypass the vigilance function when inspected.','Bypass / Rescue',rect(191,483,70,26)),
 part('bypassTCMS','TCMS Bypass Switch','Restricted bypass for selected train-management-system or associated interlock faults.','Bypass / Rescue',rect(191,515,70,26)),
 part('bypassADC','All Doors Closed (ADC) Bypass Switch','Restricted override of the all-doors-closed interlock for approved rescue procedures.','Bypass / Rescue',rect(191,548,70,26)),
 part('bypassZS','Zero Speed Bypass Switch','Restricted override of the zero-speed door interlock on equipped trains.','Bypass / Rescue',rect(191,581,70,26)),
 part('bypassATP','Automatic Train Protection (ATP) Bypass Switch','Restricted control used under authorized ATP fault or rescue conditions.','Bypass / Rescue',rect(191,614,70,26)),
 part('batteryOn','Battery ON Pushbutton','Requests switching the cab battery supply on in equipped rolling stock. No live electrical supply is changed by this TRAINEX inspection target.','Electrical Controls',circle(1555,177,23)),
 part('batteryOff','Battery OFF Pushbutton','Requests switching the cab battery supply off on the real equipment.','Electrical Controls',circle(1610,177,23)),
 part('pantograph','Pantograph Pushbutton','Controls the raising/lowering of the overhead-current collector on equipped electric trains.','Electrical Controls',circle(1665,177,23)),
 part('headLight','Headlight Switch','Switches the train headlights on or off.','Electrical Controls',rect(1555,209,73,26)),
 part('tailLight','Tail Light Switch','Switches the train tail lights on or off on the equipped train.','Electrical Controls',rect(1555,242,73,26)),
 part('parkingBrake','Parking Brake Switch','Controls parking-brake application or release when the real train is parked.','Electrical Controls',rect(1555,275,73,26)),
 part('electricBrake','Electric Brake Switch','Controls an electric-brake function on the reference cab. This switch is distinct from the service-brake notches on the master control handle.','Electrical Controls',rect(1555,308,73,26)),
 part('remoteIndicatorsBoard','Remote Departure/Stop Indicators','Status cluster for REMOTE EB, DEPART AUTHORIZED and STATION STOP indications. Selecting the cluster opens this description.','Indicators',rect(896,219,174,61)),
 part('radioStatus','Radio Status Display','Status display for onboard radio operation.','Communications',rect(158,295,110,48)),
 part('storage','Storage Compartment','Cabinet for equipment storage below the driving desk. It does not send train commands.','Cab Structure',polygon([[310,520],[715,514],[710,800],[310,810]])),
 part('breakers','Circuit Breaker Panel','Electrical protection enclosure housing circuit breakers.','Cab Structure',polygon([[1110,514],[1598,514],[1594,815],[1101,817]])),
]);
const catalogIds={"tms": "tms", "speedometer": "speedometer", "allDoorsClosedLamp": "allDoorsClosedLamp", "horn": "horn", "masterHandle": "masterHandle", "vigilanceButton": "vigilanceButton", "reverser": "reverser", "driverKey": "driverKey", "securityBrake": "securityBrake", "leftDoorClose": "leftDoorClose", "leftDoorOpen": "leftDoorOpen", "leftDoorEnable": "leftDoorEnable", "rightDoorEnable": "rightDoorEnable", "rightDoorOpen": "rightDoorOpen", "rightDoorClose": "rightDoorClose", "pa": "pa", "passengerCall": "passengerCall", "batteryOn": "batteryOn", "batteryOff": "batteryOff", "headLight": "headLight", "tailLight": "tailLight", "electricBrake": "electricBrake"};
export const CAB_PARTS=Object.freeze(LEGACY_PARTS.filter(p=>Object.hasOwn(catalogIds,p.id)).map(p=>{const entry=CAB_COMPONENT_BY_ID[catalogIds[p.id]];return Object.freeze({...p,label:p.id==='securityBrake'?'Security Brake Pushbutton (simulated input)':entry.title,description:p.id==='securityBrake'?'The manuscript designates this input to initiate emergency braking. The component table lists a separate display-only security brake; identification of EBB1/EBB2 is unresolved.':entry.description});}));
export const PART_BY_ID=Object.freeze(Object.fromEntries(CAB_PARTS.map(p=>[p.id,p])));
export const CAB_GROUPS=Object.freeze([...new Set(CAB_PARTS.map(p=>p.group))]);
