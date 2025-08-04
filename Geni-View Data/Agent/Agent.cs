using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GeniView.Data.Agent
{
    public class Agent
    {
        public long ID { get; set; }

        [Index(IsUnique = true)]
        [StringLength(40)]
        public string AgentID { get; set; }

        public string Name { get; set; }

        public string Description { get; set; }

        public string OperatingSystem { get; set; }

        public string AgentVersion { get; set; }

        public string AgentAddress { get; set; }

        public DateTime Timestamp { get; set; }
    }
}
