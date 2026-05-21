using Microsoft.Extensions.Configuration;
using MySqlConnector;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CliniCPIntegration.Services
{
    public class MySqlConnectionFactory : IMySqlConnectionFactory
    {
        private readonly IConfiguration _config;
        public MySqlConnectionFactory(IConfiguration config)
        {
            _config = config;
        }
        public MySqlConnection GetConnection(string tenantId)
        {
            // 1. Try tenant connection
            var conn = _config[$"Tenants:{tenantId}:ConnectionString"];

            // 2. Try master connection
            if (string.IsNullOrEmpty(conn))
                conn = _config[$"Master:ConnectionString"];

            // 3. If still null → error
            if (string.IsNullOrEmpty(conn))
                throw new Exception($"No DB configured for tenant or master: {tenantId}");

            return new MySqlConnection(conn);
        }
    }
}
