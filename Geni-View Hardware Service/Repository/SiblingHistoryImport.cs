using Microsoft.Data.Sqlite;
using NLog;
using System;
using System.Globalization;
using System.IO;

namespace GeniView.Hardware.Service.Repository
{
    /// <summary>
    /// Copies logs, events, and chart readings already saved by Geni-View User
    /// or Geni-View Engineer into this product's database. Each product keeps
    /// its own file, so Service would otherwise start with an empty history.
    /// </summary>
    public static class SiblingHistoryImport
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        public static void ImportIfPresent()
        {
            try
            {
                string dataDirectory = GeniViewDataPaths.DataDirectory;
                if (string.IsNullOrWhiteSpace(dataDirectory))
                    return;

                string markerPath = Path.Combine(dataDirectory, "sibling-history-import.done");
                if (File.Exists(markerPath))
                    return;

                string destinationPath = Path.Combine(dataDirectory, "GeniViewDataRepository.db");
                if (!File.Exists(destinationPath))
                    return;

                string commonData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                string[] sources =
                {
                    Path.Combine(commonData, "Bytec", "Geni-View User", "GeniViewDataRepository.db"),
                    Path.Combine(commonData, "Bytec", "Geni-View Engineer", "GeniViewDataRepository.db")
                };

                int copied = 0;
                using (SqliteConnection destination = new SqliteConnection("Data Source=" + destinationPath))
                {
                    destination.Open();
                    using (SqliteCommand setup = destination.CreateCommand())
                    {
                        setup.CommandText = "PRAGMA foreign_keys = OFF; PRAGMA journal_mode = WAL;";
                        setup.ExecuteNonQuery();
                    }

                    foreach (string sourcePath in sources)
                    {
                        if (!File.Exists(sourcePath))
                            continue;
                        if (string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(destinationPath), StringComparison.OrdinalIgnoreCase))
                            continue;

                        copied += CopySource(destination, sourcePath);
                    }
                }

                File.WriteAllText(markerPath, DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                Logger.Info("Saved readings already stored by the other Geni-View applications were copied. {0} rows added.", copied);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Copying saved readings from the other Geni-View applications failed.");
            }
        }

