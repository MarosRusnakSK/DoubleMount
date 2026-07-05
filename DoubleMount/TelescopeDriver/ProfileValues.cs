using System;
using System.Reflection;
using System.Runtime.InteropServices;
using ASCOM.Utilities;

namespace ASCOM.DoubleMount.Telescope
{
    // MRXXX: DONE: Tested and clean-up
    [ComVisible(false)]
    internal class ProfileValues
    {
        // Add this property so the constructor assignment is valid
        private string ProfileName;
        private string DriverId;

        public ProfileValues()
        {
            DriverId = "Telescope.Unknown";
            ProfileName = "ProfileValue";
        }

        public ProfileValues(string driverId, string profileName)
        {
            ProfileName = profileName ?? throw new ArgumentNullException(nameof(profileName));
            DriverId = driverId ?? throw new ArgumentNullException(nameof(driverId));
        }

        public void Save()
        {
            if (string.IsNullOrEmpty(ProfileName)) return;

            Type selfType = GetType() ?? throw new Exception("ProfileValues::Save(): GetType = NULL");

            PropertyInfo[] selfProperties = selfType.GetProperties() ?? throw new Exception("ProfileValues::Save(): GetProperties = NULL");
            if (selfProperties.Length <= 0) return;

            using (var profile = new Profile())
            {
                profile.DeviceType = "Telescope";
                profile.WriteValue(DriverId, string.Empty, ProfileName, ProfileName); // Save Default registry value for this profile

                foreach (PropertyInfo selfProperty in selfProperties)
                {
                    // Process each property
                    string propName = selfProperty.Name;
                    string propValue = selfProperty.GetValue(this)?.ToString() ?? string.Empty;
                    if (!string.IsNullOrEmpty(propName))
                    {
                        profile.WriteValue(DriverId, propName, propValue, ProfileName);
                    }
                }
            }
        }

        public void Read()
        {
            if (string.IsNullOrEmpty(ProfileName)) return;

            Type selfType = GetType() ?? throw new Exception("ProfileValues::ReadProfile(): GetType = NULL");

            PropertyInfo[] selfProperties = selfType.GetProperties() ?? throw new Exception("ProfileValues::ReadProfile(): GetProperties = NULL");
            if (selfProperties.Length <= 0) return;

            using (var profile = new Profile())
            {
                profile.DeviceType = "Telescope";

                foreach (PropertyInfo selfProperty in selfProperties)
                {
                    // Process each property
                    string propName = selfProperty.Name;
                    if (!string.IsNullOrEmpty(propName))
                    {
                        string propValue = profile.GetValue(DriverId, propName, ProfileName, string.Empty) ?? string.Empty;
                        selfProperty.SetValue(this, propValue);
                    }
                }
            }
        }

    }

    class ProfileValuesHardware : ProfileValues
    {
        // The first mount to be used in the double mount configuration
        public string FirstMount { get; set; }
        // The second mount to be used in the double mount configuration
        public string SecondMount { get; set; }
        public string TraceLoggerEnabled { get; set; }

        public ProfileValuesHardware() : base()
        {
            FirstMount = string.Empty;
            SecondMount = string.Empty;
            TraceLoggerEnabled = string.Empty;
        }

        public ProfileValuesHardware(string driverId, string profileName) : base(driverId, profileName)
        {
            FirstMount = string.Empty;
            SecondMount = string.Empty;
            TraceLoggerEnabled = string.Empty;
        }

    }

    class ProfileValuesTelescope : ProfileValues
    {
        public string Latitude { get; set; }
        public string Longitude { get; set; }
        
        public ProfileValuesTelescope() : base()
        {
            Latitude = string.Empty;
            Longitude = string.Empty;
        }

        public ProfileValuesTelescope(string driverId, string profileName) : base(driverId, profileName)
        {
            Latitude = string.Empty;
            Longitude = string.Empty;
        }

    }

}
