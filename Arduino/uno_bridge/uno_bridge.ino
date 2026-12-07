// uno_bridge.ino — Arduino Uno on the GAMING PC.
// USB serial from DuelPCRustMapHide (115200) <-> SoftwareSerial to the Leonardo (57600).
//
// Wiring (crossed, like any serial link):
//   Uno D11 (TX) -> Leonardo D0 (RX1)
//   Uno D10 (RX) <- Leonardo D1 (TX1)
//   Uno GND      -  Leonardo GND
//   Do NOT connect 5V between the boards.

#include <SoftwareSerial.h>

static const long PC_BAUD  = 115200;   // must match the app
static const long LEO_BAUD = 57600;    // must match leonardo_g_relay.ino BAUD

SoftwareSerial leo(10, 11);            // RX, TX

static unsigned long ledOffAt = 0;

void setup() {
  Serial.begin(PC_BAUD);
  leo.begin(LEO_BAUD);
  pinMode(LED_BUILTIN, OUTPUT);
}

void loop() {
  bool activity = false;

  while (Serial.available()) {         // app -> Leonardo
    leo.write((uint8_t)Serial.read());
    activity = true;
  }
  while (leo.available()) {            // Leonardo replies -> app (handshake)
    Serial.write((uint8_t)leo.read());
    activity = true;
  }

  if (activity) { digitalWrite(LED_BUILTIN, HIGH); ledOffAt = millis() + 15; }
  else if (ledOffAt && (long)(millis() - ledOffAt) >= 0) { digitalWrite(LED_BUILTIN, LOW); ledOffAt = 0; }
}
