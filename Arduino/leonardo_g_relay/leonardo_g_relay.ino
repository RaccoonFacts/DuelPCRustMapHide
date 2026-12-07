// leonardo_g_relay.ino — single Leonardo, USB to PC2 (streaming PC, appears as a keyboard).
// Gaming PC -> Arduino Uno (uno_bridge.ino) -> Leonardo Serial1 (D0 RX / D1 TX) @ 57600 -> USB HID on stream PC.
//
// Frame in: 0xA5, CMD, ARG
//   'P' key  press           'R' key  release        'T' key  tap (press, 30 ms, release)
//   'X' -    release all     'N' -    heartbeat      'H' -    legacy ping -> raw 'K'
//   'V' nonce verify: replies 0xA5 'v' nonce, then types TEST_MSG on PC2
// Watchdog: if a key is held and nothing arrives for WATCHDOG_MS (app closed, PC1 off,
// adapter unplugged, wire loose), all keys are released. The PC1 app heartbeats every 200 ms.

#include <Keyboard.h>

static const uint32_t BAUD        = 57600;    // must match uno_bridge.ino LEO_BAUD
static const uint8_t  SYNC        = 0xA5;
static const uint32_t FRAME_TO_MS = 50;
static const uint32_t WATCHDOG_MS = 1000;
static const uint16_t TAP_MS      = 30;
static const char     TEST_MSG[]  = "Test Complete, if you can read this it works!";

static uint8_t  buf[3];
static uint8_t  idx = 0;
static uint32_t lastByteMs = 0;
static uint32_t lastFrameMs = 0;
static bool     anyHeld = false;

void setup() {
  Serial1.begin(BAUD);
  Keyboard.begin();
  pinMode(LED_BUILTIN, OUTPUT);
}

static void releaseAll() {
  Keyboard.releaseAll();
  anyHeld = false;
  digitalWrite(LED_BUILTIN, LOW);
}

static void reply(uint8_t cmd, uint8_t arg) {
  uint8_t f[3] = { SYNC, cmd, arg };
  Serial1.write(f, 3);
  Serial1.flush();
}

static void handleFrame(uint8_t cmd, uint8_t arg) {
  switch (cmd) {
    case 'P': Keyboard.press(arg);   anyHeld = true; digitalWrite(LED_BUILTIN, HIGH); break;
    case 'R': Keyboard.release(arg); digitalWrite(LED_BUILTIN, LOW); break;
    case 'T':
      digitalWrite(LED_BUILTIN, HIGH);
      Keyboard.press(arg); delay(TAP_MS); Keyboard.release(arg);
      digitalWrite(LED_BUILTIN, LOW);
      break;
    case 'X': releaseAll(); break;
    case 'N': break;                       // heartbeat
    case 'H': Serial1.write('K'); break;   // legacy console GRelay ping
    case 'V':
      reply('v', arg);                     // handshake echo first, so PC1 can mark VERIFIED
      releaseAll();
      delay(50);
      Keyboard.print(TEST_MSG);            // typed into whatever has focus on PC2
      break;
    default: break;
  }
  lastFrameMs = millis();
}

void loop() {
  uint32_t now = millis();

  if (idx > 0 && (now - lastByteMs) > FRAME_TO_MS) idx = 0;   // resync on stale partial frame

  while (Serial1.available()) {
    uint8_t b = (uint8_t)Serial1.read();
    lastByteMs = now;

    if (idx == 0) {
      if (b == SYNC) buf[idx++] = b;
      continue;
    }
    buf[idx++] = b;
    if (idx == 3) {
      handleFrame(buf[1], buf[2]);
      idx = 0;
    }
  }

  if (anyHeld && (millis() - lastFrameMs) > WATCHDOG_MS) releaseAll();
}
