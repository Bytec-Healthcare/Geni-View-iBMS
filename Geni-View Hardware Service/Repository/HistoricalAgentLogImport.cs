using Microsoft.EntityFrameworkCore;
using NLog;
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace GeniView.Hardware.Service.Repository
{
    /// <summary>
    /// Copies readings the previous Geni-View Agent already saved, so a date
    /// range can include days from before this application was opened.
    /// </summary>
    public static class HistoricalAgentLogImport
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        private static readonly HashSet<string> RequiredNumbers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "IsDeactivated", "DeviceType", "DesignCapacity", "DesignVoltage", "FirmwareVersion",
            "BatteryConfiguration", "BatteryPackFirmwareVersion", "BatteryChemistry",
            "DeviceCapacity", "BatteriesPresent", "BatteriesPresentCount",
            "BatteriesPoweringSystem", "BatteriesPoweringSystemCount",
            "BatteriesCharging", "BatteriesChargingCount", "Bay", "Status",
            "EventType", "Source", "IsHandled"
        };

        public static void ImportIfPresent()
        {
            try
            {
                string dataDirectory = GeniViewDataPaths.DataDirectory;
                if (string.IsNullOrWhiteSpace(dataDirectory))
                    return;

                string markerPath = Path.Combine(dataDirectory, "historical-agent-import.done");
                if (File.Exists(markerPath))
                {
                    ImportSavedDeviceEvents();
                    return;
                }

                string sourcePath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "Bytec",
                    "Geni-View Agent",
                    "GeniViewDataRepository.sdf");
                if (File.Exists(sourcePath) == false)
                    return;

                string workDirectory = Path.Combine(Path.GetTempPath(), "GeniView-history-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(workDirectory);
                string copyPath = Path.Combine(workDirectory, "GeniViewDataRepository.sdf");
                File.Copy(sourcePath, copyPath, true);

                try
                {
                    if (ExportTables(copyPath, workDirectory) == false)
                        return;

                    int deviceLogs;
                    int batteryLogs;
                    using (GeniViewDataRepository database = new GeniViewDataRepository())
                    {
                        DbConnection connection = database.Database.GetDbConnection();
                        connection.Open();
                        Dictionary<long, long> devices = ImportDevices(connection, Path.Combine(workDirectory, "devices.tsv"));
                        Dictionary<long, long> batteries = ImportBatteries(connection, Path.Combine(workDirectory, "batteries.tsv"));
                        deviceLogs = ImportLogs(connection, Path.Combine(workDirectory, "agent-device-logs.tsv"), "AgentDeviceLogs", "Device_ID", "DeviceID", devices, "DeviceID");
                        batteryLogs = ImportLogs(connection, Path.Combine(workDirectory, "agent-battery-logs.tsv"), "AgentBatteryLogs", "Battery_ID", "BatteryID", batteries, "BatteryID");
                    }

                    File.WriteAllText(markerPath, DateTime.Now.ToString("o", CultureInfo.InvariantCulture)
                        + Environment.NewLine
                        + "device logs " + deviceLogs.ToString(CultureInfo.InvariantCulture)
                        + Environment.NewLine
                        + "battery logs " + batteryLogs.ToString(CultureInfo.InvariantCulture));
                    Logger.Info("Imported {0} saved device readings and {1} saved battery readings from the previous agent.", deviceLogs, batteryLogs);
                    ImportSavedDeviceEvents();
                }
                finally
                {
                    try
                    {
                        Directory.Delete(workDirectory, true);
                    }
                    catch (Exception ex)
                    {
                        Logger.Warn(ex, "The temporary copy of the previous agent store could not be removed.");
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Importing saved logs from the previous agent did not finish.");
            }
        }

        private static void ImportSavedDeviceEvents()
        {
            string dataDirectory = GeniViewDataPaths.DataDirectory;
            if (string.IsNullOrWhiteSpace(dataDirectory))
                return;

            string markerPath = Path.Combine(dataDirectory, "historical-events-import.done");
            if (File.Exists(markerPath))
                return;

            string sourcePath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Bytec",
                "Geni-View Agent",
                "GeniViewDataRepository.sdf");
            if (File.Exists(sourcePath) == false)
                return;

            string workDirectory = Path.Combine(Path.GetTempPath(), "GeniView-events-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(workDirectory);
            string copyPath = Path.Combine(workDirectory, "GeniViewDataRepository.sdf");
            File.Copy(sourcePath, copyPath, true);

            try
            {
                if (ExportTables(copyPath, workDirectory, EventExportScript, "device-events.tsv") == false)
                    return;

                int imported;
                using (GeniViewDataRepository database = new GeniViewDataRepository())
                {
                    DbConnection connection = database.Database.GetDbConnection();
                    connection.Open();
                    imported = ImportEvents(connection, Path.Combine(workDirectory, "device-events.tsv"));
                }

                File.WriteAllText(markerPath, DateTime.Now.ToString("o", CultureInfo.InvariantCulture)
                    + Environment.NewLine
                    + "events " + imported.ToString(CultureInfo.InvariantCulture));
                Logger.Info("Imported {0} saved device events from the previous agent.", imported);
            }
            finally
            {
                try
                {
                    Directory.Delete(workDirectory, true);
                }
                catch (Exception ex)
                {
                    Logger.Warn(ex, "The temporary copy of the previous agent store could not be removed.");
                }
            }
        }

        private static int ImportEvents(DbConnection connection, string path)
        {
            Dictionary<string, long> devices = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            using (DbCommand lookup = connection.CreateCommand())
            {
                lookup.CommandText = "SELECT ID, SerialNumber FROM Devices";
                using (DbDataReader reader = lookup.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        if (reader.IsDBNull(1))
                            continue;
                        devices[Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture)] = Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture);
                    }
                }
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            using (DbCommand existing = connection.CreateCommand())
            {
                existing.CommandText = "SELECT DeviceSerialNumber, UID, Timestamp FROM DeviceEvent";
                using (DbDataReader reader = existing.ExecuteReader())
                {
                    while (reader.Read())
                        seen.Add(Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture) + "\t" + reader.GetValue(1) + "\t" + reader.GetValue(2));
                }
            }

            int imported = 0;
            using (DbTransaction transaction = connection.BeginTransaction())
            {
                foreach (string[] row in ReadRows(path))
                {
                    string serial = Cell(row, "DeviceSerialNumber");
                    string uid = Cell(row, "UID");
                    string timestamp = Cell(row, "Timestamp");
                    long deviceId;
                    if (string.IsNullOrWhiteSpace(serial) || string.IsNullOrWhiteSpace(uid) || string.IsNullOrWhiteSpace(timestamp))
                        continue;
                    if (devices.TryGetValue(serial, out deviceId) == false)
                        continue;

                    string key = serial + "\t" + uid + "\t" + timestamp;
                    if (seen.Add(key) == false)
                        continue;

                    List<(string Name, string Value)> columns = new List<(string, string)>
                    {
                        ("DeviceID", deviceId.ToString(CultureInfo.InvariantCulture)),
                        ("DeviceSerialNumber", serial),
                        ("Description", Cell(row, "Description")),
                        ("UID", uid),
                        ("EventType", Cell(row, "EventType")),
                        ("EventTypeText", Cell(row, "EventTypeText")),
                        ("Source", Cell(row, "Source")),
                        ("SourceText", Cell(row, "SourceText")),
                        ("Timestamp", timestamp),
                        ("IsHandled", Cell(row, "IsHandled"))
                    };
                    Insert(connection, "DeviceEvent", columns, transaction);
                    imported++;
                }

                transaction.Commit();
            }

            return imported;
        }

        private static bool ExportTables(string sourcePath, string outputDirectory, string script = null, string expectedFile = null)
        {
            if (script == null)
                script = ExportScript;
            if (expectedFile == null)
                expectedFile = "agent-device-logs.tsv";

            string scriptPath = Path.Combine(outputDirectory, "export-history.ps1");
            File.WriteAllText(scriptPath, script, new UTF8Encoding(false));

            ProcessStartInfo start = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + scriptPath + "\" -Source \"" + sourcePath + "\" -Output \"" + outputDirectory + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };

            using (Process process = Process.Start(start))
            {
                if (process.WaitForExit(120000) == false)
                {
                    try
                    {
                        process.Kill();
                    }
                    catch (Exception)
                    {
                    }

                    Logger.Error("Reading the previous agent store took too long.");
                    return false;
                }

                string error = process.StandardError.ReadToEnd();
                if (process.ExitCode != 0)
                {
                    Logger.Error("Reading the previous agent store failed. {0}", error);
                    return false;
                }
            }

            return File.Exists(Path.Combine(outputDirectory, expectedFile));
        }

        private static Dictionary<long, long> ImportDevices(DbConnection connection, string path)
        {
            Dictionary<long, long> map = new Dictionary<long, long>();
            foreach (string[] row in ReadRows(path))
            {
                long oldId = ParseLong(Cell(row, "ID"));
                string serial = Cell(row, "SerialNumber");
                if (oldId == 0 || string.IsNullOrWhiteSpace(serial))
                    continue;

                long existing = ScalarLong(connection, "SELECT ID FROM Devices WHERE SerialNumber = $serial", ("$serial", serial));
                if (existing == 0)
                {
                    existing = Insert(connection, "Devices", new[]
                    {
                        Column("IsDeactivated", Cell(row, "IsDeactivated")),
                        Column("SerialNumber", serial),
                        Column("FirmwareVersion", Cell(row, "FirmwareVersion")),
                        Column("Manufacturer", Cell(row, "Manufacturer")),
                        Column("ProductName", Cell(row, "ProductName")),
                        Column("DeviceType", Cell(row, "DeviceType"))
                    });
                }

                map[oldId] = existing;
            }

            return map;
        }

        private static Dictionary<long, long> ImportBatteries(DbConnection connection, string path)
        {
            Dictionary<long, long> map = new Dictionary<long, long>();
            foreach (string[] row in ReadRows(path))
            {
                long oldId = ParseLong(Cell(row, "ID"));
                string code = Cell(row, "SerialNumberCode");
                if (oldId == 0 || string.IsNullOrWhiteSpace(code))
                    continue;

                long existing = ScalarLong(connection, "SELECT ID FROM Batteries WHERE SerialNumberCode = $code", ("$code", code));
                if (existing == 0)
                {
                    existing = Insert(connection, "Batteries", new[]
                    {
                        Column("IsDeactivated", Cell(row, "IsDeactivated")),
                        Column("DesignCapacity", Cell(row, "DesignCapacity")),
                        Column("DesignVoltage", Cell(row, "DesignVoltage")),
                        Column("SerialNumberCode", code),
                        Column("SerialNumber", Cell(row, "SerialNumber")),
                        Column("FirmwareVersion", Cell(row, "FirmwareVersion")),
                        Column("BatteryConfiguration", Cell(row, "BatteryConfiguration")),
                        Column("BatteryPackFirmwareVersion", Cell(row, "BatteryPackFirmwareVersion")),
                        Column("BatteryChemistry", Cell(row, "BatteryChemistry")),
                        Column("BatteryTechnology", Cell(row, "BatteryTechnology"))
                    });
                }

                map[oldId] = existing;
            }

            return map;
        }

        private static int ImportLogs(DbConnection connection, string path, string table, string sourceKey, string targetKey, Dictionary<long, long> owners, string ownerColumn)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            using (DbCommand existing = connection.CreateCommand())
            {
                existing.CommandText = "SELECT " + ownerColumn + ", Timestamp, " + (table == "AgentBatteryLogs" ? "Bay" : "0") + " FROM " + table;
                using (DbDataReader reader = existing.ExecuteReader())
                {
                    while (reader.Read())
                        seen.Add(reader.GetValue(0) + "\t" + Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) + "\t" + reader.GetValue(2));
                }
            }

            int imported = 0;
            using (DbTransaction transaction = connection.BeginTransaction())
            {
                foreach (string[] row in ReadRows(path))
                {
                    long oldOwner = ParseLong(Cell(row, sourceKey));
                    long newOwner;
                    if (oldOwner == 0 || owners.TryGetValue(oldOwner, out newOwner) == false)
                        continue;

                    string timestamp = Cell(row, "Timestamp");
                    if (string.IsNullOrWhiteSpace(timestamp))
                        continue;

                    string bay = table == "AgentBatteryLogs" ? Cell(row, "Bay") : "0";
                    string key = newOwner.ToString(CultureInfo.InvariantCulture) + "\t" + timestamp + "\t" + bay;
                    if (seen.Add(key) == false)
                        continue;

                    List<(string Name, string Value)> columns = new List<(string, string)>();
                    columns.Add((targetKey, newOwner.ToString(CultureInfo.InvariantCulture)));
                    foreach (KeyValuePair<string, string> cell in row.Cells())
                    {
                        if (cell.Key == "ID" || cell.Key == "Agent_ID" || cell.Key == sourceKey)
                            continue;
                        columns.Add((cell.Key, cell.Value));
                    }

                    Insert(connection, table, columns, transaction);
                    imported++;
                }

                transaction.Commit();
            }

            return imported;
        }

        private static long Insert(DbConnection connection, string table, IList<(string Name, string Value)> columns, DbTransaction transaction = null)
        {
            StringBuilder names = new StringBuilder();
            StringBuilder values = new StringBuilder();
            using (DbCommand command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                for (int i = 0; i < columns.Count; i++)
                {
                    if (i > 0)
                    {
                        names.Append(',');
                        values.Append(',');
                    }

                    names.Append(columns[i].Name);
                    values.Append("$p" + i.ToString(CultureInfo.InvariantCulture));
                    DbParameter parameter = command.CreateParameter();
                    parameter.ParameterName = "$p" + i.ToString(CultureInfo.InvariantCulture);
                    parameter.Value = ValueFor(columns[i].Name, columns[i].Value);
                    command.Parameters.Add(parameter);
                }

                command.CommandText = "INSERT INTO " + table + " (" + names + ") VALUES (" + values + "); SELECT last_insert_rowid();";
                object result = command.ExecuteScalar();
                return result == null || result is DBNull ? 0 : Convert.ToInt64(result, CultureInfo.InvariantCulture);
            }
        }

        private static object ValueFor(string column, string value)
        {
            if (string.IsNullOrEmpty(value))
                return RequiredNumbers.Contains(column) ? (object)0 : DBNull.Value;
            return value;
        }

        private static long ScalarLong(DbConnection connection, string sql, (string Name, string Value) parameter)
        {
            using (DbCommand command = connection.CreateCommand())
            {
                command.CommandText = sql;
                DbParameter sqlParameter = command.CreateParameter();
                sqlParameter.ParameterName = parameter.Name;
                sqlParameter.Value = parameter.Value;
                command.Parameters.Add(sqlParameter);
                object result = command.ExecuteScalar();
                if (result == null || result is DBNull)
                    return 0;
                return Convert.ToInt64(result, CultureInfo.InvariantCulture);
            }
        }

        private static long ParseLong(string value)
        {
            long parsed;
            return long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) ? parsed : 0;
        }

        private static IEnumerable<string[]> ReadRows(string path)
        {
            using (StreamReader reader = new StreamReader(path))
            {
                string headerLine = reader.ReadLine();
                if (headerLine == null)
                    yield break;

                string[] headers = headerLine.Split('\t');
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length == 0)
                        continue;

                    string[] cells = line.Split('\t');
                    string[] row = new string[headers.Length * 2];
                    for (int i = 0; i < headers.Length && i < cells.Length; i++)
                    {
                        row[i * 2] = headers[i];
                        row[i * 2 + 1] = cells[i];
                    }

                    yield return row;
                }
            }
        }

        private static string Cell(string[] row, string name)
        {
            for (int i = 0; i + 1 < row.Length; i += 2)
            {
                if (string.Equals(row[i], name, StringComparison.OrdinalIgnoreCase))
                    return row[i + 1] ?? "";
            }

            return "";
        }

        private static IEnumerable<KeyValuePair<string, string>> Cells(this string[] row)
        {
            for (int i = 0; i + 1 < row.Length; i += 2)
            {
                if (string.IsNullOrEmpty(row[i]) == false)
                    yield return new KeyValuePair<string, string>(row[i], row[i + 1] ?? "");
            }
        }

        private static (string Name, string Value) Column(string name, string value)
        {
            return (name, value ?? "");
        }

        private const string ExportScript = """
param(
    [string]$Source,
    [string]$Output
)
$dll = "C:\Program Files\Microsoft SQL Server Compact Edition\v4.0\Desktop\System.Data.SqlServerCe.dll"
if (-not (Test-Path $dll)) { Write-Error "SQL Compact is not installed"; exit 2 }
Add-Type -Path $dll
$connection = New-Object System.Data.SqlServerCe.SqlCeConnection ("Data Source=" + $Source)
$connection.Open()
function Export-Table([string]$name, [string]$sql) {
    $command = $connection.CreateCommand()
    $command.CommandText = $sql
    $reader = $command.ExecuteReader()
    $writer = New-Object System.IO.StreamWriter((Join-Path $Output ($name + ".tsv")), $false, [Text.UTF8Encoding]::new($false))
    $headers = @()
    for ($i = 0; $i -lt $reader.FieldCount; $i++) { $headers += $reader.GetName($i) }
    $writer.WriteLine(($headers -join "`t"))
    while ($reader.Read()) {
        $cells = @()
        for ($i = 0; $i -lt $reader.FieldCount; $i++) {
            $value = $reader.GetValue($i)
            if ($null -eq $value -or $value -is [DBNull]) { $text = "" }
            elseif ($value -is [bool]) { if ($value) { $text = "1" } else { $text = "0" } }
            elseif ($value -is [datetime]) { $text = ([datetime]$value).ToString("yyyy-MM-dd HH:mm:ss") }
            else { $text = [string]::Format([Globalization.CultureInfo]::InvariantCulture, "{0}", $value) }
            $cells += $text.Replace("`t", " ").Replace("`r", " ").Replace("`n", " ")
        }
        $writer.WriteLine(($cells -join "`t"))
    }
    $writer.Close()
    $reader.Close()
}
Export-Table "devices" "SELECT ID, IsDeactivated, SerialNumber, FirmwareVersion, Manufacturer, ProductName, DeviceType FROM Devices"
Export-Table "batteries" "SELECT ID, IsDeactivated, DesignCapacity, DesignVoltage, SerialNumberCode, SerialNumber, FirmwareVersion, BatteryConfiguration, BatteryPackFirmwareVersion, BatteryChemistry, BatteryTechnology FROM Batteries"
Export-Table "agent-device-logs" "SELECT ID, Status_StatusText, Status_Status, Status_StatusRaw, Status_Temperature, PowerInput_Voltage, PowerInput_Current, PowerOutput_Voltage, PowerOutput_Current, DeviceCapacity, TimeEstimate_Estimate, TimeEstimate_EstimateMode, TimeEstimate_EstimateDescription, IsExternalPowerInputApplied, IsExternalPowerInputNotGood, BatteriesPresentText, BatteriesPresent, BatteriesPresentCount, BatteriesPoweringSystemText, BatteriesPoweringSystem, BatteriesPoweringSystemCount, BatteriesChargingText, BatteriesCharging, BatteriesChargingCount, InternalDeviceLogCount, Location_IsUnknown, Location_Longitude, Location_Lattitude, Timestamp, Agent_ID, Device_ID FROM AgentDeviceLogs"
Export-Table "agent-battery-logs" "SELECT ID, Bay, OperatingData_Voltage, OperatingData_Current, OperatingData_AverageCurrent, OperatingData_CycleCount, OperatingData_BatteryOperatingStatus_StatusAText, OperatingData_BatteryOperatingStatus_StatusA, OperatingData_BatteryOperatingStatus_StatusARaw, OperatingData_BatteryOperatingStatus_StatusBText, OperatingData_BatteryOperatingStatus_StatusB, OperatingData_BatteryOperatingStatus_StatusBRaw, SlowChangingDataA_RelativeStateOfCharge, SlowChangingDataA_AbsoluteStateOfCharge, SlowChangingDataA_RemainingCapacity, SlowChangingDataA_EndOfLifeCapacity, SlowChangingDataA_DischargeCapacity, SlowChangingDataA_CalculatedCapacity, SlowChangingDataB_PassedCharge, SlowChangingDataB_BatteryInternalTemperature, SlowChangingDataB_AverageTimeToEmpty, SlowChangingDataB_AverageTimeToFull, SlowChangingDataB_AvailableEnergy, SlowChangingDataB_AvailablePower, SlowChangingDataB_DisplayBoardTemperature, SlowChangingDataB_DisplayBoardStatus_PerceivedStateOfCharge, SlowChangingDataB_DisplayBoardStatus_ActiveLEDs, SlowChangingDataB_DisplayBoardStatus_IsDisplayFlashing, SlowChangingDataB_DisplayBoardStatus_IsDisplayRed, SlowChangingDataB_DisplayBoardStatus_ChargeMode, SlowChangingDataB_DisplayBoardStatus_StatusRaw, SlowChangingDataB_LifeTime, TimeEstimate_Estimate, TimeEstimate_EstimateMode, TimeEstimate_EstimateDescription, Status, StatusText, InternalBatteryLogCount, DeviceSerialNumber, Timestamp, Agent_ID, Battery_ID FROM AgentBatteryLogs"
$connection.Close()
exit 0
""";

        private const string EventExportScript = """
param(
    [string]$Source,
    [string]$Output
)
$dll = "C:\Program Files\Microsoft SQL Server Compact Edition\v4.0\Desktop\System.Data.SqlServerCe.dll"
if (-not (Test-Path $dll)) { Write-Error "SQL Compact is not installed"; exit 2 }
Add-Type -Path $dll
$connection = New-Object System.Data.SqlServerCe.SqlCeConnection ("Data Source=" + $Source)
$connection.Open()
$command = $connection.CreateCommand()
$command.CommandText = "SELECT DeviceSerialNumber, Description, UID, EventType, EventTypeText, Source, SourceText, Timestamp, IsHandled FROM DeviceEvents"
$reader = $command.ExecuteReader()
$writer = New-Object System.IO.StreamWriter((Join-Path $Output "device-events.tsv"), $false, [Text.UTF8Encoding]::new($false))
$headers = @()
for ($header = 0; $header -lt $reader.FieldCount; $header++) { $headers += $reader.GetName($header) }
$writer.WriteLine(($headers -join "`t"))
while ($reader.Read()) {
    $cells = @()
    for ($column = 0; $column -lt $reader.FieldCount; $column++) {
        $value = $reader.GetValue($column)
        if ($null -eq $value -or $value -is [DBNull]) { $text = "" }
        elseif ($value -is [bool]) { if ($value) { $text = "1" } else { $text = "0" } }
        elseif ($value -is [datetime]) { $text = ([datetime]$value).ToString("yyyy-MM-dd HH:mm:ss") }
        elseif ($value -is [guid]) { $text = ([guid]$value).ToString("D") }
        else { $text = [string]::Format([Globalization.CultureInfo]::InvariantCulture, "{0}", $value) }
        $cells += $text.Replace("`t", " ").Replace("`r", " ").Replace("`n", " ")
    }
    $writer.WriteLine(($cells -join "`t"))
}
$writer.Close()
$reader.Close()
$connection.Close()
exit 0
""";
    }
}
