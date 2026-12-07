# DUELPC // MAPHIDE

**-=[ DUAL-PC STREAM SHIELD :: RUST EDITION ]=-**

> **100% WIRED. No network. No packets on your LAN. Zero latency. Zero detection surface.**

Hides your Rust map on your stream PC the moment you open it on your gaming PC — through a **direct wired serial link** between two Arduino boards, one per machine. No software on the stream PC other than OBS. No USB-TTL adapters to configure. The gaming PC app talks to an Arduino Uno over USB; that Uno relays commands over three wires to an Arduino Leonardo plugged into the stream PC, which appears as a USB keyboard and taps F13/F14 to trigger your OBS scene switch.

Made by **RaccoonFacts**.

---

## Screenshot

![DuelPCRustMapHide](docs/images/screenshot.png)

---

## Why Wired?

| Approach | Latency | Detectable on LAN? | Needs network config? |
|---|---|---|---|
| **This tool (wired)** | **~1 ms** | **No** | **No** |
| LAN/TCP relay | 2–30 ms | Yes | Yes |
| Virtual audio/HDMI capture | N/A | No | No, but complex |

The Uno → Leonardo link is **three wires: TX, RX, GND**. Nothing touches your router.

---

## System Architecture

```
[ GAMING PC ]                              [ STREAM PC ]
 Rust game running                          OBS Studio
 DuelPCRustMapHide.exe                      
      |                                          ^
      | USB (115200 baud)                        | USB HID (keyboard)
      v                                          |
 Arduino Uno                            Arduino Leonardo
 (uno_bridge.ino)                       (leonardo_g_relay.ino)
      |                                          ^
      +-- D11 TX -----> D0 RX1 ----------------+
      |                                          |
      +-- D10 RX <----- D1 TX1 ----------------+
      |                                          |
      +-- GND --------- GND --------------------+
         (3 wires, NO 5V between boards)
```

**Key press flow:**
1. You press **G** (map key) in Rust on the gaming PC
2. The app detects it via global keyboard hook and sends a 3-byte frame over USB to the Uno
3. The Uno bridges it via SoftwareSerial to the Leonardo over the wire
4. The Leonardo taps **F13** on the stream PC (OBS shows map cover)
5. You release **G** → Leonardo taps **F14** (OBS hides map cover)

---

## Hardware Required

| Item | Qty | Purpose |
|---|---|---|
| Arduino Uno R3 | 1 | Gaming PC side bridge |
| Arduino Leonardo | 1 | Stream PC HID keyboard |
| USB-B cable (Uno) | 1 | Uno ↔ Gaming PC |
| USB Micro-B cable (Leonardo) | 1 | Leonardo ↔ Stream PC |
| Jumper wires (M-M) | 3 | TX, RX, GND between boards |

**Total cost: ~$20–30 USD** for both boards if you don't already have them.

---

## Wiring

> Connect the boards to each other, then each to its respective PC. **Do NOT connect 5V or Vin between boards.** Only TX, RX, and GND.

### Arduino Uno → Arduino Leonardo

| Uno Pin | Direction | Leonardo Pin | Signal |
|---|---|---|---|
| **D11** | → | **D0 (RX1)** | TX data to Leonardo |
| **D10** | ← | **D1 (TX1)** | RX data from Leonardo |
| **GND** | — | **GND** | Common ground |

### Uno (Gaming PC side)

```
Gaming PC USB-B port
        |
   [Arduino Uno]
   D11 ──────────────────────────> Leonardo D0 (RX1)
   D10 <────────────────────────── Leonardo D1 (TX1)
   GND ───────────────────────────────────── GND
```

The Uno's D10/D11 run **SoftwareSerial at 57600 baud**. The Leonardo's D0/D1 are hardware **Serial1** at the same rate. The USB connection to the gaming PC runs at **115200 baud**.

### Arduino Leonardo (Stream PC side)

```
   [Arduino Leonardo]
   D0 (RX1) <──── Uno D11
   D1 (TX1)  ────> Uno D10
   GND       ──── Uno GND
        |
   Stream PC USB Micro-B
   (Leonardo enumerates as a USB keyboard — stream PC sees it as "Arduino LLC Arduino Leonardo")
```

### Arduino Uno Pinout Reference

```
                   [ ARDUINO UNO ]
                   +-------------+
              5V - |             | - 5V
             GND - |             | - GND   <-- connect to Leonardo GND
              A0 - |   ________  |
              A1 - |  |        | |
              A2 - |  |   ATm  | |
              A3 - |  |  328P  | |
              A4 - |  |________| |
              A5 - |             |
                   |      USB-B  |
                   +------|||---+
     D0  (RX)  --/                  \-- D13
     D1  (TX)  --                    -- D12
     D2        --                    -- D11 (TX SoftwareSerial) --> Leo D0
     D3        --                    -- D10 (RX SoftwareSerial) <-- Leo D1
     D4        --                    -- D9
     D5        --                    -- D8
     D6        --                    -- D7
```

