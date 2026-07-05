// ASCOM Telescope driver for DoubleMount
//
// ASCOM Telescope driver class for DoubleMount
//
// Description:	 ASCOM Telescope driver to handle 2 mounts as one virtual mount
//               It is assumed to have a second mount mounted on top of the first one
//               First mount os moved to "pole" of the rotation, then the second mount is activated
//               and rest commands are handled by the second mount in a reference frame set by the 1st one
//
// Implements:	ASCOM Telescope interface version: 7.0
// Author:		(XXX) Your N. Here <maros.rusnak.sk@gmail.com>


using ASCOM.DeviceInterface;
using ASCOM.LocalServer;
using ASCOM.Utilities;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;

namespace ASCOM.DoubleMount.Telescope
{
    //
    // This code is mostly a presentation layer for the functionality in the TelescopeHardware class. You should not need to change the contents of this file very much, if at all.
    // Most customisation will be in the TelescopeHardware class, which is shared by all instances of the driver, and which must handle all aspects of communicating with your device.
    //
    // Your driver's DeviceID is ASCOM.DoubleMount.Telescope
    //
    // The COM Guid attribute sets the CLSID for ASCOM.DoubleMount.Telescope
    // The COM ClassInterface/None attribute prevents an empty interface called _DoubleMount from being created and used as the [default] interface
    //

    /// <summary>
    /// ASCOM Telescope Driver for DoubleMount.
    /// </summary>
    [ComVisible(true)]
    // MRXXX GUIDs
    [Guid("090E0C23-32C0-4D1B-8C4C-36CFE9F9C840")]
    [ProgId("ASCOM.DoubleMount.Telescope")]
    [ServedClassName("ASCOM DoubleMount Telescope")] // Driver description that appears in the Chooser, customise as required
    [ClassInterface(ClassInterfaceType.None)]
    public class Telescope : ReferenceCountedObjectBase, ITelescopeV4, IDisposable
    {
        internal static string DriverProgId; // ASCOM DeviceID (COM ProgID) for this driver, the value is retrieved from the ServedClassName attribute in the class initialiser.
        internal static string DriverDescription; // The value is retrieved from the ServedClassName attribute in the class initialiser.

        // connectedState and connectingState holds the states from this driver instance's perspective, as opposed to the local server's perspective, which may be different because of other client connections.
        internal bool connectedState; // The connected state from this driver's perspective)
        internal bool connectingState; // The connecting state from this driver's perspective)
        internal Exception connectionException = null; // Record any exception thrown if the driver encounters an error when connecting to the hardware using Connect() or Disconnect

        internal TraceLogger tl; // Trace logger object to hold diagnostic information just for this instance of the driver, as opposed to the local server's log, which includes activity from all driver instances.
        private bool disposedValue;

        private Guid uniqueId; // A unique ID for this instance of the driver

        private ProfileValuesTelescope profileValues; // Profile values for this instance of the driver
        private string Latitude { get; set; }
        private string Longitude { get; set; }

        private double _targetRightAscension; // 0..24h
        private double _targetDeclination;   // -90..90deg

        private ASCOM.DriverAccess.Telescope FirstMount
        {
            get
            {
                if (firstMount == null && !string.IsNullOrEmpty(TelescopeHardware.FirstMount))
                    firstMount = new ASCOM.DriverAccess.Telescope(TelescopeHardware.FirstMount);
                // LogMessage("FirstMount", $"Returning first mount: {firstMount?.DriverInfo ?? "null"}");
                return firstMount;
            }
        }

        private ASCOM.DriverAccess.Telescope SecondMount
        {
            get
            {
                if (secondMount == null && !string.IsNullOrEmpty(TelescopeHardware.SecondMount))
                    secondMount = new ASCOM.DriverAccess.Telescope(TelescopeHardware.SecondMount);
                // LogMessage("SecondMount", $"Returning second mount: {secondMount?.DriverInfo ?? "null"}"); 
                return secondMount;
            }
        }

        // MRXXX: Specific double mount data are HERE
        private ASCOM.DriverAccess.Telescope firstMount;
        private ASCOM.DriverAccess.Telescope secondMount;

        private bool secondMountIsActive;

        private ArrayList ownActions = new ArrayList();

        const string ACTIVATE = "ActivateSecondMount";
        const string DEACTIVATE = "DeactivateSecondMount";
        const string SETCENTER = "SetTargetCenter";
        const string SETCORNER = "SetTargetCorner";
        const string SETSTEPSX = "SetMozaicStepsRA";
        const string SETSTEPSY = "SetMozaicStepsDEC";
        const string GOTONEXT = "GoToMozaicNEXT";

        private TrackingRates firstMountTrackingRates = null;
        private TrackingRates simpleTrackingRates = new TrackingRates(); // Default implementation

        private double[] MozaicCenter;
        private double[] MozaicCorner;
        private int[] MozaicSteps;
        private bool[] MozaicCovered;
        private int MozaicPosition; 
        private bool MozaicInitialized;

        #region Initialisation and Dispose

        /// <summary>
        /// Initializes a new instance of the <see cref="DoubleMount"/> class. Must be public to successfully register for COM.
        /// </summary>
        public Telescope()
        {
            try
            {
                // Pull the ProgID from the ProgID class attribute.
                Attribute attr = Attribute.GetCustomAttribute(this.GetType(), typeof(ProgIdAttribute));
                DriverProgId = ((ProgIdAttribute)attr).Value ?? "PROGID NOT SET!";  // Get the driver ProgIDfrom the ProgID attribute.

                // Pull the display name from the ServedClassName class attribute.
                attr = Attribute.GetCustomAttribute(this.GetType(), typeof(ServedClassNameAttribute));
                DriverDescription = ((ServedClassNameAttribute)attr).DisplayName ?? "DISPLAY NAME NOT SET!";  // Get the driver description that displays in the ASCOM Chooser from the ServedClassName attribute.

                // LOGGING CONFIGURATION
                // By default all driver logging will appear in Hardware log file
                // If you would like each instance of the driver to have its own log file as well, uncomment the lines below

                tl = new TraceLogger("", "DoubleMount.Driver"); // Remove the leading ASCOM. from the ProgId because this will be added back by TraceLogger.
                SetTraceState();

                // Initialise the hardware if required
                TelescopeHardware.InitialiseHardware();

                LogMessage("Telescope", "Starting driver initialisation");
                LogMessage("Telescope", $"ProgID: {DriverProgId}, Description: {DriverDescription}");

                connectedState = false; // Initialise connected to false

                // Create a unique ID to identify this driver instance
                uniqueId = Guid.NewGuid();

                profileValues = new ProfileValuesTelescope(Telescope.DriverProgId, "Telescope");
                if (profileValues != null)
                {
                    profileValues.Read();
                    Latitude = profileValues.Latitude;
                    Longitude = profileValues.Longitude;
                }

                secondMountIsActive = false; // Initialise second mount to inactive

                // MRXXX: DONE: Add all actions available locally
                ownActions.Add(ACTIVATE);
                ownActions.Add(DEACTIVATE);
                ownActions.Add(SETCENTER);
                ownActions.Add(SETCORNER);
                ownActions.Add(SETSTEPSX);
                ownActions.Add(SETSTEPSY);
                ownActions.Add(GOTONEXT);

                // initialise arrays before using them
                MozaicCenter = new double[2];
                MozaicCorner = new double[2];
                MozaicSteps = new int[2];

                // MRXXX: DONE: Mozaic definition
                MozaicCenter[0] = 90.00;
                MozaicCenter[1] = 90.00;
                MozaicCorner[0] = 90.00;
                MozaicCorner[1] = 90.00;
                MozaicSteps[0] = 0;
                MozaicSteps[1] = 0;
                MozaicCovered = null;
                MozaicPosition = -1;
                MozaicInitialized = false;

                _targetRightAscension = double.NaN;
                _targetDeclination = double.NaN;

                LogMessage("Telescope", "Completed initialisation");
            }
            catch (Exception ex)
            {
                LogMessage("Telescope", $"Initialisation exception: {ex}");
                MessageBox.Show($"{ex.Message}", "Exception creating ASCOM.DoubleMount.Telescope", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// Class destructor called automatically by the .NET runtime when the object is finalised in order to release resources that are NOT managed by the .NET runtime.
        /// </summary>
        /// <remarks>See the Dispose(bool disposing) remarks for further information.</remarks>
        ~Telescope()
        {
            // Please do not change this code.
            // The Dispose(false) method is called here just to release unmanaged resources. Managed resources will be dealt with automatically by the .NET runtime.

            Dispose(false);
        }

        /// <summary>
        /// Deterministically dispose of any managed and unmanaged resources used in this instance of the driver.
        /// </summary>
        /// <remarks>
        /// Do not dispose of items in this method, put clean-up code in the 'Dispose(bool disposing)' method instead.
        /// </remarks>
        public void Dispose()
        {
            // Please do not change the code in this method.

            // Release resources now.
            Dispose(disposing: true);

            // Do not add GC.SuppressFinalize(this); here because it breaks the ReferenceCountedObjectBase COM connection counting mechanic
        }

        /// <summary>
        /// Dispose of large or scarce resources created or used within this driver file
        /// </summary>
        /// <remarks>
        /// The purpose of this method is to enable you to release finite system resources back to the operating system as soon as possible, so that other applications work as effectively as possible.
        ///
        /// NOTES
        /// 1) Do not call the TelescopeHardware.Dispose() method from this method. Any resources used in the static TelescopeHardware class itself, 
        ///    which is shared between all instances of the driver, should be released in the TelescopeHardware.Dispose() method as usual. 
        ///    The TelescopeHardware.Dispose() method will be called automatically by the local server just before it shuts down.
        /// 2) You do not need to release every .NET resource you use in your driver because the .NET runtime is very effective at reclaiming these resources. 
        /// 3) Strong candidates for release here are:
        ///     a) Objects that have a large memory footprint (> 1Mb) such as images
        ///     b) Objects that consume finite OS resources such as file handles, synchronisation object handles, memory allocations requested directly from the operating system (NativeMemory methods) etc.
        /// 4) Please ensure that you do not return exceptions from this method
        /// 5) Be aware that Dispose() can be called more than once:
        ///     a) By the client application
        ///     b) Automatically, by the .NET runtime during finalisation
        /// 6) Because of 5) above, you should make sure that your code is tolerant of multiple calls.    
        /// </remarks>
        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    try
                    {
                        // Dispose of managed objects here

                        // Clean up the trace logger object
                        if (!(tl is null))
                        {
                            tl.Enabled = false;
                            tl.Dispose();
                            tl = null;
                        }

                        // Clear settings NOT to connect to mounts unexpectedly when the driver is reloaded.
                        Latitude = null;
                        Longitude = null;

                        // Dispose of the first mount
                        if (!(firstMount is null))
                        {
                            firstMount.Connected = false;
                            firstMount.Dispose();
                            firstMount = null;
                        }
                        // Dispose of the second mount
                        if (!(secondMount is null))
                        {
                            secondMount.Connected = false;
                            secondMount.Dispose();
                            secondMount = null;
                        }

                    }
                    catch (Exception)
                    {
                        // Any exception is not re-thrown because Microsoft's best practice says not to return exceptions from the Dispose method. 
                    }
                }

                try
                {
                    // Dispose of unmanaged objects, if any, here (OS handles etc.)
                }
                catch (Exception)
                {
                    // Any exception is not re-thrown because Microsoft's best practice says not to return exceptions from the Dispose method. 
                }

                // Flag that Dispose() has already run and disposed of all resources
                disposedValue = true;
            }
        }

        #endregion

        // PUBLIC COM INTERFACE ITelescopeV4 IMPLEMENTATION

        #region Common properties and methods.

