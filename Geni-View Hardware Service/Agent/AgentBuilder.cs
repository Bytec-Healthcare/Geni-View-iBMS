using GeniView.Data.Agent;
using System.Reflection;

namespace GeniView.Hardware.Service.Agent
{
    /// <summary>
    /// Class to create Agent filling with properties.
    /// </summary>
    internal class AgentBuilder
    {
        public static Data.Agent.Agent Build()
        {
            Data.Agent.Agent a = new Data.Agent.Agent();
            AgentSettings agentSettings = AgentSettingsManager.GetSettings();

            a.AgentID = agentSettings.AgentID;
            a.Name = agentSettings.AgentName;
            a.Description = agentSettings.AgentDescription;
            a.OperatingSystem = Hardware.Service.Agent.MachineIdentification.GetOperatingSystemName();

            // MSDN: null when a managed assembly has been loaded from an unmanaged application.
            a.AgentVersion = Assembly.GetEntryAssembly()?.GetName().Version.ToString();

            return a;
        }
    }
}
