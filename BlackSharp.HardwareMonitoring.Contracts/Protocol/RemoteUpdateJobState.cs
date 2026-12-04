// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Defines the supported remote update job state values.
    /// </summary>
    public enum RemoteUpdateJobState
    {
        /// <summary>
        /// Indicates that no remote update job state option is selected.
        /// </summary>
        None            = 0,

        /// <summary>
        /// Identifies the checking remote update job state option.
        /// </summary>
        Checking        = 1,

        /// <summary>
        /// Identifies the update available remote update job state option.
        /// </summary>
        UpdateAvailable = 2,

        /// <summary>
        /// Identifies the waiting for user remote update job state option.
        /// </summary>
        WaitingForUser  = 3,

        /// <summary>
        /// Identifies the downloading remote update job state option.
        /// </summary>
        Downloading     = 4,

        /// <summary>
        /// Identifies the verifying remote update job state option.
        /// </summary>
        Verifying       = 5,

        /// <summary>
        /// Identifies the applying remote update job state option.
        /// </summary>
        Applying        = 6,

        /// <summary>
        /// Identifies the restarting remote update job state option.
        /// </summary>
        Restarting      = 7,

        /// <summary>
        /// Identifies the completed remote update job state option.
        /// </summary>
        Completed       = 8,

        /// <summary>
        /// Identifies the no update remote update job state option.
        /// </summary>
        NoUpdate        = 9,

        /// <summary>
        /// Identifies the canceled remote update job state option.
        /// </summary>
        Canceled        = 10,

        /// <summary>
        /// Identifies the failed remote update job state option.
        /// </summary>
        Failed          = 11,
    }
}
