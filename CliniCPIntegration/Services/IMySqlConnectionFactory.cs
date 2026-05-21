using MySqlConnector;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CliniCPIntegration.Services
{
    public interface IMySqlConnectionFactory
    {
        MySqlConnection GetConnection(string tenantId);
    }

}
