// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages;
using System.Text.Json.Serialization;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Provides generated JSON metadata for concrete protocol messages.
    /// </summary>
    [JsonSourceGenerationOptions(
        GenerationMode = JsonSourceGenerationMode.Metadata,
        PropertyNameCaseInsensitive = true)]
    [JsonSerializable(typeof(ACPITableChunkProtocolMessage                          ))]
    [JsonSerializable(typeof(ACPITableSnapshotProtocolMessage                       ))]
    [JsonSerializable(typeof(CancelRemoteUpdateProtocolMessage                      ))]
    [JsonSerializable(typeof(CheckRemoteUpdateProtocolMessage                       ))]
    [JsonSerializable(typeof(CommandResultProtocolMessage                           ))]
    [JsonSerializable(typeof(ErrorProtocolMessage                                   ))]
    [JsonSerializable(typeof(GetACPITableChunkProtocolMessage                       ))]
    [JsonSerializable(typeof(GetACPITableSnapshotProtocolMessage                    ))]
    [JsonSerializable(typeof(GetHardwareReportProtocolMessage                       ))]
    [JsonSerializable(typeof(GetRecordedSensorHistoryProtocolMessage                ))]
    [JsonSerializable(typeof(GetRemoteUpdateStatusProtocolMessage                   ))]
    [JsonSerializable(typeof(GetSensorWarningRulesProtocolMessage                   ))]
    [JsonSerializable(typeof(GetServiceConfigurationProtocolMessage                 ))]
    [JsonSerializable(typeof(GetServiceProcessCpuSampleProtocolMessage              ))]
    [JsonSerializable(typeof(HardwareReportProtocolMessage                          ))]
    [JsonSerializable(typeof(HardwareUpdateProtocolMessage                          ))]
    [JsonSerializable(typeof(HelloProtocolMessage                                   ))]
    [JsonSerializable(typeof(HelloResultProtocolMessage                             ))]
    [JsonSerializable(typeof(PingProtocolMessage                                    ))]
    [JsonSerializable(typeof(PongProtocolMessage                                    ))]
    [JsonSerializable(typeof(RecordedSensorHistoryProtocolMessage                   ))]
    [JsonSerializable(typeof(RemoteUpdateStatusProtocolMessage                      ))]
    [JsonSerializable(typeof(RemoveSensorWarningRuleProtocolMessage                 ))]
    [JsonSerializable(typeof(RestartServiceProtocolMessage                          ))]
    [JsonSerializable(typeof(SensorWarningRulesProtocolMessage                      ))]
    [JsonSerializable(typeof(ServiceConfigurationProtocolMessage                    ))]
    [JsonSerializable(typeof(ServiceProcessCpuSampleProtocolMessage                 ))]
    [JsonSerializable(typeof(ServiceStoppingProtocolMessage                         ))]
    [JsonSerializable(typeof(SetAutomaticFanControlProtocolMessage                  ))]
    [JsonSerializable(typeof(SetHardwareCategoryUpdateIntervalsProtocolMessage      ))]
    [JsonSerializable(typeof(SetManualFanDutyPercentProtocolMessage                 ))]
    [JsonSerializable(typeof(SetServiceUpdateIntervalProtocolMessage                ))]
    [JsonSerializable(typeof(ShutdownServiceProtocolMessage                         ))]
    [JsonSerializable(typeof(StartRemoteUpdateProtocolMessage                       ))]
    [JsonSerializable(typeof(SubscribeUpdatesProtocolMessage                        ))]
    [JsonSerializable(typeof(TrayHelloProtocolMessage                               ))]
    [JsonSerializable(typeof(TrayReadyProtocolMessage                               ))]
    [JsonSerializable(typeof(UpdateCredentialsProtocolMessage                       ))]
    [JsonSerializable(typeof(UpdateHardwareMonitoringProtocolMessage                ))]
    [JsonSerializable(typeof(UpdateServiceConfigurationAndCredentialsProtocolMessage))]
    [JsonSerializable(typeof(UpdateServiceConfigurationProtocolMessage              ))]
    [JsonSerializable(typeof(UpdateSubscriptionProtocolMessage                      ))]
    [JsonSerializable(typeof(UpsertSensorWarningRuleProtocolMessage                 ))]
    internal sealed partial class HardwareMonitorProtocolJsonContext : JsonSerializerContext
    {
    }
}