        private static int CopySource(SqliteConnection destination, string sourcePath)
        {
            string escaped = sourcePath.Replace("'", "''");
            using (SqliteCommand attach = destination.CreateCommand())
            {
                attach.CommandText = "ATTACH DATABASE '" + escaped + "' AS src;";
                attach.ExecuteNonQuery();
            }

            int copied = 0;
            using (SqliteTransaction transaction = destination.BeginTransaction())
            {
                copied += Execute(destination, transaction, @"
INSERT INTO main.Devices (IsDeactivated, SerialNumber, FirmwareVersion, Manufacturer, ProductName, DeviceType, CommunityID, GroupID)
SELECT s.IsDeactivated, s.SerialNumber, s.FirmwareVersion, s.Manufacturer, s.ProductName, s.DeviceType, NULL, NULL
FROM src.Devices s
WHERE s.SerialNumber IS NOT NULL AND s.SerialNumber != ''
AND NOT EXISTS (SELECT 1 FROM main.Devices d WHERE d.SerialNumber = s.SerialNumber);");

                copied += Execute(destination, transaction, @"
INSERT INTO main.Batteries (IsDeactivated, DesignCapacity, DesignVoltage, SerialNumberCode, SerialNumber, FirmwareVersion, BatteryConfiguration, BatteryPackFirmwareVersion, BatteryChemistry, BatteryTechnology, CommunityID, GroupID)
SELECT s.IsDeactivated, s.DesignCapacity, s.DesignVoltage, s.SerialNumberCode, s.SerialNumber, s.FirmwareVersion, s.BatteryConfiguration, s.BatteryPackFirmwareVersion, s.BatteryChemistry, s.BatteryTechnology, NULL, NULL
FROM src.Batteries s
WHERE s.SerialNumber IS NOT NULL AND s.SerialNumber != ''
AND NOT EXISTS (SELECT 1 FROM main.Batteries b WHERE b.SerialNumber = s.SerialNumber);");

                copied += Execute(destination, transaction, @"
INSERT INTO main.InternalDeviceLogs (LogIndex, EventCodeText, EventCode, EventCodeRaw, Timestamp, DeviceSerialNumber, BatteriesPresentText, BatteriesPresent, BatteriesPresentCount, BatteriesPresentRaw, BatteriesPoweringSystemText, BatteriesPoweringSystem, BatteriesPoweringSystemCount, BatteriesPoweringSystemRaw, BatteriesChargingText, BatteriesCharging, BatteriesChargingCount, BatteriesChargingRaw, Status_StatusText, Status_Status, Status_StatusRaw, Status_Temperature, PowerOutput_Voltage, PowerOutput_Current, RawData, DeviceID, AgentID)
SELECT s.LogIndex, s.EventCodeText, s.EventCode, s.EventCodeRaw, s.Timestamp, s.DeviceSerialNumber, s.BatteriesPresentText, s.BatteriesPresent, s.BatteriesPresentCount, s.BatteriesPresentRaw, s.BatteriesPoweringSystemText, s.BatteriesPoweringSystem, s.BatteriesPoweringSystemCount, s.BatteriesPoweringSystemRaw, s.BatteriesChargingText, s.BatteriesCharging, s.BatteriesChargingCount, s.BatteriesChargingRaw, s.Status_StatusText, s.Status_Status, s.Status_StatusRaw, s.Status_Temperature, s.PowerOutput_Voltage, s.PowerOutput_Current, s.RawData,
       (SELECT d.ID FROM main.Devices d WHERE d.SerialNumber = s.DeviceSerialNumber LIMIT 1), NULL
FROM src.InternalDeviceLogs s
WHERE NOT EXISTS (
    SELECT 1 FROM main.InternalDeviceLogs existing
    WHERE existing.DeviceSerialNumber = s.DeviceSerialNumber AND existing.LogIndex = s.LogIndex);");

                copied += Execute(destination, transaction, @"
INSERT INTO main.InternalBatteryLogs (Bay, UniqueLogIndex, LogIndex, EventCodeText, EventCode, EventCodeRaw, Timestamp, BatterySerialNumberCode, BatterySerialNumber, BatteryFirmwareVersion, DeviceSerialNumber, DeviceLogIndex, Voltage, Current, AverageCurrent, RelativeStateOfCharge, RemainingCapacity, OemIdentifier, CycleCount, BatteryOperatingStatus_StatusAText, BatteryOperatingStatus_StatusA, BatteryOperatingStatus_StatusARaw, BatteryOperatingStatus_StatusBText, BatteryOperatingStatus_StatusB, BatteryOperatingStatus_StatusBRaw, Temperature, CalculatedCapacity, Source, Status, StatusText, RawData, BatteryID, AgentID)
SELECT s.Bay, s.UniqueLogIndex, s.LogIndex, s.EventCodeText, s.EventCode, s.EventCodeRaw, s.Timestamp, s.BatterySerialNumberCode, s.BatterySerialNumber, s.BatteryFirmwareVersion, s.DeviceSerialNumber, s.DeviceLogIndex, s.Voltage, s.Current, s.AverageCurrent, s.RelativeStateOfCharge, s.RemainingCapacity, s.OemIdentifier, s.CycleCount, s.BatteryOperatingStatus_StatusAText, s.BatteryOperatingStatus_StatusA, s.BatteryOperatingStatus_StatusARaw, s.BatteryOperatingStatus_StatusBText, s.BatteryOperatingStatus_StatusB, s.BatteryOperatingStatus_StatusBRaw, s.Temperature, s.CalculatedCapacity, s.Source, s.Status, s.StatusText, s.RawData,
       (SELECT b.ID FROM main.Batteries b WHERE b.SerialNumber = s.BatterySerialNumber LIMIT 1), NULL
FROM src.InternalBatteryLogs s
WHERE NOT EXISTS (
    SELECT 1 FROM main.InternalBatteryLogs existing
    WHERE existing.DeviceSerialNumber = s.DeviceSerialNumber
      AND existing.BatterySerialNumber = s.BatterySerialNumber
      AND existing.LogIndex = s.LogIndex
      AND existing.DeviceLogIndex = s.DeviceLogIndex);");

                copied += Execute(destination, transaction, @"
INSERT INTO main.DeviceEvent (DeviceSerialNumber, Description, UID, EventType, EventTypeText, Source, SourceText, Timestamp, IsHandled, DeviceID, AgentID)
SELECT s.DeviceSerialNumber, s.Description, s.UID, s.EventType, s.EventTypeText, s.Source, s.SourceText, s.Timestamp, s.IsHandled,
       (SELECT d.ID FROM main.Devices d WHERE d.SerialNumber = s.DeviceSerialNumber LIMIT 1), NULL
FROM src.DeviceEvent s
WHERE NOT EXISTS (
    SELECT 1 FROM main.DeviceEvent existing
    WHERE existing.DeviceSerialNumber = s.DeviceSerialNumber
      AND existing.Timestamp = s.Timestamp
      AND existing.Description = s.Description
      AND IFNULL(existing.UID, '') = IFNULL(s.UID, ''));");

                copied += Execute(destination, transaction, @"
INSERT INTO main.AgentDeviceLogs (Status_StatusText, Status_Status, Status_StatusRaw, Status_Temperature, PowerInput_Voltage, PowerInput_Current, PowerOutput_Voltage, PowerOutput_Current, DeviceCapacity, TimeEstimate_Estimate, TimeEstimate_EstimateMode, TimeEstimate_EstimateDescription, IsExternalPowerInputApplied, IsExternalPowerInputNotGood, BatteriesPresentText, BatteriesPresent, BatteriesPresentCount, BatteriesPoweringSystemText, BatteriesPoweringSystem, BatteriesPoweringSystemCount, BatteriesChargingText, BatteriesCharging, BatteriesChargingCount, InternalDeviceLogCount, Location_IsUnknown, Location_Longitude, Location_Lattitude, Timestamp, DeviceID, AgentID)
SELECT s.Status_StatusText, s.Status_Status, s.Status_StatusRaw, s.Status_Temperature, s.PowerInput_Voltage, s.PowerInput_Current, s.PowerOutput_Voltage, s.PowerOutput_Current, s.DeviceCapacity, s.TimeEstimate_Estimate, s.TimeEstimate_EstimateMode, s.TimeEstimate_EstimateDescription, s.IsExternalPowerInputApplied, s.IsExternalPowerInputNotGood, s.BatteriesPresentText, s.BatteriesPresent, s.BatteriesPresentCount, s.BatteriesPoweringSystemText, s.BatteriesPoweringSystem, s.BatteriesPoweringSystemCount, s.BatteriesChargingText, s.BatteriesCharging, s.BatteriesChargingCount, s.InternalDeviceLogCount, s.Location_IsUnknown, s.Location_Longitude, s.Location_Lattitude, s.Timestamp,
       (SELECT d.ID FROM main.Devices d WHERE d.SerialNumber = sd.SerialNumber LIMIT 1), NULL
FROM src.AgentDeviceLogs s
JOIN src.Devices sd ON sd.ID = s.DeviceID
WHERE sd.SerialNumber IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM main.AgentDeviceLogs existing
    JOIN main.Devices md ON md.ID = existing.DeviceID
    WHERE md.SerialNumber = sd.SerialNumber AND existing.Timestamp = s.Timestamp);");

                copied += Execute(destination, transaction, @"
INSERT INTO main.AgentBatteryLogs (Bay, OperatingData_Voltage, OperatingData_Current, OperatingData_AverageCurrent, OperatingData_CycleCount, OperatingData_BatteryOperatingStatus_StatusAText, OperatingData_BatteryOperatingStatus_StatusA, OperatingData_BatteryOperatingStatus_StatusARaw, OperatingData_BatteryOperatingStatus_StatusBText, OperatingData_BatteryOperatingStatus_StatusB, OperatingData_BatteryOperatingStatus_StatusBRaw, SlowChangingDataA_RelativeStateOfCharge, SlowChangingDataA_AbsoluteStateOfCharge, SlowChangingDataA_RemainingCapacity, SlowChangingDataA_EndOfLifeCapacity, SlowChangingDataA_DischargeCapacity, SlowChangingDataA_CalculatedCapacity, SlowChangingDataB_PassedCharge, SlowChangingDataB_BatteryInternalTemperature, SlowChangingDataB_AverageTimeToEmpty, SlowChangingDataB_AverageTimeToFull, SlowChangingDataB_AvailableEnergy, SlowChangingDataB_AvailablePower, SlowChangingDataB_DisplayBoardTemperature, SlowChangingDataB_DisplayBoardStatus_PerceivedStateOfCharge, SlowChangingDataB_DisplayBoardStatus_ActiveLEDs, SlowChangingDataB_DisplayBoardStatus_IsDisplayFlashing, SlowChangingDataB_DisplayBoardStatus_IsDisplayRed, SlowChangingDataB_DisplayBoardStatus_ChargeMode, SlowChangingDataB_DisplayBoardStatus_StatusRaw, SlowChangingDataB_LifeTime, TimeEstimate_Estimate, TimeEstimate_EstimateMode, TimeEstimate_EstimateDescription, Status, StatusText, InternalBatteryLogCount, DeviceSerialNumber, Timestamp, BatteryID, AgentID)
SELECT s.Bay, s.OperatingData_Voltage, s.OperatingData_Current, s.OperatingData_AverageCurrent, s.OperatingData_CycleCount, s.OperatingData_BatteryOperatingStatus_StatusAText, s.OperatingData_BatteryOperatingStatus_StatusA, s.OperatingData_BatteryOperatingStatus_StatusARaw, s.OperatingData_BatteryOperatingStatus_StatusBText, s.OperatingData_BatteryOperatingStatus_StatusB, s.OperatingData_BatteryOperatingStatus_StatusBRaw, s.SlowChangingDataA_RelativeStateOfCharge, s.SlowChangingDataA_AbsoluteStateOfCharge, s.SlowChangingDataA_RemainingCapacity, s.SlowChangingDataA_EndOfLifeCapacity, s.SlowChangingDataA_DischargeCapacity, s.SlowChangingDataA_CalculatedCapacity, s.SlowChangingDataB_PassedCharge, s.SlowChangingDataB_BatteryInternalTemperature, s.SlowChangingDataB_AverageTimeToEmpty, s.SlowChangingDataB_AverageTimeToFull, s.SlowChangingDataB_AvailableEnergy, s.SlowChangingDataB_AvailablePower, s.SlowChangingDataB_DisplayBoardTemperature, s.SlowChangingDataB_DisplayBoardStatus_PerceivedStateOfCharge, s.SlowChangingDataB_DisplayBoardStatus_ActiveLEDs, s.SlowChangingDataB_DisplayBoardStatus_IsDisplayFlashing, s.SlowChangingDataB_DisplayBoardStatus_IsDisplayRed, s.SlowChangingDataB_DisplayBoardStatus_ChargeMode, s.SlowChangingDataB_DisplayBoardStatus_StatusRaw, s.SlowChangingDataB_LifeTime, s.TimeEstimate_Estimate, s.TimeEstimate_EstimateMode, s.TimeEstimate_EstimateDescription, s.Status, s.StatusText, s.InternalBatteryLogCount, s.DeviceSerialNumber, s.Timestamp,
       (SELECT b.ID FROM main.Batteries b WHERE b.SerialNumber = sb.SerialNumber LIMIT 1), NULL
FROM src.AgentBatteryLogs s
JOIN src.Batteries sb ON sb.ID = s.BatteryID
WHERE sb.SerialNumber IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM main.AgentBatteryLogs existing
    WHERE existing.DeviceSerialNumber = s.DeviceSerialNumber
      AND existing.Bay = s.Bay
      AND existing.Timestamp = s.Timestamp
      AND existing.BatteryID = (SELECT b.ID FROM main.Batteries b WHERE b.SerialNumber = sb.SerialNumber LIMIT 1));");

                transaction.Commit();
            }

            using (SqliteCommand detach = destination.CreateCommand())
            {
                detach.CommandText = "DETACH DATABASE src;";
                detach.ExecuteNonQuery();
            }

            Logger.Info("Copied saved readings from {0}.", sourcePath);
            return copied;
        }

        private static int Execute(SqliteConnection connection, SqliteTransaction transaction, string sql)
        {
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandTimeout = 300;
                command.CommandText = sql;
                command.ExecuteNonQuery();
                using (SqliteCommand changes = connection.CreateCommand())
                {
                    changes.Transaction = transaction;
                    changes.CommandText = "SELECT changes();";
                    object value = changes.ExecuteScalar();
                    return value == null || value == DBNull.Value ? 0 : Convert.ToInt32(value, CultureInfo.InvariantCulture);
                }
            }
        }
    }
}