        /// <summary>
        /// Displays the Setup Dialogue form.
        /// If the user clicks the OK button to dismiss the form, then
        /// the new settings are saved, otherwise the old values are reloaded.
        /// THIS IS THE ONLY PLACE WHERE SHOWING USER INTERFACE IS ALLOWED!
        /// </summary>
        public void SetupDialog()
        {
            try
            {
                if (connectedState) // Don't show if already connected
                {
                    MessageBox.Show("Already connected, just press OK");
                }
                else // Show dialogue
                {
                    LogMessage("Telescope.SetupDialog", $"Calling SetupDialog.");
                    TelescopeHardware.Latitude = Latitude;
                    TelescopeHardware.Longitude = Longitude;
                    TelescopeHardware.UpdateDriverProfile = false;
                    TelescopeHardware.UpdateMountProfiles = false;   
                    TelescopeHardware.SetupDialog();

                    UpdateProfile(TelescopeHardware.UpdateDriverProfile, TelescopeHardware.UpdateMountProfiles);

                    LogMessage("Telescope.SetupDialog", $"Completed.");
                }
            }
            catch (Exception ex)
            {
                LogMessage("SetupDialog", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>Returns the list of custom action names supported by this driver.</summary>
        /// <value>An ArrayList of strings (SafeArray collection) containing the names of supported actions.</value>
        public ArrayList SupportedActions  // MRXXX: DONE: Added second mount activation/deactivation action
        {
            get
            {
                try
                {
                    CheckConnected($"SupportedActions");
                    ArrayList supportedActions = new ArrayList();
                    supportedActions.AddRange(ownActions);
                    if (FirstMount != null && FirstMount.Connected)
                    {
                        supportedActions.AddRange(AddActionPrefix("M1.", FirstMount.SupportedActions));
                    }
                    if (SecondMount != null && SecondMount.Connected)
                    {
                        supportedActions.AddRange(AddActionPrefix("M2.", SecondMount.SupportedActions));
                    }
                    LogMessage("SupportedActions", $"Returning {supportedActions.Count} actions.");
                    return supportedActions;
                }
                catch (Exception ex)
                {
                    LogMessage("SupportedActions", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>Invokes the specified device-specific custom action.</summary>
        /// <param name="ActionName">A well known name agreed by interested parties that represents the action to be carried out.</param>
        /// <param name="ActionParameters">List of required parameters or an <see cref="String.Empty">Empty String</see> if none are required.</param>
        /// <returns>A string response. The meaning of returned strings is set by the driver author.
        /// <para>Suppose filter wheels start to appear with automatic wheel changers; new actions could be <c>QueryWheels</c> and <c>SelectWheel</c>. The former returning a formatted list
        /// of wheel names and the second taking a wheel name and making the change, returning appropriate values to indicate success or failure.</para>
        /// </returns>
        public string Action(string actionName, string actionParameters)
        {
            // MRXXX: DONE: Implemented second mount activation/deactivation action
            bool result = false;
            string actionResponse = "Action failed.";
            string otherAction;
            int steps = 0;
            try
            {
                CheckConnected($"Action {actionName} - {actionParameters}");
                LogMessage("", $"Calling Action: {actionName} with parameters: {actionParameters}");

                int i = ownActions.IndexOf(actionName);

                if (string.Equals(actionName, ACTIVATE, StringComparison.InvariantCultureIgnoreCase))
                {
                    result = ActivateSecondMount(true);
                    if (result) actionResponse = "Second mount activated.";
                    else actionResponse = "Second mount activation failed.";
                }
                else if (string.Equals(actionName, DEACTIVATE, StringComparison.InvariantCultureIgnoreCase))
                {
                    result = ActivateSecondMount(false);
                    if (result) actionResponse = "Second mount deactivated.";
                    else actionResponse = "Second mount deactivation failed.";
                }
                else if (string.Equals(actionName, SETCENTER, StringComparison.InvariantCultureIgnoreCase))
                {
                    if (secondMountIsActive && SecondMount != null && SecondMount.Connected)
                    {
                        MozaicCenter[0] = SecondMount.Azimuth;
                        MozaicCenter[1] = SecondMount.Altitude;
                        result = true;
                        actionResponse = $"Mozaic Center Set to (X AZ/Alt): {MozaicCenter[0]}, {MozaicCenter[1]}";
                    }
                }
                else if (string.Equals(actionName, SETCORNER, StringComparison.InvariantCultureIgnoreCase))
                {
                    if (secondMountIsActive && SecondMount != null && SecondMount.Connected)
                    {
                        MozaicCorner[0] = SecondMount.Azimuth;
                        MozaicCorner[1] = SecondMount.Altitude;
                        result = true;
                        actionResponse = $"Mozaic Corner Set to (L AZ/Alt): {MozaicCorner[0]}, {MozaicCorner[1]}";
                    }
                }
                else if (string.Equals(actionName, SETSTEPSX, StringComparison.InvariantCultureIgnoreCase))
                {
                    if (secondMountIsActive && SecondMount != null && SecondMount.Connected)
                    {
                        try { steps = int.Parse(actionParameters); }
                        catch { steps = -1; }
                        if (steps < 0) steps = 0;
                        MozaicSteps[0] = steps;
                        result = true;
                        actionResponse = $"MozaicSteps[0] = {MozaicSteps[0]}";
                    }
                }
                else if (string.Equals(actionName, SETSTEPSY, StringComparison.InvariantCultureIgnoreCase))
                {
                    if (secondMountIsActive && SecondMount != null && SecondMount.Connected)
                    {
                        try { steps = int.Parse(actionParameters); }
                        catch { steps = -1; }
                        if (steps < 0) steps = 0;
                        MozaicSteps[1] = steps;
                        result = true;
                        actionResponse = $"MozaicSteps[1] = {MozaicSteps[1]}";
                    }
                }
                else if (string.Equals(actionName, GOTONEXT, StringComparison.InvariantCultureIgnoreCase))
                {
                    if (secondMountIsActive && SecondMount != null && SecondMount.Connected)
                    {
                        if (string.Equals(actionParameters, "RA", StringComparison.InvariantCultureIgnoreCase))
                            result = GoToNextMozaic(1, 0);
                        else
                            result = GoToNextMozaic(0, 1);
                        if (result) actionResponse = "Second Mount MOVED to next mozaic plate...";
                        else actionResponse = "GOTO Mozaic next FAILED!";

                    }
                }
                else if (actionName.Length > 3)  // Forward action to active mount, if the action is supported by that mount
                {
                    otherAction = actionName.Substring(3); // remove prefix "M1." or "M2."
                    if (FirstMount != null && FirstMount.Connected && actionName.StartsWith("M1."))
                    {
                        if (FirstMount.SupportedActions.IndexOf(otherAction) != -1)
                        {
                            LogMessage("", $"Calling Action: >>> FirstMount: {otherAction} with parameters: {actionParameters}");
                            actionResponse = FirstMount.Action(otherAction, actionParameters);
                        }
                    }
                    if (secondMountIsActive && SecondMount != null && SecondMount.Connected && actionName.StartsWith("M2."))
                    {
                        if (SecondMount.SupportedActions.IndexOf(otherAction) != -1)
                        {
                            LogMessage("", $"Calling Action: >>> SecondMount: {otherAction} with parameters: {actionParameters}");
                            actionResponse = SecondMount.Action(otherAction, actionParameters);
                        }
                    }
                }
                LogMessage("Action", $"Completed, {actionName} ({i}), result: {actionResponse}");
                return actionResponse;
            }
            catch (Exception ex)
            {
                LogMessage("Action", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// Transmits an arbitrary string to the device and does not wait for a response.
        /// Optionally, protocol framing characters may be added to the string before transmission.
        /// </summary>
        /// <param name="Command">The literal command string to be transmitted.</param>
        /// <param name="Raw">
        /// if set to <c>true</c> the string is transmitted 'as-is'.
        /// If set to <c>false</c> then protocol framing characters may be added prior to transmission.
        /// </param>
        public void CommandBlind(string command, bool raw)
        {
            try
            {
                CheckConnected($"CommandBlind: {command}, Raw: {raw}");
                LogMessage("CommandBlind", $"Calling method - Command: {command}, Raw: {raw}");
                // TelescopeHardware.CommandBlind(command, raw);
                // Handle only special commands here, otherwise pass to the active mount
                if (FirstMount  != null && FirstMount.Connected)
                    FirstMount.CommandBlind(command, raw);
                LogMessage("CommandBlind", $"Completed.");
            }
            catch (Exception ex)
            {
                LogMessage("CommandBlind", $"Command: {command}, Raw: {raw} threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// Transmits an arbitrary string to the device and waits for a boolean response.
        /// Optionally, protocol framing characters may be added to the string before transmission.
        /// </summary>
        /// <param name="Command">The literal command string to be transmitted.</param>
        /// <param name="Raw">
        /// if set to <c>true</c> the string is transmitted 'as-is'.
        /// If set to <c>false</c> then protocol framing characters may be added prior to transmission.
        /// </param>
        /// <returns>
        /// Returns the interpreted boolean response received from the device.
        /// </returns>
        public bool CommandBool(string command, bool raw)
        {
            try
            {
                bool commandBoolResponse = false; // Default to false if no mount is connected
                CheckConnected($"CommandBool: {command}, Raw: {raw}");
                LogMessage("CommandBool", $"Calling method - Command: {command}, Raw: {raw}");
                // bool commandBoolResponse = TelescopeHardware.CommandBool(command, raw);
                // Handle only special commands here, otherwise pass to the active mount
                if (FirstMount != null && FirstMount.Connected)
                    commandBoolResponse = FirstMount.CommandBool(command, raw);
                LogMessage("CommandBool", $"Returning: {commandBoolResponse}.");
                return commandBoolResponse;
            }
            catch (Exception ex)
            {
                LogMessage("CommandBool", $"Command: {command}, Raw: {raw} threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// Transmits an arbitrary string to the device and waits for a string response.
        /// Optionally, protocol framing characters may be added to the string before transmission.
        /// </summary>
        /// <param name="Command">The literal command string to be transmitted.</param>
        /// <param name="Raw">
        /// if set to <c>true</c> the string is transmitted 'as-is'.
        /// If set to <c>false</c> then protocol framing characters may be added prior to transmission.
        /// </param>
        /// <returns>
        /// Returns the string response received from the device.
        /// </returns>
        public string CommandString(string command, bool raw)
        {
            try
            {
                string commandStringResponse = null; // Default to null if no mount is connected
                CheckConnected($"CommandString: {command}, Raw: {raw}");
                LogMessage("CommandString", $"Calling method - Command: {command}, Raw: {raw}");
                // string commandStringResponse = TelescopeHardware.CommandString(command, raw);
                // Handle only special commands here, otherwise pass to the active mount
                if (FirstMount != null && FirstMount.Connected)
                    commandStringResponse = FirstMount.CommandString(command, raw);
                LogMessage("CommandString", $"Returning: {commandStringResponse}.");
                return commandStringResponse;
            }
            catch (Exception ex)
            {
                LogMessage("CommandString", $"Command: {command}, Raw: {raw} threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// Connect to the device asynchronously using Connecting as the completion variable
        /// </summary>
        public void Connect()
        {
            if (connectedState)
            {
                LogMessage("Connect", "Device already connected, ignoring method");
                return;
            }

            // Initialise connection variables
            connectionException = null; // Clear any previous exception
            connectingState = true;

            try
            {
                // Connect to the First mount.
                if (FirstMount == null || !ConnectMount(1) || !FirstMount.Connected)
                    throw new Exception("Cannot connect to the First mount!");

                // Connect to the Second mount, if it is configured in the driver profile.
                if (SecondMount != null && !SecondMount.Connected && !ConnectMount(2))
                    throw new Exception("Cannot connect to the Second mount!");

                // Connection successfull, set the state and log the event.
                connectedState = true;
                LogMessage("Connect", $"Connect completed OK");
            }
            catch (Exception ex)
            {
                // Something went wrong so save the returned exception to return through Connecting and log the event.
                connectionException = ex;
                LogMessage("Connect", $"The connect method threw an exception: {ex.Message}\r\n{ex}");
            }
            finally
            {
                // Clear temporary connection variables so that the driver is ready for the next Connect() or Disconnect() call.
                connectingState = false;
            }

            if (!connectedState && connectionException != null)
                throw connectionException;

            // MRXXX: DONE: No tasks is needed - synchronous methods. 
            // Start a task to connect to the hardware and then set the connected state to true
            // _ = Task.Run(() =>
            // {
            // try
            // {
            //     LogMessage("Connect Task", "Starting connection");
            //     TelescopeHardware.SetConnected(uniqueId, true);
            //     LogMessage("Connect Task", "Connection completed");
            // }
            // });
        }

        /// <summary>
        /// Set True to connect to the device hardware. Set False to disconnect from the device hardware.
        /// You can also read the property to check whether it is connected. This reports the current hardware state.
        /// </summary>
        /// <value><c>true</c> if connected to the hardware; otherwise, <c>false</c>.</value>
        public bool Connected
        {
            get
            {
                try
                {
                    // Returns the driver's connection state rather than the local server's connected state, which could be different because there may be other client connections still active.
                    LogMessage("Connected Get", connectedState.ToString());
                    return connectedState;
                }
                catch (Exception ex)
                {
                    LogMessage("Connected Get", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
            set
            {
                try
                {
                    if (value == connectedState)
                    {
                        LogMessage("Connected Set", "Device already connected, ignoring Connected Set = true");
                        return;
                    }

                    if (value)
                    {
                        LogMessage("Connected Set", "Connecting to device...");
                        // TelescopeHardware.SetConnected(uniqueId, true);
                        // Connect to the mount(s) and set the connected state to true
                        Connect();
                        LogMessage("Connected Set", "Connected OK");
                        connectedState = true;
                    }
                    else
                    {
                        LogMessage("Connected Set", "Disconnecting from device...");
                        // TelescopeHardware.SetConnected(uniqueId, false);
                        // Disconnect from the mount(s) and set the connected state to true
                        Disconnect();
                        LogMessage("Connected Set", "Disconnected OK");
                        connectedState = false;
                    }
                }
                catch (Exception ex)
                {
                    LogMessage("Connected Set", $"Threw an exception: {ex.Message}\r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// Completion variable for the asynchronous Connect() and Disconnect()  methods
        /// </summary>
        public bool Connecting
        {
            get
            {
                // Return any exception returned by the Connect() or Disconnect() methods
                if (!(connectionException is null))
                    throw connectionException;

                // Otherwise return the current connecting state
                return connectingState;
            }
        }

        /// <summary>
        /// Disconnect from the device asynchronously using Connecting as the completion variable
        /// </summary>
        public void Disconnect()
        {
            if (!connectedState)
            {
                LogMessage("Disconnect", "Device already disconnected, ignoring method");
                return;
            }

            // Initialise connection variables
            connectionException = null; // Clear any previous exception
            connectingState = true;

            try
            {
                // Perform the actual disconnection logic here

                // "Deactivate" the second mount if it is active
                ActivateSecondMount(false);

                // Disconnect the second mount if it is connected
                if (SecondMount != null && SecondMount.Connected)
                {
                    SecondMount.Connected = false;
                    LogMessage("Disconnect", "Disconnected from the Second mount.");
                }

                // Disconnect the first mount if it is connected
                if (FirstMount != null && FirstMount.Connected)
                {
                    FirstMount.Connected = false;
                    LogMessage("Disconnect", "Disconnected from the First mount.");
                }

                // Disconnection successfull, set the state and log the event.
                connectedState = false;
                LogMessage("Disconnect", $"Disconnect completed OK");

            }
            catch (Exception ex)
            {
                // Something went wrong so save the returned exception to return through Connecting and log the event.
                connectionException = ex;
                LogMessage("Disconnect", $"The disconnect method threw an exception: {ex.Message}\r\n{ex}");
            }
            finally
            {
                // Clear temporary connection variables so that the driver is ready for the next Connect() or Disconnect() call.
                connectingState = false;
            }

            if (connectedState && connectionException != null)
                throw connectionException;

            // MRXXX: DONE: No tasks is needed - synchronous methods. 
            // Start a task to disconnect from the hardware and then set the connected state to true
            /*
            _ = Task.Run(() =>
            {
                try
                {
                    LogMessage("Disconnect Task", "Calling Connected");
                    TelescopeHardware.SetConnected(uniqueId, false);
                    connectedState = false;
                    LogMessage("Disconnect Task", "Disconnection completed");
                }
            });
            */
        }

        /// <summary>
        /// Returns a description of the device, such as manufacturer and model number. Any ASCII characters may be used.
        /// </summary>
        /// <value>The description.</value>
        public string Description
        {
            get
            {
                try
                {
                    // CheckConnected($"Description");
                    string description = TelescopeHardware.Description;
                    LogMessage("Description", description);
                    return description;
                }
                catch (Exception ex)
                {
                    LogMessage("Description", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// Descriptive and version information about this ASCOM driver.
        /// </summary>
        public string DriverInfo
        {
            get
            {
                try
                {
                    // This should work regardless of whether or not the driver is Connected, hence no CheckConnected method.
                    string driverInfo = TelescopeHardware.DriverInfo;
                    LogMessage("DriverInfo", driverInfo);
                    return driverInfo;
                }
                catch (Exception ex)
                {
                    LogMessage("DriverInfo", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// A string containing only the major and minor version of the driver formatted as 'm.n'.
        /// </summary>
        public string DriverVersion
        {
            get
            {
                try
                {
                    // This should work regardless of whether or not the driver is Connected, hence no CheckConnected method.
                    string driverVersion = TelescopeHardware.DriverVersion;
                    LogMessage("DriverVersion", driverVersion);
                    return driverVersion;
                }
                catch (Exception ex)
                {
                    LogMessage("DriverVersion", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// The interface version number that this device supports.
        /// </summary>
        public short InterfaceVersion
        {
            get
            {
                try
                {
                    // This should work regardless of whether or not the driver is Connected, hence no CheckConnected method.
                    short interfaceVersion = TelescopeHardware.InterfaceVersion;
                    LogMessage("InterfaceVersion", interfaceVersion.ToString());
                    return interfaceVersion;
                }
                catch (Exception ex)
                {
                    LogMessage("InterfaceVersion", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// The short name of the driver, for display purposes
        /// </summary>
        public string Name
        {
            get
            {
                try
                {
                    // This should work regardless of whether or not the driver is Connected, hence no CheckConnected method.
                    string name = TelescopeHardware.Name;
                    LogMessage("Name Get", name);
                    return name;
                }
                catch (Exception ex)
                {
                    LogMessage("Name", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        #endregion

        #region ITelescope Implementation

        /// <summary>
        /// Stops a slew in progress.
        /// </summary>
        public void AbortSlew()
        {
            try
            {
                CheckConnected("AbortSlew");
                LogMessage("AbortSlew", $"Calling method.");
                // TelescopeHardware.AbortSlew();
                if (secondMountIsActive && SecondMount != null && SecondMount.Connected)
                {
                    SecondMount.AbortSlew();
                    LogMessage("AbortSlew", $"Aborted slew on the Second mount.");
                }
                else if (FirstMount != null && FirstMount.Connected)
                {
                    FirstMount.AbortSlew();
                    LogMessage("AbortSlew", $"Aborted slew on the First mount.");
                }
                LogMessage("AbortSlew", $"Completed.");
            }
            catch (Exception ex)
            {
                LogMessage("AbortSlew", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// The alignment mode of the mount (Alt/Az, Polar, German Polar).
        /// </summary>
        public AlignmentModes AlignmentMode
        {
            get
            {
                try
                {
                    AlignmentModes alignmentMode = AlignmentModes.algGermanPolar; // Default to German Polar if no mount is connected
                    CheckConnected("AlignmentMode");
                    // AlignmentModes alignmentMode = TelescopeHardware.AlignmentMode;
                    if (FirstMount != null && FirstMount.Connected)
                        alignmentMode = FirstMount.AlignmentMode;
                    LogMessage("AlignmentMode", alignmentMode.ToString());
                    return alignmentMode;
                }
                catch (Exception ex)
                {
                    LogMessage("AlignmentMode", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// The Altitude above the local horizon of the telescope's current position (degrees, positive up)
        /// </summary>
        public double Altitude
        {
            get
            {
                try
                {
                    double altitude = 0.00; // Default value
                    double azimuth = 0.00;
                    CheckConnected("Altitude");
                    // double altitude = TelescopeHardware.Altitude;
                    if (secondMountIsActive && SecondMount != null && SecondMount.Connected)
                    {
                        // MRXXX: DONE: Implement Coordinates Transformations
                        // see also get_Azimuth
                        azimuth = (FirstMount.SideOfPier == PierSide.pierEast) ? SecondMount.Azimuth - 90.0 : SecondMount.Azimuth + 90.0;
                        azimuth = Range.Range360(azimuth);
                        // Calculate vector = HA + DEC of the First mount....
                        double[] vector = Coordinate.AltAz2HaDec(SecondMount.Altitude, azimuth, FirstMount.Declination);
                        // Calculate actual HA by adding HA of the first mount
                        azimuth = vector[0] + FirstMount.SiderealTime - FirstMount.RightAscension;
                        vector[0] = Range.Range24(azimuth);
                        // Calculate back Altitude and Azimuth via FirstMount coordinates transform
                        double[] vector2 = Coordinate.HaDec2AltAz(vector[0], vector[1], FirstMount.SiteLatitude);
                        altitude = vector2[0];  // Altitude
                        // altitude = SecondMount.Altitude;  // DONE implemented, not needed more
                    }
                    else if (FirstMount != null && FirstMount.Connected)
                    {
                        altitude = FirstMount.Altitude;
                    }
                    LogMessage("Altitude", altitude.ToString());
                    return altitude;
                }
                catch (Exception ex)
                {
                    LogMessage("Altitude", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// The area of the telescope's aperture, taking into account any obstructions (square meters)
        /// </summary>
        public double ApertureArea
        {
            get
            {
                try
                {
                    double apertureArea = 0.0001; // Default value to avoid divide by zero errors
                    CheckConnected("ApertureArea");
                    // double apertureArea = TelescopeHardware.ApertureArea;
                    if (FirstMount != null && FirstMount.Connected)
                        apertureArea = FirstMount.ApertureArea;
                    LogMessage("ApertureArea", apertureArea.ToString());
                    return apertureArea;
                }
                catch (Exception ex)
                {
                    LogMessage("ApertureArea", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// The telescope's effective aperture diameter (meters)
        /// </summary>
        public double ApertureDiameter
        {
            get
            {
                try
                {
                    double apertureDiameter = 0.01; // Default value to avoid divide by zero errors
                    CheckConnected("ApertureDiameter");
                    // double apertureDiameter = TelescopeHardware.ApertureDiameter;
                    if (FirstMount != null && FirstMount.Connected)
                        apertureDiameter = FirstMount.ApertureDiameter;
                    LogMessage("ApertureDiameter", apertureDiameter.ToString());
                    return apertureDiameter;
                }
                catch (Exception ex)
                {
                    LogMessage("ApertureDiameter", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// True if the telescope is stopped in the Home position. Set only following a <see cref="FindHome"></see> operation,
        /// and reset with any slew operation. This property must be False if the telescope does not support homing.
        /// </summary>
        public bool AtHome
        {
            get
            {
                try
                {
                    bool atHome = true; // Default value
                    CheckConnected("AtHome");
                    // bool atHome = TelescopeHardware.AtHome;
                    // While second mount is active, check status of the second mount first
                    if (atHome && secondMountIsActive && SecondMount != null && SecondMount.Connected)
                        atHome = SecondMount.AtHome;
                    // Check status of the firest mount
                    if (atHome && FirstMount != null && FirstMount.Connected)
                        atHome = FirstMount.AtHome;
                    LogMessage("AtHome", atHome.ToString());
                    return atHome;
                }
                catch (Exception ex)
                {
                    LogMessage("AtHome", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// True if the telescope has been put into the parked state by the <see cref="Park" /> method. Set False by calling the Unpark() method.
        /// </summary>
        public bool AtPark
        {
            get
            {
                try
                {
                    bool atPark = true;
                    CheckConnected("AtPark");
                    // bool atPark = TelescopeHardware.AtPark;
                    // While second mount is active, check status of the second mount first
                    if (atPark && secondMountIsActive && SecondMount != null && SecondMount.Connected)
                        atPark = SecondMount.AtPark;
                    // Deactivate the second mount when it is parked
                    if (atPark && secondMountIsActive)
                        secondMountIsActive = false;
                    // Check status of the firest mount
                    if (atPark && FirstMount != null && FirstMount.Connected)
                        atPark = FirstMount.AtPark;
                    LogMessage("AtPark", atPark.ToString());
                    return atPark;
                }
                catch (Exception ex)
                {
                    LogMessage("AtPark", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// Determine the rates at which the telescope may be moved about the specified axis by the <see cref="MoveAxis" /> method.
        /// </summary>
        /// <param name="axis">The axis about which rate information is desired (TelescopeAxes value)</param>
        /// <returns>Collection of <see cref="IRate" /> rate objects</returns>
        public IAxisRates AxisRates(TelescopeAxes axis)
        {
            try
            {
                IAxisRates axisRates = new AxisRates(axis);
                CheckConnected("AxisRates");
                // IAxisRates axisRates = TelescopeHardware.AxisRates(axis);
                if (FirstMount != null && FirstMount.Connected)
                    axisRates = FirstMount.AxisRates(axis);
                LogMessage("AxisRates", $"Axis: {axis} returned {axisRates.Count} rates.");
                return axisRates;
            }
            catch (Exception ex)
            {
                LogMessage("AxisRates", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// The azimuth at the local horizon of the telescope's current position (degrees, North-referenced, positive East/clockwise).
        /// </summary>
        public double Azimuth
        {
            get
            {
                try
                {
                    double azimuth = 0.00; // Default value
                    CheckConnected("Azimuth");
                    // double azimuth = TelescopeHardware.Azimuth;
                    if (secondMountIsActive && SecondMount != null && SecondMount.Connected)
                    {
                        // MRXXX: DONE: Implement Coordinates Transformations
                        // see also get_Altitude
                        azimuth = (FirstMount.SideOfPier == PierSide.pierEast) ? SecondMount.Azimuth - 90.0 : SecondMount.Azimuth + 90.0;
                        azimuth = Range.Range360(azimuth);
                        // Calculate vector = HA + DEC of the First mount....
                        double[] vector = Coordinate.AltAz2HaDec(SecondMount.Altitude, azimuth, FirstMount.Declination);
                        // Calculate actual HA by adding HA of the first mount
                        azimuth = vector[0] + FirstMount.SiderealTime - FirstMount.RightAscension;
                        vector[0] = Range.Range24(azimuth);
                        // Calculate back Altitude and Azimuth via FirstMount coordinates transform
                        double[] vector2 = Coordinate.HaDec2AltAz(vector[0], vector[1], FirstMount.SiteLatitude);
                        azimuth = vector2[1];  // Azimuth
                        // azimuth = SecondMount.Azimuth; // DONE implemented, not needed more
                    }
                    else if (FirstMount != null && FirstMount.Connected)
                    {
                        azimuth = FirstMount.Azimuth;
                    }
                    LogMessage("Azimuth", azimuth.ToString());
                    return azimuth;
                }
                catch (Exception ex)
                {
                    LogMessage("Azimuth", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// True if this telescope is capable of programmed finding its home position (<see cref="FindHome" /> method).
        /// </summary>
        public bool CanFindHome
        {
            get
            {
                try
                {
                    bool canFindHome = false; // Default value
                    CheckConnected("CanFindHome");
                    // bool canFindHome = TelescopeHardware.CanFindHome;
                    if (FirstMount != null && FirstMount.Connected)
                        canFindHome = FirstMount.CanFindHome;
                    LogMessage("CanFindHome", canFindHome.ToString());
                    return canFindHome;
                }
                catch (Exception ex)
                {
                    LogMessage("CanFindHome", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// True if this telescope can move the requested axis
        /// </summary>
        public bool CanMoveAxis(TelescopeAxes axis)
        {
            try
            {
                bool canMoveAxis = false;
                CheckConnected("CanMoveAxis");
                // bool canMoveAxis = TelescopeHardware.CanMoveAxis(axis);
                if (FirstMount != null && FirstMount.Connected)
                    canMoveAxis = FirstMount.CanMoveAxis(axis);
                LogMessage("CanMoveAxis", $"Axis: {axis} returned {canMoveAxis}.");
                return canMoveAxis;
            }
            catch (Exception ex)
            {
                LogMessage("CanMoveAxis", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// True if this telescope is capable of programmed parking (<see cref="Park" />method)
        /// </summary>
        public bool CanPark
        {
            get
            {
                try
                {
                    bool canPark = false; // Default value
                    CheckConnected("CanPark");
                    // bool canPark = TelescopeHardware.CanPark;
                    if (FirstMount != null && FirstMount.Connected)
                        canPark = FirstMount.CanPark;
                    LogMessage("CanPark", canPark.ToString());
                    return canPark;
                }
                catch (Exception ex)
                {
                    LogMessage("CanPark", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// True if this telescope is capable of software-pulsed guiding (via the <see cref="PulseGuide" /> method)
        /// </summary>
        public bool CanPulseGuide
        {
            get
            {
                try
                {
                    bool canPulseGuide = false; // Default value
                    CheckConnected("CanPulseGuide");
                    // bool canPulseGuide = TelescopeHardware.CanPulseGuide;
                    if (FirstMount != null && FirstMount.Connected)
                        canPulseGuide = FirstMount.CanPulseGuide;
                    LogMessage("CanPulseGuide", canPulseGuide.ToString());
                    return canPulseGuide;
                }
                catch (Exception ex)
                {
                    LogMessage("CanPulseGuide", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// True if the <see cref="DeclinationRate" /> property can be changed to provide offset tracking in the declination axis.
        /// </summary>
        public bool CanSetDeclinationRate
        {
            get
            {
                try
                {
                    bool canSetDeclinationRate = false;
                    CheckConnected("CanSetDeclinationRate");
                    // bool canSetDeclinationRate = TelescopeHardware.CanSetDeclinationRate;
                    if (FirstMount != null && FirstMount.Connected)
                        canSetDeclinationRate = FirstMount.CanSetDeclinationRate;
                    LogMessage("CanSetDeclinationRate", canSetDeclinationRate.ToString());
                    return canSetDeclinationRate;
                }
                catch (Exception ex)
                {
                    LogMessage("CanSetDeclinationRate", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// True if the guide rate properties used for <see cref="PulseGuide" /> can be adjusted.
        /// </summary>
        public bool CanSetGuideRates
        {
            get
            {
                try
                {
                    bool canSetGuideRates = false; // Default value
                    CheckConnected("CanSetGuideRates");
                    if (FirstMount != null && FirstMount.Connected)
                        canSetGuideRates = FirstMount.CanSetGuideRates;
                    LogMessage("CanSetGuideRates", canSetGuideRates.ToString());
                    return canSetGuideRates;
                }
                catch (Exception ex)
                {
                    LogMessage("CanSetGuideRates", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// True if this telescope is capable of programmed setting of its park position (<see cref="SetPark" /> method)
        /// </summary>
        public bool CanSetPark
        {
            get
            {
                try
                {
                    bool canSetPark = false;
                    CheckConnected("CanSetPark");
                    if (FirstMount != null && FirstMount.Connected)
                        canSetPark = FirstMount.CanSetPark;
                    LogMessage("CanSetPark", canSetPark.ToString());
                    return canSetPark;
                }
                catch (Exception ex)
                {
                    LogMessage("CanSetPark", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// True if the <see cref="SideOfPier" /> property can be set, meaning that the mount can be forced to flip.
        /// </summary>
        public bool CanSetPierSide
        {
            get
            {
                try
                {
                    bool canSetPierSide = false;
                    CheckConnected("CanSetPierSide");
                    if (FirstMount != null && FirstMount.Connected)
                        canSetPierSide = FirstMount.CanSetPierSide;
                    LogMessage("CanSetPierSide", canSetPierSide.ToString());
                    return canSetPierSide;
                }
                catch (Exception ex)
                {
                    LogMessage("CanSetPierSide", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// True if the <see cref="RightAscensionRate" /> property can be changed to provide offset tracking in the right ascension axis.
        /// </summary>
        public bool CanSetRightAscensionRate
        {
            get
            {
                try
                {
                    bool canSetRightAscensionRate = false;
                    CheckConnected("CanSetRightAscensionRate");
                    if (FirstMount != null && FirstMount.Connected)
                        canSetRightAscensionRate = FirstMount.CanSetRightAscensionRate;
                    LogMessage("CanSetRightAscensionRate", canSetRightAscensionRate.ToString());
                    return canSetRightAscensionRate;
                }
                catch (Exception ex)
                {
                    LogMessage("CanSetRightAscensionRate", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// True if the <see cref="Tracking" /> property can be changed, turning telescope sidereal tracking on and off.
        /// </summary>
        public bool CanSetTracking
        {
            get
            {
                try
                {
                    bool canSetTracking = false;
                    CheckConnected("CanSetTracking");
                    if (FirstMount != null && FirstMount.Connected)
                        canSetTracking = FirstMount.CanSetTracking;
                    LogMessage("CanSetTracking", canSetTracking.ToString());
                    return canSetTracking;
                }
                catch (Exception ex)
                {
                    LogMessage("CanSetTracking", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// True if this telescope is capable of programmed slewing (synchronous or asynchronous) to equatorial coordinates
        /// </summary>
        public bool CanSlew
        {
            get
            {
                try
                {
                    bool canSlew = false;
                    CheckConnected("CanSlew");
                    if (FirstMount != null && FirstMount.Connected)
                        canSlew = FirstMount.CanSlew;
                    LogMessage("CanSlew", canSlew.ToString());
                    return canSlew;
                }
                catch (Exception ex)
                {
                    LogMessage("CanSlew", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// True if this telescope is capable of programmed slewing (synchronous or asynchronous) to local horizontal coordinates
        /// </summary>
        public bool CanSlewAltAz
        {
            get
            {
                try
                {
                    bool canSlewAltAz = false;
                    CheckConnected("CanSlewAltAz");
                    if (FirstMount != null && FirstMount.Connected)
                        canSlewAltAz = FirstMount.CanSlewAltAz;
                    LogMessage("CanSlewAltAz", canSlewAltAz.ToString());
                    return canSlewAltAz;
                }
                catch (Exception ex)
                {
                    LogMessage("CanSlewAltAz", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// True if this telescope is capable of programmed asynchronous slewing to local horizontal coordinates
        /// </summary>
        public bool CanSlewAltAzAsync
        {
            get
            {
                try
                {
                    bool canSlewAltAzAsync = false;
                    CheckConnected("CanSlewAltAzAsync");
                    // bool canSlewAltAzAsync = TelescopeHardware.CanSlewAltAzAsync;
                    if (FirstMount != null && FirstMount.Connected)
                        canSlewAltAzAsync = FirstMount.CanSlewAltAzAsync;
                    LogMessage("CanSlewAltAzAsync", canSlewAltAzAsync.ToString());
                    return canSlewAltAzAsync;
                }
                catch (Exception ex)
                {
                    LogMessage("CanSlewAltAzAsync", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// True if this telescope is capable of programmed asynchronous slewing to equatorial coordinates.
        /// </summary>
        public bool CanSlewAsync
        {
            get
            {
                try
                {
                    bool canSlewAsync = false;
                    CheckConnected("CanSlewAsync");
                    if (FirstMount != null && FirstMount.Connected)
                        canSlewAsync = FirstMount.CanSlewAsync;
                    LogMessage("CanSlewAsync", canSlewAsync.ToString());
                    return canSlewAsync;
                }
                catch (Exception ex)
                {
                    LogMessage("CanSlewAsync", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// True if this telescope is capable of programmed syncing to equatorial coordinates.
        /// </summary>
        public bool CanSync
        {
            get
            {
                try
                {
                    bool canSync = false;
                    CheckConnected("CanSync");
                    if (FirstMount != null && FirstMount.Connected)
                        canSync = FirstMount.CanSync;
                    LogMessage("CanSync", canSync.ToString());
                    return canSync;
                }
                catch (Exception ex)
                {
                    LogMessage("CanSync", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// True if this telescope is capable of programmed syncing to local horizontal coordinates
        /// </summary>
        public bool CanSyncAltAz
        {
            get
            {
                try
                {
                    bool canSyncAltAz = false;
                    CheckConnected("CanSyncAltAz");
                    if (FirstMount != null && FirstMount.Connected)
                        canSyncAltAz = FirstMount.CanSyncAltAz;
                    LogMessage("CanSyncAltAz", canSyncAltAz.ToString());
                    return canSyncAltAz;
                }
                catch (Exception ex)
                {
                    LogMessage("CanSyncAltAz", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// True if this telescope is capable of programmed unparking (<see cref="Unpark" /> method).
        /// </summary>
        public bool CanUnpark
        {
            get
            {
                try
                {
                    bool canUnpark = false;
                    CheckConnected("CanUnpark");
                    if (FirstMount != null && FirstMount.Connected)
                        canUnpark = FirstMount.CanUnpark;
                    LogMessage("CanUnpark", canUnpark.ToString());
                    return canUnpark;
                }
                catch (Exception ex)
                {
                    LogMessage("CanUnpark", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// The declination (degrees) of the telescope's current equatorial coordinates, in the coordinate system given by the <see cref="EquatorialSystem" /> property.
        /// Reading the property will raise an error if the value is unavailable.
        /// </summary>
        public double Declination
        {
            get
            {
                try
                {
                    double declination = 90.00;  // At parking position, default value
                    double azimuth = 0.00; 
                    CheckConnected("Declination");
                    // double declination = TelescopeHardware.Declination;
                    if (secondMountIsActive && SecondMount != null && SecondMount.Connected)
                    {
                        // MRXXX: DONE: Implement Coordinates Transformations
                        // see also get_RightAscension
                        azimuth = (FirstMount.SideOfPier == PierSide.pierEast) ? SecondMount.Azimuth - 90.0 : SecondMount.Azimuth + 90.0;
                        azimuth = Range.Range360(azimuth);
                        // Calculate vector = HA + DEC of the First mount....
                        double[] vector = Coordinate.AltAz2HaDec(SecondMount.Altitude, azimuth, FirstMount.Declination);
                        declination = vector[1];  // Declination
                        // declination = SecondMount.Declination; // DONE implemented, not needed more
                    }
                    else if (FirstMount != null && FirstMount.Connected)
                    {
                        declination = FirstMount.Declination;
                    }
                    LogMessage("Declination", declination.ToString());
                    return declination;
                }
                catch (Exception ex)
                {
                    LogMessage("Declination", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// The declination tracking rate (arc-seconds per SI second, default = 0.0)
        /// </summary>
        public double DeclinationRate
        {
            get
            {
                try
                {
                    double declinationRate = 0.0;  // Default value
                    CheckConnected("DeclinationRate Get");
                    // double declinationRate = TelescopeHardware.DeclinationRate;
                    if (FirstMount != null && FirstMount.Connected)
                        declinationRate = FirstMount.DeclinationRate;
                    LogMessage("DeclinationRate Get", declinationRate.ToString());
                    return declinationRate;
                }
                catch (Exception ex)
                {
                    LogMessage("DeclinationRate Get", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
            set
            {
                try
                {
                    CheckConnected("DeclinationRate Set");
                    LogMessage("DeclinationRate Set", value.ToString());
                    // TelescopeHardware.DeclinationRate = value;
                    if (FirstMount != null && FirstMount.Connected)
                        FirstMount.DeclinationRate = value;
                }
                catch (Exception ex)
                {
                    LogMessage("DeclinationRate Set", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// Predict side of pier for German equatorial mounts at the provided coordinates
        /// </summary>
        public PierSide DestinationSideOfPier(double rightAscension, double declination)
        {
            try
            {
                PierSide destinationSideOfPier = PierSide.pierEast;
                CheckConnected("DestinationSideOfPier");
                // PierSide destinationSideOfPier = TelescopeHardware.DestinationSideOfPier(rightAscension, declination);
                // MRXXX: NONE: Implement Coordinates Transformations - not needed?
                if (FirstMount != null && FirstMount.Connected)
                    destinationSideOfPier = FirstMount.DestinationSideOfPier(rightAscension, declination);
                LogMessage("DestinationSideOfPier", $"RA: {rightAscension}, Dec: {declination} - {destinationSideOfPier}.");
                return destinationSideOfPier;
            }
            catch (Exception ex)
            {
                LogMessage("DestinationSideOfPier", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// Return the device's operational state in one call
        /// </summary>
        public IStateValueCollection DeviceState
        {
            get
            {
                try
                {
                    CheckConnected("DeviceState");

                    string msg = "";

                    // Create an array list to hold the IStateValue entries
                    List<IStateValue> deviceState = new List<IStateValue>();

                    // Add one entry for each operational state, if possible
                    try { deviceState.Add(new StateValue(nameof(ITelescopeV4.Altitude), Altitude)); } catch { }
                    try { deviceState.Add(new StateValue(nameof(ITelescopeV4.AtHome), AtHome)); } catch { }
                    try { deviceState.Add(new StateValue(nameof(ITelescopeV4.AtPark), AtPark)); } catch { }
                    try { deviceState.Add(new StateValue(nameof(ITelescopeV4.Azimuth), Azimuth)); } catch { }
                    try { deviceState.Add(new StateValue(nameof(ITelescopeV4.Declination), Declination)); } catch { }
                    try { deviceState.Add(new StateValue(nameof(ITelescopeV4.IsPulseGuiding), IsPulseGuiding)); } catch { }
                    try { deviceState.Add(new StateValue(nameof(ITelescopeV4.RightAscension), RightAscension)); } catch { }
                    try { deviceState.Add(new StateValue(nameof(ITelescopeV4.SideOfPier), SideOfPier)); } catch { }
                    try { deviceState.Add(new StateValue(nameof(ITelescopeV4.SiderealTime), SiderealTime)); } catch { }
                    try { deviceState.Add(new StateValue(nameof(ITelescopeV4.Slewing), Slewing)); } catch { }
                    try { deviceState.Add(new StateValue(nameof(ITelescopeV4.Tracking), Tracking)); } catch { }
                    try { deviceState.Add(new StateValue(nameof(ITelescopeV4.UTCDate), UTCDate)); } catch { }
                    // MRXXX: DONE: add all other properties not in ITelescopeV4
                    try { deviceState.Add(new StateValue(nameof(secondMountIsActive), secondMountIsActive)); } catch { }
                    // Actual date and time
                    try { deviceState.Add(new StateValue(DateTime.Now)); } catch { }

                    var r = new StateValueCollection(deviceState);

                    for (var index = 0; index < r.Count; index++)
                    {
                        var a = r[index];
                        msg += $"{a.Name}-{a.Value}|";
                    }

                    LogMessage("DeviceState", msg);

                    // Return the overall device state
                    return r;

                }
                catch (Exception ex)
                {
                    LogMessage("DeviceState", $"Threw an exception: {ex.Message}\r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// True if the telescope or driver applies atmospheric refraction to coordinates.
        /// </summary>
        public bool DoesRefraction
        {
            get
            {
                try
                {
                    bool doesRefraction = false;
                    CheckConnected("DoesRefraction Get");
                    // bool doesRefraction = TelescopeHardware.DoesRefraction;
                    if (FirstMount != null && FirstMount.Connected)
                        doesRefraction = FirstMount.DoesRefraction;
                    LogMessage("DoesRefraction Get", doesRefraction.ToString());
                    return doesRefraction;
                }
                catch (Exception ex)
                {
                    LogMessage("DoesRefraction Get", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
            set
            {
                try
                {
                    CheckConnected("DoesRefraction Get");
                    LogMessage("DoesRefraction Set", value.ToString());
                    // TelescopeHardware.DoesRefraction = value;
                    if (FirstMount != null && FirstMount.Connected)
                        FirstMount.DoesRefraction = value;
                }
                catch (Exception ex)
                {
                    LogMessage("DoesRefraction Set", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// Equatorial coordinate system used by this telescope (e.g. Topocentric or J2000).
        /// </summary>
        public EquatorialCoordinateType EquatorialSystem
        {
            get
            {
                try
                {
                    EquatorialCoordinateType equatorialSystem = EquatorialCoordinateType.equTopocentric;
                    CheckConnected("EquatorialSystem");
                    // EquatorialCoordinateType equatorialSystem = TelescopeHardware.EquatorialSystem;
                    if (FirstMount != null && FirstMount.Connected) 
                        equatorialSystem = FirstMount.EquatorialSystem;
                    LogMessage("EquatorialSystem", equatorialSystem.ToString());
                    return equatorialSystem;
                }
                catch (Exception ex)
                {
                    LogMessage("EquatorialSystem", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// Locates the telescope's "home" position (synchronous)
        /// </summary>
        public void FindHome()
        {
            try
            {
                CheckConnected("FindHome");
                LogMessage("FindHome", $"Calling method.");
                // TelescopeHardware.FindHome();
                if (FirstMount != null && FirstMount.Connected)
                    FirstMount.FindHome();
                LogMessage("FindHome", $"Completed.");
            }
            catch (Exception ex)
            {
                LogMessage("FindHome", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// The telescope's focal length, meters
        /// </summary>
        public double FocalLength
        {
            get
            {
                try
                {
                    double focalLength = 1.0; // Default value
                    CheckConnected("FocalLength");
                    // double focalLength = TelescopeHardware.FocalLength;
                    if (FirstMount != null && FirstMount.Connected)
                        focalLength = FirstMount.FocalLength;
                    LogMessage("FocalLength", focalLength.ToString());
                    return focalLength;
                }
                catch (Exception ex)
                {
                    LogMessage("FocalLength", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// The current Declination movement rate offset for telescope guiding (degrees/sec)
        /// </summary>
        public double GuideRateDeclination
        {
            get
            {
                try
                {
                    double guideRateDeclination = 0.0; // Default value
                    CheckConnected("GuideRateDeclination Get");
                    // double guideRateDeclination = TelescopeHardware.GuideRateDeclination;
                    if (FirstMount != null && FirstMount.Connected)
                        guideRateDeclination = FirstMount.GuideRateDeclination;
                    LogMessage("GuideRateDeclination Get", guideRateDeclination.ToString());
                    return guideRateDeclination;
                }
                catch (Exception ex)
                {
                    LogMessage("GuideRateDeclination Get", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
            set
            {
                try
                {
                    CheckConnected("GuideRateDeclination Set");
                    LogMessage("GuideRateDeclination Set", value.ToString());
                    // TelescopeHardware.GuideRateDeclination = value;
                    if (FirstMount != null && FirstMount.Connected)
                        FirstMount.GuideRateDeclination = value;
                }
                catch (Exception ex)
                {
                    LogMessage("GuideRateDeclination Set", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// The current Right Ascension movement rate offset for telescope guiding (degrees/sec)
        /// </summary>
        public double GuideRateRightAscension
        {
            get
            {
                try
                {
                    double guideRateRightAscension = 0.0;  
                    CheckConnected("GuideRateRightAscension Get");
                    // double guideRateRightAscension = TelescopeHardware.GuideRateRightAscension;
                    if (FirstMount != null && FirstMount.Connected)
                        guideRateRightAscension = FirstMount.GuideRateRightAscension;
                    LogMessage("GuideRateRightAscension Get", guideRateRightAscension.ToString());
                    return guideRateRightAscension;
                }
                catch (Exception ex)
                {
                    LogMessage("GuideRateRightAscension Get", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
            set
            {
                try
                {
                    CheckConnected("GuideRateRightAscension Set");
                    LogMessage("GuideRateRightAscension Set", value.ToString());
                    // TelescopeHardware.GuideRateRightAscension = value;
                    if (FirstMount != null && FirstMount.Connected)
                        FirstMount.GuideRateRightAscension = value;
                }
                catch (Exception ex)
                {
                    LogMessage("GuideRateRightAscension Set", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// True if a <see cref="PulseGuide" /> command is in progress, False otherwise
        /// </summary>
        public bool IsPulseGuiding
        {
            get
            {
                try
                {
                    bool isPulseGuiding = false;
                    CheckConnected("IsPulseGuiding");
                    // bool isPulseGuiding = TelescopeHardware.IsPulseGuiding;
                    if (FirstMount != null && FirstMount.Connected)
                        isPulseGuiding = FirstMount.IsPulseGuiding;
                    LogMessage("IsPulseGuiding", isPulseGuiding.ToString());
                    return isPulseGuiding;
                }
                catch (Exception ex)
                {
                    LogMessage("IsPulseGuiding", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// Move the telescope in one axis at the given rate.
        /// </summary>
        /// <param name="axis">The physical axis about which movement is desired</param>
        /// <param name="rate">The rate of motion (deg/sec) about the specified axis</param>
        public void MoveAxis(TelescopeAxes axis, double rate)
        {
            try
            {
                CheckConnected("MoveAxis");
                LogMessage("MoveAxis", $"Calling method - Axis: {axis}, Rate: {rate}.");
                // TelescopeHardware.MoveAxis(axis, rate);
                if (FirstMount != null && FirstMount.Connected)
                    FirstMount.MoveAxis(axis, rate);
                LogMessage("MoveAxis", $"Completed.");
            }
            catch (Exception ex)
            {
                LogMessage("MoveAxis", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }


        /// <summary>
        /// Move the telescope to its park position, stop all motion (or restrict to a small safe range), and set <see cref="AtPark" /> to True.
        /// </summary>
        public void Park()
        {
            try
            {
                CheckConnected("Park");
                LogMessage("Park", $"Calling method.");
                // TelescopeHardware.Park();
                // Park both mounts in oposite way how they were unparked! 
                // Start with the SECOND mount, because it is on top of the FIRST mount and it can block the FIRST mount from parking if it is not parked first.
                if (SecondMount != null && SecondMount.Connected)
                    SecondMount.Park();
                if (FirstMount != null && FirstMount.Connected)
                    FirstMount.Park();
                LogMessage("Park", $"Completed.");
            }
            catch (Exception ex)
            {
                LogMessage("Park", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// Moves the scope in the given direction for the given interval or time at
        /// the rate given by the corresponding guide rate property
        /// </summary>
        /// <param name="direction">The direction in which the guide-rate motion is to be made</param>
        /// <param name="duration">The duration of the guide-rate motion (milliseconds)</param>
        public void PulseGuide(GuideDirections direction, int duration)
        {
            try
            {
                CheckConnected("PulseGuide");
                LogMessage("PulseGuide", $"Calling method.");
                // TelescopeHardware.PulseGuide(direction, duration);
                // Perform pulse guiding ONLY on the First mount; or eventually:
                // MRXXX: NONE: Implement Coordinates Transformations for PulseGuide??
                if (FirstMount != null && FirstMount.Connected)
                    FirstMount.PulseGuide(direction, duration);
                LogMessage("PulseGuide", $"Completed.");
            }
            catch (Exception ex)
            {
                LogMessage("PulseGuide", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// The right ascension (hours) of the telescope's current equatorial coordinates,
        /// in the coordinate system given by the EquatorialSystem property
        /// </summary>
        public double RightAscension
        {
            get
            {
                try
                {
                    double rightAscension = SiderealTime - 6.0; // Default value, Parking position, 6 hours offset from Sidereal Time
                    double azimuth = 0.00;
                    CheckConnected("RightAscension");
                    // double rightAscension = TelescopeHardware.RightAscension;
                    if (secondMountIsActive && SecondMount != null && SecondMount.Connected)
                    {
                        // MRXXX: DONE: Implement Coordinates Transformations
                        // see also get_Declination
                        azimuth = (FirstMount.SideOfPier == PierSide.pierEast) ? SecondMount.Azimuth - 90.0 : SecondMount.Azimuth + 90.0;
                        azimuth = Range.Range360(azimuth);
                        // Calculate vector = HA + DEC of the First mount....
                        double[] vector = Coordinate.AltAz2HaDec(SecondMount.Altitude, azimuth, FirstMount.Declination);
                        // Calculate actual RA by adding HA of the first mount
                        rightAscension = FirstMount.RightAscension - vector[0];
                        rightAscension = Range.Range24(rightAscension);
                        // rightAscension = SecondMount.RightAscension; // DONE implemented, not needed more
                    }
                    else if (FirstMount != null && FirstMount.Connected)
                    {
                        rightAscension = FirstMount.RightAscension;
                    }

                    // 0-24h values only!!
                    if (rightAscension < 0.0)
                        rightAscension += 24.0;
                    if (rightAscension >= 24.0)
                        rightAscension -= 24.0;

                    LogMessage("RightAscension", rightAscension.ToString());
                    return rightAscension;
                }
                catch (Exception ex)
                {
                    LogMessage("RightAscension", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// The right ascension tracking rate offset from sidereal (seconds per sidereal second, default = 0.0)
        /// </summary>
        public double RightAscensionRate
        {
            get
            {
                try
                {
                    double rightAscensionRate = 0.0;  // Default value
                    CheckConnected("RightAscensionRate Get");
                    // double rightAscensionRate = TelescopeHardware.RightAscensionRate;
                    if (FirstMount != null && FirstMount.Connected)
                        rightAscensionRate = FirstMount.RightAscensionRate;
                    LogMessage("RightAscensionRate Get", rightAscensionRate.ToString());
                    return rightAscensionRate;
                }
                catch (Exception ex)
                {
                    LogMessage("RightAscensionRate Get", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
            set
            {
                try
                {
                    CheckConnected("RightAscensionRate Set");
                    LogMessage("RightAscensionRate Set", value.ToString());
                    // TelescopeHardware.RightAscensionRate = value;
                    if (FirstMount != null && FirstMount.Connected)
                        FirstMount.RightAscensionRate = value;
                }
                catch (Exception ex)
                {
                    LogMessage("RightAscensionRate Set", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// Sets the telescope's park position to be its current position.
        /// </summary>
        public void SetPark()
        {
            try
            {
                CheckConnected("SetPark");
                LogMessage("SetPark", $"Calling method.");
                // TelescopeHardware.SetPark();
                if (FirstMount != null && FirstMount.Connected)
                    FirstMount.SetPark();
                LogMessage("SetPark", $"Completed.");
            }
            catch (Exception ex)
            {
                LogMessage("SetPark", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// Indicates the pointing state of the mount. Read the articles installed with the ASCOM Developer
        /// Components for more detailed information.
        /// </summary>
        public PierSide SideOfPier
        {
            get
            {
                try
                {
                    PierSide sideOfPier = PierSide.pierEast;
                    PierSide sideOfPier2 = PierSide.pierEast;
                    CheckConnected("SideOfPier Get");
                    // PierSide sideOfPier = TelescopeHardware.SideOfPier;
                    // MRXXX: NONE: Implement Coordinates Transformations
                    if (secondMountIsActive && SecondMount != null && SecondMount.Connected)
                        sideOfPier2 = SecondMount.SideOfPier;
                    else
                        sideOfPier2 = PierSide.pierUnknown;
                    if (FirstMount != null && FirstMount.Connected)
                        sideOfPier = FirstMount.SideOfPier;
                    else
                        sideOfPier = PierSide.pierUnknown;
                    LogMessage("SideOfPier Get", $"FirstMount: {sideOfPier}, SecondMount: {sideOfPier2}");
                    // Return side of the pier of the 1st mount. 
                    // Eventual meridian flip is initiated by position of 1st mount 
                    LogMessage("SideOfPier Get", sideOfPier.ToString());
                    return sideOfPier;
                }
                catch (Exception ex)
                {
                    LogMessage("SideOfPier Get", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
            set
            {
                try
                {
                    CheckConnected("SideOfPier Set");
                    LogMessage("SideOfPier Set", value.ToString());
                    // TelescopeHardware.SideOfPier = value;
                    // MRXXX: NONE: Implement Coordinates Transformations
                    // MRXXX: TODO: Continue HERE
                    // MRXXX: TODO: Implement Meridian flip on BOTH mounts; updating also coordinate transformation model!
                    if (FirstMount != null && FirstMount.Connected)
                        FirstMount.SideOfPier = value;
                }
                catch (Exception ex)
                {
                    LogMessage("SideOfPier Set", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// The local apparent sidereal time from the telescope's internal clock (hours, sidereal)
        /// </summary>
        public double SiderealTime
        {
            get
            {
                try
                {
                    double siderealTime = 0.0;  // Default value
                    CheckConnected("SiderealTime");
                    // double siderealTime = TelescopeHardware.SiderealTime;
                    // BOTH mounts have the same sideral time => take from the first mount only
                    if (FirstMount != null && FirstMount.Connected)
                        siderealTime = FirstMount.SiderealTime;
                    LogMessage("SiderealTime", siderealTime.ToString());
                    return siderealTime;
                }
                catch (Exception ex)
                {
                    LogMessage("SiderealTime", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// The elevation above mean sea level (meters) of the site at which the telescope is located
        /// </summary>
        public double SiteElevation
        {
            get
            {
                try
                {
                    double siteElevation = 0.0;
                    CheckConnected("SiteElevation Get");
                    // double siteElevation = TelescopeHardware.SiteElevation;
                    // BOTH mounts are in the same site => take from the first mount only
                    if (FirstMount != null && FirstMount.Connected)
                        siteElevation = FirstMount.SiteElevation;
                    LogMessage("SiteElevation Get", siteElevation.ToString());
                    return siteElevation;
                }
                catch (Exception ex)
                {
                    LogMessage("SiteElevation Get", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
            set
            {
                try
                {
                    CheckConnected("SiteElevation Set");
                    LogMessage("SiteElevation Set", value.ToString());
                    // TelescopeHardware.SiteElevation = value;
                    // BOTH mounts are in the same site => update the first mount only
                    if (FirstMount != null && FirstMount.Connected)
                        FirstMount.SiteElevation = value;
                }
                catch (Exception ex)
                {
                    LogMessage("SiteElevation Set", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// The geodetic(map) latitude (degrees, positive North, WGS84) of the site at which the telescope is located.
        /// </summary>
        public double SiteLatitude
        {
            get
            {
                try
                {
                    double siteLatitude = 0.0;
                    CheckConnected("SiteLatitude Get");
                    // double siteLatitude = TelescopeHardware.SiteLatitude;
                    // BOTH mounts are in the same site => take from the first mount only
                    if (FirstMount != null && FirstMount.Connected)
                        siteLatitude = FirstMount.SiteLatitude;
                    LogMessage("SiteLatitude Get", siteLatitude.ToString());
                    return siteLatitude;
                }
                catch (Exception ex)
                {
                    LogMessage("SiteLatitude Get", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
            set
            {
                try
                {
                    CheckConnected("SiteLatitude Set");
                    LogMessage("SiteLatitude Set", value.ToString());
                    // TelescopeHardware.SiteLatitude = value;
                    // BOTH mounts are in the same site => update the first mount only
                    if (FirstMount != null && FirstMount.Connected)
                        FirstMount.SiteLatitude = value;
                }
                catch (Exception ex)
                {
                    LogMessage("SiteLatitude Set", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// The longitude (degrees, positive East, WGS84) of the site at which the telescope is located.
        /// </summary>
        public double SiteLongitude
        {
            get
            {
                try
                {
                    double siteLongitude = 0.0;
                    CheckConnected("SiteLongitude Get");
                    // double siteLongitude = TelescopeHardware.SiteLongitude;
                    // BOTH mounts are in the same site => take from the first mount only
                    if (FirstMount != null && FirstMount.Connected)
                        siteLongitude = FirstMount.SiteLongitude;
                    LogMessage("SiteLongitude Get", siteLongitude.ToString());
                    return siteLongitude;
                }
                catch (Exception ex)
                {
                    LogMessage("SiteLongitude Get", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
            set
            {
                try
                {
                    CheckConnected("SiteLongitude Set");
                    LogMessage("SiteLongitude Set", value.ToString());
                    // TelescopeHardware.SiteLongitude = value;
                    // BOTH mounts are in the same site => update the first mount only
                    if (FirstMount != null && FirstMount.Connected)
                        FirstMount.SiteLongitude = value;
                }
                catch (Exception ex)
                {
                    LogMessage("SiteLongitude Set", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// Specifies a post-slew settling time (sec.).
        /// </summary>
        public short SlewSettleTime
        {
            get
            {
                try
                {
                    short slewSettleTime = 5;
                    CheckConnected("SlewSettleTime Get");
                    // short slewSettleTime = TelescopeHardware.SlewSettleTime;
                    // The settlement is needed only for the FIRST mount
                    if (FirstMount != null && FirstMount.Connected)
                        slewSettleTime = FirstMount.SlewSettleTime;
                    LogMessage("SlewSettleTime Get", slewSettleTime.ToString());
                    return slewSettleTime;
                }
                catch (Exception ex)
                {
                    LogMessage("SlewSettleTime Get", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
            set
            {
                try
                {
                    CheckConnected("SlewSettleTime Set");
                    LogMessage("SlewSettleTime Set", value.ToString());
                    // TelescopeHardware.SlewSettleTime = value;
                    // The settlement is needed only for the FIRST mount
                    if (FirstMount != null && FirstMount.Connected)
                        FirstMount.SlewSettleTime = value;
                }
                catch (Exception ex)
                {
                    LogMessage("SlewSettleTime Set", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// Move the telescope to the given local horizontal coordinates
        /// This method must be implemented if <see cref="CanSlewAltAz" /> returns True.
        /// It does not return until the slew is complete.
        /// </summary>
        public void SlewToAltAz(double azimuth, double altitude)
        {
            try
            {
                double local_HA = 0.00;  // local variable of Hour Angle - 0..24h
                CheckConnected("SlewToAltAz");
                LogMessage("SlewToAltAz", $"Calling method - Azimuth: {azimuth}, Altitude: {altitude}.");
                // TelescopeHardware.SlewToAltAz(azimuth, altitude);
                if (secondMountIsActive && SecondMount != null && SecondMount.Connected)
                {
                    // MRXXX: DONE: Implement Coordinates Transformations
                    // inverse transform see get_Azimuth, get_Altitude

                    // Calculate back First Mount HA+DEC from the input Altitude and Azimuth
                    // use FirstMount coordinates transform
                    double[] vector = Coordinate.AltAz2HaDec(altitude, azimuth, FirstMount.SiteLatitude);

                    // Calculate actual HA by adding HA of the first mount
                    local_HA = vector[0] + FirstMount.RightAscension - FirstMount.SiderealTime;
                    vector[0] = Range.Range24(local_HA);

                    // Calculate back Second Mount HA and DEC from HA + DEC of the First mount....
                    double[] vector2 = Coordinate.HaDec2AltAz(vector[0], vector[1], FirstMount.Declination);

                    // correct HA of the Second Mount by 90 degrees depending on Pier Side
                    vector2[1] = (FirstMount.SideOfPier == PierSide.pierEast) ? vector2[1] + 90.0 : vector2[1] - 90.0;
                    vector2[1] = Range.Range360(vector2[1]);
                    // vector2 is Altitide + Azimuth of the Second Mount

                    // MRXXX: NONE: Stop tracking of the First Mount?
                    // The tacking is stopped by client application ( NINA )
                    LogMessage("SlewToAltAz", $"SecondMount to ALT: {vector2[0]}, AZ: {vector2[1]}.");
                    SecondMount.SlewToAltAz(vector2[1], vector2[0]);

                } else if (FirstMount != null && FirstMount.Connected)
                {
                    FirstMount.SlewToAltAz(azimuth, altitude);
                }
                LogMessage("SlewToAltAz", $"Completed.");
            }
            catch (Exception ex)
            {
                LogMessage("SlewToAltAz", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// Move the telescope to the given local horizontal coordinates.
        /// This method must be implemented if <see cref="CanSlewAltAzAsync" /> returns True.
        /// It returns immediately, with <see cref="Slewing" /> set to True
        /// </summary>
        /// <param name="Azimuth">Azimuth to which to move</param>
        /// <param name="Altitude">Altitude to which to move to</param>
        [System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "VSTHRD200:Use \"Async\" suffix for async methods", Justification = "Public method name used for many years.")]
        public void SlewToAltAzAsync(double azimuth, double altitude)
        {
            try
            {
                double local_HA = 0.00;  // local variable of Hour Angle - 0..24h
                CheckConnected("SlewToAltAzAsync");
                LogMessage("SlewToAltAzAsync", $"Calling method - Azimuth: {azimuth}, Altitude: {altitude}.");
                // TelescopeHardware.SlewToAltAzAsync(azimuth, altitude);
                if (secondMountIsActive && SecondMount != null && SecondMount.Connected)
                {
                    // MRXXX: DONE: Implement Coordinates Transformations
                    // inverse transform see get_Azimuth, get_Altitude
                    // see also SlewToAltAz() method ( SAME code - re-use?? )

                    // Calculate back First Mount HA+DEC from the input Altitude and Azimuth
                    // use FirstMount coordinates transform
                    double[] vector = Coordinate.AltAz2HaDec(altitude, azimuth, FirstMount.SiteLatitude);

                    // Calculate actual HA by adding HA of the first mount
                    local_HA = vector[0] + FirstMount.RightAscension - FirstMount.SiderealTime;
                    vector[0] = Range.Range24(local_HA);

                    // Calculate back Second Mount HA and DEC from HA + DEC of the First mount....
                    double[] vector2 = Coordinate.HaDec2AltAz(vector[0], vector[1], FirstMount.Declination);

                    // correct HA of the Second Mount by 90 degrees depending on Pier Side
                    vector2[1] = (FirstMount.SideOfPier == PierSide.pierEast) ? vector2[1] + 90.0 : vector2[1] - 90.0;
                    vector2[1] = Range.Range360(vector2[1]);
                    // vector2 is Altitide + Azimuth of the Second Mount

                    // MRXXX: NONE: Stop tracking of the First Mount?
                    // The tacking is stopped by client application ( NINA )
                    LogMessage("SlewToAltAzAsync", $"SecondMount to ALT: {vector2[0]}, AZ: {vector2[1]}.");
                    SecondMount.SlewToAltAzAsync(vector2[1], vector2[0]);

                }
                else if (FirstMount != null && FirstMount.Connected)
                {
                    FirstMount.SlewToAltAzAsync(azimuth, altitude);
                }
                LogMessage("SlewToAltAzAsync", $"Completed.");
            }
            catch (Exception ex)
            {
                LogMessage("SlewToAltAzAsync", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// Move the telescope to the given equatorial coordinates.  
        /// This method must be implemented if <see cref="CanSlew" /> returns True.
        /// It does not return until the slew is complete.
        /// </summary>
        public void SlewToCoordinates(double rightAscension, double declination)
        {
            try
            {
                double localRA = 0.00;   // local RA for calculations
                CheckConnected("SlewToCoordinates");
                LogMessage("SlewToCoordinates", $"Calling method - RightAscension: {rightAscension}, Declination: {declination}.");

                // Update the target
                _targetRightAscension = rightAscension;
                _targetDeclination = declination;

                // TelescopeHardware.SlewToCoordinates(rightAscension, declination);
                if (secondMountIsActive && SecondMount != null && SecondMount.Connected)
                {
                    // MRXXX: DONE: Implement Coordinates Transformations
                    // inverse transform see get_RightAscension, get_Declination

                    // Calculate actual HA from RA by subtracting RA of the first mount
                    localRA = FirstMount.RightAscension - rightAscension;
                    localRA = Range.Range24(localRA);

                    // Calculate HA + DEC of the Second from adjusted input RA+DEC ( HA, DEC ) 
                    // Calculate back Second Mount HA and DEC from HA + DEC of the First mount....
                    double[] vector = Coordinate.HaDec2AltAz(localRA, declination, FirstMount.Declination);

                    // correct HA of the Second Mount by 90 degrees depending on Pier Side
                    vector[1] = (FirstMount.SideOfPier == PierSide.pierEast) ? vector[1] + 90.0 : vector[1] - 90.0;
                    vector[1] = Range.Range360(vector[1]);
                    // vector is Altitide + Azimuth of the Second Mount

                    LogMessage("SlewToCoordinates", $"SecondMount to ALT: {vector[0]}, AZ: {vector[1]}.");
                    SecondMount.SlewToAltAz(vector[1], vector[0]);
                    // SecondMount.SlewToCoordinates(rightAscension, declination); // DONE implemented, not needed more

                }
                else if (FirstMount != null && FirstMount.Connected)
                {
                    LogMessage("SlewToCoordinates", $"FirstMount to RA: {rightAscension}, DEC: {declination}.");
                    FirstMount.SlewToCoordinates(rightAscension, declination);
                }
                LogMessage("SlewToCoordinates", $"Completed.");
            }
            catch (Exception ex)
            {
                LogMessage("SlewToCoordinates", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// Move the telescope to the given equatorial coordinates.
        /// This method must be implemented if <see cref="CanSlewAsync" /> returns True.
        /// It returns immediately, with <see cref="Slewing" /> set to True
        /// </summary>
        [System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "VSTHRD200:Use \"Async\" suffix for async methods", Justification = "Public method name used for many years.")]
        public void SlewToCoordinatesAsync(double rightAscension, double declination)
        {
            try
            {
                double localRA = 0.00;   // local RA for calculations
                CheckConnected("SlewToCoordinatesAsync");
                LogMessage("SlewToCoordinatesAsync", $"Calling method - RightAscension: {rightAscension}, Declination: {declination}.");

                // Update the target
                _targetRightAscension = rightAscension;
                _targetDeclination = declination;

                // TelescopeHardware.SlewToCoordinatesAsync(rightAscension, declination);
                if (secondMountIsActive && SecondMount != null && SecondMount.Connected)
                {
                    // MRXXX: DONE: Implement Coordinates Transformations
                    // inverse transform see get_RightAscension, get_Declination

                    // Calculate actual HA from RA by subtracting RA of the first mount
                    localRA = FirstMount.RightAscension - rightAscension;
                    localRA = Range.Range24(localRA);
                    // LogMessage("SlewToCoordinatesAsync", $"LocalRA: {localRA} .");

                    // Calculate HA + DEC of the Second from adjusted input RA+DEC ( HA, DEC ) 
                    // Calculate back Second Mount HA and DEC from HA + DEC of the First mount....
                    double[] vector = Coordinate.HaDec2AltAz(localRA, declination, FirstMount.Declination);
                    // LogMessage("SlewToCoordinatesAsync", $"HaDec2AltAz(,,{FirstMount.Declination}) returned vector[0,1]: {vector[0]}, {vector[1]} .");

                    // correct HA of the Second Mount by 90 degrees depending on Pier Side
                    vector[1] = (FirstMount.SideOfPier == PierSide.pierEast) ? vector[1] + 90.0 : vector[1] - 90.0;
                    vector[1] = Range.Range360(vector[1]);
                    // vector is Altitide + Azimuth of the Second Mount
                    // LogMessage("SlewToCoordinatesAsync", $"vector adjusted by side of pier {FirstMount.SideOfPier} to vector[0,1]: {vector[0]}, {vector[1]} .");

                    LogMessage("SlewToCoordinatesAsync", $"SecondMount to ALT: {vector[0]}, AZ: {vector[1]}.");
                    SecondMount.SlewToAltAzAsync(vector[1], vector[0]);
                    // SecondMount.SlewToCoordinatesAsync(rightAscension, declination); // DONE implemented, not needed more

                }
                else if (FirstMount != null && FirstMount.Connected)
                {
                    LogMessage("SlewToCoordinatesAsync", $"FirstMount to RA: {rightAscension}, DEC: {declination}.");
                    FirstMount.SlewToCoordinatesAsync(rightAscension, declination);
                }
                LogMessage("SlewToCoordinatesAsync", $"Completed.");
            }
            catch (Exception ex)
            {
                LogMessage("SlewToCoordinatesAsync", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// Move the telescope to the <see cref="TargetRightAscension" /> and <see cref="TargetDeclination" /> coordinates.
        /// This method must be implemented if <see cref="CanSlew" /> returns True.
        /// It does not return until the slew is complete.
        /// </summary>
        public void SlewToTarget()
        {
            try
            {
                // MRXXX: NONE: Implement Coordinates Transformations
                CheckConnected("SlewToTarget");
                LogMessage("SlewToTarget", $"Calling method.");
                if (double.IsNaN(_targetRightAscension) || double.IsNaN(_targetDeclination))
                    return;
                SlewToCoordinates(_targetRightAscension, _targetDeclination);
                // TelescopeHardware.SlewToTarget();
                LogMessage("SlewToTarget", $"Completed.");
            }
            catch (Exception ex)
            {
                LogMessage("SlewToTarget", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// Move the telescope to the <see cref="TargetRightAscension" /> and <see cref="TargetDeclination" />  coordinates.
        /// This method must be implemented if <see cref="CanSlewAsync" /> returns True.
        /// It returns immediately, with <see cref="Slewing" /> set to True
        /// </summary>
        [System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "VSTHRD200:Use \"Async\" suffix for async methods", Justification = "Public method name used for many years.")]
        public void SlewToTargetAsync()
        {
            try
            {
                // MRXXX: NONE: Implement Coordinates Transformations
                CheckConnected("SlewToTargetAsync");
                LogMessage("SlewToTargetAsync", $"Calling method.");
                if (double.IsNaN(_targetRightAscension) || double.IsNaN(_targetDeclination))
                    return;
                SlewToCoordinatesAsync(_targetRightAscension, _targetDeclination);
                // TelescopeHardware.SlewToTargetAsync();
                LogMessage("SlewToTargetAsync", $"Completed.");
            }
            catch (Exception ex)
            {
                LogMessage("SlewToTargetAsync", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// True if telescope is in the process of moving in response to one of the
        /// Slew methods or the <see cref="MoveAxis" /> method, False at all other times.
        /// </summary>
        public bool Slewing
        {
            get
            {
                try
                {
                    bool slewing = false;
                    CheckConnected("Slewing");
                    // bool slewing = TelescopeHardware.Slewing;
                    // MRXXX: DONE: Double mount is slewing when any connected mount is slewing
                    if (FirstMount != null && FirstMount.Connected)
                    {
                        slewing = slewing || FirstMount.Slewing;
                    }
                    if (secondMountIsActive && SecondMount != null && SecondMount.Connected)
                    {
                        slewing = slewing || SecondMount.Slewing;
                    }
                    LogMessage("Slewing", slewing.ToString());
                    return slewing;
                }
                catch (Exception ex)
                {
                    LogMessage("Slewing", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// Matches the scope's local horizontal coordinates to the given local horizontal coordinates.
        /// </summary>
        public void SyncToAltAz(double azimuth, double altitude)
        {
            try
            {
                CheckConnected("SyncToAltAz");
                LogMessage("SyncToAltAz", $"Calling method - Azimuth: {azimuth}, Altitude: {altitude}.");
                // TelescopeHardware.SyncToAltAz(azimuth, altitude);
                // MRXXX: NONE: update internal model after Slew and Center
                if (!secondMountIsActive && FirstMount != null && FirstMount.Connected)
                    FirstMount.SyncToAltAz(azimuth, altitude);
                LogMessage("SyncToAltAz", $"Completed.");
            }
            catch (Exception ex)
            {
                LogMessage("SyncToAltAz", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// Matches the scope's equatorial coordinates to the given equatorial coordinates.
        /// </summary>
        public void SyncToCoordinates(double rightAscension, double declination)
        {
            try
            {
                CheckConnected("SyncToCoordinates");
                LogMessage("SyncToCoordinates", $"Calling method - RightAscension: {rightAscension}, Declination: {declination}.");
                // TelescopeHardware.SyncToCoordinates(rightAscension, declination);
                _targetRightAscension = rightAscension;
                _targetDeclination = declination;
                // MRXXX: NONE: update internal model after Slew and Center
                if (!secondMountIsActive && FirstMount != null && FirstMount.Connected)
                    FirstMount.SyncToCoordinates(rightAscension, declination);
                LogMessage("SyncToCoordinates", $"Completed.");
            }
            catch (Exception ex)
            {
                LogMessage("SyncToCoordinates", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// Matches the scope's equatorial coordinates to the target equatorial coordinates.
        /// </summary>
        public void SyncToTarget()
        {
            try
            {
                CheckConnected("SyncToTarget");
                LogMessage("SyncToTarget", $"Calling method.");
                // TelescopeHardware.SyncToTarget();
                // MRXXX: NONE: update internal model after Slew and Center
                if (!secondMountIsActive && FirstMount != null && FirstMount.Connected)
                    FirstMount.SyncToTarget();
                LogMessage("SyncToTarget", $"Completed.");
            }
            catch (Exception ex)
            {
                LogMessage("SyncToTarget", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }

        /// <summary>
        /// The declination (degrees, positive North) for the target of an equatorial slew or sync operation
        /// </summary>
        public double TargetDeclination
        {
            get
            {
                try
                {
                    // MRXXX: NONE: Implement Coordinates Transformations
                    CheckConnected("TargetDeclination Get");
                    // double targetDeclination = TelescopeHardware.TargetDeclination;
                    if (double.IsNaN(_targetDeclination)) return 90.0; // Default value, Parking position
                    if (FirstMount == null || !FirstMount.Connected) return 90.0;

                    // return value of the Target Declination
                    LogMessage("TargetDeclination Get", _targetDeclination.ToString());
                    return _targetDeclination;
                }
                catch (Exception ex)
                {
                    LogMessage("TargetDeclination Get", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
            set
            {
                try
                {
                    CheckConnected("TargetDeclination Set");
                    if (double.IsNaN(value)) return;
                    if (FirstMount == null || !FirstMount.Connected) return;
                    // Chek if we are almost there :-)
                    if (!double.IsNaN(_targetDeclination) &&
                        (_targetDeclination - value) * (_targetDeclination - value) < 1e-6) return;
                    if (FirstMount == null || !FirstMount.Connected) return;

                    // Set the TargetDeclination
                    _targetDeclination = Range.Range90(value);
                    LogMessage("TargetDeclination Set", _targetDeclination.ToString());
                    // TelescopeHardware.TargetDeclination = value;
                }
                catch (Exception ex)
                {
                    LogMessage("TargetDeclination Set", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// The right ascension (hours) for the target of an equatorial slew or sync operation
        /// </summary>
        public double TargetRightAscension
        {
            get
            {
                try
                {
                    // MRXXX: NONE: Implement Coordinates Transformations
                    // Default value, Parking position, 6 hours before meridian
                    // 0-24h values only!!
                    double targetRightAscension = Range.Range24(SiderealTime - 6.0); 
                    CheckConnected("TargetRightAscension Get");
                    // double targetRightAscension = TelescopeHardware.TargetRightAscension;
                    if (double.IsNaN(_targetRightAscension)) return targetRightAscension;
                    if (FirstMount == null || !FirstMount.Connected) return targetRightAscension;

                    // return value of the Target RA
                    LogMessage("TargetRightAscension Get", _targetRightAscension.ToString());
                    return _targetRightAscension;
                }
                catch (Exception ex)
                {
                    LogMessage("TargetRightAscension Get", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
            set
            {
                try
                {
                    CheckConnected("TargetRightAscension Set");
                    if (double.IsNaN(value)) return;
                    if (FirstMount == null || !FirstMount.Connected) return;
                    // Chek if we are almost there :-)
                    if (!double.IsNaN(_targetRightAscension) &&
                        (_targetRightAscension - value) * (_targetRightAscension - value) < 1e-6) 
                        return;
                    if (FirstMount == null || !FirstMount.Connected) return;

                    // Set the TargetRightAscension
                    _targetRightAscension = Range.Range24(value);
                    LogMessage("TargetRightAscension Set", _targetRightAscension.ToString());
                    // TelescopeHardware.TargetRightAscension = value;
                }
                catch (Exception ex)
                {
                    LogMessage("TargetRightAscension Set", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// The state of the telescope's sidereal tracking drive.
        /// </summary>
        public bool Tracking
        {
            get
            {
                try
                {
                    bool tracking = false; // Default value
                    CheckConnected("Tracking Get");
                    // bool tracking = TelescopeHardware.Tracking;
                    // Only 1st mount is tracking
                    if (FirstMount != null && FirstMount.Connected)
                        tracking = FirstMount.Tracking;
                    LogMessage("Tracking Get", tracking.ToString());
                    return tracking;
                }
                catch (Exception ex)
                {
                    LogMessage("Tracking Get", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
            set
            {
                try
                {
                    CheckConnected("Tracking Set");
                    LogMessage("Tracking Set", value.ToString());
                    // TelescopeHardware.Tracking = value;
                    // Only 1st mount is tracking
                    if (FirstMount != null && FirstMount.Connected)
                        FirstMount.Tracking = value;
                }
                catch (Exception ex)
                {
                    LogMessage("Tracking Set", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// The current tracking rate of the telescope's sidereal drive
        /// </summary>
        public DriveRates TrackingRate
        {
            get
            {
                try
                {
                    DriveRates trackingRate = DriveRates.driveSidereal; // Default value
                    CheckConnected("TrackingRate Get");
                    // DriveRates trackingRate = TelescopeHardware.TrackingRate;
                    // Only 1st mount is tracking
                    if (FirstMount != null && FirstMount.Connected)
                        trackingRate = FirstMount.TrackingRate;
                    LogMessage("TrackingRate Get", trackingRate.ToString());
                    return trackingRate;
                }
                catch (Exception ex)
                {
                    LogMessage("TrackingRate Get", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
            set
            {
                try
                {
                    CheckConnected("TrackingRate Set");
                    LogMessage("TrackingRate Set", value.ToString());
                    // TelescopeHardware.TrackingRate = value;
                    // Only 1st mount is tracking
                    if (FirstMount != null && FirstMount.Connected)
                        FirstMount.TrackingRate = value;
                }
                catch (Exception ex)
                {
                    LogMessage("TrackingRate Set", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// Returns a collection of supported <see cref="DriveRates" /> values that describe the permissible
        /// values of the <see cref="TrackingRate" /> property for this telescope type.
        /// </summary>
        public ITrackingRates TrackingRates
        {
            get
            {
                try
                {
                    TrackingRates trackingRates = null;  // return variable of the right type :-)

                    CheckConnected("TrackingRates");
                    // ITrackingRates trackingRates = TelescopeHardware.TrackingRates;

                    // MRXXX: DONE: Implemented TrackingRates typing craziness!!!
                    if (FirstMount != null && FirstMount.Connected && firstMountTrackingRates == null)
                        firstMountTrackingRates = new TrackingRates(FirstMount.TrackingRates);

                    // Take first mount tracking rates if available, otherwise only simple version with one item Sideral Rate
                    if (firstMountTrackingRates != null)
                        trackingRates = firstMountTrackingRates;
                    else
                        trackingRates = simpleTrackingRates;

                    LogMessage("TrackingRates", trackingRates.ToString());
                    return trackingRates;
                }
                catch (Exception ex)
                {
                    LogMessage("TrackingRates", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
        }

        /// <summary>
        /// The UTC date/time of the telescope's internal clock
        /// </summary>
        public DateTime UTCDate
        {
            get
            {
                try
                {
                    DateTime utcDate = DateTime.UtcNow; // Default value
                    CheckConnected("UTCDate Get");
                    // DateTime utcDate = TelescopeHardware.UTCDate;
                    // BOTH mounts have the same UTC date/time => take from the first mount only
                    if (FirstMount != null && FirstMount.Connected)
                        utcDate = FirstMount.UTCDate;
                    LogMessage("UTCDate Get", utcDate.ToString());
                    return utcDate;
                }
                catch (Exception ex)
                {
                    LogMessage("UTCDate Get", $"Threw an exception: \r\n{ex}");
                    throw;
                }
            }
            set
            {
                try
                {
                    CheckConnected("UTCDate Set");
                    LogMessage("UTCDate Set!? ", value.ToString());
                    // TelescopeHardware.UTCDate = value;
                    // BOTH mounts have the same UTC date/time => set on the first mount only
                    if (FirstMount != null && FirstMount.Connected)
                        FirstMount.UTCDate = value;
                }
                catch (Exception ex)
                {
                    LogMessage("UTCDate Set", $"Threw an exception: \r\n{ex}");
                    // throw;
                    // MRXXX: no exception when UCT date is not set... 
                    return;
                }
            }
        }

        /// <summary>
        /// Takes telescope out of the Parked state.
        /// </summary>
        public void Unpark()
        {
            LogMessage("Unpark", $"Completed.");
            try
            {
                CheckConnected("Unpark");
                LogMessage("Unpark", $"Calling method.");
                // TelescopeHardware.Unpark();
                // Unpart the first mount and set active the first mount only
                if (FirstMount != null && FirstMount.Connected)
                {
                    FirstMount.Unpark();
                    secondMountIsActive = false;
                }
                LogMessage("Unpark", $"Completed.");
            }
            catch (Exception ex)
            {
                LogMessage("Unpark", $"Threw an exception: \r\n{ex}");
                throw;
            }
        }

        #endregion

        #region Private properties and methods
        // Useful properties and methods that can be used as required to help with driver development

        /// <summary>
        /// Use this function to throw an exception if we aren't connected to the hardware
        /// </summary>
        /// <param name="message"></param>
        private void CheckConnected(string message)
        {
            if (!connectedState)
            {
                throw new NotConnectedException($"{DriverDescription} ({DriverProgId}) is not connected: {message}");
            }
        }

        /// <summary>
        /// Log helper function that writes to the driver or local server loggers as required
        /// </summary>
        /// <param name="identifier">Identifier such as method name</param>
        /// <param name="message">Message to be logged.</param>
        private void LogMessage(string identifier, string message)
        {
            // This code is currently set to write messages to an individual driver log AND to the shared hardware log.

            // Write to the individual log for this specific instance (if enabled by the driver having a TraceLogger instance)
            if (tl != null)
            {
                tl.LogMessageCrLf(identifier, message); // Write to the individual driver log
            }

            // Write to the common hardware log shared by all running instances of the driver.
            TelescopeHardware.LogMessage(identifier, message); // Write to the local server logger
        }

        /// <summary>
        /// Read the trace state from the driver's Profile and enable / disable the trace log accordingly.
        /// </summary>
        private void SetTraceState()
        {
            // Take the trace state from the shared hardware log and set the driver's trace logger accordingly
            tl.Enabled = TelescopeHardware.tl.Enabled;
        }

        private void UpdateProfile(bool updateDriverProfile, bool updateMountProfiles)
        {
            bool firstMountUpdated = false;
            if (!updateDriverProfile && !updateMountProfiles) return;

            if (updateDriverProfile || string.IsNullOrEmpty(Latitude) || string.IsNullOrEmpty(Longitude))
            {
                if (FirstMount == null || !ConnectMount(1) || !FirstMount.Connected)
                {
                    LogMessage("Telescope.UpdateProfile", $"Cannot connect to the First mount => cannot update profile values.");
                    return;
                }

                double lat = FirstMount.SiteLatitude;
                double lon = FirstMount.SiteLongitude;
                if (lat < 0)
                    Latitude = lat.ToString() + "S";
                else
                    Latitude = lat.ToString() + "N";
                if (lon < 0)
                    Longitude = lon.ToString() + "W";
                else
                    Longitude = lon.ToString() + "E";
                profileValues.Latitude = Latitude;
                profileValues.Longitude = Longitude;
                firstMountUpdated = true;
                LogMessage("Telescope.UpdateProfile", $"Updated driver profile values {Latitude}, {Longitude}");
            }

            if (updateMountProfiles && !firstMountUpdated)
            {
                if (FirstMount == null || !ConnectMount(1) || !FirstMount.Connected)
                {
                    LogMessage("Telescope.UpdateProfile", $"Cannot connect to the First mount => cannot update profile values.");
                    return;
                }

                FirstMount.SiteLatitude = ParseGeographic(Latitude);
                FirstMount.SiteLongitude = ParseGeographic(Longitude);
                firstMountUpdated = true;
                LogMessage("Telescope.UpdateProfile", $"Updated first mount profile values {FirstMount.SiteLatitude}, {FirstMount.SiteLongitude}");
            }

            if (updateMountProfiles && SecondMount != null)
            {
                if (!ConnectMount(2) || !SecondMount.Connected)
                {
                    LogMessage("Telescope.UpdateProfile", $"Cannot connect to the Second mount => cannot update profile values.");
                    return;
                }
                SecondMount.SiteLatitude = ParseGeographic("89.99972N");  // MRXXX NORTH POLE trick!
                SecondMount.SiteLongitude = ParseGeographic(Longitude);
                LogMessage("Telescope.UpdateProfile", $"Updated second mount profile values {SecondMount.SiteLatitude}, {SecondMount.SiteLongitude}");
            }

            // Save updated values to Telescope profile...
            profileValues.Save();
            LogMessage("Telescope.UpdateProfile", $"Saved driver profile values.");

        }

        private bool ConnectMount(int ID)
        {
            ASCOM.DriverAccess.Telescope mount = null;
            if (ID == 1)
                mount = FirstMount;
            else if (ID == 2)
                mount = SecondMount;
            else
                return false;
            if (mount == null)
            {
                LogMessage("Telescope.ConnectMount", $"Cannot connect to the mount {ID}");
                return false;
            }
            if (!mount.Connected)
                mount.Connected = true;
            if (!mount.Connected)
            {
                LogMessage("Telescope.ConnectMount", $"Cannot connect to the mount {ID}");
                return false;
            }
            LogMessage("Telescope.ConnectMount", $"Connected to the mount {ID}, Name: {mount.Description}");
            return true;
        }

        private double ParseGeographic(string coordinate)
        {
            if (string.IsNullOrEmpty(coordinate))
                return 0.00;
            if (coordinate.EndsWith("N", StringComparison.OrdinalIgnoreCase) || coordinate.EndsWith("E", StringComparison.OrdinalIgnoreCase))
                return double.Parse(coordinate.Substring(0, coordinate.Length - 1));
            else if (coordinate.EndsWith("S", StringComparison.OrdinalIgnoreCase) || coordinate.EndsWith("W", StringComparison.OrdinalIgnoreCase))
                return -double.Parse(coordinate.Substring(0, coordinate.Length - 1));
            else
                return double.Parse(coordinate);
        }

        private bool ActivateSecondMount(bool value)
        {
            if (secondMountIsActive == value) return true;

            if (value)
            {
                // First mount must be connected and tracking
                if (FirstMount == null || !FirstMount.Connected)
                {
                    LogMessage("ActivateSecondMount", $"Cannot connect to the First mount => cannot activate second mount.");
                    return false;
                }

                // Unpark ( if needed ) and start tracking the first mount
                if (FirstMount.AtPark)
                    FirstMount.Unpark();
                FirstMount.Tracking = true;

                // Second mount must be connected
                if (SecondMount == null || !SecondMount.Connected)
                {
                    LogMessage("ActivateSecondMount", $"Cannot connect to the Second mount => cannot activate second mount.");
                    return false;
                }

                // Unpark ( if needed ) and stop tracking the second mount
                if (SecondMount.AtPark)
                    SecondMount.Unpark();
                SecondMount.Tracking = false;

                // set the second mount as "asctive" so that the driver knows to use it for all subsequent commands
                secondMountIsActive = true;
            }
            else
            {
                // Park the second mount if connected and stop tracking 
                if (SecondMount != null && SecondMount.Connected)
                {
                    SecondMount.Tracking = false;
                    SecondMount.Park();
                }
                secondMountIsActive = false;
            }
            return true;
        }

        private ArrayList AddActionPrefix(string prefix, ArrayList supportedActions)
        {
            ArrayList actions = new ArrayList();
            foreach (var action in supportedActions)
                actions.Add(string.Concat(prefix, action));
            return actions;
        }

        // MRXXX: DONE: Mozaic Move-Shot-Move implementation
        private bool GoToNextMozaic(int stepAzimuth, int stepAltitude)
        {
            int nextPosition;
            double targetAz;
            double targetAlt;
            double rotationAngle;
            int posX;
            int posY;

            // Basic safety checks
            if (!secondMountIsActive || SecondMount == null || !SecondMount.Connected)
                return false;

            // If there are no coverage data; mozaic is still NOT yet initialized
            if (MozaicCovered == null)
                MozaicInitialized = false;

            if (MozaicInitialized == false)
                InitializeMozaic();

            if (MozaicCovered == null || MozaicInitialized == false)
                return false;     // Cannot Initialize Mozaic

            // Calculate next position INDEX
            nextPosition = CalculateNext(stepAzimuth, stepAltitude);
            // when no need to move - mount mozaic was just initialized
            if (nextPosition == MozaicPosition)
                return false;          // NOT moved

            // Mark current position as covered
            if (MozaicInitialized && MozaicCovered != null)
                MozaicCovered[MozaicPosition] = true;

            LogMessage("GoToNextMozaic", $"MozaicPosition: {MozaicPosition}, NextPosition {nextPosition}");

            MozaicPosition = nextPosition;

            // Calculate X, Y index of current position
            posX = MozaicPosition % (2 * MozaicSteps[0] + 3);
            posY = MozaicPosition / (2 * MozaicSteps[0] + 3);

            // relative shift from the Mozaic Center
            posX -= (MozaicSteps[0] + 1);
            posY -= (MozaicSteps[1] + 1);

            LogMessage("GoToNextMozaic", $"PosX: {posX}, PosY: {posY}");

            // Start with MozaicCenter (AZ,Alt)
            targetAz = MozaicCenter[0];   // stored as AZ
            targetAlt = MozaicCenter[1];  // stored as Alt

            if (MozaicSteps[0] <= 0) rotationAngle = 0.00;
            else rotationAngle = (MozaicCenter[0] - MozaicCorner[0]) / MozaicSteps[0];
            targetAz += posX * rotationAngle;

            if (MozaicSteps[1] <= 0) rotationAngle = 0.00;
            else rotationAngle = (MozaicCenter[1] - MozaicCorner[1]) / MozaicSteps[1];
            targetAlt += posY * rotationAngle;

            LogMessage("GoToNextMozaic", $"TargetAz: {targetAz}, TargetALT: {targetAlt}");

            try
            {
                // Use async slew to avoid blocking; adjust order Azimuth, Altitude
                SecondMount.SlewToAltAzAsync(targetAz, targetAlt);
                return true;
            }
            catch
            {
                return false;
            }
        }

        // MRXXX: DONE: Initialize Mozaic data: MozaicCovered[], MozaicPosition, MozaicInitialized
        private void InitializeMozaic()
        {
            int total;
            int i;
            try
            {
                // Ensure sensible step counts
                if (MozaicSteps == null || MozaicSteps.Length < 2)
                    MozaicSteps = new int[] { 0, 0 };

                if (MozaicSteps[0] < 0) MozaicSteps[0] = 0;
                if (MozaicSteps[1] < 0) MozaicSteps[1] = 0;

                total = ( 2 * MozaicSteps[0] + 3) * ( 2 * MozaicSteps[1] + 3);

                // Allocate coverage array and mark all as not covered
                if (MozaicCovered == null || MozaicCovered.Length < total)
                    MozaicCovered = new bool[total];

                for (i = 0; i < total; i++)
                    MozaicCovered[i] = false;

                // Fill border of the MozaicCovered with "true"
                for (i = 0; i < 2 * MozaicSteps[0] + 3; i++)
                {
                    MozaicCovered[i] = true;
                    MozaicCovered[total - i - 1] = true;
                }
                for (i = 2 * MozaicSteps[0] + 3; i < total; i += 2 * MozaicSteps[0] + 3)
                {
                    MozaicCovered[i - 1] = true;
                    MozaicCovered[i] = true;
                }

                // Set current position if not set yet
                if (MozaicPosition < 0 || MozaicPosition >= total || MozaicCovered[MozaicPosition])
                    MozaicPosition = 2 * MozaicSteps[0] + 4;
                MozaicCovered[MozaicPosition] = false;

                // Successfully initialized!
                MozaicInitialized = true;
                LogMessage("InitializeMozaic", $"Initialized mosaic: Steps {2*MozaicSteps[0]+1}x{2*MozaicSteps[1]+1}, total {total}");
            }
            catch (Exception ex)
            {
                MozaicCovered = null;
                MozaicInitialized = false;
                LogMessage("InitializeMozaic", $"Initialization failed: {ex}");
            }
        }

        // Finds the next uncovered mosaic cell and updates MozaicPosition.
        // stepAzimuth/stepAltitude are currently unused by this simple strategy but kept for future logic.
        private int CalculateNext(int stepAzimuth, int stepAltitude)
        {
            bool initializationNeeded = false;
            int step = 0;

            try
            {
                if (MozaicInitialized)
                {
                    if (stepAltitude == 0) step = 1;                 // Go RA++
                    else step = 2 * MozaicSteps[0] + 3;              // Go DEC++

                    if (MozaicCovered[MozaicPosition + step])
                        step = -step;                                // Go OPOSITE ( same direction )

                    if (MozaicCovered[MozaicPosition + step])
                    {
                        if (stepAltitude != 0) step = 1;             // Go RA++ ( other direction ) 
                        else step = 2 * MozaicSteps[0] + 3;          // Go DEC++ ( other direction )
                    }

                    if (MozaicCovered[MozaicPosition + step])
                        step = -step;                                // Go OPOSITE ( same direction )

                    if (MozaicCovered[MozaicPosition + step])
                        initializationNeeded = true;                 // All 4 directions are already COVERED - restart mozaic!

                }

                if (!MozaicInitialized)
                    initializationNeeded = true;                     // Reastart mozaic when not initialized already

            }
            catch
            {
                initializationNeeded = true;                         // Restart mozaic in case of errors
            }

            if (initializationNeeded)
            {
                // Reasrt the mozaic
                InitializeMozaic();
                step = 0;                                            // Stay at the current position!
            }

            // Return calculated NEXT posiotion ( NOT move )
            return MozaicPosition + step;

        }


        #endregion
    }


    // MRXXX: NONE Checked if needed to implement IDisposable for TelescopeDevice class to ensure proper cleanup of resources.
    /*
    class TelescopeDevice : IDisposable
    {
        public string Id;
        public string Name;
        private ASCOM.DriverAccess.Telescope driver;
        private bool disposedValue;

        public TelescopeDevice(string id, string name)
        {
            Id = id;
            Name = name;
            driver = null;
        }

        ~TelescopeDevice()
        {
             // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
             Dispose(disposing: false);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    // Dispose managed state (managed objects = driver)
                    driver?.Dispose();
                }

                Id = null;
                Name = null;
                driver = null;
                disposedValue = true;
            }
        }

        public void Dispose()
        {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
        }
    }
    */

}
