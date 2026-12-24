using System.Drawing;
// Every word in the cockpit. Numbers are the controls as `meshtool interior baked panels <dir>` draws them.
static partial class Interior
{
    static readonly Color Lt = Panel.White, Dm = Panel.Dim, Am = Panel.Amber, Wn = Panel.Warn, Bk = Panel.Black, Yl = Color.FromArgb(214, 170, 34), Pl = Color.FromArgb(24, 25, 27), Al = Color.FromArgb(150, 152, 150);
    public static void Letter()
    {
        foreach (var p in panels) p.Begin(); Panel P(string n) => panels.First(p => p.name == n); Parallel.Invoke(() => Dash(P("dash"), P("dashL"), P("dashR")), () => Console_(P("console")), () => Side(P("side"), P("keys")), () => Monitors(P("mon1"), P("mon2")), () => Overhead(P("overhead")), () => Backwall(P("backwall")));
        foreach (var p in panels) p.End(); Console.WriteLine($"lettering: {panels.Sum(p => p.lit.Count)} pieces of writing lit at night, {panels.Sum(p => p.missed)} without room");
    }
    static void Dash(Panel d, Panel l, Panel r)
    {
        d.Make("0-4,10,11,13-15,17,18,20-23,26,27,29,30,33", Panel.Kind.Screw); d.Make("6,8", Panel.Kind.Black); d.Make("5,7,12", Panel.Kind.Hole); d.Make("16,19", Panel.Kind.Hole); d.Make("28,31,32", Panel.Kind.Steel); d.Make("24", Panel.Kind.Plate); d.Make("34-40", Panel.Kind.Black);
        d.Text("TAIL FAN", 190, 408, 3.2f); d.Text("BRT", 107, 367, 2.1f); d.Text("SET", 363, 387, 1.8f); d.Text("SLIP", 484, 374, 2f); d.Text("WEAPONS", 470, 429, 1); 
        d.Text("AIRCRAFT  STATUS", 744, 626, 2.6f); /* under the glass: the hood hides the upper edge from the pilot */ d.Text("LIMITS\nROTOR\n94-104 %\nTORQUE\n100 %", 946, 540, 1.9f, Lt, 0, true, 21);
        // the counter and the code window are painted wheels and lamps behind glass
        d.Fill(112, 463, 251, 493, Color.FromArgb(9, 9, 10)); for (int i = 0; i < 6; i++) { float x = 121 + 21 * i; d.Fill(x, 466, x + 19, 490, i == 5 ? Color.FromArgb(190, 190, 184) : Color.FromArgb(24, 24, 25)); d.Text("041273"[i].ToString(), x + 9.5f, 478, 7.2f, i == 5 ? Bk : Lt, 0, i < 5); } d.Text("AIRFRAME HOURS", 181, 510, 2.7f);
        d.Fill(348, 421, 514, 452, Color.FromArgb(8, 8, 9)); d.Text("STORES", 431, 437, 6.2f, Am, 0, true, 70);
        d.Placard(131, 565, 302, 643, Color.FromArgb(142, 144, 142), Bk, 3.4f, "SPECIAL   N01BT\nVNE 200 KT\nNO SMOKING", 5.4f, "THUNDERBOLT");
        d.Label("28,31,32", "ARM/FLOATS|AUTO/STAB|TEST/LTS", 1.9f, "right"); d.Text("ON", 82, 583, 1.5f); d.Label("5,7,12", "PHONE|MIC|AUX", 2.1f, "below", null, 3.4f);
        l.Make("5,6,9,12", Panel.Kind.Screw); l.Make("0-4", Panel.Kind.Black, true); l.Make("7,8", Panel.Kind.Black, true); l.Make("10,11", Panel.Kind.Hole); l.Label("0-4", "PANEL|FLOOD|MAP|HOIST|RADIO", 2.1f, "below", null, .8f); l.Text("ENGINE  1", 332, 188, 2.6f); l.Label("7,8", "DIM|TEST", 2.2f, "below", null, .7f); l.Label("10,11", "TEL|EXT", 1.9f, "below", null, 3.4f); l.Text("LIGHTS", 285, 105, 1.9f);
        r.Make("0,1,6,7,8,9", Panel.Kind.Screw); r.Make("2,4,16", Panel.Kind.Hole); r.Make("3,5", Panel.Kind.Black, true); r.Make("10-15,17-19", Panel.Kind.Key); r.Text("ENGINE  2", 238, 184, 2.6f); r.Label("2,4", "HOT|CHIP", 2f, "below", null, 3.4f); r.Label("3,5", "DIM|TEST", 2.2f, "below", null, .7f); r.Text("INTERCOM", 226, 388, 2.6f); r.Label("10-15,17-19", "1|2|3|4|5|6|7|8|9", 4f, "on", Lt);
    }
    static void Console_(Panel c)
    {
        c.Make("0-35", Panel.Kind.Lens); c.Make("36-44", Panel.Kind.Black); c.Text("SYSTEMS  ADVISORY", 220, 70, 3f); for (int i = 0; i < 3; i++) c.Text("ABC"[i].ToString(), 61, 103 + 25 * i, 1.8f); for (int i = 0; i < 12; i++) c.Text((i + 1).ToString(), 75 + 25.8f * i, 173, 1.6f);
        c.Head("ELECTRICAL", 56, 384, 216, 3.1f); c.Head("FUEL  -  HYDRAULIC", 56, 384, 381, 3.1f); c.Text("AIR DATA  -  IDENT  -  TAPE", 220, 525, 2.5f);
        for (int i = 0; i < 9; i++) { var (x, y) = c.Mid(36 + i); float ky = y + (i < 6 ? 30 : 31); c.Text("OFF", x - 33, ky, 2.8f); c.Text("ON", x + 33, ky, 2.8f); c.Line(x, ky - 9, x, ky + 9, .7f); }
        c.Stripes(40, 756, 200, 768, 3, Yl, Bk);
    }
    static void Side(Panel s, Panel k)
    {
        s.Make("0-6,8-12,31-33,35", Panel.Kind.Black, true); s.Make("7", Panel.Kind.Red); s.Make("13,15", Panel.Kind.Hole); s.Make("14,16,18,34", Panel.Kind.Black, true); s.Make("17,19-22,30", Panel.Kind.Lens); s.Make("23-25,27-29", Panel.Kind.Black, true); s.Make("26,36", Panel.Kind.Key);
        s.Text("SURVEILLANCE", 420, 218, 3.6f); s.Label("0-6,8-12", "HOIST|SEARCH/LIGHT|SMOKE|FLARE|MIC L|MIC R|FILTER|GAIN|SQUELCH|THERMAL|ZOOM|FOCUS", 2.3f, "below", null, 1f); s.Text("MASTER", 367, 559, 2.3f); s.Text("ARM", 367, 484, 2f, Wn); foreach (int i in new[] { 10, 11, 12 }) s.Dial(i.ToString(), 7); s.Head("CAMERA", 346, 540, 577, 2.6f, false); s.Text("HUSH", 516, 180, 2.4f, Dm);
        s.Fill(353, 706, 490, 737, Color.FromArgb(8, 14, 9)); s.Text("243.000", 421, 722, 8f, Color.FromArgb(96, 235, 120), 0, true, 60); s.Fill(353, 755, 471, 787, Color.FromArgb(8, 14, 9)); s.Text("121.500", 412, 771, 7.4f, Color.FromArgb(96, 235, 120), 0, true, 52);
        s.Dial("14", 11); s.Text("TUNE", 547, 794, 2.4f); s.Text("ACT", 516, 712, 2.2f, Lt, -1, true, 9); s.Label("16,18", "VOL|SQL", 2.1f, "below", null, .7f); s.Text("COMM", 505, 700, 2.4f); s.Label("19-21", "TX|RX|GD", 1.7f, "above", null, .8f);
        for (int i = 0; i < 12; i++) s.Text("123456789*0#"[i].ToString(), 412 + 29.3f * (i % 3), 889.5f + 35.3f * (i / 3), 4.4f); s.Label("25,29", "CLR|ENT", 2f, "below", null, .7f); s.Label("23,24,27,28", "UHF|VHF|HF|FM", 1.8f, "below", null, .6f); s.Text("DATA ENTRY", 442, 858, 2.2f);
        s.Text("SEAT", 380, 1137, 2.2f); s.Label("31-35", "FWD|AFT|LAMP|MIC|STOW", 2.1f, "below", null, .8f);
        string Join(string row) => string.Join("|", row.Split(' ')); k.Make("0-73", Panel.Kind.Key); void Keys(string ids, string row, float cap) => k.Label(ids, Join(row).Replace('_', ' '), cap, "on");
        Keys("0-12", "ESC F1 F2 F3 F4 F5 F6 F7 F8 PLATE NAME ZONE FILE", 3f); Keys("13-25", "` 1 2 3 4 5 6 7 8 9 0 - =", 4.2f); Keys("26,27,40,54,66", "BACK TAB CAPS SHIFT SHIFT", 2.8f); { var (ex, ey) = k.Mid(53); k.Text("ENTER", ex + 14.5f, ey, 2.8f, null, 0, true, 14, 0, grow: false); } /* the key is a hook: its name stands on the long side */ Keys("28-39", "Q W E R T Y U I O P [ ]", 4.2f); Keys("41-52", "A S D F G H J K L ; ' \\", 4.2f); Keys("55-65", "Z X C V B N M , . ? UP", 4.2f); Keys("67-73", "CTRL ALT CODE CODE LT DN RT", 2.8f); k.Text("CITY DATA NETWORK", 420, 95, 2.8f); k.Text("TERMINAL 2", 730, 95, 2.4f, Dm);
    }
    static void Monitors(Panel a, Panel b)
    {
        a.Make("0-3", Panel.Kind.Hole); a.Make("4-19", Panel.Kind.Black); a.Make("21,22,26-28", Panel.Kind.Hole); a.Make("23", Panel.Kind.Red); a.Make("24,25,29,30", Panel.Kind.Screw);
        string[] h = { "TAPE", "RADIO", "AUDIO", "POWER" }; for (int i = 0; i < 4; i++) a.Text(h[i], 327 + 207.3f * i, 121, 2.4f); a.Label("4-19", "PLAY|REC|REW|STOP|CH 1|CH 2|CH 3|GD|LOW|MID|HIGH|FLT|BUS A|BUS B|INV|TEST", 2f, "below", null, 1f);
        a.Text("SURVEILLANCE  STATION  1", 635, 350, 4.2f); a.Line(200, 350, 400, 350, .5f); a.Line(870, 350, 1072, 350, .5f); a.Text("NOSE CAMERA", 552, 401, 3.2f); a.Text("JACKS", 965, 432, 2.4f); a.Label("21,22,26-28", "L|R|1|2|3", 2.4f, "below", null, 1.8f); a.Text("KILL", 1010, 490, 1.9f, Wn);
        a.Fill(915, 590, 1015, 690, Color.FromArgb(16, 16, 17), 1); a.Frame(915, 590, 1015, 690, .4f, Dm, 1); a.Text("VIDEO\nCASSETTE", 965, 622, 3.2f, Lt, 0, true, 42); a.Text("3/4 INCH  60 MIN", 965, 664, 2.6f, Dm, 0, false, 42); a.Stripes(915, 704, 1015, 716, 3, Yl, Bk); a.Text("INSERT THIS WAY UP", 965, 734, 2f, Lt, 0, true, 46); a.Placard(912, 760, 1018, 872, Color.FromArgb(196, 196, 186), Bk, 3.5f, "ERASE NOTHING.\nLOG EVERY TAPE.\nSEAL THE CASE.", 5, "EVIDENCE");
        a.Text("CONTRAST      BRIGHT", 762, 915, 2.2f); a.Text("POWER", 340, 919, 2.2f);
        b.Text("DATA  TERMINAL  2", 430, 598, 4f); b.Text("CITY OF LOS ANGELES", 640, 598, 1.9f, Dm); b.Text("PWR", 176, 598, 2.2f); b.Fill(152, 594, 160, 602, Color.FromArgb(60, 210, 90), 1);
    }
    static void Overhead(Panel o)
    {
        const float q = 1.087f; o.spin = 180; o.Make("0", Panel.Kind.Red); o.Make("1-6,8,9,19,20", Panel.Kind.Black, true); o.Make("10-13,15-18,21-24", Panel.Kind.Steel); o.Make("14,28,29,33,34,72", Panel.Kind.Black, true); o.Make("25", Panel.Kind.Hole); o.Make("35", Panel.Kind.Black); o.Make("36", Panel.Kind.Red); o.Make("37,47,57,67", Panel.Kind.Hole); o.Make("68-71", Panel.Kind.Black, true); o.Make("73", Panel.Kind.Steel); o.Make("74-87", Panel.Kind.Black);
        void T(string s, float x, float y, float cap, Color? c = null, float w = 0, bool light = true) => o.Text(s, x * q, y * q, cap, c, 0, light, w);
        T("CABIN  -  LIGHTS", 270, 441, 4f); o.Label("1-6,8,9,19,20", "WIPER|DEFOG|VENT|HEAT|PITOT HEAT|ICE DETECT|DOME|PANEL|CONSOLE|MAP", 3f, "below", null, 1.8f); o.Dial("1-6,8,9,19,20", 7, -120, 120, 1.2f, 1.8f);
        T("ENG 1", 478, 662, 3.4f); T("ENG 2", 570, 662, 3.4f); T("FUEL SHUTOFF", 524, 686, 3.2f, Wn); T("X-FEED", 692, 634, 3.2f); T("ROTOR BRAKE", 886, 770, 3.2f, Wn, 62); o.Stripes(818 * q, 784 * q, 954 * q, 794 * q, 4, Yl, Bk); T("PULL AFT TO SHUT", 524, 710, 2.4f, Dm); T("ROTOR BELOW 40 %", 735, 740, 2.4f, Dm);
        T("POWER", 612, 850, 3.2f); o.Label("10-13,15-18,21-24", "BATT|GEN 1|GEN 2|EXT|PUMP 1|PUMP 2|INV 1|INV 2|HYD A|HYD B|STAB|TRIM", 2.6f, "left", null, 1f); T("INTERIOR LIGHTS", 870, 972, 2.4f); o.Dial("14", 11, -135, 135, 1.2f, 2f); T("LAMP TEST", 870, 1066, 2.4f); T("UP IS ON", 612, 1070, 2.4f, Dm);
        o.Label("28,33,29,34", "VOLTS|TEST|AC AMPS|DC AMPS", 2.6f, "below", null, 1.2f); T("ELECTRICAL", 640, 1180, 3f); T("BUS TIE", 232, 1158, 2f); T("LOADS", 393, 1150, 2.4f); T("PRESS\nTO TALK", 316, 1500, 2.3f); T("SPEAKER", 236, 1410, 2.6f); 
        o.Placard(400 * q, 1405 * q, 930 * q, 1530 * q, Color.FromArgb(26, 27, 29), Lt, 6f, "NO CIRCUIT IS TO BE RESET\nMORE THAN ONCE IN FLIGHT", 8, "CAUTION");
        o.Head("ANNUNCIATORS", 266 * q, 884 * q, 1573 * q, 3.4f); foreach (var (id, t) in new[] { (37, "AC"), (47, "DC"), (57, "TEST"), (67, "DIM") }) o.Label(id.ToString(), t, 2.4f, "right", null, 1f);
        T("AUDIO", 380, 1900, 3f); o.Label("68-71", "ICS|UHF|VHF|GUARD", 2.8f, "below", null, 1.2f); o.Dial("68-71", 7, -120, 120, 1f, 1.5f); T("MASTER\nVOLUME", 669, 2028, 2.8f); o.Dial("72", 11, -135, 135, 1.2f, 2f);
        o.Placard(262 * q, 2022 * q, 576 * q, 2198 * q, Color.FromArgb(198, 198, 188), Bk, 5.4f, "1  BATTERY ON         5  ENGINE 1 START\n2  FUEL VALVES OPEN   6  ENGINE 2 START\n3  PUMPS ON           7  GENERATORS ON\n4  ROTOR BRAKE OFF    8  WARNINGS OUT", 7, "BEFORE FLIGHT"); T("SPARE", 669, 2100, 2.6f, Dm); o.Placard(612 * q, 2130 * q, 728 * q, 2330 * q, Color.FromArgb(150, 30, 24), Lt, 5f, "PULL PIN.\nAIM LOW.\nBOTTLE IS\nBEHIND THE\nLEFT SEAT.", 8, "FIRE");
        o.Label("74-87", "DOOR L|LAND LT|SEARCH|STROBE|DOOR R|HOIST|CARGO|WINCH|SMOKE|FLOATS|SIREN|SPKR|MIC L|MIC R", 2.2f, "below", null, .6f);
    }
    static void Backwall(Panel w)
    {
        w.Make("0-3,30,31,39-42,97-104,140-143,157,158,161,162,173-176,209-212", Panel.Kind.Screw); w.Make("4-9", Panel.Kind.Plate); w.Make("24-29", Panel.Kind.Lens); w.Make("153-156,163-166,168-172,179-182,195,196,202-208", Panel.Kind.Steel); w.Make("177,178,159,160", Panel.Kind.Lens); w.Make("167,199-201", Panel.Kind.Black); w.Make("151,152", Panel.Kind.Black, true); w.Make("190-194,197,198", Panel.Kind.Black, true); w.Make("7", Panel.Kind.Red); w.Make("52,59,96,82", Panel.Kind.Red);
        void L(string ids, string t) => w.Label(ids, t, 2.7f, "below", null, 1.5f); void H(string t, float x0, float x1, float y) => w.Head(t, x0, x1, y, 3.4f); void R(string ids, string t) { foreach (var (i, s) in ids.Split(',').SelectMany(q => { var e = q.Split('-').Select(int.Parse).ToArray(); return Enumerable.Range(e[0], e[^1] - e[0] + 1); }).Zip(t.Split('|'))) if (s != "") w.Text(s, w.Mid(i).x, w.Mid(i).y, 2.6f, Lt, 0, true, 8); }
        H("MAIN FUSES", 428, 776, 60); L("4-9", "BUS A|BUS B|ESS BUS|BATT|INV 1|INV 2"); L("24-29", "100|100|60|200|35|35"); w.Text("AMPERES", 601, 268, 2.6f);
        H("28 V DC  BUS A", 850, 1196, 72); L("10-16", "PUMP 1|PUMP 2|START 1|START 2|IGN 1|IGN 2|FIRE DET"); L("17-23", "HYD A|HYD B|FLOATS|FLAPS|FAN|TRIM|STAB"); L("32-38", "GEAR|BRAKE|WIPER|DEFOG|PITOT 1|PITOT 2|ICE DET"); H("28 V DC  BUS B", 850, 1196, 348); L("50-55", "UHF|VHF||ICS|IFF|NAV".Replace("||", "|GUARD|").Replace("|IFF|NAV", "|IFF|NAV")); L("62-68", "CAMERA|THERMAL|FILTER|TAPE 1|TAPE 2|MIC L|MIC R"); L("76-82", "TERMINAL|KEYS|LINK|PRINTER|DISPLAY 1|DISPLAY 2|SPARE"); L("90-96", "TURRET|GUN FEED|SIGHT|STORES 1|STORES 2|FLARE|JETTISON");
        H("115 V AC", 428, 776, 344); L("43-49", "GYRO 1|GYRO 2|HORIZON|COMPASS|AIR DATA|RADAR ALT|TRANSP"); L("56-61", "PH A|PH B|PH C|HEAT|VENT|FAN AC"); L("69-75", "PANEL LT|FLOOD LT|DOME LT|MAP LT|STROBE|NAV LT|LANDING"); L("83-89", "SEARCH|HOIST|WINCH|SMOKE|SIREN|SPEAKER|SPARE");
        H("SYSTEM STATUS", 428, 776, 758); w.Text("PRESS ANY TILE TO TEST", 601, 921, 2.4f, Dm); H("ENGINE  -  ROTOR", 850, 1196, 768); L("112-118", "OIL 1|OIL 2|CHIP 1|CHIP 2|TORQ 1|TORQ 2|RPM"); L("133-139", "TEMP 1|TEMP 2|BLEED|INLET|GOV 1|GOV 2|DROOP"); L("144-150", "GBOX|MAST|HEAD|SPINE|TAIL|DUCT|SPARE");
        w.Text("GROUND SERVICE", 526, 986, 3f); L("153-156", "PUMP A|PUMP B|VENT|PURGE"); L("163-166", "TEST|DRAIN|FILL|LOCK"); w.Label("151,152", "GAIN|ZERO", 2.4f, "below", null, 1); w.Label("159,160", "GO|NO GO", 2.3f, "below", null, 1); w.Dial("167", 11, -135, 135, 1.2f, 2f); w.Text("SELECT", 712, 1166, 2.7f);
        w.Text("MISSION SYSTEMS", 960, 1092, 3.2f); L("169-172,168", "HUSH|BLOWER|BAFFLE|INTAKE|AUTO"); L("180-182,179", "MIC L|MIC R|BOOM|MIX"); L("190-194", "BASS|TREBLE|GATE|DELAY|LEVEL"); L("197,198", "LOOP|MARK"); L("199-201", "POWER|RECORD|STANDBY"); L("204-208", "TAPE A|TAPE B|COPY|ERASE|LINK"); w.Text("ERASE NEEDS TWO KEYS", 1022, 1530, 2.5f, Am);
        H("SPARES", 428, 776, 1238); L("183-189", "1|2|3|5|10|15|20"); L("195,196,202,203", "HEAT|COOL|HIGH|LOW"); w.Placard(424, 1330, 648, 1516, Color.FromArgb(186, 146, 34), Bk, 5f, "400 VOLTS INSIDE.\nPULL THE BATTERY\nBEFORE OPENING.", 9, "DANGER");
    }
}
