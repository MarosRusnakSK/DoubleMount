using ASCOM.Utilities;
using System;
using System.Collections;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ASCOM.DoubleMount.Telescope
{
    [ComVisible(false)] // Form not registered for COM!
    public partial class SetupDialogForm : Form
    {
        const string NO_DRIVER_MESSAGE = "No telescope drivers found";
        TraceLogger tl; // Holder for a reference to the driver's trace logger

        public SetupDialogForm(TraceLogger tlDriver)
        {
            InitializeComponent();

            // Save the provided trace logger for use within the setup dialogue
            tl = tlDriver;

            // Initialise current values of user settings from the ASCOM Profile
            InitUI();
        }

        private void CmdOK_Click(object sender, EventArgs e) // OK button event handler
        {
            // Place any validation constraint checks here and update the state variables with results from the dialogue

            tl.Enabled = chkTrace.Checked;
            TelescopeHardware.tl.Enabled = tl.Enabled;

            if (comboBoxTelescopeDriver1.SelectedItem == null)
            {
                tl.LogMessage("Setup OK", $"New configuration values - FirstMount: Not selected");
                TelescopeHardware.FirstMount = string.Empty;
            }
            else if (comboBoxTelescopeDriver1.SelectedItem.ToString() == NO_DRIVER_MESSAGE)
            {
                tl.LogMessage("Setup OK", $"New configuration values - FirstMount: No telescope drivers found / N/A");
                TelescopeHardware.FirstMount = string.Empty;
            }
            else
            {
                TelescopeHardware.FirstMount = comboBoxTelescopeDriver1.SelectedItem.ToString();
                tl.LogMessage("Setup OK", $"New configuration values - FirstMount: {TelescopeHardware.FirstMount}");
            }

            if (comboBoxTelescopeDriver2.SelectedItem == null)
            {
                tl.LogMessage("Setup OK", $"New configuration values - SecondMount: Not selected");
                TelescopeHardware.SecondMount = string.Empty;
            }
            else if (comboBoxTelescopeDriver2.SelectedItem.ToString() == NO_DRIVER_MESSAGE)
            {
                tl.LogMessage("Setup OK", $"New configuration values - SecondMount: No telescope drivers found / N/A");
                TelescopeHardware.SecondMount = string.Empty;
            }
            else
            {
                TelescopeHardware.SecondMount = comboBoxTelescopeDriver2.SelectedItem.ToString();
                if (TelescopeHardware.SecondMount == TelescopeHardware.FirstMount)
                    TelescopeHardware.SecondMount = string.Empty; // Prevent the same driver being selected for both mounts
                tl.LogMessage("Setup OK", $"New configuration values - SecondMount: {TelescopeHardware.SecondMount}");
            }

            TelescopeHardware.UpdateDriverProfile = checkBoxUpdateDriver.Checked;
            TelescopeHardware.UpdateMountProfiles = checkBoxUpdateMounts.Checked;
        }

        private void CmdCancel_Click(object sender, EventArgs e) // Cancel button event handler
        {
            Close();
        }

        private void BrowseToAscom(object sender, EventArgs e) // Click on ASCOM logo event handler
        {
            try
            {
                System.Diagnostics.Process.Start("https://ascom-standards.org/");
            }
            catch (Win32Exception noBrowser)
            {
                if (noBrowser.ErrorCode == -2147467259)
                    MessageBox.Show(noBrowser.Message);
            }
            catch (Exception other)
            {
                MessageBox.Show(other.Message);
            }
        }

        private void InitUI()
        {

            // Set the trace checkbox
            chkTrace.Checked = tl.Enabled;

            // Set list of telescope drivers for combo box in SetupDialogForm.
            // This is done by querying the ASCOM Profile for registered telescope drivers and populating the combo box with the results.
            comboBoxTelescopeDriver1.Items.Clear(); // Clear any existing entries
            comboBoxTelescopeDriver2.Items.Clear(); // Clear any existing entries
            foreach (KeyValuePair kv in TelescopeHardware.registeredTelescopeDevices)
                if (kv.Key.ToString() != Telescope.DriverProgId.ToString())
                {
                    comboBoxTelescopeDriver1.Items.Add(kv.Key);
                    if (kv.Key.ToString() == TelescopeHardware.FirstMount)
                    {
                        comboBoxTelescopeDriver1.SelectedItem = kv.Key;
                    }
                    else
                    {
                        comboBoxTelescopeDriver2.Items.Add(kv.Key);
                        if (kv.Key.ToString() == TelescopeHardware.SecondMount)
                        {
                            comboBoxTelescopeDriver2.SelectedItem = kv.Key;
                        }
                    }
                }

            if (comboBoxTelescopeDriver1.Items.Count == 0)
            {
                comboBoxTelescopeDriver1.Items.Add(NO_DRIVER_MESSAGE);
                comboBoxTelescopeDriver1.SelectedItem = NO_DRIVER_MESSAGE;
            }

            if (comboBoxTelescopeDriver2.Items.Count == 0)
            {
                comboBoxTelescopeDriver2.Items.Add(NO_DRIVER_MESSAGE);
                comboBoxTelescopeDriver2.SelectedItem = NO_DRIVER_MESSAGE;
            }

            textBoxCoordinates.Text = string.IsNullOrEmpty(TelescopeHardware.Latitude) ? "SITE NOT SET" : 
                TelescopeHardware.Latitude + ", " + TelescopeHardware.Longitude;

            checkBoxUpdateDriver.Checked = TelescopeHardware.UpdateDriverProfile;
            checkBoxUpdateMounts.Checked = TelescopeHardware.UpdateMountProfiles;

            tl.LogMessage("InitUI", 
                $"Set UI controls to Trace: {chkTrace.Checked}, FirstMount: {comboBoxTelescopeDriver1.SelectedItem}, SecondMount: {comboBoxTelescopeDriver2.SelectedItem}");

        }

        private void SetupDialogForm_Load(object sender, EventArgs e)
        {
            // Bring the setup dialogue to the front of the screen
            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;
            else
            {
                TopMost = true;
                Focus();
                BringToFront();
                TopMost = false;
            }
        }
    }
}