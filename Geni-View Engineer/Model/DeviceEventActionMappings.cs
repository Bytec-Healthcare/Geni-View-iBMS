using System;
using System.Collections.Generic;
using System.Linq;

namespace GeniView.Engineer.Model
{
    internal static class DeviceEventActionMappings
    {
        public static DeviceEventActionRule GetActionRuleForEvent(Guid eventUId)
        {
            var actionRule = ActionMappings.FirstOrDefault(x => x.EventUid == eventUId);
            if (actionRule == null)
                actionRule = DefaultActionMapping;

            return actionRule;
        }

        public static List<DeviceEventActionRule> ActionMappings { get; private set; }

        public static DeviceEventActionRule DefaultActionMapping { get; set; }

        static DeviceEventActionMappings()
        {
            DefaultActionMapping = new Model.DeviceEventActionRule()
            {
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = false
            };

            ActionMappings = new List<Model.DeviceEventActionRule>();

            #region From Internal Device Logs

            // IMPORTANT: Events triggered by InternalDeviceLog will have a challenge of knowing when to dismiss the event,
            // unlike Agent Device Logs events, clearing of the states will indicate the event is gone...
            // Make sure we are not missing out on important events with this thinking.

            // Battery Attached
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{30DF2195-2AF9-4766-B2EB-3A7950BA3584}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = false
            });

