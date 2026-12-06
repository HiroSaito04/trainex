using System;
using UnityEngine;

namespace Trainex {
    [Serializable]
    public class TrainexState {
        public float speed;
        public float distanceMeters;
        public float acceleration;
        public float accelerationMps2;
        public float accelerationDemandMps2;
        public string masterHandle = "N";
        public string leftDoorState = "CLOSED";
        public string rightDoorState = "CLOSED";
        public string sessionStatus = "IDLE";
        public bool emergencyBrake;
        public bool emergencyBrakeReleasing;
        public bool departureAuthorized;
        public bool hasDepartureAuthorization;
        public bool allDoorsClosed;
        public string clock = "";
        public string date = "";
    }

    [Serializable]
    public class TrainexCommand {
        public string type;
        public string value;
        public string source = "3d";
    }
}
