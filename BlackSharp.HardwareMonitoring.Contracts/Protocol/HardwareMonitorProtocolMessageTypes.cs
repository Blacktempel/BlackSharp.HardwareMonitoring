// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages;
using System.Text.Json.Serialization.Metadata;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Resolves a message kind to its generated JSON metadata.
    /// </summary>
    internal static class HardwareMonitorProtocolMessageTypes
    {
        #region Public

        /// <summary>
        /// Gets the JSON metadata for a concrete protocol message.
        /// </summary>
        /// <param name="kind">The message kind to resolve.</param>
        /// <returns>The generated metadata for the matching message type.</returns>
        /// <exception cref="InvalidDataException">The message kind is not supported.</exception>
        public static JsonTypeInfo GetTypeInfo(HardwareMonitorProtocolMessageKind kind)
        {
            var type = kind switch
            {
                HardwareMonitorProtocolMessageKind.Hello                                    => typeof(HelloProtocolMessage                                   ),
                HardwareMonitorProtocolMessageKind.HelloResult                              => typeof(HelloResultProtocolMessage                             ),
                HardwareMonitorProtocolMessageKind.SubscribeUpdates                         => typeof(SubscribeUpdatesProtocolMessage                        ),
                HardwareMonitorProtocolMessageKind.UpdateSubscription                       => typeof(UpdateSubscriptionProtocolMessage                      ),
                HardwareMonitorProtocolMessageKind.SetAutomaticFanControl                   => typeof(SetAutomaticFanControlProtocolMessage                  ),
                HardwareMonitorProtocolMessageKind.SetManualFanDutyPercent                  => typeof(SetManualFanDutyPercentProtocolMessage                 ),
                HardwareMonitorProtocolMessageKind.CommandResult                            => typeof(CommandResultProtocolMessage                           ),
                HardwareMonitorProtocolMessageKind.Error                                    => typeof(ErrorProtocolMessage                                   ),
                HardwareMonitorProtocolMessageKind.GetHardwareReport                        => typeof(GetHardwareReportProtocolMessage                       ),
                HardwareMonitorProtocolMessageKind.HardwareReport                           => typeof(HardwareReportProtocolMessage                          ),
                HardwareMonitorProtocolMessageKind.ShutdownService                          => typeof(ShutdownServiceProtocolMessage                         ),
                HardwareMonitorProtocolMessageKind.HardwareUpdate                           => typeof(HardwareUpdateProtocolMessage                          ),
                HardwareMonitorProtocolMessageKind.SetServiceUpdateInterval                 => typeof(SetServiceUpdateIntervalProtocolMessage                ),
                HardwareMonitorProtocolMessageKind.UpdateHardwareMonitoring                 => typeof(UpdateHardwareMonitoringProtocolMessage                ),
                HardwareMonitorProtocolMessageKind.RestartService                           => typeof(RestartServiceProtocolMessage                          ),
                HardwareMonitorProtocolMessageKind.GetServiceConfiguration                  => typeof(GetServiceConfigurationProtocolMessage                 ),
                HardwareMonitorProtocolMessageKind.ServiceConfiguration                     => typeof(ServiceConfigurationProtocolMessage                    ),
                HardwareMonitorProtocolMessageKind.UpdateServiceConfiguration               => typeof(UpdateServiceConfigurationProtocolMessage              ),
                HardwareMonitorProtocolMessageKind.UpdateCredentials                        => typeof(UpdateCredentialsProtocolMessage                       ),
                HardwareMonitorProtocolMessageKind.Ping                                     => typeof(PingProtocolMessage                                    ),
                HardwareMonitorProtocolMessageKind.Pong                                     => typeof(PongProtocolMessage                                    ),
                HardwareMonitorProtocolMessageKind.UpdateServiceConfigurationAndCredentials => typeof(UpdateServiceConfigurationAndCredentialsProtocolMessage),
                HardwareMonitorProtocolMessageKind.SetHardwareCategoryUpdateIntervals       => typeof(SetHardwareCategoryUpdateIntervalsProtocolMessage      ),
                HardwareMonitorProtocolMessageKind.TrayHello                                => typeof(TrayHelloProtocolMessage                               ),
                HardwareMonitorProtocolMessageKind.TrayReady                                => typeof(TrayReadyProtocolMessage                               ),
                HardwareMonitorProtocolMessageKind.ServiceStopping                          => typeof(ServiceStoppingProtocolMessage                         ),
                HardwareMonitorProtocolMessageKind.GetRecordedSensorHistory                 => typeof(GetRecordedSensorHistoryProtocolMessage                ),
                HardwareMonitorProtocolMessageKind.RecordedSensorHistory                    => typeof(RecordedSensorHistoryProtocolMessage                   ),
                HardwareMonitorProtocolMessageKind.GetSensorWarningRules                    => typeof(GetSensorWarningRulesProtocolMessage                   ),
                HardwareMonitorProtocolMessageKind.SensorWarningRules                       => typeof(SensorWarningRulesProtocolMessage                      ),
                HardwareMonitorProtocolMessageKind.UpsertSensorWarningRule                  => typeof(UpsertSensorWarningRuleProtocolMessage                 ),
                HardwareMonitorProtocolMessageKind.RemoveSensorWarningRule                  => typeof(RemoveSensorWarningRuleProtocolMessage                 ),
                HardwareMonitorProtocolMessageKind.GetServiceProcessCpuSample               => typeof(GetServiceProcessCpuSampleProtocolMessage              ),
                HardwareMonitorProtocolMessageKind.ServiceProcessCpuSample                  => typeof(ServiceProcessCpuSampleProtocolMessage                 ),
                HardwareMonitorProtocolMessageKind.GetACPITableSnapshot                     => typeof(GetACPITableSnapshotProtocolMessage                    ),
                HardwareMonitorProtocolMessageKind.ACPITableSnapshot                        => typeof(ACPITableSnapshotProtocolMessage                       ),
                HardwareMonitorProtocolMessageKind.GetACPITableChunk                        => typeof(GetACPITableChunkProtocolMessage                       ),
                HardwareMonitorProtocolMessageKind.ACPITableChunk                           => typeof(ACPITableChunkProtocolMessage                          ),
                HardwareMonitorProtocolMessageKind.CheckRemoteUpdate                        => typeof(CheckRemoteUpdateProtocolMessage                       ),
                HardwareMonitorProtocolMessageKind.StartRemoteUpdate                        => typeof(StartRemoteUpdateProtocolMessage                       ),
                HardwareMonitorProtocolMessageKind.GetRemoteUpdateStatus                    => typeof(GetRemoteUpdateStatusProtocolMessage                   ),
                HardwareMonitorProtocolMessageKind.CancelRemoteUpdate                       => typeof(CancelRemoteUpdateProtocolMessage                      ),
                HardwareMonitorProtocolMessageKind.RemoteUpdateStatus                       => typeof(RemoteUpdateStatusProtocolMessage                      ),
                _ => throw new InvalidDataException($"Unsupported protocol message kind: {kind}."),
            };

            return HardwareMonitorProtocolJsonContext.Default.GetTypeInfo(type)
                ?? throw new InvalidDataException($"JSON metadata is unavailable for {kind}.");
        }

        #endregion
    }
}