            // Battery Removed
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{337893EB-B8C0-4E10-974A-16EEBDF92A2B}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = false
            });

            // External Power Input Applied
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{B4E22FB3-A4C4-45BD-A80E-17A268659A85}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = false
            });

            // External Power Input Removed
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{12D74D9D-0EA0-42EC-B19F-F15F8CA35ABF}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = false
            });

            // Standby Mode Activated
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{1A1E26D4-267A-4576-9C37-FE1D77949B8F}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = false
            });

            // Standby Mode Deactivated
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{74688061-D7EA-4BA6-A3B8-A24A614863AB}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = false
            });

            // Low Battery Warning
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{FC9C06CD-5B49-4761-90A2-4A86150FDBA0}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = false
            });

            // Battery Authentication Failure
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{E838C770-AEA9-400B-BB37-321CAD14FFCE}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = false
            });

            // Load Present
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{7F9E2EBA-05AE-4A34-B6B1-27977E2C5C30}"),
                AddToEventHistory = true,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            // Load Removed
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{B38D5D53-70E1-453F-9BA0-D1099CE3218A}"),
                AddToEventHistory = true,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            // Overload Warning
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{F8D0E91C-2150-48E0-82A4-CD21EF272130}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = false
            });

            // Low Temperature Warning
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{81B6E8F6-D2A7-4E56-92EB-F82400B23AA9}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = false
            });

            // High Temperature Warning
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{64C99D9F-F37E-458A-B1E3-8C73D574A903}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = false
            });

            // SM Bus Communication Issue
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{C37937F0-9378-42D8-B3A9-D8C2758215AC}"),
                AddToEventHistory = true,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            // System Power-up
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{039A1FDE-8EFF-4BB6-B87B-F6340FB57A2E}"),
                AddToEventHistory = true,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            // System Power-down
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{7E862E40-BD1C-4A4F-8DC0-37E0F507EE0D}"),
                AddToEventHistory = true,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            // Automatic Power-down
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{1A4296CC-B977-43BD-910F-C53914FC68FF}"),
                AddToEventHistory = true,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            // Lost Comms with Fuel Gauge
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{1752A0DE-1DD8-46BF-8F51-156D2B361B7B}"),
                AddToEventHistory = true,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            // Factory Defaults Reset
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{17744954-240F-4E4A-A2B9-011F004F078E}"),
                AddToEventHistory = true,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            // Serial Number Updated
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{E000A3A2-D619-4475-B56A-FE5612D91860}"),
                AddToEventHistory = true,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            // Set Device to Firmware Mode
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{E36D8342-B648-47C4-BC9C-33A2D603708B}"),
                AddToEventHistory = true,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            // Sync Device Clock
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{69127B83-A6A2-49B2-A0A3-513B7B96D0C8}"),
                AddToEventHistory = true,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            // Periodic Data Logging Triggered
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{8AF4DDB7-0510-478A-ADF6-DCC72ED992A9}"),
                AddToEventHistory = false,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            // Battery 1 Switch OFF
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{541F52AB-C575-4576-AE7B-D647F2C81C11}"),
                AddToEventHistory = true,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            // Battery 2 Switch OFF
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{3B0A4528-E073-4677-9170-8F31EE8529D7}"),
                AddToEventHistory = true,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });


            // FET 1 Switch OFF
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{4E13901C-45B7-4157-ABBA-B3D7A82F878B}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = false
            });

            // FET 2 Switch OFF
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{501D0BB1-F15F-4680-B5A5-48CBC1FEB65B}"),
                AddToEventHistory = true,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            // Service Indicator Reset
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{EEBBBA37-67FA-49E8-B3D0-8A1B7E78009A}"),
                AddToEventHistory = true,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            // OEM ID Check Failed
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{1A6833A3-ADD1-47FE-A7A3-8917F61FBC78}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = false
            });

            // Battery 1 Service Indicator Reset
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{1E8DACFA-E5CA-4C02-9A28-610AF6E8C541}"),
                AddToEventHistory = true,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            // Battery 2 Service Indicator Reset
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{A806710D-B1E9-4D50-BBB0-8E85938BCC20}"),
                AddToEventHistory = true,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            // Battery 3 Service Indicator Reset
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{D64D1511-5E93-4C51-BAF4-E4C676239AB2}"),
                AddToEventHistory = true,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            // Battery 4 Service Indicator Reset
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{BE006E23-E7FF-4D11-8724-B76A29D88226}"),
                AddToEventHistory = true,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            // Battery 5 Service Indicator Reset
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{40FBCAD4-4955-49C6-AC5B-CDC8EC5EB2BB}"),
                AddToEventHistory = true,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            // Data Upload
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{5DCF3CD5-81A6-47C6-AFD3-300C0B02071D}"),
                AddToEventHistory = false,
                ShowPopupNotification = false,
                ShowSummaryScreenAlert = false
            });

            #endregion

            #region From Agent Device Logs

            // Battery 1 Failed Encryption
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{5EE641CF-A90E-4A4D-A674-2004B2330C5E}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = true
            });

            // Battery 2 Failed Encryption
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{BA51396C-713F-4C72-9E34-821902C2954A}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = true
            });

            // Battery 1 Over Temperature
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{3D902146-4CF4-48C5-A866-CD60EF724FE0}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = true
            });

            // Battery 2 Over Temperature
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{8748D6FC-5398-426A-8833-8207DAFFEE43}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = true
            });

            // Battery 1 Under Temperature
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{D335ABCF-2D9F-4DC9-A74A-40CFA6BE6BBB}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = true
            });

            // Battery 2 Under Temperature
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{61589C6A-BF7C-4451-A1EA-5095EA336699}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = true
            });

            // Battery 1 FET Failed
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{F5DF6384-6122-45E0-B52C-D5C09831269D}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = true
            });

            // Battery 2 FET Failed
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{A4CDD5C9-E185-4571-BFD9-5F46AE238BAA}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = true
            });

            // Short Circuit Protection Tripped
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{FB4C31C9-C80C-4E91-B69C-A24676A77EFC}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = true
            });

            // LTC Overcurrent Protection Tripped
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{96488729-20BB-4B56-A6A7-6D9E563BA9B1}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = true
            });

            // Firmware Overcurrent Detected
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{234F2890-3AA6-4FCF-97F5-C8CEAD62732E}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = true
            });

            // Firmware Overcurrent Tripped
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{4562ADE9-740C-4AB5-A3E5-0ECD39D76E43}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = true
            });

            // Battery 1 OEM Identification Incorrect
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{56D10889-B928-41FC-8C4F-CD1A48940F83}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = true
            });

            // Battery 2 OEM Identification Incorrect
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{427E8889-240A-41B2-8643-AF49A6DD46F9}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = true
            });

            // Device Power Level Low
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{44DD2CFF-CCF0-4DC5-A36B-3F2CD138A75B}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = true
            });

            // Device Power Level Critical
            ActionMappings.Add(new DeviceEventActionRule()
            {
                EventUid = new Guid("{1E8E3422-24F3-4064-A9EC-DE3C0EF6C063}"),
                AddToEventHistory = true,
                ShowPopupNotification = true,
                ShowSummaryScreenAlert = true
            });

            #endregion
        }
    }
}
