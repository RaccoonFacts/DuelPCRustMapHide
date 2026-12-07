// DuelPC Stacked Case — Arduino Uno + Leonardo (two-tier)
// Both boards share the same PCB footprint: 68.6 × 53.4 mm.
// Print two of BOARD_TRAY and one of BASE + LID, or just stack two trays.
//
// M3 × 25 mm standoffs go between the two board layers.
// M3 × 6 mm screws into the bottom of the base and top of the lid.
//
// Adjust WALL, GAP, and STANDOFF_H to taste.

// ── dimensions ───────────────────────────────────────────────────
PCB_W        = 68.6;    // board width  (long side)
PCB_D        = 53.4;    // board depth  (short side)
PCB_T        = 1.6;     // PCB thickness
COMP_H       = 15.0;    // component clearance above PCB (USB, headers)
COMP_H_BOT   = 4.0;     // clearance below PCB (pins hanging down)

WALL         = 2.4;     // shell wall thickness
FLOOR        = 1.6;     // floor thickness
GAP          = 0.4;     // board-to-wall fit clearance on each side
STANDOFF_H   = 25.0;    // height of M3 standoff between the two tiers
STANDOFF_OD  = 6.0;     // outer diameter of standoff (printed post)
STANDOFF_ID  = 3.4;     // M3 clearance hole

// Uno/Leonardo hole pattern (measured from front-left corner of PCB)
// Approximate positions; adjust if your caliper says different.
HOLES = [
    [  2.54, 15.24 ],
    [  2.54, 36.83 ],
    [ 66.04,  7.62 ],
    [ 66.04, 50.80 ],
];

// USB cutout (front edge, long side where the USB port is)
USB_W   = 14.0;
USB_H   = 10.0;
USB_X   = 11.0;   // from left edge of board

// ── derived ──────────────────────────────────────────────────────
OUTER_W = PCB_W + 2 * (WALL + GAP);
OUTER_D = PCB_D + 2 * (WALL + GAP);
TIER_H  = FLOOR + COMP_H_BOT + PCB_T + COMP_H;

// ── helpers ──────────────────────────────────────────────────────
module m3_hole(h) {
    cylinder(d = STANDOFF_ID, h = h + 0.1, $fn = 20);
}

module standoff_post(h) {
    difference() {
        cylinder(d = STANDOFF_OD, h = h, $fn = 24);
        m3_hole(h);
    }
}

// ── single board tray ────────────────────────────────────────────
module board_tray(usb_cutout = true) {
    // outer shell
    difference() {
        // shell
        cube([OUTER_W, OUTER_D, TIER_H]);

        // hollow interior
        translate([WALL, WALL, FLOOR])
            cube([OUTER_W - 2*WALL, OUTER_D - 2*WALL, TIER_H]);

        // USB cutout on the front face
        if (usb_cutout)
            translate([WALL + GAP + USB_X, -0.1, FLOOR + COMP_H_BOT + PCB_T])
                cube([USB_W, WALL + 0.2, USB_H]);

        // standoff through-holes
        for (h = HOLES)
            translate([WALL + GAP + h[0], WALL + GAP + h[1], -0.1])
                m3_hole(FLOOR + 0.2);
    }

    // standoff posts inside (carry the board)
    for (h = HOLES)
        translate([WALL + GAP + h[0], WALL + GAP + h[1], FLOOR])
            standoff_post(COMP_H_BOT);
}

// ── inter-tier standoff ring (print 4 of these for the mid-layer) ─
module tier_standoff() {
    difference() {
        cylinder(d = STANDOFF_OD, h = STANDOFF_H, $fn = 24);
        m3_hole(STANDOFF_H);
    }
}

// ── lid (flat plate with M3 countersunk holes) ───────────────────
module lid() {
    LID_T = WALL;
    difference() {
        cube([OUTER_W, OUTER_D, LID_T]);
        for (h = HOLES)
            translate([WALL + GAP + h[0], WALL + GAP + h[1], -0.1])
                m3_hole(LID_T + 0.2);
    }
}

// ── part selector ────────────────────────────────────────────────
// PART controls what is rendered (for per-STL export):
//   0 = tray only        (print 2)
//   1 = standoff only    (print 4)
//   2 = lid only         (optional, print 1)
//   3 = full layout      (all parts arranged for a single print)
PART = 3;

if (PART == 0) board_tray(usb_cutout = true);

else if (PART == 1) tier_standoff();

else if (PART == 2) lid();

else {
    // Full layout — two trays + 4 standoffs in a flat arrangement
    board_tray(usb_cutout = true);
    translate([0, OUTER_D + 8, 0])
        board_tray(usb_cutout = true);
    for (i = [0:3])
        translate([OUTER_W + 8 + (i % 2) * (STANDOFF_OD + 4),
                   (i / 2) * (STANDOFF_OD + 4), 0])
            tier_standoff();
}
