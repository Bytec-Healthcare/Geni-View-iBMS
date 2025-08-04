using GeniView.Hardware.Data;
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GeniView.Hardware.Logging
{
    class GeniViewDataRepository : DbContext
    {
        public GeniViewDataRepository() : base("GeniViewDataRepository")
        {
            string dataDirectoryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) + @"\Bytec\Geni-View Agent");

            if(!Directory.Exists(dataDirectoryPath))
            {
                try
                {
                    Directory.CreateDirectory(dataDirectoryPath);
                }
                catch (Exception)
                {

                    throw;
                }
            }

            // To set data directory dynamically, i.e. without hardcoding in config file. Use connectionString="|DataDirectory|\GeniViewDataRepository.sdf".
            AppDomain.CurrentDomain.SetData("DataDirectory", dataDirectoryPath);
        }

        public DbSet<Device> Devices { get; set; }

        public DbSet<Battery> Batteries { get; set; }
    }
}
