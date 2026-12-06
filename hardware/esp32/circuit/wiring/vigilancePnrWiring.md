# Vigilance button and buzzer — current firmware

- Vigilance acknowledge button: **GPIO23 -> normally-open contact -> GND**.
- The 2D simulator's vigilance indicator and TMS warnings are virtual; no physical LEDs.
- Current simulation timer: visual 30 s, buzzer 32.5 s, penalty EB 35 s **when the configured movement requirement is met**. The ESP32 has no independent timer.
- Current firmware has no physical buzzer or lamp output; the browser supplies simulated sound and indications.
- GPIO25 is RIGHT OPEN and GPIO33 is RIGHT CLOSE in the current seven-button firmware. Neither is a reset or horn input.
- EB recovery uses the master-handle sensor (when installed and calibrated): stop in EB, acknowledge vigilance if tripped, then select N. The browser engine manages the 3-second release. No dedicated hardware reset button.
- See `wiringGuide.md` for the full grounding/driver circuit.
