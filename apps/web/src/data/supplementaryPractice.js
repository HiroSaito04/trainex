// Supplementary self-review exercises based on the manuscript's selected cab functions.
export const supplementaryPractice = [
  {
    id: "review-vigilance",
    title: "Vigilance acknowledgement and penalty",
    description:
      "Observe the simulated warning, acknowledgement and penalty response.",
    learningObjective:
      "Distinguish acknowledgement from emergency brake release.",
    operatingConditions: [
      "Start a running session with doors secured. The installed engine monitors qualifying motion at 10 km/h or more.",
    ],
    steps: [
      {
        id: "monitor",
        instruction:
          "Observe the vigilance indication while maintaining qualifying motion without changing the master handle.",
      },
      {
        id: "ack",
        instruction:
          "When the warning appears, press the Vigilance Acknowledgement Button and observe the warning clear.",
      },
      {
        id: "penalty",
        instruction:
          "In a separate exercise, observe the programmed penalty emergency brake when acknowledgement is not received.",
      },
      {
        id: "recover",
        instruction:
          "After a complete stop, acknowledge the penalty, select EB if necessary, then select N and observe the three-second release.",
      },
    ],
    expectedObservations: [
      "The current engine issues a visual warning at 30 seconds, buzzer at 32.5 seconds and penalty at 35 seconds. The new coding specification lists the buzzer at 30 seconds; this UI revision does not change engine timing.",
      "Acknowledgement and emergency brake release are distinct.",
    ],
    debriefQuestions: [
      "Why is the warning not equivalent to the emergency brake release?",
    ],
  },
  {
    id: "review-horn",
    title: "Horn and system indications",
    description:
      "Identify the audible warning control and distinguish it from the visual outputs.",
    learningObjective:
      "Recognize the horn’s warning function and the informational role of TMS.",
    operatingConditions: ["Use a running simulated session, at standstill."],
    steps: [
      {
        id: "horn",
        instruction:
          "Locate the horn button. Hold it briefly and release it; observe that the audible warning ceases.",
      },
      {
        id: "indications",
        instruction:
          "Locate the TMS, speedometer, train-door blocks and All Doors Closed lamp. Explain which display state rather than issuing a command.",
      },
    ],
    expectedObservations: [
      "The horn produces an audible warning, while visual indications represent simulated train state.",
    ],
  },
];