### Arduino Leonardo Pinout Reference

```
               [ ARDUINO LEONARDO ]
               +------------------+
           5V -|                  |- 5V
          GND -|   __________     |- GND  <-- connect to Uno GND
           A0 -|  |          |    |
           A1 -|  |  ATmega  |    |
           A2 -|  |   32U4   |    |
           A3 -|  |__________|    |
               |     Micro-USB    |
               +--------||-------+
  D0 (RX1) --/                     \-- D13
  D1 (TX1) --                       -- D12
  D2       --                       -- D11
  D3       --                       -- D10
  D4       --                       -- D9
  D5       --                       -- D8
  D6       --                       -- D7
```

---

## Software Setup

### 1. Flash the Arduino Uno (Gaming PC)

1. Open `Arduino/uno_bridge/uno_bridge.ino` in Arduino IDE
2. Select board: **Arduino Uno**
3. Select the COM port for the Uno (plugged into gaming PC)
4. Upload

### 2. Flash the Arduino Leonardo (Stream PC)

1. Open `Arduino/leonardo_g_relay/leonardo_g_relay.ino` in Arduino IDE
2. Select board: **Arduino Leonardo**
3. Select the COM port for the Leonardo (plugged into stream PC)
4. Upload
5. Unplug Leonardo from your computer, plug into the **stream PC**

### 3. Install DuelPCRustMapHide on the Gaming PC

Download `DuelPCRustMapHide-Setup.exe` from [Releases](../../releases) and run it.  
No admin rights needed. .NET Framework 4.7.2 is required (ships with Windows 10 1803+ and all Windows 11).

Or build from source in Visual Studio 2022.

### 4. Configure OBS on the Stream PC

Add two hotkeys in OBS → Settings → Hotkeys:
- **F13** → Show your "Map Cover" source/scene  
- **F14** → Hide your "Map Cover" source/scene

(The Leonardo sends F13 on map open, F14 on map close by default. These are configurable in the app.)

### 5. Connect and Verify

1. Launch **DuelPCRustMapHide** on the gaming PC
2. Select the COM port of your **Arduino Uno** from the dropdown
3. Click **CONNECT**
4. Click **VERIFY** — the Leonardo will echo the handshake and type a test line into whatever has focus on the stream PC
5. Set trigger key (default: **G**), mode, and output keys to match your OBS hotkeys
6. Enable "Only when Rust is focused" to avoid accidental triggers

---

## Modes

| Mode | Behavior |
|---|---|
| **HOLD MAP** | Tap Key A on press, tap Key B on release (press/release pair) |
| **TOGGLE** | Tap Key A on every press (single key toggle) |
| **MIRROR** | Hold Key A while trigger is held (held press) |

---

## 3D Printed Case

Want to stack both Arduinos into one clean unit? Here are the best printable options:

| Model | Site | Notes |
|---|---|---|
| [Electronic Prototype Stacking Case](https://www.thingiverse.com/thing:4824232) | Thingiverse | Modular stacking plates, FreeCAD source included — best pick |
| [Arduino UNO Stackable by DIYhans](https://www.thingiverse.com/thing:2817023) | Thingiverse | Stackable with add-on module support |
| [Uno+Leonardo Case by ZygmuntW](https://www.thingiverse.com/thing:628929) | Thingiverse | Separate cases with OpenSCAD source — easy to hack into a stack |
| [Arduino Leonardo/Uno Case by Mitra](https://www.printables.com/model/376150-arduino-leonardouno-case) | Printables | Single enclosure fits either board |

**Recommended:** Use M3 standoffs (25mm) between the two layers with the stacking case (thing:4824232), or remix ZygmuntW's OpenSCAD source to combine both boards.

---

## Watchdog / Safety

The Leonardo has a 1-second watchdog. If it stops receiving heartbeats (app closed, Uno unplugged, wire falls out), it **releases all held keys** automatically. No keys get stuck on the stream PC.

The app sends a heartbeat every 200 ms while connected.

---

## Building from Source

Requires Visual Studio 2022 with .NET Framework 4.7.2 workload.

```
git clone https://github.com/RaccoonFacts/DuelPCRustMapHide
cd DuelPCRustMapHide
# Open DuelPCRustMapHide.slnx in VS2022 and build Release
```

To build the installer: install [Inno Setup 6](https://jrsoftware.org/isinfo.php), open `installer/DuelPCRustMapHide.iss`, press Ctrl+F9.

---

## License

Personal / educational use. Single-player gaming tools. You own your hardware.
