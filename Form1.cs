using Microsoft.FlightSimulator.SimConnect;
using System;
// using System.Collections.Generic; // removed: probe helper no longer needed
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MSFS_AP_Panel
{
    public partial class Form1 : Form
    {

        // Constant for the Windows message loop (SimConnect communication)
        private const int WM_USER_SIMCONNECT = 0x0402;

        private SimConnect? simconnect = null;
        // Edit lock: true while the user is editing txtAltSoll until Enter is pressed
        private bool isEditingAltSoll = false;
        // Edit lock for txtVS (VS target)
        private bool isEditingVS = false;
        // Edit lock for txtHDGSoll (HDG target)
        private bool isEditingHdgSoll = false;
        // Edit lock for txtNav1 (NAV1 frequency)
        // Currently not needed by the UI flow, but kept for consistency
        private bool isEditingNav1 = false;
        // Current APR state (true = APPROACH ON)
        private bool isAprOn = false;
        // Current ALT state (true = ALT ON)
        private bool isAltOn = false;
        // Current HDG state (true = HDG Hold ON)
        private bool isHdgOn = false;
        // Last known VS target
        private int lastVsSollInt = 0;
        // Last known target value (integer, feet)
        private int lastAltTargetInt = 0;
        // Last known HDG target value (integer, degrees)
        private int lastHdgTargetInt = 0;
        // Last known NAV1 frequency (display text)
        private string lastNav1Text = string.Empty;
        // SimConnect data definitions / requests
        private enum DEFINITIONS : uint { AP_STATE = 0, ALTITUDE = 1, ALT_TARGET = 2, VERTICAL_SPEED = 3, VERT_HOLD = 4, ALT_LOCK = 5, HEADING = 6, HEADING_LOCK = 7, HEADING_TARGET = 8, APPROACH_ACTIVE = 9, NAV1_FREQUENCY = 10, AIRSPEED = 11 }
        // Use only the CHANGED subscription; ONCE logic removed
        private enum DATA_REQUESTS : uint { REQUEST_AP_STATE_CHANGED = 0, REQUEST_ALTITUDE = 1, REQUEST_ALT_TARGET = 2, REQUEST_VERTICAL_SPEED = 3, REQUEST_VERT_HOLD = 4, REQUEST_ALT_LOCK = 5, REQUEST_HEADING = 6, REQUEST_HEADING_LOCK = 7, REQUEST_HEADING_TARGET = 8, REQUEST_APPROACH = 9, REQUEST_NAV1 = 10, REQUEST_AIRSPEED = 11 }
        private enum CLIENT_EVENTS : uint { AP_MASTER = 0, AP_PANEL_ALTITUDE_SET = 1, AP_PANEL_VS_SET = 2, AP_PANEL_HEADING_HOLD = 3, AP_APR_HOLD = 4, NAV1_RADIO_SET = 5 }

        // Define notification groups (for mapping/transmit)
        private enum NOTIFICATION_GROUPS : uint { GROUP0 = 0 }

        private static class SimVarNames
        {
            // SimVar names
            public const string AUTOPILOT_MASTER = "AUTOPILOT MASTER";  //btnAutopilot => Autopilot ON/OFF
            public const string PLANE_ALTITUDE = "PLANE ALTITUDE";  //lblAltIst => Display of the current altitude
            public const string AUTOPILOT_ALTITUDE_LOCK = "AUTOPILOT ALTITUDE LOCK";  //btnALT => Display altitude hold active
            public const string AUTOPILOT_ALTITUDE_LOCK_VAR = "AUTOPILOT ALTITUDE LOCK VAR";  //txtAltSoll => Display and setting of the target altitude
            public const string VERTICAL_SPEED = "VERTICAL SPEED";  //ctrVS => Display of the current vertical speed
            public const string AUTOPILOT_VERTICAL_HOLD_VAR = "AUTOPILOT VERTICAL HOLD VAR";  //txtVS => Display and setting of the target vertical speed
            public const string PLANE_HEADING_DEGREES_TRUE = "PLANE HEADING DEGREES MAGNETIC"; // lblHDGIst => Display of heading (HDG)
            public const string AUTOPILOT_HEADING_LOCK = "AUTOPILOT HEADING LOCK"; // btnHDG => Display heading hold active
            public const string AUTOPILOT_HEADING_LOCK_DIR = "AUTOPILOT HEADING LOCK DIR"; // txtHDGSoll => Display of heading (HDG) target value
            public const string AUTOPILOT_APPROACH_ACTIVE = "AUTOPILOT APPROACH ACTIVE"; // btnAPPR => Display approach (ILS / Approach) active
            public const string NAV_ACTIVE_FREQUENCY_1 = "NAV ACTIVE FREQUENCY:1"; // txtNav1 => Display of NAV1 frequency
            public const string AIRSPEED_INDICATED = "AIRSPEED INDICATED"; // Airspeed in knots
        }

        private static class SimEventNames
        {
            // Event strings
            public const string AP_MASTER = "AP_MASTER";  // turns the autopilot on/off
            public const string AP_PANEL_ALTITUDE_SET = "AP_PANEL_ALTITUDE_SET";  // sets the target altitude (ALT) to the value of AUTOPILOT ALTITUDE LOCK VAR
            public const string AP_PANEL_VS_SET = "AP_PANEL_VS_SET"; // turns VS hold on/off (1/0)
            public const string AP_PANEL_HEADING_HOLD = "AP_PANEL_HEADING_HOLD"; // turns heading (HDG) hold on/off
            public const string AP_APR_HOLD = "AP_APR_HOLD"; // turns the automatic approach (ILS system) ON/OFF
            public const string NAV1_RADIO_SET = "NAV1_RADIO_SET"; // sets the receive frequency of the ILS automatic approach (ILS system)
        }

        public Form1()
        {
            InitializeComponent();
            // Always keep the window on top
            this.TopMost = true;
            // Set default start text (label from the designer)
            lblStatus.Text = "Start...";
            TryConnect();
        }

        private void TryConnect()
        {
            try
            {
                UpdateStatus("TryConnect: start", System.Drawing.Color.Blue);

                // Connect to MSFS (uses the window handle)
                simconnect = new SimConnect("MSFS_AP_Panel", this.Handle, WM_USER_SIMCONNECT, null, 0);
                UpdateStatus("SimConnect: message receiver created", System.Drawing.Color.DarkGreen);

                // Register event handlers
                simconnect.OnRecvOpen += Simconnect_OnRecvOpen;
                simconnect.OnRecvQuit += Simconnect_OnRecvQuit;
                simconnect.OnRecvException += Simconnect_OnRecvException;
                // Receives data messages (bytype)
                simconnect.OnRecvSimobjectDataBytype += Simconnect_OnRecvSimobjectDataBytype;
                // Some requests deliver SIMOBJECT_DATA (not BYTYPE) - register both handlers
                simconnect.OnRecvSimobjectData += Simconnect_OnRecvSimobjectData;
                UpdateStatus("SimConnect: event handlers registered", System.Drawing.Color.DarkGreen);

                // Inform the user
                UpdateStatus("Connected: waiting for SimConnect events...", System.Drawing.Color.DarkGreen);
            }
            catch (COMException)
            {
                // MSFS is not running: panel shows a notice and closes cleanly after the MessageBox dialog is dismissed
                MessageBox.Show("MSFS is not running. Please start MSFS first, then open the panel.", "MSFS not found", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Debug.WriteLine($"{DateTime.Now:O} [Status] MSFS is not running. Please start MSFS first, then open the panel.");
                // Close the form after the message box — ensure Close runs on the UI thread after constructor completes
                this.BeginInvoke((Action)(() => { this.Close(); }));
                return;
            }
            catch (Exception ex)
            {
                // Make all other errors visible
                UpdateStatus("Error while connecting: " + ex.Message, System.Drawing.Color.Red);
            }
        }

        // txtNav1 handlers
        private void TxtNav1_Enter(object? sender, EventArgs e)
        {
            if (sender is TextBox tb && tb.Name == "txtNav1")
            {
                isEditingNav1 = true;
                Debug.WriteLine($"{DateTime.Now:O} [Debug] User starts editing txtNav1");
            }
        }

        private void TxtNav1_KeyDown(object? sender, KeyEventArgs e)
        {
            try
            {
                if (sender is TextBox typing) MarkEditingOnTyping(typing, e);
                if (e.KeyCode == Keys.Escape)
                {
                    e.SuppressKeyPress = true;
                    isEditingNav1 = false;
                    txtNav1.Text = lastNav1Text;
                    return;
                }
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    if (sender is TextBox tb)
                    {
                        isEditingNav1 = false;
                        Debug.WriteLine($"{DateTime.Now:O} [Debug] User finishes editing txtNav1 with Enter");

                        // Parse input value and send NAV1_RADIO_SET
                        try
                        {
                            var sc = simconnect;
                            if (sc == null)
                            {
                                UpdateStatus("SimConnect not connected", System.Drawing.Color.Orange);
                                return;
                            }

                            string text = tb.Text?.Trim() ?? string.Empty;
                            // Expected formats like "110.30" or "110,30". NAV1_RADIO_SET expects the frequency as BCD16
                            // without the leading "1" (110.30 -> 0x1030, 108.10 -> 0x0810).
                            // Accepts input with or without a separator; for a format without a separator (e.g. 11030)
                            //   the last two digits are interpreted as decimal places.
                            string cleaned = string.Empty;
                            foreach (char c in text)
                            {
                                if (char.IsDigit(c)) cleaned += c;
                                else if (c == '.' || c == ',') cleaned += '.';
                            }

                            int mhz = 0;
                            int frac = 0;
                            if (cleaned.Contains('.'))
                            {
                                var parts = cleaned.Split('.', 2);
                                _ = int.TryParse(parts[0], out mhz);
                                // Use up to two digits of the fractional part
                                string fracPart = parts.Length > 1 ? parts[1] : "";
                                if (fracPart.Length == 1) fracPart += "0"; // e.g. .3 -> 30
                                if (fracPart.Length > 2) fracPart = fracPart[..2];
                                _ = int.TryParse(fracPart, out frac);
                            }
                            else
                            {
                                // No dot: the last two digits are the decimal places
                                string digits = string.Empty;
                                foreach (char c in cleaned)
                                    if (char.IsDigit(c)) digits += c;
                                if (digits.Length <= 2)
                                {
                                    // Invalid format
                                    UpdateStatus("Invalid NAV1 value", System.Drawing.Color.Orange);
                                    txtNav1.Text = lastNav1Text;
                                    return;
                                }
                                int all = int.Parse(digits);
                                frac = all % 100;
                                mhz = all / 100;
                            }

                            // NAV-Band 108.00 - 117.95 MHz
                            if (mhz < 108 || mhz > 117 || frac > 95)
                            {
                                UpdateStatus("NAV1 frequency outside 108.00 - 117.95", System.Drawing.Color.Orange);
                                txtNav1.Text = lastNav1Text;
                                return;
                            }

                            // BCD16: tens/units of the MHz (without the leading 1) and decimal places
                            int mhzRest = mhz - 100;
                            int param = (((mhzRest / 10) << 4 | (mhzRest % 10)) << 8) | ((frac / 10) << 4) | (frac % 10);

                            Debug.WriteLine($"{DateTime.Now:O} [Status] Send Event NAV1_RADIO_SET param=0x{param:X4} ({param}) for input '{text}'");
                            SendEvent(sc, CLIENT_EVENTS.NAV1_RADIO_SET, (uint)param);
                        }
                        catch (Exception ex)
                        {
                            UpdateStatus("Error while sending the NAV1 value: " + ex.Message, System.Drawing.Color.Red);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                UpdateStatus("TxtNav1_KeyDown: " + ex.Message, System.Drawing.Color.Orange);
            }
        }

        // Establish connections
        private void Simconnect_OnRecvOpen(SimConnect sender, SIMCONNECT_RECV_OPEN data)
        {
            // If SimConnect reports here, we are connected
            UpdateStatus("Connected to MSFS 2024", System.Drawing.Color.DarkGreen);

            // --------------- Autopilot state ----------------
            // Initial autopilot state unknown -> set to off
            UpdateAutopilotIndicator(false);
            Debug.WriteLine($"{DateTime.Now:O} [Status] Set btnAutopilot initial false");
            try
            {
                // Register data definition for AUTOPILOT MASTER
                Debug.Assert(simconnect != null, "SimConnect is set in OnRecvOpen");
                {
                    // Register autopilot status with "AUTOPILOT MASTER"
                    try
                    {
                        simconnect!.AddToDataDefinition(
                            DEFINITIONS.AP_STATE,
                            SimVarNames.AUTOPILOT_MASTER,
                            "Bool",
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATATYPE.INT32,
                            0.0f,
                            SimConnect.SIMCONNECT_UNUSED);
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error in AddToDataDefinition: " + ex.Message, System.Drawing.Color.Red);
                    }

                    // Register autopilot status managed struct layout
                    try
                    {
                        simconnect!.RegisterDataDefineStruct<int>(DEFINITIONS.AP_STATE);
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error in RegisterDataDefineStruct: " + ex.Message, System.Drawing.Color.Red);
                    }

                    // Subscribe to autopilot changes
                    try
                    {
                        simconnect!.RequestDataOnSimObject(
                            DATA_REQUESTS.REQUEST_AP_STATE_CHANGED,
                            DEFINITIONS.AP_STATE,
                            SimConnect.SIMCONNECT_OBJECT_ID_USER,
                                        Microsoft.FlightSimulator.SimConnect.SIMCONNECT_PERIOD.SIM_FRAME,
                                        Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATA_REQUEST_FLAG.CHANGED,
                            0u,
                            0u,
                            SimConnect.SIMCONNECT_UNUSED);
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error in RequestDataOnSimObject(CHANGED): " + ex.Message, System.Drawing.Color.Red);
                    }

                    // Map client events for autopilot control to simulator events
                    try
                    {
                        // Only map events that have no SimVar equivalent; sent via GROUPID_IS_PRIORITY
                        // (no notification group, so cockpit inputs are not masked)
                        simconnect!.MapClientEventToSimEvent((Enum)CLIENT_EVENTS.AP_MASTER, SimEventNames.AP_MASTER);
                        simconnect!.MapClientEventToSimEvent((Enum)CLIENT_EVENTS.AP_PANEL_ALTITUDE_SET, SimEventNames.AP_PANEL_ALTITUDE_SET);
                        simconnect!.MapClientEventToSimEvent((Enum)CLIENT_EVENTS.AP_PANEL_VS_SET, SimEventNames.AP_PANEL_VS_SET);
                        simconnect!.MapClientEventToSimEvent((Enum)CLIENT_EVENTS.AP_PANEL_HEADING_HOLD, SimEventNames.AP_PANEL_HEADING_HOLD);
                        simconnect!.MapClientEventToSimEvent((Enum)CLIENT_EVENTS.AP_APR_HOLD, SimEventNames.AP_APR_HOLD);
                        simconnect!.MapClientEventToSimEvent((Enum)CLIENT_EVENTS.NAV1_RADIO_SET, SimEventNames.NAV1_RADIO_SET);
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error mapping client events: " + ex.Message, System.Drawing.Color.Red);
                    }

                    // Register data definition for altitude (PLANE ALTITUDE) and CHANGED subscription
                    try
                    {
                        simconnect!.AddToDataDefinition(
                            DEFINITIONS.ALTITUDE,
                            SimVarNames.PLANE_ALTITUDE,
                            "Feet",
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATATYPE.FLOAT64,
                            0.0f,
                            SimConnect.SIMCONNECT_UNUSED);

                        simconnect!.RegisterDataDefineStruct<AltitudeStruct>(DEFINITIONS.ALTITUDE);

                        // Subscribe to altitude changes (CHANGED -> delivers only changes)
                        simconnect!.RequestDataOnSimObject(
                            DATA_REQUESTS.REQUEST_ALTITUDE,
                            DEFINITIONS.ALTITUDE,
                            SimConnect.SIMCONNECT_OBJECT_ID_USER,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_PERIOD.SIM_FRAME,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATA_REQUEST_FLAG.CHANGED,
                            0u,
                            0u,
                            SimConnect.SIMCONNECT_UNUSED);
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error in altitude definition/request: " + ex.Message, System.Drawing.Color.Orange);
                    }

                    // Register data definition for autopilot target altitude and CHANGED subscription
                    try
                    {
                        simconnect!.AddToDataDefinition(
                            DEFINITIONS.ALT_TARGET,
                            SimVarNames.AUTOPILOT_ALTITUDE_LOCK_VAR,
                            "Feet",
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATATYPE.FLOAT64,
                            0.0f,
                            SimConnect.SIMCONNECT_UNUSED);

                        // Register as plain double (no custom struct)
                        simconnect!.RegisterDataDefineStruct<double>(DEFINITIONS.ALT_TARGET);

                        simconnect!.RequestDataOnSimObject(
                            DATA_REQUESTS.REQUEST_ALT_TARGET,
                            DEFINITIONS.ALT_TARGET,
                            SimConnect.SIMCONNECT_OBJECT_ID_USER,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_PERIOD.SIM_FRAME,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATA_REQUEST_FLAG.CHANGED,
                            0u,
                            0u,
                            SimConnect.SIMCONNECT_UNUSED);
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error in AltTarget definition/request: " + ex.Message, System.Drawing.Color.Orange);
                    }

                    // Register data definition for AUTOPILOT ALTITUDE LOCK (ON/OFF) and CHANGED subscription
                    try
                    {
                        simconnect!.AddToDataDefinition(
                            DEFINITIONS.ALT_LOCK,
                            SimVarNames.AUTOPILOT_ALTITUDE_LOCK,
                            "Bool",
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATATYPE.INT32,
                            0.0f,
                            SimConnect.SIMCONNECT_UNUSED);

                        // Bool is delivered as INT32 -> register as int
                        simconnect!.RegisterDataDefineStruct<int>(DEFINITIONS.ALT_LOCK);

                        simconnect!.RequestDataOnSimObject(
                            DATA_REQUESTS.REQUEST_ALT_LOCK,
                            DEFINITIONS.ALT_LOCK,
                            SimConnect.SIMCONNECT_OBJECT_ID_USER,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_PERIOD.SIM_FRAME,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATA_REQUEST_FLAG.CHANGED,
                            0u,
                            0u,
                            SimConnect.SIMCONNECT_UNUSED);
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error in AltLock definition/request: " + ex.Message, System.Drawing.Color.Orange);
                    }

                    // Register data definition for vertical speed (current value) and CHANGED subscription
                    try
                    {
                        simconnect!.AddToDataDefinition(
                            DEFINITIONS.VERTICAL_SPEED,
                            SimVarNames.VERTICAL_SPEED,
                            "Feet per minute",
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATATYPE.FLOAT64,
                            0.0f,
                            SimConnect.SIMCONNECT_UNUSED);

                        simconnect!.RegisterDataDefineStruct<double>(DEFINITIONS.VERTICAL_SPEED);

                        simconnect!.RequestDataOnSimObject(
                            DATA_REQUESTS.REQUEST_VERTICAL_SPEED,
                            DEFINITIONS.VERTICAL_SPEED,
                            SimConnect.SIMCONNECT_OBJECT_ID_USER,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_PERIOD.SIM_FRAME,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATA_REQUEST_FLAG.CHANGED,
                            0u,
                            0u,
                            SimConnect.SIMCONNECT_UNUSED);
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error in VerticalSpeed definition/request: " + ex.Message, System.Drawing.Color.Orange);
                    }

                    // Register data definition for heading and CHANGED subscription
                    try
                    {
                        simconnect!.AddToDataDefinition(
                            DEFINITIONS.HEADING,
                            SimVarNames.PLANE_HEADING_DEGREES_TRUE,
                            "Degrees",
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATATYPE.FLOAT64,
                            0.0f,
                            SimConnect.SIMCONNECT_UNUSED);

                        simconnect!.RegisterDataDefineStruct<double>(DEFINITIONS.HEADING);

                        simconnect!.RequestDataOnSimObject(
                            DATA_REQUESTS.REQUEST_HEADING,
                            DEFINITIONS.HEADING,
                            SimConnect.SIMCONNECT_OBJECT_ID_USER,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_PERIOD.SIM_FRAME,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATA_REQUEST_FLAG.CHANGED,
                            0u,
                            0u,
                            SimConnect.SIMCONNECT_UNUSED);
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error in heading definition/request: " + ex.Message, System.Drawing.Color.Orange);
                    }

                    // Register data definition for vertical speed target and CHANGED subscription
                    try
                    {
                        simconnect!.AddToDataDefinition(
                            DEFINITIONS.VERT_HOLD,
                            SimVarNames.AUTOPILOT_VERTICAL_HOLD_VAR,
                            "Feet per minute",
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATATYPE.FLOAT64,
                            0.0f,
                            SimConnect.SIMCONNECT_UNUSED);

                        simconnect!.RegisterDataDefineStruct<double>(DEFINITIONS.VERT_HOLD);

                        simconnect!.RequestDataOnSimObject(
                            DATA_REQUESTS.REQUEST_VERT_HOLD,
                            DEFINITIONS.VERT_HOLD,
                            SimConnect.SIMCONNECT_OBJECT_ID_USER,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_PERIOD.SIM_FRAME,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATA_REQUEST_FLAG.CHANGED,
                            0u,
                            0u,
                            SimConnect.SIMCONNECT_UNUSED);
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error in VertHold definition/request: " + ex.Message, System.Drawing.Color.Orange);
                    }

                    // Register data definition for AUTOPILOT HEADING LOCK (ON/OFF) and CHANGED subscription
                    try
                    {
                        simconnect!.AddToDataDefinition(
                            DEFINITIONS.HEADING_LOCK,
                            SimVarNames.AUTOPILOT_HEADING_LOCK,
                            "Bool",
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATATYPE.INT32,
                            0.0f,
                            SimConnect.SIMCONNECT_UNUSED);

                        // Bool is delivered as INT32 -> register as int
                        simconnect!.RegisterDataDefineStruct<int>(DEFINITIONS.HEADING_LOCK);

                        simconnect!.RequestDataOnSimObject(
                            DATA_REQUESTS.REQUEST_HEADING_LOCK,
                            DEFINITIONS.HEADING_LOCK,
                            SimConnect.SIMCONNECT_OBJECT_ID_USER,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_PERIOD.SIM_FRAME,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATA_REQUEST_FLAG.CHANGED,
                            0u,
                            0u,
                            SimConnect.SIMCONNECT_UNUSED);
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error in HeadingLock definition/request: " + ex.Message, System.Drawing.Color.Orange);
                    }

                    // Register data definition for AUTOPILOT HEADING LOCK DIR (target value) and CHANGED subscription
                    try
                    {
                        simconnect!.AddToDataDefinition(
                            DEFINITIONS.HEADING_TARGET,
                            SimVarNames.AUTOPILOT_HEADING_LOCK_DIR,
                            "Degrees",
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATATYPE.FLOAT64,
                            0.0f,
                            SimConnect.SIMCONNECT_UNUSED);

                        simconnect!.RegisterDataDefineStruct<double>(DEFINITIONS.HEADING_TARGET);

                        simconnect!.RequestDataOnSimObject(
                            DATA_REQUESTS.REQUEST_HEADING_TARGET,
                            DEFINITIONS.HEADING_TARGET,
                            SimConnect.SIMCONNECT_OBJECT_ID_USER,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_PERIOD.SIM_FRAME,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATA_REQUEST_FLAG.CHANGED,
                            0u,
                            0u,
                            SimConnect.SIMCONNECT_UNUSED);
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error in HeadingTarget definition/request: " + ex.Message, System.Drawing.Color.Orange);
                    }

                    // Register data definition for AUTOPILOT APPROACH ACTIVE (ON/OFF) and CHANGED subscription
                    try
                    {
                        simconnect!.AddToDataDefinition(
                            DEFINITIONS.APPROACH_ACTIVE,
                            SimVarNames.AUTOPILOT_APPROACH_ACTIVE,
                            "Bool",
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATATYPE.INT32,
                            0.0f,
                            SimConnect.SIMCONNECT_UNUSED);

                        // Bool is delivered as INT32 -> register as int
                        simconnect!.RegisterDataDefineStruct<int>(DEFINITIONS.APPROACH_ACTIVE);

                        simconnect!.RequestDataOnSimObject(
                            DATA_REQUESTS.REQUEST_APPROACH,
                            DEFINITIONS.APPROACH_ACTIVE,
                            SimConnect.SIMCONNECT_OBJECT_ID_USER,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_PERIOD.SIM_FRAME,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATA_REQUEST_FLAG.CHANGED,
                            0u,
                            0u,
                            SimConnect.SIMCONNECT_UNUSED);
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error in Approach definition/request: " + ex.Message, System.Drawing.Color.Orange);
                    }

                    // Register data definition for NAV ACTIVE FREQUENCY:1 and CHANGED subscription
                    try
                    {
                        simconnect!.AddToDataDefinition(
                            DEFINITIONS.NAV1_FREQUENCY,
                            SimVarNames.NAV_ACTIVE_FREQUENCY_1,
                            "MHz",
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATATYPE.FLOAT64,
                            0.0f,
                            SimConnect.SIMCONNECT_UNUSED);

                        simconnect!.RegisterDataDefineStruct<double>(DEFINITIONS.NAV1_FREQUENCY);

                        simconnect!.RequestDataOnSimObject(
                            DATA_REQUESTS.REQUEST_NAV1,
                            DEFINITIONS.NAV1_FREQUENCY,
                            SimConnect.SIMCONNECT_OBJECT_ID_USER,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_PERIOD.SIM_FRAME,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATA_REQUEST_FLAG.CHANGED,
                            0u,
                            0u,
                            SimConnect.SIMCONNECT_UNUSED);
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error in NAV1 definition/request: " + ex.Message, System.Drawing.Color.Orange);
                    }

                    // Register data definition for AIRSPEED_INDICATED and CHANGED subscription
                    try
                    {
                        simconnect!.AddToDataDefinition(
                            DEFINITIONS.AIRSPEED,
                            SimVarNames.AIRSPEED_INDICATED,
                            "Knots",
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATATYPE.FLOAT64,
                            0.0f,
                            SimConnect.SIMCONNECT_UNUSED);

                        simconnect!.RegisterDataDefineStruct<double>(DEFINITIONS.AIRSPEED);

                        simconnect!.RequestDataOnSimObject(
                            DATA_REQUESTS.REQUEST_AIRSPEED,
                            DEFINITIONS.AIRSPEED,
                            SimConnect.SIMCONNECT_OBJECT_ID_USER,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_PERIOD.SIM_FRAME,
                            Microsoft.FlightSimulator.SimConnect.SIMCONNECT_DATA_REQUEST_FLAG.CHANGED,
                            0u,
                            0u,
                            SimConnect.SIMCONNECT_UNUSED);
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error in Airspeed definition/request: " + ex.Message, System.Drawing.Color.Orange);
                    }

                }
            }
            catch (Exception ex)
            {
                UpdateStatus("Error in DataDefinition/request: " + ex.Message, System.Drawing.Color.Red);
            }
        }

        // Fallback handler in case data is delivered as SIMOBJECT_DATA (not BYTYPE)
        private void Simconnect_OnRecvSimobjectData(SimConnect sender, SIMCONNECT_RECV_SIMOBJECT_DATA data)
        {
            try
            {
                // dwData can also be an object[] here
                // Cast to object to allow pattern matching against different runtime types
                object? field = (object?)data.dwData;

                // Actual altitude (PLANE ALTITUDE) -> lblAltIst
                if (data.dwRequestID == (uint)DATA_REQUESTS.REQUEST_ALTITUDE)
                {
                    try
                    {
                        double altFt;

                        // Direct struct
                        if (field is AltitudeStruct alt)
                        {
                            altFt = alt.altitude;
                        }
                        // Sometimes the wrapper delivers an array with one element
                        else if (field is object[] arrAlt && arrAlt.Length > 0)
                        {
                            object v = arrAlt[0] ?? 0.0;
                            if (v is AltitudeStruct alt2)
                            {
                                altFt = alt2.altitude;
                            }
                            else if (v is double dv)
                            {
                                altFt = dv;
                            }
                            else if (v is float fv)
                            {
                                altFt = fv;
                            }
                            else if (v is IConvertible)
                            {
                                altFt = Convert.ToDouble(v);
                            }
                            else
                            {
                                UpdateStatus("Unknown altitude data type: " + (v?.GetType().FullName ?? "null"), System.Drawing.Color.Orange);
                                return;
                            }
                        }
                        // If dwData is directly a numeric value
                        else if (field is double dv2)
                        {
                            altFt = dv2;
                        }
                        else if (field is float fv2)
                        {
                            altFt = fv2;
                        }
                        else
                        {
                            UpdateStatus("Altitude response: unknown data format.", System.Drawing.Color.Orange);
                            return;
                        }

                        // Thread-safe UI update — update AltitudeTape (scale-oriented display)
                        int altInt = (int)Math.Round(altFt);
                        if (this.InvokeRequired)
                        {
                            this.BeginInvoke(() => altitudeTape.Value = altInt);
                        }
                        else
                        {
                            altitudeTape.Value = altInt;
                        }

                        // After the altitude was processed successfully, return
                        // so the following generic array‑fallback is not executed
                        // (avoids Convert.ToInt32 on an AltitudeStruct).
                        return;
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error processing altitude response: " + ex.Message, System.Drawing.Color.Orange);
                    }
                }

                // AUTOPILOT ALTITUDE LOCK VAR (target altitude) -> txtAltSoll (only when not editing)
                if (data.dwRequestID == (uint)DATA_REQUESTS.REQUEST_ALT_TARGET)
                {
                    try
                    {
                        double val;

                        if (field is object[] arrAltT && arrAltT.Length > 0)
                        {
                            object v = arrAltT[0] ?? 0.0;
                            if (v is double dv) val = dv;
                            else if (v is float fv) val = fv;
                            else if (v is IConvertible) val = Convert.ToDouble(v);
                            else { UpdateStatus("Unknown AltTarget data type: " + (v?.GetType().FullName ?? "null"), System.Drawing.Color.Orange); return; }
                        }
                        else if (field is double dv2) val = dv2;
                        else if (field is float fv2) val = fv2;
                        else { UpdateStatus("AltTarget response: unknown data format.", System.Drawing.Color.Orange); return; }

                        int intVal = (int)Math.Round(val);
                        lastAltTargetInt = intVal;

                        // Only update when the user is not currently editing
                        if (!isEditingAltSoll)
                        {
                            if (this.InvokeRequired) this.BeginInvoke(() => txtAltSoll.Text = intVal.ToString());
                            else txtAltSoll.Text = intVal.ToString();
                        }

                        return;
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error processing AltTarget response: " + ex.Message, System.Drawing.Color.Orange);
                    }
                }

                // Actual vertical speed (VERTICAL SPEED) -> ctrVS
                if (data.dwRequestID == (uint)DATA_REQUESTS.REQUEST_VERTICAL_SPEED)
                {
                    try
                    {
                        double vsVal;
                        if (field is object[] arrVs && arrVs.Length > 0)
                        {
                            object v = arrVs[0] ?? 0.0;
                            if (v is double dv)
                            {
                                vsVal = dv;
                            }
                            else if (v is float fv)
                            {
                                vsVal = fv;
                            }
                            else if (v is IConvertible)
                            {
                                vsVal = Convert.ToDouble(v);
                            }
                            else
                            {
                                UpdateStatus("Unknown VerticalSpeed data type: " + (v?.GetType().FullName ?? "null"), System.Drawing.Color.Orange);
                                return;
                            }
                        }
                        else if (field is double dv2)
                        {
                            vsVal = dv2;
                        }
                        else if (field is float fv2)
                        {
                            vsVal = fv2;
                        }
                        else
                        {
                            UpdateStatus("VerticalSpeed response: unknown data format.", System.Drawing.Color.Orange);
                            return;
                        }

                        int vsInt = (int)Math.Round(vsVal);
                        if (this.InvokeRequired)
                        {
                            this.BeginInvoke(() => { ctrVS.Value = vsInt; ctrVS.Unit = "ft/min"; });
                        }
                        else
                        {
                            ctrVS.Value = vsInt;
                            ctrVS.Unit = "ft/min";
                        }

                        return;
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error processing VerticalSpeed response: " + ex.Message, System.Drawing.Color.Orange);
                    }
                }

                // Heading (PLANE HEADING DEGREES TRUE) -> lblHDGIst
                if (data.dwRequestID == (uint)DATA_REQUESTS.REQUEST_HEADING)
                {
                    try
                    {
                        double headingVal;
                        if (field is object[] arrH && arrH.Length > 0)
                        {
                            object v = arrH[0] ?? 0.0;
                            if (v is double dv) headingVal = dv;
                            else if (v is float fv) headingVal = fv;
                            else if (v is IConvertible) headingVal = Convert.ToDouble(v);
                            else { UpdateStatus("Unknown heading data type: " + (v?.GetType().FullName ?? "null"), System.Drawing.Color.Orange); return; }
                        }
                        else if (field is double dv2) headingVal = dv2;
                        else if (field is float fv2) headingVal = fv2;
                        else { UpdateStatus("Heading response: unknown data format.", System.Drawing.Color.Orange); return; }

                        int headingInt = (int)Math.Round(headingVal) % 360;
                        if (headingInt < 0) headingInt += 360;
                        // Update the HeadingTape control (scale-oriented display).
                        if (this.InvokeRequired) this.BeginInvoke(() => headingTape.Value = headingInt);
                        else headingTape.Value = headingInt;

                        return;
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error processing heading response: " + ex.Message, System.Drawing.Color.Orange);
                    }
                }

                // Vertical target speed (VERTICAL HOLD VAR) -> txtVS (only when not editing)
                if (data.dwRequestID == (uint)DATA_REQUESTS.REQUEST_VERT_HOLD)
                {
                    try
                    {
                        double val;
                        if (field is object[] arrHold && arrHold.Length > 0)
                        {
                            object v = arrHold[0] ?? 0.0;
                            if (v is double dv) val = dv;
                            else if (v is float fv) val = fv;
                            else if (v is IConvertible) val = Convert.ToDouble(v);
                            else { UpdateStatus("Unknown VertHold data type: " + (v?.GetType().FullName ?? "null"), System.Drawing.Color.Orange); return; }
                        }
                        else if (field is double dv2) val = dv2;
                        else if (field is float fv2) val = fv2;
                        else { UpdateStatus("VertHold response: unknown data format.", System.Drawing.Color.Orange); return; }

                        int intVal = (int)Math.Round(val);
                        lastVsSollInt = intVal;

                        if (!isEditingVS)
                        {
                            if (this.InvokeRequired) this.BeginInvoke(() => txtVS.Text = intVal.ToString());
                            else txtVS.Text = intVal.ToString();
                        }

                        return;
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error processing VertHold response: " + ex.Message, System.Drawing.Color.Orange);
                    }
                }

                // AUTOPILOT ALT ON/OFF -> btnALT
                if (data.dwRequestID == (uint)DATA_REQUESTS.REQUEST_ALT_LOCK)
                {
                    try
                    {
                        int altLock;
                        if (field is object[] arrLock && arrLock.Length > 0)
                        {
                            object v = arrLock[0] ?? 0;
                            if (v is IConvertible) altLock = Convert.ToInt32(v);
                            else { UpdateStatus("Unknown AltLock data type: " + (v?.GetType().FullName ?? "null"), System.Drawing.Color.Orange); return; }
                        }
                        else if (field is IConvertible conv) altLock = Convert.ToInt32(conv);
                        else { UpdateStatus("AltLock response: unknown data format.", System.Drawing.Color.Orange); return; }

                        bool altOn = altLock != 0;
                        UpdateAltIndicator(altOn);
                        // maintain local state
                        isAltOn = altOn;
                        return;
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error processing AltLock response: " + ex.Message, System.Drawing.Color.Orange);
                    }
                }

                // AUTOPILOT HEADING LOCK (ON/OFF) -> btnHDG
                if (data.dwRequestID == (uint)DATA_REQUESTS.REQUEST_HEADING_LOCK)
                {
                    try
                    {
                        int hdgLock;
                        if (field is object[] arrLock && arrLock.Length > 0)
                        {
                            object v = arrLock[0] ?? 0;
                            if (v is IConvertible) hdgLock = Convert.ToInt32(v);
                            else { UpdateStatus("Unknown HeadingLock data type: " + (v?.GetType().FullName ?? "null"), System.Drawing.Color.Orange); return; }
                        }
                        else if (field is IConvertible conv) hdgLock = Convert.ToInt32(conv);
                        else { UpdateStatus("HeadingLock response: unknown data format.", System.Drawing.Color.Orange); return; }

                        bool hdgOn = hdgLock != 0;
                        UpdateHdgIndicator(hdgOn);
                        // maintain local state
                        isHdgOn = hdgOn;
                        return;
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error processing HeadingLock response: " + ex.Message, System.Drawing.Color.Orange);
                    }
                }

                // AUTOPILOT APPROACH ACTIVE (ON/OFF) -> btnAPPR
                if (data.dwRequestID == (uint)DATA_REQUESTS.REQUEST_APPROACH)
                {
                    try
                    {
                        int aprVal;
                        if (field is object[] arrLock && arrLock.Length > 0)
                        {
                            object v = arrLock[0] ?? 0;
                            if (v is IConvertible) aprVal = Convert.ToInt32(v);
                            else { UpdateStatus("Unknown Approach data type: " + (v?.GetType().FullName ?? "null"), System.Drawing.Color.Orange); return; }
                        }
                        else if (field is IConvertible conv) aprVal = Convert.ToInt32(conv);
                        else { UpdateStatus("Approach response: unknown data format.", System.Drawing.Color.Orange); return; }

                        bool aprOn = aprVal != 0;
                        UpdateButtonIndicator(btnAPPR, aprOn);
                        // maintain local state
                        isAprOn = aprOn;
                        return;
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error processing Approach response: " + ex.Message, System.Drawing.Color.Orange);
                    }
                }

                // NAV1 ACTIVE FREQUENCY -> txtNav1
                if (data.dwRequestID == (uint)DATA_REQUESTS.REQUEST_NAV1)
                {
                    try
                    {
                        double freqMHz;
                        if (field is object[] arrLock && arrLock.Length > 0)
                        {
                            object v = arrLock[0] ?? 0.0;
                            if (v is IConvertible) freqMHz = Convert.ToDouble(v);
                            else { UpdateStatus("Unknown NAV1 data type: " + (v?.GetType().FullName ?? "null"), System.Drawing.Color.Orange); return; }
                        }
                        else if (field is IConvertible conv) freqMHz = Convert.ToDouble(conv);
                        else { UpdateStatus("NAV1 response: unknown data format.", System.Drawing.Color.Orange); return; }

                        // Formatting: e.g. 110.300 -> "110.30"
                        string txt = freqMHz.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                        lastNav1Text = txt;
                        // Only update when the user is not currently editing txtNav1
                        if (!isEditingNav1)
                        {
                            if (this.InvokeRequired) this.BeginInvoke(() => txtNav1.Text = txt);
                            else txtNav1.Text = txt;
                        }
                        else
                        {
                            Debug.WriteLine($"{DateTime.Now:O} [Debug] txtNav1: update suppressed, user is editing");
                        }

                        return;
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error processing NAV1 response: " + ex.Message, System.Drawing.Color.Orange);
                    }
                }

                // AIRSPEED_INDICATED -> label1
                if (data.dwRequestID == (uint)DATA_REQUESTS.REQUEST_AIRSPEED)
                {
                    try
                    {
                        double tas;
                        if (field is object[] arrAirspeed && arrAirspeed.Length > 0)
                        {
                            object v = arrAirspeed[0] ?? 0.0;
                            if (v is IConvertible) tas = Convert.ToDouble(v);
                            else { UpdateStatus("Unknown Airspeed data type: " + (v?.GetType().FullName ?? "null"), System.Drawing.Color.Orange); return; }
                        }
                        else if (field is IConvertible conv) tas = Convert.ToDouble(conv);
                        else { UpdateStatus("Airspeed response: unknown data format.", System.Drawing.Color.Orange); return; }

                        // Update AirspeedTape value (thread-safe). Cache reference and use double directly.
                        double airspeedVal = Math.Round(tas, 1);
                        var tape = airspeedTape;
                        if (tape == null) return;
                        if (this.InvokeRequired)
                        {
                            this.BeginInvoke((Action)(() => tape.Value = airspeedVal));
                        }
                        else
                        {
                            tape.Value = airspeedVal;
                        }

                        return;
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error processing Airspeed response: " + ex.Message, System.Drawing.Color.Orange);
                    }
                }

                // Autopilot status (AUTOPILOT MASTER) -> btnAutopilot (only for its own request, otherwise
                // e.g. the heading data would be wrongly interpreted as AP status)
                if (data.dwRequestID == (uint)DATA_REQUESTS.REQUEST_AP_STATE_CHANGED && field is object[] arrMaster && arrMaster.Length > 0)
                {
                    // dwData can also be a boxed numeric value here (wrapper sometimes delivers arrays)
                    try
                    {
                        // If the first element is a numeric value, convert to int
                        object first = arrMaster[0];
                        if (first is IConvertible convFirst)
                        {
                            try
                            {
                                int ap_master = Convert.ToInt32(convFirst);
                                bool isOn = ap_master != 0;
                                UpdateAutopilotIndicator(isOn);
                                Debug.WriteLine($"{DateTime.Now:O} [Status] Set btnAutopilot {isOn}");
                            }
                            catch (Exception ex)
                            {
                                UpdateStatus("OnRecvSimobjectData: error in numeric conversion - " + ex.Message, System.Drawing.Color.Red);
                            }
                        }
                        else
                        {
                            // Unexpected data type (e.g. AltitudeStruct) — log and abort
                            UpdateStatus("OnRecvSimobjectData: unexpected data type in array: " + (first?.GetType().FullName ?? "null"), System.Drawing.Color.Orange);
                            return;
                        }
                    }
                    catch (Exception ex)
                    {
                        // Continue to log conversion errors explicitly
                        UpdateStatus("OnRecvSimobjectData: conversion error - " + ex.Message, System.Drawing.Color.Red);
                    }
                }

                // AUTOPILOT HEADING LOCK DIR (target value) -> txtHDGSoll (only when not editing)
                if (data.dwRequestID == (uint)DATA_REQUESTS.REQUEST_HEADING_TARGET)
                {
                    try
                    {
                        double val;
                        if (field is object[] arrHold && arrHold.Length > 0)
                        {
                            object v = arrHold[0] ?? 0.0;
                            if (v is double dv) val = dv;
                            else if (v is float fv) val = fv;
                            else if (v is IConvertible) val = Convert.ToDouble(v);
                            else { UpdateStatus("Unknown HeadingTarget data type: " + (v?.GetType().FullName ?? "null"), System.Drawing.Color.Orange); return; }
                        }
                        else if (field is double dv2) val = dv2;
                        else if (field is float fv2) val = fv2;
                        else { UpdateStatus("HeadingTarget response: unknown data format.", System.Drawing.Color.Orange); return; }

                        int intVal = (int)Math.Round(val) % 360;
                        if (intVal < 0) intVal += 360;
                        lastHdgTargetInt = intVal;

                        if (!isEditingHdgSoll)
                        {
                            if (this.InvokeRequired) this.BeginInvoke(() => txtHDGSoll.Text = intVal.ToString());
                            else txtHDGSoll.Text = intVal.ToString();
                        }

                        return;
                    }
                    catch (Exception ex)
                    {
                        UpdateStatus("Error processing HeadingTarget response: " + ex.Message, System.Drawing.Color.Orange);
                    }
                }

            }
            catch (Exception ex)
            {
                UpdateStatus($"OnRecvSimobjectData: Exception - {ex.Message}", System.Drawing.Color.Red);
            }
        }

        // Click handler: toggles approach hold via SimConnect client event
        private void BtnAPPR_Click(object sender, EventArgs e)
        {
            try
            {
                var sc = simconnect;
                if (sc == null)
                {
                    UpdateStatus("SimConnect not connected", System.Drawing.Color.Orange);
                    return;
                }

                Debug.WriteLine($"{DateTime.Now:O} [Status] Send Event AP_APR_HOLD toggle");
                SendEvent(sc, CLIENT_EVENTS.AP_APR_HOLD);
            }
            catch (Exception ex)
            {
                UpdateStatus("Error sending the AP_APR_HOLD event: " + ex.Message, System.Drawing.Color.Red);
            }
        }

        // Shared helper to update a toggle button (blue = ON)
        private static void UpdateButtonIndicator(Button btn, bool isOn)
        {
            if (btn is null) return;
            if (btn.InvokeRequired)
            {
                btn.Invoke(new Action(() => UpdateButtonIndicator(btn, isOn)));
                return;
            }

            if (isOn)
            {
                Debug.WriteLine($"{DateTime.Now:O} [Status] {btn.Name}: Set On");
                btn.BackColor = System.Drawing.Color.DodgerBlue;
                btn.ForeColor = System.Drawing.Color.White;
            }
            else
            {
                Debug.WriteLine($"{DateTime.Now:O} [Status] {btn.Name}: Set OFF");
                btn.BackColor = System.Drawing.SystemColors.Control;
                btn.ForeColor = System.Drawing.Color.Black;
            }
        }

        // Updates the display of the ALT button (blue = ON)
        private void UpdateAltIndicator(bool isOn) => UpdateButtonIndicator(btnALT, isOn);

        // Updates the display of the autopilot button (blue = ON)
        private void UpdateAutopilotIndicator(bool isOn) => UpdateButtonIndicator(btnAutopilot, isOn);

        // Updates the display of the HDG button (blue = ON)
        private void UpdateHdgIndicator(bool isOn) => UpdateButtonIndicator(btnHDG, isOn);

        // Sends a client event without a notification group (priority flag) so cockpit inputs are not masked
        private static void SendEvent(SimConnect sc, CLIENT_EVENTS ev, uint param = 0u) =>
            sc.TransmitClientEvent(SimConnect.SIMCONNECT_OBJECT_ID_USER, (Enum)ev, param, NOTIFICATION_GROUPS.GROUP0, SIMCONNECT_EVENT_FLAG.GROUPID_IS_PRIORITY);

        // Writes a SimVar directly via its registered DataDefinition
        private static void WriteValue(SimConnect sc, DEFINITIONS def, double value) =>
            sc.SetDataOnSimObject(def, SimConnect.SIMCONNECT_OBJECT_ID_USER, SIMCONNECT_DATA_SET_FLAG.DEFAULT, value);

        // User interaction: txtAltSoll / txtVS
        private void TxtAltSoll_Enter(object? sender, EventArgs e)
        {
            if (sender is TextBox tb && tb.Name == "txtVS")
            {
                isEditingVS = true;
                Debug.WriteLine($"{DateTime.Now:O} [Debug] User starts editing txtVS");
            }
            else
            {
                isEditingAltSoll = true;
                Debug.WriteLine($"{DateTime.Now:O} [Debug] User starts editing txtAltSoll");
            }
        }

        // Leaving the input field: release the edit lock and show the last known simulator value again,
        // otherwise the field stays permanently excluded from simulator updates
        private void TxtSoll_Leave(object? sender, EventArgs e)
        {
            if (sender is not TextBox tb) return;
            switch (tb.Name)
            {
                case "txtAltSoll": isEditingAltSoll = false; tb.Text = lastAltTargetInt.ToString(); break;
                case "txtVS": isEditingVS = false; tb.Text = lastVsSollInt.ToString(); break;
                case "txtHDGSoll": isEditingHdgSoll = false; tb.Text = lastHdgTargetInt.ToString(); break;
                case "txtNav1": isEditingNav1 = false; tb.Text = lastNav1Text; break;
            }
        }

        // After sending, the field stays focused: as soon as typing resumes, set the edit lock again
        private void MarkEditingOnTyping(TextBox tb, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Escape) return;
            switch (tb.Name)
            {
                case "txtAltSoll": isEditingAltSoll = true; break;
                case "txtVS": isEditingVS = true; break;
                case "txtHDGSoll": isEditingHdgSoll = true; break;
                case "txtNav1": isEditingNav1 = true; break;
            }
        }

        private async void TxtAltSoll_KeyDown(object? sender, KeyEventArgs e)
        {
            try
            {
                if (sender is TextBox typing) MarkEditingOnTyping(typing, e);
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    // Send the target value to the simulator; distinguish by sender
                    if (sender is TextBox tb)
                    {
                        if (tb.Name == "txtAltSoll")
                        {
                            if (!int.TryParse(tb.Text.Trim(), out int newAlt))
                            {
                                UpdateStatus("Invalid target value", System.Drawing.Color.Orange);
                                isEditingAltSoll = false;
                                tb.Text = lastAltTargetInt.ToString();
                                return;
                            }
                            double altToSend = newAlt; // feet
                            try
                            {
                                var sc = simconnect;
                                if (sc == null)
                                {
                                    // Safety check: abort if SimConnect is not available
                                    isEditingAltSoll = false;
                                    isEditingVS = false;
                                    return;
                                }

                                Debug.WriteLine($"{DateTime.Now:O} [Status] Send ALT target=" + newAlt);
                                // 1) AP_PANEL_ALTITUDE_SET = 0
                                // 2) AP_PANEL_VS_SET = 1
                                // 3) write AUTOPILOT ALTITUDE LOCK VAR directly (the event AP_ALT_VAR_SET_ENGLISH
                                //    only changes the value in steps of 100/1000 ft and therefore does not reach the target value)
                                SendEvent(sc, CLIENT_EVENTS.AP_PANEL_ALTITUDE_SET, 0u);
                                Debug.WriteLine($"{DateTime.Now:O} [Status] Send Event AP_PANEL_ALTITUDE_SET = 0");
                                SendEvent(sc, CLIENT_EVENTS.AP_PANEL_VS_SET, 1u);
                                Debug.WriteLine($"{DateTime.Now:O} [Status] Send Event AP_PANEL_VS_SET = 1");
                                WriteValue(sc, DEFINITIONS.ALT_TARGET, altToSend);
                                Debug.WriteLine($"{DateTime.Now:O} [Status] ALTITUDE LOCK VAR = " + newAlt);
                                await Task.Delay(200);

                                // Get the current actual value (lblAltIst is hidden and not populated)
                                int currentAlt = altitudeTape.Value;

                                // Determine the sign for VS: +500 if new target > actual, -500 if new target < actual
                                int vsToSend = 0;
                                if (newAlt < currentAlt)
                                    vsToSend = -500;
                                else
                                    vsToSend = 500;

                                WriteValue(sc, DEFINITIONS.VERT_HOLD, vsToSend);
                                Debug.WriteLine($"{DateTime.Now:O} [Status] VERTICAL HOLD VAR = {vsToSend}");

                                // Update the local last target value
                                lastAltTargetInt = newAlt;
                            }
                            catch (Exception ex)
                            {
                                UpdateStatus("Error sending ALT target: " + ex.Message, System.Drawing.Color.Red);
                            }
                            finally { isEditingAltSoll = false; }
                        }
                        else if (tb.Name == "txtVS")
                        {
                            if (!int.TryParse(tb.Text.Trim(), out int newVs))
                            {
                                UpdateStatus("Invalid VS target value", System.Drawing.Color.Orange);
                                isEditingVS = false;
                                tb.Text = lastVsSollInt.ToString();
                                return;
                            }
                            double vsToSend = newVs; // feet per minute
                            try
                            {
                                var sc = simconnect;
                                if (sc == null)
                                {
                                    // Safety check: abort if SimConnect is not available
                                    isEditingAltSoll = false;
                                    isEditingVS = false;
                                    return;
                                }
                                Debug.WriteLine($"{DateTime.Now:O} [Status] Send VS target=" + newVs);
                                // A VS input should activate VS mode: if ALT hold is active, switch ALT off first
                                // (otherwise VS_SET 1 is ignored), then VS_SET 1, and only write the value after a short pause,
                                // since VS_SET takes the current climb rate into VERTICAL HOLD VAR
                                if (isAltOn) SendEvent(sc, CLIENT_EVENTS.AP_PANEL_ALTITUDE_SET, 0u);
                                SendEvent(sc, CLIENT_EVENTS.AP_PANEL_VS_SET, 1u);
                                await Task.Delay(200);
                                WriteValue(sc, DEFINITIONS.VERT_HOLD, vsToSend);
                                Debug.WriteLine($"{DateTime.Now:O} [Status] VERTICAL HOLD VAR = {newVs}");
                                lastVsSollInt = newVs;
                            }
                            catch (Exception ex)
                            {
                                UpdateStatus("Error sending VS target: " + ex.Message, System.Drawing.Color.Red);
                                Debug.WriteLine($"{DateTime.Now:O} [Debug] Error in SetDataOnSimObject VERT_HOLD: {ex}");
                            }
                            finally { isEditingVS = false; }
                        }
                    }
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    // Cancel, revert to the last known value
                    if (sender is TextBox tb2)
                    {
                        if (tb2.Name == "txtAltSoll") { txtAltSoll.Text = lastAltTargetInt.ToString(); isEditingAltSoll = false; }
                        else if (tb2.Name == "txtVS") { txtVS.Text = lastVsSollInt.ToString(); isEditingVS = false; }
                    }
                    e.SuppressKeyPress = true;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"{DateTime.Now:O} [Debug] TxtAltSoll_KeyDown Exception: {ex}");
            }
        }

        // Altitude struct (for PLANE ALTITUDE)
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct AltitudeStruct
        {
            public double altitude; // in feet
        }

        // Click handler: toggles the autopilot via SimConnect client event
        private void BtnAutopilot_Click(object sender, EventArgs e)
        {
            try
            {
                // Send the previously mapped client event to the simulator (toggle)
                try
                {
                    var sc = simconnect;
                    if (sc == null)
                    {
                        UpdateStatus("SimConnect not connected", System.Drawing.Color.Orange);
                        return;
                    }

                    Debug.WriteLine($"{DateTime.Now:O} [Status] Send Event AP_MASTER Autopilot toggle");
                    // AP_MASTER toggles the autopilot
                    SendEvent(sc, CLIENT_EVENTS.AP_MASTER);
                    Debug.WriteLine($"{DateTime.Now:O} [Status] Send Event AP_MASTER");
                }
                catch (Exception ex)
                {
                    UpdateStatus("Error sending the autopilot event: " + ex.Message, System.Drawing.Color.Red);
                }
                return;
            }
            catch { }
        }

        // Click handler: toggles heading hold via SimConnect client event
        private void BtnHDG_Click(object sender, EventArgs e)
        {
            try
            {
                var sc = simconnect;
                if (sc == null)
                {
                    UpdateStatus("SimConnect not connected", System.Drawing.Color.Orange);
                    return;
                }

                // AP_PANEL_HEADING_HOLD toggles heading hold
                Debug.WriteLine($"{DateTime.Now:O} [Status] Send Event HDG Autopilot toggle");
                SendEvent(sc, CLIENT_EVENTS.AP_PANEL_HEADING_HOLD);
                Debug.WriteLine($"{DateTime.Now:O} [Status] Send Event AP_PANEL_HEADING_HOLD");
            }
            catch (Exception ex)
            {
                UpdateStatus("Error sending the HDG event: " + ex.Message, System.Drawing.Color.Red);
            }
        }

        // User interaction: txtHDGSoll
        private void TxtHdgSoll_Enter(object? sender, EventArgs e)
        {
            if (sender is TextBox tb && tb.Name == "txtHDGSoll")
            {
                isEditingHdgSoll = true;
                Debug.WriteLine($"{DateTime.Now:O} [Debug] User starts editing txtHDGSoll");
            }
        }

        private void TxtHdgSoll_KeyDown(object? sender, KeyEventArgs e)
        {
            try
            {
                if (sender is TextBox typing) MarkEditingOnTyping(typing, e);
                if (e.KeyCode == Keys.Escape)
                {
                    e.SuppressKeyPress = true;
                    isEditingHdgSoll = false;
                    txtHDGSoll.Text = lastHdgTargetInt.ToString();
                    return;
                }
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    if (sender is TextBox tb)
                    {
                        // Parse value and send it to the simulator as HEADING_BUG_SET
                        isEditingHdgSoll = false;
                        Debug.WriteLine($"{DateTime.Now:O} [Debug] User finishes editing txtHDGSoll with Enter");
                        try
                        {
                            var sc = simconnect;
                            if (sc == null)
                            {
                                UpdateStatus("SimConnect not connected", System.Drawing.Color.Orange);
                                return;
                            }

                            string text = tb.Text?.Trim() ?? string.Empty;
                            if (text.EndsWith('°')) text = text[..^1].Trim();
                            if (!int.TryParse(text, out int hdgValue))
                            {
                                UpdateStatus("Invalid heading value", System.Drawing.Color.Orange);
                                tb.Text = lastHdgTargetInt.ToString();
                                return;
                            }

                            // Write the target heading directly to AUTOPILOT HEADING LOCK DIR (0-359 degrees)
                            int hdgNorm = ((hdgValue % 360) + 360) % 360;
                            Debug.WriteLine($"{DateTime.Now:O} [Status] Write HEADING LOCK DIR = {hdgNorm}");
                            WriteValue(sc, DEFINITIONS.HEADING_TARGET, hdgNorm);
                        }
                        catch (Exception ex)
                        {
                            UpdateStatus("Error sending the heading value: " + ex.Message, System.Drawing.Color.Red);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                UpdateStatus("TxtHdgSoll_KeyDown: " + ex.Message, System.Drawing.Color.Orange);
            }
        }

        // BtnALT handler: turns ALT hold on/off
        private async void BtnALT_Click(object sender, EventArgs e)
        {
            try
            {
                var sc = simconnect;
                if (sc == null)
                {
                    UpdateStatus("SimConnect not connected", System.Drawing.Color.Orange);
                    return;
                }

                if (isAltOn)
                {
                    // Turn ALT off
                    Debug.WriteLine($"{DateTime.Now:O} [Status] Send Event ALT OFF");
                    SendEvent(sc, CLIENT_EVENTS.AP_PANEL_ALTITUDE_SET, 0u);
                    Debug.WriteLine($"{DateTime.Now:O} [Status] Send Event AP_PANEL_ALTITUDE_SET = 0");
                    WriteValue(sc, DEFINITIONS.VERT_HOLD, 0);
                    Debug.WriteLine($"{DateTime.Now:O} [Status] VERTICAL HOLD VAR = 0");
                    isAltOn = false;
                    UpdateAltIndicator(false);
                }
                else
                {
                    // Turn ALT on
                    int currentAlt = altitudeTape.Value;

                    int vsValue = 0;
                    if (lastAltTargetInt > currentAlt) vsValue = 500;
                    else if (lastAltTargetInt < currentAlt) vsValue = -500;

                    Debug.WriteLine($"{DateTime.Now:O} [Status] Send Event ALT ON");
                    SendEvent(sc, CLIENT_EVENTS.AP_PANEL_VS_SET, 1u);
                    Debug.WriteLine($"{DateTime.Now:O} [Status] Send Event AP_PANEL_VS_SET = 1");
                    // AP_PANEL_VS_SET takes the current climb rate into VERTICAL HOLD VAR; wait briefly so our value is not overwritten
                    await Task.Delay(200);
                    WriteValue(sc, DEFINITIONS.VERT_HOLD, vsValue);
                    Debug.WriteLine($"{DateTime.Now:O} [Status] VERTICAL HOLD VAR = {vsValue}");

                    isAltOn = true;
                    UpdateAltIndicator(true);
                }
            }
            catch (Exception ex)
            {
                UpdateStatus("Error toggling ALT: " + ex.Message, System.Drawing.Color.Red);
            }
        }

        // Event: MSFS was closed
        private void Simconnect_OnRecvQuit(SimConnect sender, SIMCONNECT_RECV data)
        {
            // MSFS has quit — close the panel
            Disconnect();
        }

        // Event: SimConnect raises an exception
        private void Simconnect_OnRecvException(SimConnect sender, SIMCONNECT_RECV_EXCEPTION data)
        {
            UpdateStatus($"SimConnect error: {data.dwException}", System.Drawing.Color.Red);
            try { Debug.WriteLine($"{DateTime.Now:O} [Status] [SimConnect Exception] dwException={data.dwException}, dwSendID={data.dwSendID}, dwIndex={data.dwIndex}, dwVersion={data.dwVersion}"); } catch { }
        }

        // Process received SimConnect data
        private void Simconnect_OnRecvSimobjectDataBytype(SimConnect sender, SIMCONNECT_RECV_SIMOBJECT_DATA_BYTYPE data)
        {
            try
            {
                if (data.dwRequestID == (uint)DATA_REQUESTS.REQUEST_AP_STATE_CHANGED)
                {
                    //  In the managed wrapper dwData is passed as object[] when RegisterDataDefineStruct is used.
                    if (data.dwData is object[] arr && arr.Length > 0)
                    {
                        Debug.WriteLine($"{DateTime.Now:O} [Debug] OnRecvSimobjectDataBytype REQUEST_AP_STATE_CHANGED dwRequestID={data.dwRequestID}, raw[0]={{0}}, type={{1}}", arr[0], arr[0]?.GetType().FullName);
                        try
                        {
                            int ap_master = Convert.ToInt32(arr[0]);
                            bool isOn = ap_master != 0;
                            UpdateAutopilotIndicator(isOn);
                            Debug.WriteLine($"{DateTime.Now:O} [Status] Set btnAutopilot {isOn}");
                        }
                        catch (Exception)
                        {
                            // Ignore conversion errors for ap_master
                        }

                        // If arr[1] is present, try to read it as ALT_LOCK
                        if (arr.Length > 1)
                        {
                            try
                            {
                                int altLock = Convert.ToInt32(arr[1]);
                                UpdateAltIndicator(altLock != 0);
                            }
                            catch { }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                UpdateStatus("Error processing AP data: " + ex.Message, System.Drawing.Color.Red);
            }
        }

        private void Disconnect()
        {
            simconnect?.Dispose();
            simconnect = null;
            UpdateAutopilotIndicator(false);
            Debug.WriteLine($"{DateTime.Now:O} [Status] Set btnAutopilot false");
            // If the connection is lost, exit the panel (MSFS was closed)
            Application.Exit();
        }

        // Thread-safe update of the status line
        // Maximum number of characters before truncation
        private const int MaxStatusLength = 60;
        private void UpdateStatus(string text, System.Drawing.Color color)
        {
            // Ignore empty updates to avoid accidentally clearing the status line.
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            if (statusStrip1.InvokeRequired)
            {
                statusStrip1.Invoke(new Action(() => UpdateStatus(text, color)));
                return;
            }

            // Make sure the status bar shows item tooltips (can be overridden in the designer)
            try { statusStrip1.ShowItemToolTips = true; } catch { }

            // Make sure the status label is visible and takes up the available space.
            try
            {
                lblStatus.Visible = true;
                statusStrip1.BringToFront();
                // "Spring" lets the label fill the remaining space in the status bar.
                lblStatus.Spring = true;
                lblStatus.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            }
            catch { }

            // If the text exceeds the allowed length, the shortened text is displayed
            //   and the full text is placed in the tooltip
            if (!string.IsNullOrEmpty(text) && text.Length > MaxStatusLength)
            {
                string shortText = string.Concat(text.AsSpan(0, MaxStatusLength - 3), "...");
                lblStatus.Text = shortText;
                try { lblStatus.ToolTipText = text; } catch { }
            }
            else
            {
                lblStatus.Text = text ?? string.Empty;
                try { lblStatus.ToolTipText = string.Empty; } catch { }
            }

            // Write to the Visual Studio output window (debug output)
            try { Debug.WriteLine($"{DateTime.Now:O} [Status] {text}"); } catch { }

            lblStatus.ForeColor = color;
        }

        // Handles the incoming Windows messages from SimConnect
        protected override void DefWndProc(ref Message m)
        {
            if (m.Msg == WM_USER_SIMCONNECT)
            {
                try
                {
                    simconnect?.ReceiveMessage();
                }
                catch (Exception ex)
                {
                    UpdateStatus("Error in ReceiveMessage: " + ex.Message, System.Drawing.Color.Red);
                    Disconnect();
                }
            }
            else
            {
                base.DefWndProc(ref m);
            }
        }


        // Cleanly disconnect when the window is closed
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            simconnect?.Dispose();
            base.OnFormClosing(e);
        }
    }
}
