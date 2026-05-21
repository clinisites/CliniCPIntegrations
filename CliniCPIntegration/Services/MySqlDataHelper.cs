using CliniCPIntegration.Services;
using MySqlConnector;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CliniCPIntegration.Services
{
    public class MySqlDataHelper
    {
        private readonly IMySqlConnectionFactory _factory;

        public MySqlDataHelper(IMySqlConnectionFactory factory)
        {
            _factory = factory;
        }

        // Execute Stored Procedure and return DataTable
        public async Task<DataTable> ExecuteStoredProcToDataTableAsync(string tenantId, string procName, IEnumerable<MySqlParameter>? parameters = null, CancellationToken ct = default)
        {
            await using var conn = _factory.GetConnection(tenantId);
            await conn.OpenAsync(ct);

            using var cmd = new MySqlCommand(procName, conn)
            {
                CommandType = CommandType.StoredProcedure
            };

            if (parameters != null)
            {
                foreach (var p in parameters)
                    cmd.Parameters.Add(p);
            }

            using var reader = await cmd.ExecuteReaderAsync(ct);

            var dt = new DataTable(procName);
            var schema = reader.GetColumnSchema();

            foreach (var col in schema)
            {
                if (col.DataType == typeof(Guid))
                {
                    dt.Columns.Add(col.ColumnName!, typeof(string));
                }
                else
                {
                    dt.Columns.Add(col.ColumnName!, col.DataType ?? typeof(object));
                }
            }

            int fieldCount = reader.FieldCount;

            while (await reader.ReadAsync(ct))
            {
                var values = new object[fieldCount];
                reader.GetValues(values);
                dt.Rows.Add(values);
            }

            return dt;
        }
        // Execute SELECT query
        public async Task<DataTable> QueryToDataTableAsync(string tenantId, string sql, IEnumerable<MySqlParameter>? parameters = null, CancellationToken ct = default)
        {
            await using var conn = _factory.GetConnection(tenantId);
            await conn.OpenAsync(ct);

            using var cmd = new MySqlCommand(sql, conn)
            {
                CommandType = CommandType.Text
            };

            if (parameters != null)
                foreach (var p in parameters)
                    cmd.Parameters.Add(p);

            using var reader = await cmd.ExecuteReaderAsync(ct);

            var dt = new DataTable("Result");
            var schema = reader.GetColumnSchema();

            foreach (var col in schema)
                dt.Columns.Add(col.ColumnName ?? $"Col{dt.Columns.Count + 1}", col.DataType ?? typeof(object));

            var fieldCount = reader.FieldCount;

            while (await reader.ReadAsync(ct))
            {
                var values = new object[fieldCount];
                reader.GetValues(values);
                dt.Rows.Add(values);
            }

            return dt;
        }
        public async Task<int> ExecuteNonQueryAsync(string tenantId, string sqlQuery, IEnumerable<MySqlParameter>? parameters = null, CancellationToken ct = default)
        {
            await using var conn = _factory.GetConnection(tenantId);
            await conn.OpenAsync(ct);

            using var cmd = new MySqlCommand(sqlQuery, conn)
            {
                CommandType = CommandType.Text
            };

            if (parameters != null)
            {
                foreach (var p in parameters)
                    cmd.Parameters.Add(p);
            }

            return await cmd.ExecuteNonQueryAsync(ct);
        }
        public Dictionary<string, object?> RowToDictionary(DataRow row)
        {
            return row.Table.Columns
                .Cast<DataColumn>()
                .ToDictionary(
                    col => col.ColumnName,
                    col => row[col] == DBNull.Value ? null : row[col]
                );
        }
        public async Task<int> UpsertDynamicAsync(string TargettenantId, string table, Dictionary<string, object?> data, string pk)
        {
            var columns = string.Join(", ", data.Keys);
            var paramNames = string.Join(", ", data.Keys.Select(k => "@" + k));
            var updateSet = string.Join(", ",
                data.Keys.Where(k => !string.Equals(k, pk, StringComparison.OrdinalIgnoreCase))
                         .Select(k => $"{k}=VALUES({k})"));

            var sql = $@"INSERT INTO {table} ({columns}) VALUES ({paramNames}) ON DUPLICATE KEY UPDATE {updateSet};";

            var parameters = data.Select(kvp =>
                new MySqlParameter("@" + kvp.Key, kvp.Value ?? DBNull.Value));

            return await ExecuteNonQueryAsync(TargettenantId, sql, parameters);
        }
        public async Task MarkRecordSyncedAsync(string tenantId, string table, string pkColumn, object pkValue, CancellationToken ct = default)
        {
            string sql = $@"UPDATE {table} SET 
            synched_to_ng = 1,
            date_of_sync = UTC_TIMESTAMP()
            WHERE {pkColumn} = @id;
            ";

            var parameters = new[]
            {
                new MySqlParameter("@id", pkValue)
            };

            await ExecuteNonQueryAsync(tenantId, sql, parameters, ct);
        }
    }
}

