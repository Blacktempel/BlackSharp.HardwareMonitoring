// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.CommandLine
{
    /// <summary>
    /// Provides the update command line implementation used by the hardware monitoring system.
    /// </summary>
    public static class UpdateCommandLine
    {
        #region Fields

        /// <summary>
        /// Defines the fixed calling application arg value used by this component.
        /// </summary>
        public const string CallingApplicationArg = "--calling-app";

        /// <summary>
        /// Defines the fixed calling process ID arg value used by this component.
        /// </summary>
        public const string CallingProcessIDArg   = "--calling-process-id";

        /// <summary>
        /// Defines the fixed language arg value used by this component.
        /// </summary>
        public const string LanguageArg           = "--language";

        /// <summary>
        /// Defines the fixed repository owner arg value used by this component.
        /// </summary>
        public const string RepositoryOwnerArg    = "--repository-owner";

        /// <summary>
        /// Defines the fixed repository name arg value used by this component.
        /// </summary>
        public const string RepositoryNameArg     = "--repository-name";

        /// <summary>
        /// Defines the fixed source directory arg value used by this component.
        /// </summary>
        public const string SourceDirectoryArg    = "--source-directory";

        /// <summary>
        /// Defines the fixed start self update arg value used by this component.
        /// </summary>
        public const string StartSelfUpdateArg    = "--start-self-update";

        /// <summary>
        /// Defines the fixed start update arg value used by this component.
        /// </summary>
        public const string StartUpdateArg        = "--start-update";

        /// <summary>
        /// Defines the fixed start remote update arg value used by this component.
        /// </summary>
        public const string StartRemoteUpdateArg  = "--start-remote-update";

        /// <summary>
        /// Defines the fixed remote update job ID arg value used by this component.
        /// </summary>
        public const string RemoteUpdateJobIDArg  = "--remote-update-job-id";

        /// <summary>
        /// Defines the fixed remote update status path arg value used by this component.
        /// </summary>
        public const string RemoteUpdateStatusPathArg = "--remote-update-status-path";

        /// <summary>
        /// Defines the fixed remote update cancellation path arg value used by this component.
        /// </summary>
        public const string RemoteUpdateCancellationPathArg = "--remote-update-cancellation-path";

        /// <summary>
        /// Defines the maximum duration allowed for user cancellation timeout arg.
        /// </summary>
        public const string UserCancellationTimeoutArg = "--user-cancellation-timeout";

        /// <summary>
        /// Defines the fixed skip user opt out arg value used by this component.
        /// </summary>
        public const string SkipUserOptOutArg      = "--skip-user-opt-out";

        /// <summary>
        /// Defines the fixed repair arg value used by this component.
        /// </summary>
        public const string RepairArg             = "--repair";

        /// <summary>
        /// Defines the fixed trusted publisher arg value used by this component.
        /// </summary>
        public const string TrustedPublisherArg   = "--trusted-publisher";

        /// <summary>
        /// Defines the fixed trusted thumbprint arg value used by this component.
        /// </summary>
        public const string TrustedThumbprintArg  = "--trusted-thumbprint";

        /// <summary>
        /// Defines the fixed verify signatures arg value used by this component.
        /// </summary>
        public const string VerifySignaturesArg   = "--verify-signatures";

        #endregion
    }
}
