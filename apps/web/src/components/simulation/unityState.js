// Additive bridge fields; older Unity builds safely ignore unknown JSON keys.
export function serializeUnityState(trainState, sessionStatus) {
  const raw=trainState??{}, display=raw.display??{};
  const get=(key,fallback)=>raw[key]??display[key]??fallback;
  const number=key=>{const n=Number(get(key,0));return Number.isFinite(n)?n:0;};
  return {
    speed:number('speed'),distanceMeters:number('distanceMeters'),
    acceleration:number('acceleration'),accelerationMps2:number('accelerationMps2'),
    masterHandle:String(get('masterHandle','N')),
    leftDoorState:String(get('leftDoorState','UNKNOWN')),
    rightDoorState:String(get('rightDoorState','UNKNOWN')),
    emergencyBrake:Boolean(get('emergencyBrake',false)),
    emergencyBrakeReleasing:Boolean(get('emergencyBrakeReleasing',false)),
    allDoorsClosed:Boolean(get('allDoorsClosed',false)),
    leftDoorEnabled:Boolean(get('leftDoorEnabled',false)),
    rightDoorEnabled:Boolean(get('rightDoorEnabled',false)),
    vigilanceWarning:Boolean(get('vigilanceWarning',false)),
    vigilanceBuzzer:Boolean(get('vigilanceBuzzer',false)),
    vigilanceTrip:Boolean(get('vigilanceTrip',false)),
    hornActive:Boolean(get('hornActive',false)),
    sessionStatus:sessionStatus??'IDLE',
  };
}
