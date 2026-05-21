using CliniCPIntegration.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MySqlConnector;
using System.Data;
using System.Net;
using System.Text.Json;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace CliniCPIntegration;

public class Function1
{

    private readonly ILogger _logger;
    private readonly MySqlDataHelper _helper;
    private readonly IConfiguration _config;
    public Function1(ILoggerFactory loggerFactory, MySqlDataHelper helper, IConfiguration config)
    {
        _logger = loggerFactory.CreateLogger<Function1>();
        _helper = helper;
        _config = config;
    }

    [Function("Function1")]
    public async Task<HttpResponseData> Run(
            [HttpTrigger(AuthorizationLevel.Function, "get", "post")] HttpRequestData req)
    {

        _logger.LogInformation("Master to Tenants sync started at: {time}", DateTime.UtcNow);

        // 1. Load pending master records
        var dt = await _helper.ExecuteStoredProcToDataTableAsync("Master", "patients_not_synched_to_cp", null);
        if (dt.Rows.Count == 0)
        {
            _logger.LogInformation("No pending master records for reverse sync.");
        }
        foreach (DataRow row in dt.Rows)
        {
            string masterRecordId = row["ng_id"]?.ToString() ?? "";

            try
            {
                // --------------------------
                // 2. Determine the target tenant
                // --------------------------
                string tenantId = row["source"]?.ToString() ?? "";
                if (string.IsNullOrWhiteSpace(tenantId))
                {
                    _logger.LogError("Record {id} has NO source tenant; skipping.", masterRecordId);
                    continue;
                }

                // --------------------------
                // 3. Build dictionary for tenant record
                // --------------------------
                var dict = _helper.RowToDictionary(row);

                // --------------------------
                // 4. UP SERT back to tenant DB
                // --------------------------
                await _helper.UpsertDynamicAsync(tenantId, "patients", dict, "patient_id");

                _logger.LogInformation(
                    "Reverse sync OK to tenant {tenant}, patient_id {id}",
                    tenantId, masterRecordId);

                // --------------------------
                // 5. mark master record as synced_back = 1
                // --------------------------
                await _helper.ExecuteNonQueryAsync(
                    "Master",
                    @"UPDATE cp_sync_consumers 
                          SET synched_to_cp = 1
                          WHERE cp_id = @id",
                    new[]
                    {
                            new MySqlParameter("@id", row["patient_id"])
                    }
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Reverse sync FAILED for master record {id} (tenant={tenant})",
                    masterRecordId,
                    row["source"]);
            }
        }



        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteStringAsync("Welcome to Azure Functions (Isolated)!");

        return response;
    }

}